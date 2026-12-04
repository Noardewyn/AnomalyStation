using System.Linq;
using Godot;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.Play;
using Anomaly.Client.Shared.World;
using Anomaly.Protocol;

namespace Anomaly.Client.Render;

/// <summary>
/// The blob carpet (DEVIATION(DV916), docs/ai/specs/blob.md section 3 Q5): the blob tiles drawn as one low layer of flesh over the floor
/// with its tendrils (<see cref="BlobCarpet"/>): per block of tiles one carpet mesh and two MultiMeshes of its tendrils (round
/// tubes near the eye; far away every third strand as an eye-facing ribbon three times as wide), built again only when a blob tile in or beside the block comes, goes or changes its
/// look; all the motion is in the shaders (<see cref="CarpetMotion"/>). The map renderer hands it every blob structure: a normal, strong
/// or reflective blob is drawn by the carpet alone; the core, a node, a factory and a resource blob keep their tg sprite (a static prop of the map renderer) and get carpet under
/// them. The tiles stay tg's dense blobs on the server; this is only their look.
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
    private readonly ShaderMaterial _material, _strandMaterial, _farStrandMaterial;
    private readonly ArrayMesh _nearStrand = ToArrayMesh(BlobCarpet.StrandMesh(BlobCarpet.TendrilRings, BlobCarpet.TendrilSides)), _farStrand = ToArrayMesh(BlobCarpet.RibbonMesh(BlobCarpet.RibbonRows));
    private bool _picturesTried;

    // DV916: the motion's clock (seconds since the layer was made; the shader's "now"), the last hits, whether the shader still holds a live
    // hit, and the server tick in which a tile last left a cell (a tile replaced by another kind keeps its grown strands)
    private readonly long _started = System.Diagnostics.Stopwatch.GetTimestamp();
    private readonly CarpetImpacts _impacts = new();
    private bool _impactsShown;
    private readonly Dictionary<(int X, int Y, int Z), long> _left = new();
    private readonly CarpetMotion _motion = CarpetMotion.Default;
    private readonly HashSet<long> _mobs = new();

    private float Now => (float)System.Diagnostics.Stopwatch.GetElapsedTime(_started).TotalSeconds;

    // the distance (metres, from a block's middle) past which a block shows its far detail, and the margin against flicker at the switch
    private const float LodDistance = 12f, LodMargin = 1f;

    // the most time (ms) a frame spends building blocks again
    private const double RebuildBudgetMs = 2.0;

    private static int BlockOf(int cell) => Math.Max(0, cell - 1) / BlobCarpet.Block;

    public BlobCarpetLayer(ReplicaWorld replica, IconLibrary icons)
    {
        Name = "BlobCarpet";
        _replica = replica;
        _icons = icons;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_carpet.gdshader") };
        _strandMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_strands.gdshader") };
        _farStrandMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blob_strands_far.gdshader") };
        CarpetMotion m = _motion;
        foreach ((string name, float value) in new[] { ("wave_speed", m.WaveSpeed), ("wave_amplitude", m.WaveAmplitude), ("swarm_scale", m.SwarmScale),
            ("swarm_speed", m.SwarmSpeed), ("swarm_amplitude", m.SwarmAmplitude), ("hit_radius", m.HitRadius), ("hit_strength", m.HitStrength),
            ("hit_seconds", m.HitSeconds), ("sense_radius", m.SenseRadius), ("sense_lean", m.SenseLean), ("rise_seconds", m.RiseSeconds),
            ("ripple", m.Ripple), ("detail_distance", m.DetailDistance), ("contain", m.Contain), ("tile_size", TileSpace.TileSize) })
            Set(name, value);
        Set("impacts", ToGodot(_impacts.Live(0f, 0f)));
        Set("mobs", ToGodot(Enumerable.Repeat(CarpetImpacts.None, CarpetSenses.Capacity).ToArray()));
        _replica.SoundsReceived += HearHits;
        // the living mobs, which the strands lean toward: kept as they come and go, so a tick looks at them and not at every entity
        foreach (ReplicaEntity e in _replica.Entities)
            Spawn(e);
        _replica.Spawned += Spawn;
        _replica.Despawned += Despawn;
    }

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
        RebuildDirty();
    }

    private void RebuildDirty()
    {
        if (_dirty.Count == 0)
            return;
        // a join or a big change dirties many blocks: they are built over the next frames within the budget (the rest stay dirty)
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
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
        _replica.Spawned -= Spawn;
        _replica.Despawned -= Despawn;
    }

    private void Spawn(ReplicaEntity e)
    {
        if (!e.IsVisual && e.TypePath != null && e.TypePath.StartsWith("/mob/living", StringComparison.Ordinal))
            _mobs.Add(e.Id);
    }

    private void Despawn(ReplicaEntity e) => _mobs.Remove(e.Id);

    // DV916: a blob tile hit (tg's play_attack_sound at its tile) makes the strands round it recoil
    private void HearHits(IReadOnlyList<SoundEvent> events)
    {
        foreach (SoundEvent sound in events)
        {
            if (!CarpetImpacts.IsHit(sound, (x, y, z) => _byCell.ContainsKey((x, y, z))))
                continue;
            _impacts.Add(new System.Numerics.Vector3(TileSpace.WorldX(sound.X), TileSpace.WorldY(sound.Z) + 1f, TileSpace.WorldZ(sound.Y)), Now);
            _impactsShown = false;
        }
    }

    // Once a frame: the shader's clock, and its list of hits while one is live (and once more when the last ends).
    private void StepMotion()
    {
        float now = Now;
        Set("now", now);
        bool live = _impacts.AnyLive(now, _motion.HitSeconds);
        if (live || !_impactsShown)
        {
            Set("impacts", ToGodot(_impacts.Live(now, _motion.HitSeconds)));
            _impactsShown = !live;
        }
    }

    // Once a tick: the living mobs near the blob that its strands lean toward, the own mob first, then the nearest to the eye.
    private void SenseMobs()
    {
        var mobs = new List<(System.Numerics.Vector3 Place, bool Own)>();
        foreach (long id in _mobs)
        {
            if (!_replica.TryGet(id, out ReplicaEntity e))
                continue;
            EntityState s = e.State;
            if (!NearBlob(s.X, s.Y, s.Z))
                continue;
            mobs.Add((new System.Numerics.Vector3((s.PosX / 256f - 0.5f) * TileSpace.TileSize, TileSpace.WorldY(s.Z), -(s.PosY / 256f - 0.5f) * TileSpace.TileSize),
                e.Id == _replica.OwnEntity));
        }
        Vector3 eye = GetViewport()?.GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
        List<System.Numerics.Vector3> picked = CarpetSenses.Pick(mobs, new System.Numerics.Vector3(eye.X, eye.Y, eye.Z), _ => true);
        var slots = new System.Numerics.Vector4[CarpetSenses.Capacity];
        for (int i = 0; i < slots.Length; i++)
            slots[i] = i < picked.Count ? new System.Numerics.Vector4(picked[i], 1f) : CarpetImpacts.None;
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
        _strandMaterial.SetShaderParameter(name, value);
        _farStrandMaterial.SetShaderParameter(name, value);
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

    // A tile shapes the edges of the tiles round it, so the blocks of its neighbours are built again too.
    private void Dirty((int X, int Y, int Z) cell)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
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
    // tendril, three times as wide, as ribbons that face the eye (BlobCarpet.FarKeep; a ribbon has a fifth of a tube's faces): three draws at most, two at a time, whatever the number of tiles and strands. Each node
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
                    Name = name + "_Near", Position = middle, MaterialOverride = _strandMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeEnd = LodDistance, VisibilityRangeEndMargin = LodMargin,
                }),
                Add(new MultiMeshInstance3D
                {
                    Name = name + "_Far", Position = middle, MaterialOverride = _farStrandMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeBegin = LodDistance, VisibilityRangeBeginMargin = LodMargin,
                }));
            _blocks[block] = nodes;
        }
        nodes.Carpet.Mesh = ToMesh(carpet, middle);
        List<StrandInstance> strands = BlobCarpet.Strands(CellAt, minX, minY, maxX, maxY, floor, TileSpace.LevelHeight);
        float epoch = Now;
        nodes.Near.Multimesh = ToStrands(StrandBuffer(strands, middle, epoch), strands.Count, _nearStrand);
        // far away fewer, wider ribbons cover as much (BlobCarpet.FarKeep)
        List<StrandInstance> far = BlobCarpet.Strands(CellAt, minX, minY, maxX, maxY, floor, TileSpace.LevelHeight, BlobCarpet.FarKeep);
        nodes.Far.Multimesh = ToStrands(StrandBuffer(far, middle, epoch), far.Count, _farStrand);
        nodes.Near.SetInstanceShaderParameter("born_epoch", epoch);
        nodes.Far.SetInstanceShaderParameter("born_epoch", epoch);
    }

    private sealed record Block(MeshInstance3D Carpet, MultiMeshInstance3D Near, MultiMeshInstance3D Far);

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
