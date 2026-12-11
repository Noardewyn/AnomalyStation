using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Play;
using Anomaly.Protocol;

namespace Anomaly.Client.Hud.Tgui;

/// <summary>
/// M10 slice D (D268): tgui-core's ByondUi map as a second 3D view: a SubViewport sharing the game's world, its camera placed by
/// <see cref="CameraViewPose"/> at the entity <see cref="From"/> names (the camera console's active camera, which the server's interest
/// sends with the turfs it sees). With no such entity, a map whose turfs the server names (<see cref="ViewArea"/>: the gateway control
/// console's 3 by 3 tiles of its destination, tg's <c>gateway_port</c>) is seen from above, as tg draws it flat. With neither it shows tg's
/// static as a dark screen. The map's own screen objects (tg's <c>register_map_obj</c>: the gateway's scanline background) are drawn over
/// it. D383: its eye is on any level (Render/MapViewSight.cs), the own stack's or another's.
/// </summary>
public partial class TguiMapView : SubViewportContainer
{
    private readonly Func<ReplicaWorld> _replica;
    private readonly SubViewport _viewport;
    private readonly Camera3D _camera;
    private readonly ColorRect _static;
    private readonly MapScreenOverlay _overlay;

    /// <summary>The REF of the atom the view is drawn from (<c>"[0x1f]"</c>), null for none.</summary>
    public string From { get; set; }

    /// <summary>The map's id (tg's <c>assigned_map</c>): the server's turf rectangle of the map and its screen objects are found by it.</summary>
    public string MapRef { get; set; }

    public TguiMapView(Func<ReplicaWorld> replica, IAppearanceTextures textures = null)
    {
        _replica = replica;
        Stretch = true;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(320, 240);
        MouseFilter = MouseFilterEnum.Ignore;
        _viewport = new SubViewport { HandleInputLocally = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        _camera = new Camera3D { Fov = 70f, Near = 0.05f, Far = PerspectiveFar, Current = true };
        _viewport.AddChild(_camera);
        AddChild(_viewport);
        _static = new ColorRect { Color = new Color(0.07f, 0.08f, 0.09f), MouseFilter = MouseFilterEnum.Ignore };
        _static.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_static);
        _overlay = new MapScreenOverlay(replica, textures);
        _overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_overlay);
    }

    private const float PerspectiveFar = 60f;

    // freed, not merely taken out of the tree: a window's rebuild takes its map views out and puts them back in the same frame, and an eye
    // dropped for that frame would put the other level's chunks back on their own layers and off again
    public override void _Notification(int what)
    {
        if (what == NotificationPredelete)
            MapViewSight.Close(this);
    }

    public override void _Process(double delta)
    {
        ReplicaWorld replica = IsVisibleInTree() ? _replica() : null; // a hidden window's view draws nothing and holds no eye
        _overlay.MapRef = MapRef;
        long id = CameraViewPose.IdOfRef(From);
        if (replica != null && id != 0 && replica.TryGet(id, out ReplicaEntity seen))
        {
            ShowLive();
            (float x, float y, float z, float yaw, float pitch) = CameraViewPose.Of(seen.State.X, seen.State.Y, seen.State.Z, seen.State.Dir);
            _camera.Projection = Camera3D.ProjectionType.Perspective;
            _camera.Far = PerspectiveFar;
            _camera.Position = new Vector3(x, y, z);
            _camera.Rotation = new Vector3(pitch, yaw, 0f);
            MapViewSight.Look(this, new MapViewSight.Eye(seen.State.X, seen.State.Y, seen.State.Z, (int)MathF.Ceiling(PerspectiveFar / TileSpace.TileSize)));
            Report($"from {From} at {seen.State.X},{seen.State.Y},{seen.State.Z}");
            return;
        }
        if (replica != null && From == null && !string.IsNullOrEmpty(MapRef) && AreaOf(replica, MapRef) is ViewArea area)
        {
            ShowLive();
            // tg draws a map's turfs flat, from above: under the level's ceiling, looking straight down, the rectangle filling the box's
            // height (or its width, whichever is the tighter)
            float cx = (TileSpace.WorldX(area.X1) + TileSpace.WorldX(area.X2)) / 2f, cz = (TileSpace.WorldZ(area.Y1) + TileSpace.WorldZ(area.Y2)) / 2f;
            int tilesHigh = area.Y2 - area.Y1 + 1, tilesWide = area.X2 - area.X1 + 1;
            float aspect = Size.Y > 0 ? Size.X / Size.Y : 1f;
            float tall = Math.Max(tilesHigh, tilesWide / Math.Max(aspect, 0.01f));
            _camera.Projection = Camera3D.ProjectionType.Orthogonal;
            _camera.KeepAspect = Camera3D.KeepAspectEnum.Height;
            _camera.Size = tall * TileSpace.TileSize;
            _camera.Far = TileSpace.LevelHeight * 1.5f;
            _camera.Position = new Vector3(cx, TileSpace.WorldY(area.Z) + TileSpace.LevelHeight * 0.95f, cz);
            _camera.Rotation = new Vector3(-Mathf.Pi / 2f, 0f, 0f);
            int reach = (int)MathF.Ceiling(Math.Max(tall, tall * aspect) / 2f) + 1;
            MapViewSight.Look(this, new MapViewSight.Eye((area.X1 + area.X2) / 2, (area.Y1 + area.Y2) / 2, area.Z, reach));
            Report($"from above {area.X1},{area.Y1} to {area.X2},{area.Y2} on level {area.Z}");
            return;
        }
        _overlay.OverWorld = false;
        _static.Visible = true;
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        MapViewSight.Close(this);
        Report(replica == null ? null : "static");
    }

    private string _reported;

    // the client log's line when what the view draws changes (the shots and a player's report say what a map view showed)
    private void Report(string what)
    {
        if (what == _reported)
            return;
        _reported = what;
        if (what != null)
            GD.Print($"[anomaly] map view {MapRef}: {what}");
    }

    private void ShowLive()
    {
        _overlay.OverWorld = true;
        _static.Visible = false;
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    }

    private static ViewArea? AreaOf(ReplicaWorld replica, string map)
    {
        foreach (ViewArea area in replica.ViewAreas)
            if (area.ScreenId == 0 && area.Z > 0 && area.Map == map)
                return area;
        return null;
    }
}

/// <summary>
/// A ByondUi map's own screen objects over its 3D view (tg's <c>register_map_obj</c>): the first one whose screen_loc names the map, its
/// picture tiled over the rectangle its screen_loc fills (the gateway's <c>cam_background</c>, <c>fill_rect(1, 1, 3, 3)</c>: a scanline in
/// its colour and alpha), the rows filling the box's height. Over a live view only one on a plane above the map's world (the gateway's, on
/// HIGHEST_EVER_PLANE) is drawn: a camera console's background lies under its turfs (GAME_PLANE) and shows only as the static. tg's blur
/// filter on it is not drawn.
/// </summary>
public partial class MapScreenOverlay : Control
{
    private readonly Func<ReplicaWorld> _replica;
    private readonly IAppearanceTextures _textures;
    private ComposedAppearance? _composed;
    private int _rows = 1;

    public string MapRef { get; set; }

    /// <summary>Whether the map's world is drawn under it (a live view), not the static.</summary>
    public bool OverWorld { get; set; }

    private const int HudPlane = 40; // tg's HUD_PLANE: the first plane over the game world's

    public MapScreenOverlay(Func<ReplicaWorld> replica, IAppearanceTextures textures)
    {
        _replica = replica;
        _textures = textures;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        ClipContents = true;
    }

    public override void _Process(double delta)
    {
        ComposedAppearance? was = _composed;
        _composed = null;
        ReplicaWorld replica = _replica();
        if (replica != null && _textures != null && !string.IsNullOrEmpty(MapRef))
        {
            string prefix = MapRef + ":";
            foreach (ScreenEntry entry in replica.Screen.Values)
            {
                if (entry.ScreenLoc == null || !entry.ScreenLoc.StartsWith(prefix, StringComparison.Ordinal))
                    continue;
                if (OverWorld && (!replica.TryGetAppearance(entry.Appearance, out AppearanceEntry look) || look.Plane < HudPlane))
                    break;
                if (_textures.TryCompose(replica, entry.Appearance, 2, Time.GetTicksMsec() / 1000.0, out ComposedAppearance composed))
                {
                    _composed = composed;
                    _rows = Rows(entry.ScreenLoc.Substring(prefix.Length));
                }
                break;
            }
        }
        if (_composed != null || was != null)
            QueueRedraw();
    }

    // "1,1 to 3,3": the rows the rectangle spans; 1 for a single cell or a screen_loc this does not read
    private static int Rows(string loc)
    {
        string[] ends = loc.Split(" to ");
        if (ends.Length != 2 || !TryY(ends[0], out int y1) || !TryY(ends[1], out int y2))
            return 1;
        return Math.Max(1, Math.Abs(y2 - y1) + 1);
    }

    private static bool TryY(string cell, out int y)
    {
        string[] parts = cell.Split(',');
        y = 0;
        return parts.Length == 2 && int.TryParse(parts[1].Split(':')[0].Trim(), out y);
    }

    public override void _Draw()
    {
        if (_composed is not ComposedAppearance c || c.Texture == null || c.PixelWidth <= 0 || c.PixelHeight <= 0 || Size.Y <= 0)
            return;
        float scale = Size.Y / (_rows * (float)c.PixelHeight);
        DrawSetTransform(Vector2.Zero, 0f, new Vector2(scale, scale));
        DrawTextureRect(c.Texture, new Rect2(Vector2.Zero, new Vector2(Size.X / scale, Size.Y / scale)), true);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
