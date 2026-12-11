using System.Linq;
using Godot;
using Anomaly.Client.Shared;
using Anomaly.Client.Render;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.Models;
using Anomaly.Client.Shared.World;
using Anomaly.Protocol;

namespace Anomaly.Client;

public partial class MapRenderer
{
    private readonly HashSet<StaticRecord> _overlayAnimated = new();
    private readonly Dictionary<StaticRecord, List<(OmniLight3D Light, Vector3 Position, Vector3 Pivot, ModelPart Part)>> _modelLights = new();

    /// <summary>Visible local lights from model indicators; useful for repeatable state checks.</summary>
    public int ModelLightCount => _modelLights.Values.Sum(lights => lights.Count(l => l.Light.Visible));

    private void ClearModelLights(StaticRecord record)
    {
        if (!_modelLights.Remove(record, out var lights))
            return;
        foreach (var light in lights)
        {
            light.Light.Visible = false;
            light.Light.QueueFree();
        }
    }

    private void AddModelLight(StaticRecord record, ModelPart part, Vector3 pivot)
    {
        ModelPointLight spec = part.Light;
        System.Numerics.Vector3 color = part.Color ?? spec.Color;
        var scale = ModelMesh.Scale(record.Model, TileSpace.TileSize, WorldScale.WallHeight, WorldScale.TableTop);
        var light = new OmniLight3D
        {
            Visible = false,
            LightColor = new Color(color.X, color.Y, color.Z),
            LightEnergy = spec.Energy,
            OmniRange = spec.Range * scale.Horizontal,
            DistanceFadeEnabled = true,
            DistanceFadeBegin = 18f,
            DistanceFadeLength = 4f,
        };
        AddChild(light);
        if (!_modelLights.TryGetValue(record, out var lights))
            _modelLights[record] = lights = new();
        lights.Add((light, new Vector3(spec.Position.X * scale.Horizontal, spec.Position.Y * scale.Vertical, spec.Position.Z * scale.Horizontal), pivot, part));
    }

    private void StepModelLights()
    {
        foreach (var record in _modelLights)
            foreach (var light in record.Value)
            {
                Transform3D transform = light.Part.Pivot && light.Part.Degrees != 0f
                    ? HingeTransform(record.Key, light.Pivot, new Vector3(light.Part.Axis.X, light.Part.Axis.Y, light.Part.Axis.Z), light.Part.Degrees)
                    : new Transform3D(new Basis(Vector3.Up, record.Key.ModelYaw), record.Key.ModelOrigin + record.Key.CarryOffset);
                light.Light.Position = transform * (light.Position - (light.Part.Pivot ? light.Pivot : Vector3.Zero));
                light.Light.Visible = light.Part.LitAt(_clock);
            }
    }

    // Keep the overlay's own appearance, including nested charge/safety indicators on a defibrillator.
    // The model frame fixes the surface UVs; only its atlas picture changes during animation.
    private bool TryModelOverlayPicture(AppearanceEntry entry, ModelFrame frame, out int picture, out AtlasAnimation animation)
    {
        picture = -1;
        animation = null;
        foreach ((TableRef reference, AppearanceEntry overlay) in ModelOverlays.All(_tables, entry))
        {
            if (_tables.ResolveString(overlay.IconState) == frame.State)
            {
                bool found = IsSquareFrame(frame)
                    ? _atlas.TryPictureFacing(_tables, reference, frame.Dir, trim: false, out picture)
                    : _atlas.TryPictureFrame(_tables, reference, frame.Width, frame.Height, out picture);
                if (!found)
                    return false;
                _atlas.TryModelAnimation(_tables, reference, frame.Dir, frame.Width, frame.Height, out animation);
                return true;
            }
        }
        return false;
    }

    private void StepModelOverlayFrames()
    {
        foreach (StaticRecord record in _overlayAnimated)
            foreach ((PropInstance instance, AtlasAnimation animation) in record.OverlayFrames)
            {
                int picture = animation.Ids[animation.Timeline.FrameAt(_clock)];
                if (instance.Custom.R != picture % 2048 || instance.Custom.G != picture / 2048)
                    record.Batch.SetPieceCustom(instance, new Color(picture % 2048, picture / 2048, instance.Custom.B, instance.Custom.A));
            }
    }

    private string[] _standingPrefixes;

    /// <summary>Pixels a standing overlay (a tray's plant) is sunk into the model's overlay point.</summary>
    private const float PlantSink = 2f;

    // An overlay that stands in a model as tg's picture (ModelEntry.StandingOverlays: a hydroponics tray's plant), not painted on the model's faces.
    private bool IsStandingOverlay(TableRef overlay)
    {
        _standingPrefixes ??= _models?.Catalog.Entries.SelectMany(e => e.StandingOverlays).Distinct().ToArray() ?? System.Array.Empty<string>();
        return _standingPrefixes.Length > 0 && _replica != null && _replica.TryGetAppearance(overlay, out AppearanceEntry o)
            && _replica.ResolveResource(o.Icon) is string icon && _standingPrefixes.Any(p => icon.StartsWith(p, System.StringComparison.Ordinal));
    }

    private readonly Dictionary<StaticRecord, List<MeshInstance3D>> _standing = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Raster, Mesh> StandingMeshes = new();
    private static Shader _standingShader;

    /// <summary>
    /// tg's plant in a hydroponics tray or soil (seeds.dm get_tray_overlay): each overlay of the entry's <see cref="ModelEntry.StandingOverlays"/> icons stands as
    /// its picture made solid, one pixel thick (SpriteExtrusion), along the model's longer side, its feet on the model's <see cref="AttachPoints.Overlay"/> point
    /// (the tray's basin) or on the middle of its top. tg lifts it by pixel_z into the 2D tray; the model's basin holds it instead. It grows, ripens and dies
    /// with the overlay's state (the record is built again).
    /// </summary>
    private void AddStandingOverlays(StaticRecord record, AppearanceEntry entry, ModelEntry model)
    {
        if (model.StandingOverlays.Length == 0 || entry.OverlayCount == 0)
            return;
        Aabb? bounds = BoundsOf(record);
        Vector3? feet = null;
        foreach (AttachPoint p in _models.AttachPointsOf(model))
            if (p.Name == AttachPoints.Overlay)
            {
                Vector3 origin = record.ModelOrigin + record.CarryOffset;
                System.Numerics.Vector3 at = AttachPoints.Placed(p, new System.Numerics.Vector3(origin.X, origin.Y, origin.Z), record.ModelYaw).Position;
                feet = new Vector3(at.X, at.Y, at.Z);
            }
        if (feet == null && bounds is Aabb box)
            feet = new Vector3(box.GetCenter().X, box.End.Y, box.GetCenter().Z);
        if (feet == null)
            return;
        float pixel = TileSpace.TileSize / AppearanceCompositor.DefaultIconSize;
        // tg's plant sprites end in a row or two of soil; sunk by those pixels it grows out of the basin instead of standing on its water
        feet -= new Vector3(0f, PlantSink * pixel, 0f);
        // the picture's plane runs along the model's longer side (x, or z turned a quarter)
        Basis along = bounds is Aabb b && b.Size.Z > b.Size.X ? new Basis(Vector3.Up, Mathf.Pi / 2f) : Basis.Identity;
        foreach (TableRef reference in entry.Overlays)
        {
            if (!IsStandingOverlay(reference) || !_textures.TryGet(_tables, reference, ByondDir.South, 0, out ComposedRaster raster, out _))
                continue;
            Mesh mesh = StandingMeshes.GetValue(raster.Image, image => StandingMesh(image, raster.OriginX + AppearanceCompositor.DefaultIconSize / 2.0, pixel));
            if (mesh == null)
                continue;
            var node = new MeshInstance3D { Name = "Standing", Mesh = mesh, Transform = new Transform3D(along, feet.Value), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(node);
            if (!_standing.TryGetValue(record, out var nodes))
                _standing[record] = nodes = new();
            nodes.Add(node);
        }
    }

    // What stands in or lies on a carried model (a dragged tray's plant, a rolled bed's sheet) moves with it.
    private void MoveStanding(StaticRecord record, Vector3 by)
    {
        if (by == Vector3.Zero)
            return;
        if (_standing.TryGetValue(record, out var nodes))
            foreach (MeshInstance3D node in nodes)
                node.Position += by;
        foreach (var laid in _laidSheets.Values)
            if (laid.Bed == record && GodotObject.IsInstanceValid(laid.Node))
                laid.Node.Position += by;
    }

    private void ClearStandingOverlays(StaticRecord record)
    {
        _sheetBoxes.Remove(record);
        if (!_standing.Remove(record, out var nodes))
            return;
        foreach (MeshInstance3D node in nodes)
            node.QueueFree();
    }

    // The picture's solid, its lowest drawn row's bottom at the origin under the icon's middle (x: pixels from the picture's left); null when nothing is drawn.
    private static Mesh StandingMesh(Raster image, double middleX, float pixel)
    {
        int bottom = -1;
        for (int i = 3; i < image.Pixels.Length; i += 4)
            if (image.Pixels[i] >= SpriteExtrusion.AlphaCut)
                bottom = i / 4 / image.Width;
        if (bottom < 0)
            return null;
        ExtrudedSprite solid = SpriteExtrusion.Build(image, middleX, bottom + 1, pixel, thicknessPixels: 1f);
        if (solid == null)
            return null;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        var positions = new Vector3[solid.Positions.Length / 3];
        var normals = new Vector3[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = new Vector3(solid.Positions[i * 3], solid.Positions[i * 3 + 1], solid.Positions[i * 3 + 2]);
            normals[i] = new Vector3(solid.Normals[i * 3], solid.Normals[i * 3 + 1], solid.Normals[i * 3 + 2]);
        }
        var uvs = new Vector2[solid.Uvs.Length / 2];
        for (int i = 0; i < uvs.Length; i++)
            uvs[i] = new Vector2(solid.Uvs[i * 2], solid.Uvs[i * 2 + 1]);
        arrays[(int)Mesh.ArrayType.Vertex] = positions;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = solid.Indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        _standingShader ??= GD.Load<Shader>("res://shaders/extruded_picture.gdshader");
        var material = new ShaderMaterial { Shader = _standingShader };
        material.SetShaderParameter("picture", ImageTexture.CreateFromImage(AppearanceTextures.ToImage(solid.Texture)));
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    // The pick box of a bedsheet laid on a bed (world metres), clicked over the bed (CollectStatic).
    private readonly Dictionary<StaticRecord, Aabb> _sheetBoxes = new();

    // A moving bedsheet (EntityLayer's) laid on a bed: its tile, its picture, the bed under it, its node and its pick box.
    private readonly Dictionary<long, (Vector3I Cell, TableRef Look, StaticRecord Bed, MeshInstance3D Node, Aabb Box)> _laidSheets = new();

    // A static bedsheet on a bed's tile: laid on the mattress (LaySheet), tracked with the record's standing overlays.
    private bool TryAddSheetOnBed(StaticRecord record)
    {
        Placed p = record.Placed;
        StaticRecord bed = BedAt(p.X, p.Y, p.Z);
        if (bed == null || LaySheet(bed, Look(record), out Aabb box) is not MeshInstance3D node)
            return false;
        if (!_standing.TryGetValue(record, out var nodes))
            _standing[record] = nodes = new();
        nodes.Add(node);
        _sheetBoxes[record] = box;
        return true;
    }

    /// <summary>
    /// A moving bedsheet at rest on (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) (EntityLayer: one put on a bed, tucked over a sleeper):
    /// true when a bed model is there, the sheet then laid on its mattress (its billboard hidden); false, and any sheet it laid before taken up, otherwise.
    /// </summary>
    public bool TrySheetOnBed(long id, int x, int y, int z, TableRef look)
    {
        StaticRecord bed = BedAt(x, y, z);
        var cell = new Vector3I(x, y, z);
        if (_laidSheets.TryGetValue(id, out var laid))
        {
            if (laid.Bed == bed && laid.Cell == cell && laid.Look.Equals(look) && GodotObject.IsInstanceValid(laid.Node))
                return true;
            TakeSheet(id);
        }
        if (bed == null || LaySheet(bed, look, out Aabb box) is not MeshInstance3D node)
            return false;
        _laidSheets[id] = (cell, look, bed, node, box);
        return true;
    }

    /// <summary>Takes up the sheet <see cref="TrySheetOnBed"/> laid for a moving bedsheet (it left the bed, or it is gone).</summary>
    public void TakeSheet(long id)
    {
        if (_laidSheets.Remove(id, out var laid) && GodotObject.IsInstanceValid(laid.Node))
            laid.Node.QueueFree();
    }

    // The bed model built on the tile (a RestOnTop model: a bed, a stretcher), or null.
    private StaticRecord BedAt(int x, int y, int z) =>
        _models != null && _byCell.TryGetValue((x, y, z), out List<StaticRecord> here)
            ? here.Find(r => r.Model is { RestOnTop: true } && r.Instances.Count > 0 && _models.TopOf(r.Model) > 0f)
            : null;

    /// <summary>
    /// A bedsheet on a bed (bedsheet_bin.dm: tg draws its picture over the bed's): its south picture laid flat on the mattress in the bed model's frame,
    /// across the share of the bed's width tg's sheet covers of the bed's picture (to the pillow) and over the bed's depth; its world pick box with it.
    /// Null when the picture or the bed's measures are not there yet.
    /// </summary>
    private MeshInstance3D LaySheet(StaticRecord bed, TableRef look, out Aabb box)
    {
        box = default;
        if (_textures == null || !_models.TryFaceOf(bed.Model, out var face) || _models.FrontOf(bed.Model) <= 0f
            || !_textures.TryGet(_tables, look, ByondDir.South, 0, out ComposedRaster sheet, out _))
            return null;
        Raster image = sheet.Image;
        AtlasBuilder.TrimBounds(image, out int left, out int top, out int width, out int height);
        if (width <= 0 || height <= 0)
            return null;
        // the bed's drawn columns in icon pixels (its whole icon when unknown): the white sheet covers 22 of the bed's 30
        float bedLeft = 0f, bedWidth = image.Width;
        if (_textures.TryGet(_tables, Look(bed), ByondDir.South, 0, out ComposedRaster bedPicture, out _))
        {
            AtlasBuilder.TrimBounds(bedPicture.Image, out int bx, out _, out int bw, out _);
            if (bw > 0)
                (bedLeft, bedWidth) = (bx - bedPicture.OriginX, bw);
        }
        float from = Mathf.Clamp((left - sheet.OriginX - bedLeft) / bedWidth, 0f, 1f), to = Mathf.Clamp((left + width - sheet.OriginX - bedLeft) / bedWidth, 0f, 1f);
        float x0 = face.MinX + from * (face.MaxX - face.MinX), x1 = face.MinX + to * (face.MaxX - face.MinX);
        // shortcut: the bed's depth is taken as symmetric about its origin (FrontOf both ways); measure its back when a bed model is not centred
        float depth = _models.FrontOf(bed.Model), y = _models.LieTopOf(bed.Model) + 0.005f;
        if (x1 - x0 <= 0f)
            return null;
        // the picture's top row lies at the bed's back (-z), as tg's top-down picture of a south-facing bed
        float u0 = (float)left / image.Width, u1 = (float)(left + width) / image.Width, v0 = (float)top / image.Height, v1 = (float)(top + height) / image.Height;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new[] { new Vector3(x0, y, -depth), new Vector3(x1, y, -depth), new Vector3(x1, y, depth), new Vector3(x0, y, depth) };
        arrays[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up };
        arrays[(int)Mesh.ArrayType.TexUV] = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1) };
        arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 };
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        _standingShader ??= GD.Load<Shader>("res://shaders/extruded_picture.gdshader");
        var material = new ShaderMaterial { Shader = _standingShader };
        material.SetShaderParameter("picture", ImageTexture.CreateFromImage(AppearanceTextures.ToImage(image)));
        mesh.SurfaceSetMaterial(0, material);
        // IgnoreOcclusionCulling: the wall occluders' coarse depth test culled the flat sheet's zero-height bounds from some sides
        var node = new MeshInstance3D { Name = "SheetOnBed", Mesh = mesh, Transform = new Transform3D(new Basis(Vector3.Up, bed.ModelYaw), bed.ModelOrigin + bed.CarryOffset),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true };
        AddChild(node);
        box = node.Transform * new Aabb(new Vector3(x0, y - 0.01f, -depth), new Vector3(x1 - x0, 0.03f, 2f * depth));
        return node;
    }
}
