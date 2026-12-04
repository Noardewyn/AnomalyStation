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

    private void ClearStandingOverlays(StaticRecord record)
    {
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
}
