using System.Linq;
using Godot;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Client.Render;

/// <summary>
/// DEVIATION(DV1434): tg's plumbing connection stubs, drawn in the world instead of on the machines. A side a duct (or another machine)
/// meets gets half of tg's straight duct on the machine's tile, from that edge to the centre, in the duct's colour and shifted by its layer
/// as the ducts are, so the pipe runs on under the machine. While the player holds a plumbing tool, each free side gets an arrow at its
/// edge in tg's colour (red in, blue out), pointing into the machine for an input and out of it for an output; it pulses, and what the
/// machine's model hides of it shows faintly through.
/// </summary>
public partial class PlumbingMarkers : Node3D
{
    private const string DuctIcon = "icons/obj/pipes_n_cables/hydrochem/fluid_ducts.dmi";
    private const double RescanSeconds = 0.25;
    private const int Radius = 16; // tiles around the player
    private const float DuctLift = 0.012f; // a hair over the floor, as the ducts lie
    private const float ArrowHeight = 0.02f; // lying on the floor, over the ducts
    private const float XrayAlpha = 0.5f; // the part of an arrow the machine's model hides

    private readonly List<MeshInstance3D> _pool = new();
    private readonly Dictionary<uint, ShaderMaterial> _ducts = new();
    private readonly Dictionary<uint, StandardMaterial3D> _arrows = new();
    private Shader _ductShader;
    private QuadMesh _halfDuct;
    private ImageTexture _halfDuctTexture;
    private ArrayMesh _arrowMesh;
    private double _nextScan;
    private bool _toolShown;
    private int _used;

    /// <summary>
    /// Draws the half ducts of the plumbing machines around (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>), and their
    /// free sides' arrows while <paramref name="tool"/>, rescanning the replica a few times a second.
    /// </summary>
    public void Step(double clock, IAppearanceSource tables, ReplicaWorld replica, IconLibrary icons, int x, int y, int z, bool tool)
    {
        if (replica == null || tables == null)
        {
            Visible = false;
            return;
        }
        Visible = true;
        Pulse(clock);
        if (clock < _nextScan && tool == _toolShown)
            return;
        _nextScan = clock + RescanSeconds;
        _toolShown = tool;
        _halfDuctTexture ??= HalfDuct(icons);
        var things = new List<PlumbingMarks.Thing>();
        foreach (ReplicaEntity e in replica.Entities)
        {
            EntityState s = e.State;
            if (s.Z == z && Math.Abs(s.X - x) <= Radius && Math.Abs(s.Y - y) <= Radius)
                things.Add(new PlumbingMarks.Thing(s.X, s.Y, s.Z, s.Dir, s.Appearance));
        }
        _used = 0;
        foreach (PlumbingMark mark in PlumbingMarks.Of(tables, things))
        {
            if (mark.Joined)
                PlaceDuct(mark);
            else if (tool)
                PlaceArrow(mark);
        }
        for (int i = _used; i < _pool.Count; i++)
            _pool[i].Visible = false;
    }

    // the tile's centre at the mark's duct layer (ducts.dm Initialize: pixel_x and pixel_y both shifted), and the way out of its side
    private static (Vector3 Centre, Basis Out, Vector3 Outward) Frame(PlumbingMark mark, float lift)
    {
        float shift = PlumbingMarks.OffsetPixels(mark.Layer) * TileSpace.TileSize / 32f;
        (int dx, int dy) = PlumbingMarks.Step(mark.Side);
        var centre = new Vector3(TileSpace.WorldX(mark.X) + shift, TileSpace.WorldY(mark.Z) + lift, TileSpace.WorldZ(mark.Y) - shift);
        return (centre, new Basis(Vector3.Up, TileSpace.DirYaw(mark.Side)), new Vector3(dx, 0f, -dy)); // the basis's -Z points out of the side
    }

    private void PlaceDuct(PlumbingMark mark)
    {
        if (_halfDuctTexture == null)
            return;
        (Vector3 centre, Basis basis, Vector3 outward) = Frame(mark, DuctLift);
        float half = TileSpace.TileSize * 0.5f;
        // the picture's top edge (the straight duct's north end) lies on the side's edge, its cut end at the centre
        MeshInstance3D duct = Next(_halfDuct ??= new QuadMesh { Size = new Vector2(TileSpace.TileSize, half), Orientation = PlaneMesh.OrientationEnum.Y });
        duct.Transform = new Transform3D(basis, centre + outward * (half * 0.5f));
        duct.MaterialOverride = DuctMaterial(mark.DuctRgba);
    }

    private void PlaceArrow(PlumbingMark mark)
    {
        (Vector3 centre, Basis basis, Vector3 outward) = Frame(mark, ArrowHeight);
        MeshInstance3D arrow = Next(_arrowMesh ??= Arrow());
        Basis turned = mark.Input ? basis.Rotated(Vector3.Up, Mathf.Pi) : basis; // into the machine for an input, away for an output
        arrow.Transform = new Transform3D(turned, centre + outward * (TileSpace.TileSize * 0.5f));
        arrow.MaterialOverride = ArrowMaterial(mark.Rgba);
    }

    private MeshInstance3D Next(Mesh mesh)
    {
        if (_used == _pool.Count)
        {
            var instance = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(instance);
            _pool.Add(instance);
        }
        MeshInstance3D next = _pool[_used++];
        next.Mesh = mesh;
        next.Visible = true;
        return next;
    }

    private ShaderMaterial DuctMaterial(uint rgba)
    {
        if (_ducts.TryGetValue(rgba, out ShaderMaterial material))
            return material;
        material = new ShaderMaterial { Shader = _ductShader ??= GD.Load<Shader>("res://shaders/plumbing_half_duct.gdshader") };
        material.SetShaderParameter("picture", _halfDuctTexture);
        material.SetShaderParameter("color", new Color(rgba) { A = 1f });
        return _ducts[rgba] = material;
    }

    private StandardMaterial3D ArrowMaterial(uint rgba)
    {
        if (_arrows.TryGetValue(rgba, out StandardMaterial3D material))
            return material;
        var colour = new Color(rgba) { A = 1f };
        material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, // readable in a dark room
            AlbedoColor = colour,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            // a second pass drawn through whatever stands in front (the machine's own model), faint
            NextPass = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                NoDepthTest = true,
                AlbedoColor = colour with { A = XrayAlpha },
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                RenderPriority = -1,
            },
        };
        return _arrows[rgba] = material;
    }

    // a free side's arrow brightens toward white and back, about once a second
    private void Pulse(double clock)
    {
        if (!_toolShown)
            return;
        float glow = 0.25f - 0.25f * Mathf.Cos((float)(clock * Math.Tau)); // 0 to 0.5
        foreach ((uint rgba, StandardMaterial3D material) in _arrows)
        {
            Color colour = new Color(rgba) { A = 1f }.Lerp(Colors.White, glow);
            material.AlbedoColor = colour;
            ((StandardMaterial3D)material.NextPass).AlbedoColor = colour with { A = XrayAlpha };
        }
    }

    // the north half of tg's straight duct (fluid_ducts.dmi "nduct_n_s"): its top rows, from the tile's edge to its centre
    private static ImageTexture HalfDuct(IconLibrary icons)
    {
        if (icons?.GetSheet(DuctIcon) is not IconSheet sheet || !sheet.TryGetState("nduct_n_s", out IIconState state) || state.Get(0, 0) is not Raster raster)
            return null;
        Image whole = AppearanceTextures.ToImage(raster);
        return ImageTexture.CreateFromImage(whole.GetRegion(new Rect2I(0, 0, raster.Width, raster.Height / 2)));
    }

    // a flat arrow on the floor along local -Z about the origin: the head ahead and a short shaft behind
    private static ArrayMesh Arrow()
    {
        var flat = new[]
        {
            new Vector2(0f, -0.36f), new Vector2(0.3f, 0f), new Vector2(-0.3f, 0f),
            new Vector2(-0.1f, 0f), new Vector2(0.1f, 0f), new Vector2(0.1f, 0.3f),
            new Vector2(-0.1f, 0f), new Vector2(0.1f, 0.3f), new Vector2(-0.1f, 0.3f),
        };
        Vector3[] points = flat.Select(p => new Vector3(p.X, 0f, p.Y)).ToArray();
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
