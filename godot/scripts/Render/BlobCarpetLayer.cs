using System.Linq;
using Godot;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.Play;
using Anomaly.Client.Shared.World;
using Anomaly.Protocol;

namespace Anomaly.Client.Render;

/// <summary>
/// The jelly blob (DEVIATION(DV916), docs/ai/specs/blob.md section 3 Q5): the blob tiles drawn as a see-through mass of jelly filling each
/// tile up to the ceiling, over a carpet of flesh with its tendrils inside (<see cref="BlobCarpet"/>), dark veins hung in it and flesh lining
/// the walls, closed doors, windows and ceiling round it (<see cref="BlobJelly"/>). Per block of tiles: the carpet mesh, the jelly's shell,
/// the lining, a MultiMesh of veins and two of tendrils (round tubes near the eye; far away every third strand of a clump as a wider
/// eye-facing ribbon, moving as the tube it stands for), built again only when a blob tile in or beside the block comes, goes or changes
/// its look, or a door, window or wall beside one changes. How much jelly the view crosses the shell's shader works out from a texture of
/// the blob's cells, all levels in one (<see cref="BlobJelly.PackCells"/>); all the motion is in the shaders (<see cref="CarpetMotion"/>).
/// The map renderer hands it every blob structure: a normal, strong or reflective blob is drawn by this layer alone; the core, a node, a
/// factory and a resource blob keep their tg sprite (a static prop of the map renderer) and stand in a low dip of the jelly. The tiles stay
/// tg's dense blobs on the server; this is only their look.
/// </summary>
public partial class BlobCarpetLayer : Node3D
{
    private sealed class Tracked
    {
        public ReplicaEntity Entity;
        public (int X, int Y, int Z) Cell;
        public TableRef Appearance;
        public byte Dir;
        public CarpetCell Look;
    }

    private readonly ReplicaWorld _replica;
    private readonly IconLibrary _icons;
    private readonly Dictionary<long, Tracked> _byId = new();
    private readonly Dictionary<(int X, int Y, int Z), Tracked> _byCell = new();
    private readonly Dictionary<(int X, int Y, int Z), Block> _blocks = new();
    private readonly HashSet<(int X, int Y, int Z)> _dirty = new();
    private readonly BlobJelly.WallMemory _wallsSeen = new();
    private readonly HashSet<(int X, int Y, int Z)> _wallsPending = new();
    // the carpet; the lining; the tendrils near (from outside the jelly, and from inside it, fading by the eye) and far; the jelly seen from
    // outside (front faces only) and from inside it (both); the veins
    private readonly ShaderMaterial _material, _liningMaterial, _strandMaterial, _strandInsideMaterial, _farStrandMaterial, _jellyMaterial, _jellyInsideMaterial, _veinMaterial;
    private readonly ArrayMesh _nearStrand = ToArrayMesh(BlobCarpet.StrandMesh(BlobCarpet.TendrilRings, BlobCarpet.TendrilSides)), _farStrand = ToArrayMesh(BlobCarpet.RibbonMesh(BlobCarpet.RibbonRows));
    private readonly ArrayMesh _vein = ToArrayMesh(BlobJelly.VeinMesh(2, 3));
    private bool _picturesTried;

    /// <summary>Which cells are walls, closed doors or windows (the map renderer's own test); without it, the opaque cells.</summary>
    public Func<int, int, int, bool> WallTest { get; set; }

    // the jelly's cell texture (BlobJelly.PackCells), painted again when a tile or a wall beside one changes; whether the eye is in the jelly;
    // the cores and nodes it glows round, as last handed to the shader
    private byte[] _cells;
    private Texture2DArray _cellsTexture;
    private (int W, int H, int Levels) _cellsShape;
    private readonly HashSet<(int X, int Y, int Z)> _cellsChanged = new();
    private bool _cellsDirty, _eyeInside;
    private readonly Vector4[] _glows = new Vector4[MaxGlows];
    private int _glowCount = -1;
    private const int MaxGlows = 16;

    private static float JellyTop => BlobJelly.ShellTop(TileSpace.LevelHeight);

    // DV916: the motion's clock (seconds since the layer was made; the shader's "now"), the last hits, whether the shader still holds a live
    // hit, and the server tick in which a tile last left a cell (a tile replaced by another kind keeps its grown strands)
    private readonly long _started = System.Diagnostics.Stopwatch.GetTimestamp();
    private readonly CarpetImpacts _impacts = new();
    private bool _impactsShown;
    private readonly Dictionary<(int X, int Y, int Z), long> _left = new();
    private readonly CarpetMotion _motion = CarpetMotion.Default;
    private readonly HashSet<long> _mobs = new();
    private readonly Dictionary<long, System.Numerics.Vector3> _mobTargets = new(), _mobDrawn = new();
    private float _lastStep;

    private float Now => (float)System.Diagnostics.Stopwatch.GetElapsedTime(_started).TotalSeconds;

    // the distance (metres, from a block's middle) past which a block shows its far detail, and the margin against flicker at the switch
    private const float LodDistance = 12f, LodMargin = 1f;

    // the distance (metres, from a block's middle) past which a block draws no veins
    private const float VeinDistance = 20f;

    // the most time (ms) a frame spends building blocks again
    private const double RebuildBudgetMs = 2.0;

    private static int BlockOf(int cell) => Math.Max(0, cell - 1) / BlobCarpet.Block;

    public BlobCarpetLayer(ReplicaWorld replica, IconLibrary icons)
    {
        Name = "BlobCarpet";
        _replica = replica;
        _icons = icons;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_carpet.gdshader") };
        _liningMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_lining.gdshader") };
        _strandMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_strands.gdshader") };
        _strandInsideMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_strands_inside.gdshader") };
        _farStrandMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_strands_far.gdshader") };
        _jellyMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_jelly.gdshader") };
        _jellyInsideMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_jelly_inside.gdshader") };
        _veinMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_veins.gdshader") };
        CarpetMotion m = _motion;
        foreach ((string name, float value) in new[] { ("wave_speed", m.WaveSpeed), ("wave_amplitude", m.WaveAmplitude), ("wave_lag", m.WaveLag), ("swarm_scale", m.SwarmScale),
            ("swarm_speed", m.SwarmSpeed), ("swarm_amplitude", m.SwarmAmplitude), ("hit_rise", m.HitRise), ("hit_core", m.HitCore), ("hit_radius", m.HitRadius),
            ("hit_hold", m.HitHold), ("hit_relax", m.HitRelax), ("hit_splay", m.HitSplay), ("hit_tense", m.HitTense), ("hit_shiver", m.HitShiver), ("hit_shade", m.HitShade),
            ("sense_radius", m.SenseRadius), ("sense_tilt", m.SenseTilt), ("sense_curl", m.SenseCurl),
            ("sense_stretch", m.SenseStretch), ("keep", m.Keep), ("max_tilt", m.MaxTilt), ("rise_seconds", m.RiseSeconds), ("ripple", m.Ripple),
            ("detail_distance", m.DetailDistance), ("detail_fade", m.DetailFade), ("contain", m.Contain), ("tile_size", TileSpace.TileSize), ("ceiling", TileSpace.LevelHeight - 0.1f),
            ("level_height", TileSpace.LevelHeight), ("shell_top", JellyTop), ("edge_round", BlobJelly.ShellEdge * TileSpace.TileSize) })
            Set(name, value);
        Set("impacts", ToGodot(_impacts.Live(0f, 0f)));
        Set("glows", _glows);
        Set("glow_count", 0);
        Set("mobs", ToGodot(Enumerable.Repeat(CarpetImpacts.None, CarpetSenses.Capacity).ToArray()));
        _replica.SoundsReceived += HearHits;
        // a door opening or closing, a window breaking, a wall built or taken down beside the blob reshapes its shell and lining
        _replica.CellsChanged += WallsChanged;
        _replica.MapGrown += Grown; // version 110: the cells texture takes the new levels
        // the living mobs, which the strands lean toward: kept as they come and go, so a tick looks at them and not at every entity
        foreach (ReplicaEntity e in _replica.Entities)
            Spawn(e);
        _replica.Spawned += Spawn;
        _replica.Despawned += Despawn;
    }

    /// <summary>
    /// Whether the map's ceilings are drawn (the map renderer's own switch: off in the orbit and the free cameras unless asked for): the
    /// ceiling's lining shows with them, so an orbit over the blob draws none.
    /// </summary>
    public void SetCeilingVisible(bool visible)
    {
        if (visible == _ceilingShown)
            return;
        _ceilingShown = visible;
        foreach (Block block in _blocks.Values)
            block.Ceiling.Visible = visible;
    }

    private bool _ceilingShown = true;

    /// <summary>Blob tiles drawn now (for the dev overlay and the tests by hand).</summary>
    public int TileCount => _byId.Count;

    /// <summary>A blob structure spawned (or exists at the join): true when the carpet alone draws it, so no sprite is made for it.</summary>
    public bool Track(ReplicaEntity entity)
    {
        CarpetPart part = BlobCarpet.PartOf(entity.TypePath);
        if (part == CarpetPart.None)
            return false;
        Forget(entity);
        float now = Now;
        EntityState at = entity.State;
        // a tile that takes the place of another (a normal blob made strong, tg's change_to) keeps its grown strands; one made in the last
        // half second rises, and one made before (only now in view) is grown: a blob tile never moves, so its LastMoveTick is when it was made
        float born = _byCell.TryGetValue((at.X, at.Y, at.Z), out Tracked before) ? before.Look.Born
            : CarpetRise.BornOf(now, at.LastMoveTick, _replica.Tick, TileSpace.TickRate,
                _left.Remove((at.X, at.Y, at.Z), out long left) && CarpetRise.Replaces(left, at.LastMoveTick), _motion.RiseSeconds);
        var tracked = new Tracked { Entity = entity, Look = new CarpetCell(part, Born: born) };
        Refresh(tracked, part);
        _byId[entity.Id] = tracked;
        Place(tracked);
        return part != CarpetPart.Under;
    }

    /// <summary>A blob structure left: true when it was the carpet's alone.</summary>
    public bool Forget(ReplicaEntity entity)
    {
        if (!_byId.Remove(entity.Id, out Tracked tracked))
            return false;
        Unplace(tracked);
        return tracked.Look.Part != CarpetPart.Under;
    }

    /// <summary>Once a server tick: a tile whose look (its state when damaged, its strain's colour, its dir) or place changed is drawn again.</summary>
    public void Scan()
    {
        List<Tracked> gone = null;
        foreach (Tracked tracked in _byId.Values)
        {
            // a special whose sprite the entity layer took over (it moved) leaves without the map renderer hearing of it
            if (!_replica.TryGet(tracked.Entity.Id, out ReplicaEntity now) || !ReferenceEquals(now, tracked.Entity))
            {
                (gone ??= new List<Tracked>()).Add(tracked);
                continue;
            }
            EntityState s = tracked.Entity.State;
            if ((s.X, s.Y, s.Z) != tracked.Cell)
            {
                Unplace(tracked);
                Place(tracked);
            }
            if (s.Appearance == tracked.Appearance && s.Dir == tracked.Dir)
                continue;
            CarpetCell was = tracked.Look;
            Refresh(tracked, was.Part);
            if (tracked.Look != was)
                Dirty(tracked.Cell);
        }
        if (_byId.Count > 0)
            SenseMobs();
        Glows();
        if (gone != null)
            foreach (Tracked tracked in gone)
                Forget(tracked.Entity);
        // a cell left long enough ago is forgotten: a tile there now is no replacement
        if (_left.Count > 0)
        {
            long stale = _replica.Tick - CarpetRise.LeftTicks;
            foreach ((int X, int Y, int Z) cell in _left.Where(kv => kv.Value < stale).Select(kv => kv.Key).ToList())
                _left.Remove(cell);
        }
    }

    /// <summary>Once a frame: the blocks whose tiles changed are built again.</summary>
    public void Flush()
    {
        if (_byId.Count > 0 || _blocks.Count > 0)
            StepMotion();
        TakeWallChanges();
        // the cell texture first, its time taken from the frame's budget for the blocks (the first, whole-map pack after a join is the
        // dearest part of that frame)
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_cellsDirty)
            PaintCells();
        RebuildDirty(start);
        if (_blocks.Count > 0)
            StepEye();
    }

    // a join or a big change dirties many blocks: they are built over the next frames within the budget counted from `start` (the rest
    // stay dirty); a frame whose budget is already spent still builds one, so the work always moves on
    private void RebuildDirty(long start)
    {
        if (_dirty.Count == 0)
            return;
        foreach ((int X, int Y, int Z) block in _dirty.ToList())
        {
            Rebuild(block);
            _dirty.Remove(block);
            if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds >= RebuildBudgetMs)
                break;
        }
    }

    /// <summary>The pick box of the blob tile in a cell: its footprint up to the carpet's height, so a click on the carpet hits that blob.</summary>
    public void CollectPick(int x, int y, int z, List<PickShape> into)
    {
        if (!_byCell.TryGetValue((x, y, z), out Tracked tracked))
            return;
        double cx = (x - 0.5) * TileSpace.TileSize, cy = (y - 0.5) * TileSpace.TileSize, half = TileSpace.TileSize / 2.0;
        into.Add(PickShape.BoxOf(tracked.Entity.Id, PickSurface.StaticProp, x, y, z, cx - half, cy - half, 0, cx + half, cy + half,
            BlobCarpet.PickHeight(tracked.Look.Part, TileSpace.LevelHeight), WorldScale.WallHeight));
    }

    public override void _ExitTree()
    {
        _replica.SoundsReceived -= HearHits;
        _replica.CellsChanged -= WallsChanged;
        _replica.MapGrown -= Grown;
        _replica.Spawned -= Spawn;
        _replica.Despawned -= Despawn;
    }

    private void Spawn(ReplicaEntity e)
    {
        if (!e.IsVisual && e.TypePath != null && e.TypePath.StartsWith("/mob/living", StringComparison.Ordinal))
            _mobs.Add(e.Id);
        // DV916: a shot's impact effect on a blob tile (a projectile plays no hit sound there)
        EntityState s = e.State;
        if (CarpetImpacts.IsShot(e.TypePath, s.X, s.Y, s.Z, (x, y, z) => _byCell.ContainsKey((x, y, z))))
            Struck(s.X, s.Y, s.Z);
    }

    private void Struck(int x, int y, int z)
    {
        _impacts.Add(new System.Numerics.Vector3(TileSpace.WorldX(x), TileSpace.WorldY(z) + 1f, TileSpace.WorldZ(y)), Now);
        _impactsShown = false;
    }

    private void Despawn(ReplicaEntity e) => _mobs.Remove(e.Id);

    // DV916: a cell's solidity or turf changed (a door opened or closed, a window broke, a wall came or went): the blocks of the blob tiles
    // beside it are built again (their shell rounds down or not at that side, their lining covers it or not), and the jelly's cells repainted
    private void Grown(MapGrowth growth) => _cellsDirty = true;

    private void WallsChanged(IReadOnlyList<(int X, int Y, int Z)> cells)
    {
        // read at the next Flush, once the renderer has taken in the change (a window's prop, a door's state)
        foreach ((int X, int Y, int Z) cell in cells)
            _wallsPending.Add(cell);
    }

    // Once a frame: the cells changed since the last, read now (BlobJelly.WallMemory: only a wall state that really changed near the blob counts)
    private void TakeWallChanges()
    {
        if (_wallsPending.Count == 0)
            return;
        HashSet<(int X, int Y, int Z)> blocks = _wallsSeen.Take(_wallsPending, (x, y, z) => _byCell.ContainsKey((x, y, z)), WallAt3, BlockOf);
        if (blocks.Count > 0)
        {
            _dirty.UnionWith(blocks);
            // the texels round the changed cells (their bare neighbours) are written again
            _cellsChanged.UnionWith(_wallsPending);
            _cellsDirty = true;
        }
        _wallsPending.Clear();
    }

    // Once a frame: whether the eye is in the jelly. Outside it only the shell's front faces are drawn (its top seen from under it is culled)
    // and the tendrils are plain opaque tubes; inside it the shell's back faces too, which the inside material draws (BlobJelly.IsInside, the
    // shader's own rule), and the tendrils by the eye dissolve.
    private void StepEye()
    {
        Camera3D camera = GetViewport()?.GetCamera3D();
        if (camera == null)
            return;
        Vector3 eye = camera.GlobalPosition;
        bool inside = BlobJelly.IsInside((x, y, z) => _byCell.TryGetValue((x, y, z), out Tracked t) ? t.Look : default, new System.Numerics.Vector3(eye.X, eye.Y, eye.Z),
            TileSpace.LevelHeight, WallAt3);
        if (inside == _eyeInside)
            return;
        _eyeInside = inside;
        foreach (Block block in _blocks.Values)
        {
            block.Shell.MaterialOverride = inside ? _jellyInsideMaterial : _jellyMaterial;
            block.Near.MaterialOverride = inside ? _strandInsideMaterial : _strandMaterial;
        }
    }

    // DV916: a blob tile hit (tg's play_attack_sound at its tile) bristles the strands round it
    private void HearHits(IReadOnlyList<SoundEvent> events)
    {
        foreach (SoundEvent sound in events)
        {
            if (CarpetImpacts.IsHit(sound, (x, y, z) => _byCell.ContainsKey((x, y, z))))
                Struck(sound.X, sound.Y, sound.Z);
        }
    }

    // Once a frame: the shader's clock, and its list of hits while one is live (and once more when the last ends).
    private void StepMotion()
    {
        float now = Now;
        Set("now", now);
        StepMobs(now - _lastStep);
        _lastStep = now;
        bool live = _impacts.AnyLive(now, _motion.ImpactSeconds);
        if (live || !_impactsShown)
        {
            Set("impacts", ToGodot(_impacts.Live(now, _motion.ImpactSeconds)));
            _impactsShown = !live;
        }
    }

    // Once a tick: the living mobs near the blob that its strands lean toward, the own mob first, then the nearest to the eye.
    private void SenseMobs()
    {
        var mobs = new List<(System.Numerics.Vector3 Place, bool Own, long Id)>();
        foreach (long id in _mobs)
        {
            if (!_replica.TryGet(id, out ReplicaEntity e))
                continue;
            EntityState s = e.State;
            if (!NearBlob(s.X, s.Y, s.Z))
                continue;
            mobs.Add((new System.Numerics.Vector3((s.PosX / 256f - 0.5f) * TileSpace.TileSize, TileSpace.WorldY(s.Z), -(s.PosY / 256f - 0.5f) * TileSpace.TileSize),
                e.Id == _replica.OwnEntity, e.Id));
        }
        Vector3 eye = GetViewport()?.GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
        _mobTargets.Clear();
        foreach ((System.Numerics.Vector3 place, long id) in CarpetSenses.Pick(mobs, new System.Numerics.Vector3(eye.X, eye.Y, eye.Z), _ => true))
            _mobTargets[id] = place;
    }

    // Once a frame: the shader's mobs, each eased from where it was toward its tile (tg steps a mob a whole tile at a time; the strands follow it
    // as smoothly as it is drawn gliding)
    private void StepMobs(float seconds)
    {
        if (_mobTargets.Count == 0 && _mobDrawn.Count == 0)
            return;
        foreach (long id in _mobDrawn.Keys.Where(id => !_mobTargets.ContainsKey(id)).ToList())
            _mobDrawn.Remove(id);
        var slots = Enumerable.Repeat(CarpetImpacts.None, CarpetSenses.Capacity).ToArray();
        int i = 0;
        foreach ((long id, System.Numerics.Vector3 target) in _mobTargets)
        {
            System.Numerics.Vector3 drawn = _mobDrawn.TryGetValue(id, out System.Numerics.Vector3 was) ? CarpetSenses.Follow(was, target, seconds) : target;
            _mobDrawn[id] = drawn;
            slots[i++] = new System.Numerics.Vector4(drawn, 1f);
        }
        Set("mobs", ToGodot(slots));
    }

    // a mob within the strands' reach of a blob tile of its level
    private bool NearBlob(int x, int y, int z)
    {
        int reach = (int)MathF.Ceiling(_motion.SenseRadius / TileSpace.TileSize);
        for (int dy = -reach; dy <= reach; dy++)
            for (int dx = -reach; dx <= reach; dx++)
                if (_byCell.ContainsKey((x + dx, y + dy, z)))
                    return true;
        return false;
    }

    // a uniform the three materials share
    private void Set(string name, Variant value)
    {
        _material.SetShaderParameter(name, value);
        _liningMaterial.SetShaderParameter(name, value);
        _strandMaterial.SetShaderParameter(name, value);
        _strandInsideMaterial.SetShaderParameter(name, value);
        _farStrandMaterial.SetShaderParameter(name, value);
        _jellyMaterial.SetShaderParameter(name, value);
        _jellyInsideMaterial.SetShaderParameter(name, value);
        _veinMaterial.SetShaderParameter(name, value);
    }

    private static Vector4[] ToGodot(System.Numerics.Vector4[] values)
        => values.Select(v => new Vector4(v.X, v.Y, v.Z, v.W)).ToArray();

    private void Place(Tracked tracked)
    {
        EntityState s = tracked.Entity.State;
        tracked.Cell = (s.X, s.Y, s.Z);
        _byCell[tracked.Cell] = tracked; // tg keeps one blob a turf; the newest wins
        Dirty(tracked.Cell);
    }

    private void Unplace(Tracked tracked)
    {
        _left[tracked.Cell] = _replica.Tick;
        if (_byCell.TryGetValue(tracked.Cell, out Tracked here) && ReferenceEquals(here, tracked))
            _byCell.Remove(tracked.Cell);
        Dirty(tracked.Cell);
    }

    // A tile shapes the edges of the tiles round it and whether those within BlobJelly.DeepReach lie deep, so the blocks round it are built again too.
    private void Dirty((int X, int Y, int Z) cell)
    {
        _cellsDirty = true;
        _cellsChanged.Add(cell);
        for (int dy = -BlobJelly.DeepReach; dy <= BlobJelly.DeepReach; dy++)
            for (int dx = -BlobJelly.DeepReach; dx <= BlobJelly.DeepReach; dx++)
                _dirty.Add((BlockOf(cell.X + dx), BlockOf(cell.Y + dy), cell.Z));
    }

    // The tile's picture and tint from its appearance: its own icon state when the carpet has it, else tg's plain flesh; its colour, or for
    // the core and a node (colour null, tg's "blob" overlay carries the strain's colour, core.dm:48) that overlay's.
    private void Refresh(Tracked tracked, CarpetPart part)
    {
        EntityState s = tracked.Entity.State;
        tracked.Appearance = s.Appearance;
        tracked.Dir = s.Dir;
        string state = null;
        uint rgba = 0xFFFFFFFF;
        if (_replica.TryGetAppearance(s.Appearance, out AppearanceEntry entry))
        {
            state = _replica.ResolveString(entry.IconState);
            rgba = entry.Rgba;
            if (rgba == 0xFFFFFFFF && entry.OverlayCount > 0)
            {
                foreach (TableRef overlay in entry.Overlays)
                {
                    if (_replica.TryGetAppearance(overlay, out AppearanceEntry o) && _replica.ResolveString(o.IconState) == "blob")
                    {
                        rgba = o.Rgba;
                        break;
                    }
                }
            }
            if (!_picturesTried)
                LoadPictures(_replica.ResolveResource(entry.Icon));
        }
        tracked.Look = new CarpetCell(part, BlobCarpet.Layer(BlobCarpet.StateIndex(state), ByondDir.Index(s.Dir, BlobCarpet.Dirs)), rgba, tracked.Look.Born);
    }

    // tg's tile pictures, one layer per state, dir and frame (BlobCarpet.Layer); a pixel tg leaves clear is the flesh's dark crease, as
    // the carpet has no floor showing through it.
    private void LoadPictures(string resource)
    {
        _picturesTried = true;
        if (string.IsNullOrEmpty(resource) || !_icons.TryGetIcon(resource, out IIcon icon))
            return;
        if (!icon.TryGetState(BlobCarpet.States[0], out IIconState fallback))
            return;
        var images = new Godot.Collections.Array<Image>();
        int size = fallback.Width;
        foreach (string name in BlobCarpet.States)
        {
            IIconState state = icon.TryGetState(name, out IIconState found) && found.Width == size && found.Height == size ? found : fallback;
            for (int dir = 0; dir < BlobCarpet.Dirs; dir++)
            {
                for (int frame = 0; frame < BlobCarpet.Frames; frame++)
                {
                    Raster raster = state.Get(Math.Min(dir, state.Dirs - 1), frame % state.Frames);
                    byte[] pixels = (byte[])raster.Pixels.Clone();
                    for (int p = 0; p < pixels.Length; p += 4)
                    {
                        if (pixels[p + 3] >= 128)
                            continue;
                        pixels[p] = pixels[p + 1] = pixels[p + 2] = 48;
                        pixels[p + 3] = 255;
                    }
                    Image image = Image.CreateFromData(raster.Width, raster.Height, false, Image.Format.Rgba8, pixels);
                    image.GenerateMipmaps();
                    images.Add(image);
                }
            }
        }
        var array = new Texture2DArray();
        if (array.CreateFromImages(images) != Error.Ok)
        {
            GD.PushError("[anomaly] blob carpet: the texture array of " + resource + " failed");
            return;
        }
        Set("pictures", array);
        Set("has_pictures", true);
        if (fallback.Delays is { Length: > 0 } delays)
            Set("frame_seconds", (float)(delays[0] / 10.0));
    }

    // A block of BlobCarpet.Block tiles a side: its carpet, its tendrils as round tubes near the eye up to LodDistance, and beyond it every third
    // tendril of a clump, wider, as ribbons that face the eye (BlobCarpet.FarKeep; a ribbon has a fifth of a tube's faces): three draws at most, two at a time, whatever the number of tiles and strands. Each node
    // stands at the block's middle on its floor, so Godot's visibility range measures from there and the shaders read the floor's height.
    private void Rebuild((int X, int Y, int Z) block)
    {
        int minX = block.X * BlobCarpet.Block + 1, minY = block.Y * BlobCarpet.Block + 1, z = block.Z;
        int maxX = minX + BlobCarpet.Block - 1, maxY = minY + BlobCarpet.Block - 1;
        CarpetCell CellAt(int x, int y) => _byCell.TryGetValue((x, y, z), out Tracked t) ? t.Look : default;
        float floor = TileSpace.WorldY(z);
        var middle = new Vector3((minX - 1 + BlobCarpet.Block / 2f) * TileSpace.TileSize, floor, -(minY - 1 + BlobCarpet.Block / 2f) * TileSpace.TileSize);
        CarpetMesh carpet = BlobCarpet.Build(CellAt, minX, minY, maxX, maxY, floor);
        if (carpet.VertexCount == 0)
        {
            if (_blocks.Remove(block, out Block gone))
            {
                gone.Carpet.QueueFree();
                gone.Near.QueueFree();
                gone.Far.QueueFree();
                gone.Shell.QueueFree();
                gone.Veins.QueueFree();
                gone.Lining.QueueFree();
                gone.Ceiling.QueueFree();
            }
            return;
        }
        if (!_blocks.TryGetValue(block, out Block nodes))
        {
            string name = $"Carpet_{block.X}_{block.Y}_{block.Z}";
            nodes = new Block(
                Add(new MeshInstance3D { Name = name, Position = middle, MaterialOverride = _material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }),
                Add(new MultiMeshInstance3D
                {
                    Name = name + "_Near", Position = middle, MaterialOverride = _eyeInside ? _strandInsideMaterial : _strandMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeEnd = LodDistance, VisibilityRangeEndMargin = LodMargin,
                }),
                Add(new MultiMeshInstance3D
                {
                    Name = name + "_Far", Position = middle, MaterialOverride = _farStrandMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeBegin = LodDistance, VisibilityRangeBeginMargin = LodMargin,
                }),
                Add(new MeshInstance3D { Name = name + "_Jelly", Position = middle, MaterialOverride = _eyeInside ? _jellyInsideMaterial : _jellyMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }),
                // the veins only near: past VeinDistance they are thin lines behind metres of murky jelly
                Add(new MultiMeshInstance3D
                {
                    Name = name + "_Veins", Position = middle, MaterialOverride = _veinMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeEnd = VeinDistance, VisibilityRangeEndMargin = LodMargin,
                }),
                Add(new MeshInstance3D { Name = name + "_Lining", Position = middle, MaterialOverride = _liningMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }),
                Add(new MeshInstance3D { Name = name + "_Ceiling", Position = middle, MaterialOverride = _liningMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = _ceilingShown }));
            _blocks[block] = nodes;
        }
        nodes.Carpet.Mesh = ToMesh(carpet, middle);
        bool WallAt(int x, int y) => WallAt3(x, y, z);
        CarpetMesh shell = BlobJelly.Shell(CellAt, minX, minY, maxX, maxY, floor, WallAt, JellyTop);
        nodes.Shell.Mesh = shell.VertexCount > 0 ? ToMesh(shell, middle) : null;
        CarpetMesh lining = BlobJelly.Lining(CellAt, minX, minY, maxX, maxY, floor, TileSpace.LevelHeight, WallAt, ceiling: false);
        nodes.Lining.Mesh = lining.VertexCount > 0 ? ToMesh(lining, middle) : null;
        CarpetMesh ceiling = BlobJelly.Lining(CellAt, minX, minY, maxX, maxY, floor, TileSpace.LevelHeight, WallAt, walls: false);
        nodes.Ceiling.Mesh = ceiling.VertexCount > 0 ? ToMesh(ceiling, middle) : null;
        List<VeinInstance> veins = BlobJelly.Veins(CellAt, minX, minY, maxX, maxY, floor);
        nodes.Veins.Multimesh = ToStrands(VeinBuffer(veins, middle), veins.Count, _vein);
        // deep in the jelly fewer, wider near tubes: the murk in front hides most of them (BlobJelly.IsDeep)
        List<StrandInstance> strands = BlobCarpet.Strands(CellAt, minX, minY, maxX, maxY, floor, TileSpace.LevelHeight,
            keepAt: (x, y) => BlobJelly.IsDeep((bx, by) => CellAt(bx, by).IsBlob, WallAt, x, y) ? BlobJelly.DeepKeep : 1);
        float epoch = Now;
        nodes.Near.Multimesh = ToStrands(StrandBuffer(strands, middle, epoch), strands.Count, _nearStrand);
        // far away fewer, wider ribbons cover as much (BlobCarpet.FarKeep)
        List<StrandInstance> far = BlobCarpet.Strands(CellAt, minX, minY, maxX, maxY, floor, TileSpace.LevelHeight, BlobCarpet.FarKeep);
        nodes.Far.Multimesh = ToStrands(StrandBuffer(far, middle, epoch), far.Count, _farStrand);
        nodes.Near.SetInstanceShaderParameter("born_epoch", epoch);
        nodes.Far.SetInstanceShaderParameter("born_epoch", epoch);
    }

    private sealed record Block(MeshInstance3D Carpet, MultiMeshInstance3D Near, MultiMeshInstance3D Far, MeshInstance3D Shell, MultiMeshInstance3D Veins, MeshInstance3D Lining, MeshInstance3D Ceiling);

    // which cells are walls, closed doors or windows (the lining covers them, the shell meets them at its full height)
    private bool WallAt3(int x, int y, int z) => WallTest?.Invoke(x, y, z) ?? _replica.IsOpaque(x, y, z);

    // The veins as MultiMesh instances: the unit tube stretched from one point to the other (its y axis) at its radius (x and z), the tint
    // with the picture layer in its alpha, the sag in the custom data's x
    private static float[] VeinBuffer(List<VeinInstance> veins, Vector3 origin)
    {
        var buffer = new float[veins.Count * MultiMeshBuffer.Stride];
        Span<float> v = stackalloc float[MultiMeshBuffer.Stride];
        for (int i = 0; i < veins.Count; i++)
        {
            VeinInstance c = veins[i];
            var from = new Vector3(c.From.X, c.From.Y, c.From.Z);
            Vector3 axis = new Vector3(c.To.X, c.To.Y, c.To.Z) - from;
            Vector3 side = axis.Cross(Mathf.Abs(axis.Normalized().Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized() * c.Radius;
            Vector3 other = side.Cross(axis).Normalized() * c.Radius;
            Color tint = Tint(c.Rgba);
            v.Clear();
            (v[0], v[1], v[2]) = (side.X, axis.X, other.X);
            (v[3], v[4], v[5]) = (side.Y, axis.Y, other.Y);
            (v[6], v[7], v[8]) = (side.Z, axis.Z, other.Z);
            (v[9], v[10], v[11]) = (from.X - origin.X, from.Y - origin.Y, from.Z - origin.Z);
            (v[12], v[13], v[14], v[15]) = (tint.R, tint.G, tint.B, c.Layer);
            v[16] = c.Sag;
            MultiMeshBuffer.Write(buffer, i, v);
        }
        return buffer;
    }

    // The jelly's cells of every level (BlobJelly.PackCells) into its texture, one layer a level: all of it when the texture is made, then
    // only the texels round the cells that changed (BlobJelly.RepackCells), and only the levels written are sent to the GPU (a level of
    // 255 x 255 tiles is 254 KiB).
    private void PaintCells()
    {
        if (_replica.Map == null)
            return;
        _cellsDirty = false;
        int w = _replica.Map.Width, h = _replica.Map.Height, levels = Math.Max(1, _replica.Map.Levels);
        int bytes = w * h * BlobJelly.TexelBytes;
        Image Level(int index) => Image.CreateFromData(w, h, false, Image.Format.Rgba8, _cells.AsSpan(index * bytes, bytes).ToArray());
        if (_cellsTexture == null || _cellsShape != (w, h, levels))
        {
            _cells = BlobJelly.PackCells(_byCell.Select(kv => KeyValuePair.Create(kv.Key, kv.Value.Look)), w, h, levels, WallAt3, JellyTop, _cells);
            var images = new Godot.Collections.Array<Image>();
            for (int i = 0; i < levels; i++)
                images.Add(Level(i));
            _cellsTexture = new Texture2DArray();
            if (_cellsTexture.CreateFromImages(images) != Error.Ok)
            {
                GD.PushError("[anomaly] blob jelly: the cell texture failed");
                _cellsTexture = null;
                return;
            }
            _cellsShape = (w, h, levels);
            Set("cells", _cellsTexture);
            Set("cells_size", new Vector3(w, h, levels));
        }
        else
        {
            foreach (int z in BlobJelly.RepackCells(_cells, _cellsChanged, (x, y, z) => _byCell.TryGetValue((x, y, z), out Tracked t) ? t.Look : default, w, h, levels, WallAt3, JellyTop))
                _cellsTexture.UpdateLayer(Level(z - 1), z - 1);
        }
        _cellsChanged.Clear();
    }

    // Once a tick: the cores and nodes the jelly glows round, at their sprite's middle (at most MaxGlows), handed to the shaders when they change
    private void Glows()
    {
        Span<Vector4> now = stackalloc Vector4[MaxGlows];
        int n = 0;
        foreach (Tracked t in _byId.Values)
        {
            string type = t.Entity.TypePath;
            if (n >= MaxGlows || type == null || !(type.Contains("/special/core", StringComparison.Ordinal) || type.Contains("/special/node", StringComparison.Ordinal)))
                continue;
            (int x, int y, int z) = t.Cell;
            now[n++] = new Vector4(TileSpace.WorldX(x), TileSpace.WorldY(z) + 0.9f, TileSpace.WorldZ(y), 1f);
        }
        if (n == _glowCount && now[..n].SequenceEqual(_glows.AsSpan(0, n)))
            return;
        _glowCount = n;
        Array.Clear(_glows);
        now[..n].CopyTo(_glows);
        Set("glows", _glows);
        Set("glow_count", n);
    }

    private T Add<T>(T node) where T : Node
    {
        AddChild(node);
        return node;
    }

    // The block's tendrils as one MultiMesh of a strand mesh, from the instance buffer of StrandBuffer.
    private static MultiMesh ToStrands(float[] buffer, int count, ArrayMesh strand)
    {
        var multi = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = strand,
            InstanceCount = count,
        };
        if (count > 0)
            multi.Buffer = buffer;
        return multi;
    }

    // The block's strands as MultiMesh instances: per strand its root and size (the transform), its tint (linear) with its picture layer in
    // the colour's alpha, and its phase, lean, lean's way and growth time in the custom data. The growth time is kept as seconds from
    // the block's build (its born_epoch, a 32-bit instance uniform): the Compatibility renderer (Godot's fallback without Vulkan or D3D12)
    // stores colour and custom data as half floats, which hold a time from a long-running clock only to the second, but a few seconds
    // to a millisecond; a layer index (at most 287) is a whole number, which a half holds exactly.
    private static float[] StrandBuffer(List<StrandInstance> strands, Vector3 origin, float epoch)
    {
        var buffer = new float[strands.Count * MultiMeshBuffer.Stride];
        Span<float> v = stackalloc float[MultiMeshBuffer.Stride];
        for (int i = 0; i < strands.Count; i++)
        {
            StrandInstance s = strands[i];
            Color tint = Tint(s.Rgba);
            v.Clear();
            v[0] = s.Radius;
            v[4] = s.Top;
            v[8] = s.Radius;
            v[9] = s.Root.X - origin.X;
            v[10] = s.Root.Y - origin.Y;
            v[11] = s.Root.Z - origin.Z;
            (v[12], v[13], v[14], v[15]) = (tint.R, tint.G, tint.B, s.Layer);
            (v[16], v[17], v[18], v[19]) = (s.Phase, s.Bend, s.BendAngle, s.Born - epoch);
            MultiMeshBuffer.Write(buffer, i, v);
        }
        return buffer;
    }

    // the shader multiplies the picture (decoded to linear) by the tint, so the tint is made linear too
    private static Color Tint(uint c) => new Color(((c >> 24) & 255) / 255f, ((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f).SrgbToLinear();

    // A strand mesh every tendril is an instance of (BlobCarpet.StrandMesh near the eye, RibbonMesh far away), with no colours of its own:
    // COLOR is the instance's.
    private static ArrayMesh ToArrayMesh(CarpetMesh built)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = built.Positions.Select(p => new Vector3(p.X, p.Y, p.Z)).ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = built.Normals.Select(p => new Vector3(p.X, p.Y, p.Z)).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = built.Uvs.Select(p => new Vector2(p.X, p.Y)).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = built.Sways.Select(up => new Vector2(0f, up)).ToArray();
        arrays[(int)Mesh.ArrayType.Index] = built.Indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static ArrayMesh ToMesh(CarpetMesh built, Vector3 origin)
    {
        int n = built.VertexCount;
        var vertices = new Vector3[n];
        var normals = new Vector3[n];
        var uvs = new Vector2[n];
        var uv2 = new Vector2[n];
        var colours = new Color[n];
        for (int i = 0; i < n; i++)
        {
            System.Numerics.Vector3 p = built.Positions[i], q = built.Normals[i];
            vertices[i] = new Vector3(p.X, p.Y, p.Z) - origin;
            normals[i] = new Vector3(q.X, q.Y, q.Z);
            uvs[i] = new Vector2(built.Uvs[i].X, built.Uvs[i].Y);
            uv2[i] = new Vector2(built.Layers[i], built.Sways[i]);
            uint c = built.Colours[i];
            colours[i] = Tint(c);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.TexUV2] = uv2;
        arrays[(int)Mesh.ArrayType.Color] = colours;
        arrays[(int)Mesh.ArrayType.Custom0] = built.Borns.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = built.Indices.ToArray();
        var mesh = new ArrayMesh();
        // CUSTOM0.x: when the vertex's tile grew (its strands rise out of the carpet then)
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null,
            (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
        return mesh;
    }
}
