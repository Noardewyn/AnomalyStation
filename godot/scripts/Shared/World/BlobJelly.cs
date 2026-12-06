using System.Numerics;

namespace Anomaly.Client.Shared.World;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>One vein hung in the jelly: a sagging segment between two points (world metres), its radius, its sag (metres at its middle) and its tile's picture layer and tint.</summary>
public readonly record struct VeinInstance(Vector3 From, Vector3 To, float Radius, float Sag, int Layer, uint Rgba);

/// <summary>
/// The jelly blob's geometry and data (DEVIATION(DV916), docs/ai/specs/blob.md section 3 Q5): a see-through mass of jelly filling each
/// blob tile up to the ceiling (tg: dense, but <c>opacity = FALSE</c>, _blob.dm:8), drawn as a front-facing shell whose shader works out
/// how much jelly the view crosses from the per-level cell texture (<see cref="PackCells"/>); the flesh lining the walls, closed doors,
/// windows and ceiling round it (<see cref="Lining"/>); and the dark veins hung inside (<see cref="Veins"/>). The carpet of flesh on the
/// floor and the tendrils stay <see cref="BlobCarpet"/>'s.
/// </summary>
public static class BlobJelly
{
    /// <summary>
    /// How far under the ceiling (metres) the jelly stops: under the ceiling's lining at its thickest, so from inside the view leaves the
    /// jelly in front of the lining (whose depth would hide a face behind it); and its height over a special (low, so its sprite stands out).
    /// </summary>
    public const float CeilingGap = LiningThickness * (1f + LiningLumps) + 0.01f, ShellUnder = 0.3f;

    /// <summary>How far in from a wall (metres) the shell's skirt stands: in front of the wall's lining at its thickest, for the same reason.</summary>
    public const float SkirtInset = LiningThickness * (1f + LiningLumps) + 0.01f;

    /// <summary>How far in (tiles) the shell rounds down at a side facing bare floor (<see cref="BlobCarpet.EdgeRound"/>'s rule and share).</summary>
    public const float ShellEdge = BlobCarpet.EdgeRound;

    /// <summary>The jelly's top over a level's floor.</summary>
    public static float ShellTop(float levelHeight) => levelHeight - CeilingGap;

    /// <summary>The shell's height over a tile of <paramref name="part"/>: the whole storey over a normal or strong blob, low over a special.</summary>
    public static float ShellHeightOf(CarpetPart part, float top) => part switch
    {
        CarpetPart.Flat or CarpetPart.Ridge => top,
        CarpetPart.Under => ShellUnder,
        _ => 0f,
    };

    /// <summary>
    /// The shell over the blob tiles of a block: the carpet's surface rule at <paramref name="top"/>, steep pillowy sides at bare floor
    /// (within <see cref="ShellEdge"/> of the side), full height against a wall (<paramref name="wallAt"/>), dips over the specials.
    /// </summary>
    /// <remarks>
    /// Where a tile meets a wall the heightfield ends at its full height with no face of its own, so the shell gets a skirt there: a
    /// vertical face <see cref="SkirtInset"/> in from the tile's side (in front of the wall's lining), from the floor up to the surface's
    /// edge height, facing the wall like the rest of the shell faces out. Seen from inside the jelly it is the face the view leaves through
    /// (the jelly before a lined wall, door or window is drawn), and seen through a window from outside, the face it enters through.
    /// </remarks>
    public static CarpetMesh Shell(Func<int, int, CarpetCell> cellAt, int minX, int minY, int maxX, int maxY, float floorY, Func<int, int, bool> wallAt, float top)
    {
        CarpetMesh mesh = BlobCarpet.BuildSurface(cellAt, minX, minY, maxX, maxY, floorY, part => ShellHeightOf(part, top), wallAt, ShellEdge, 0f);
        const int s = BlobCarpet.Subdivisions, grid = (s + 1) * (s + 1);
        // BuildSurface writes (s + 1)^2 vertices a blob tile, row by row from the south-west, in this order
        int first = 0;
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                CarpetCell cell = cellAt(x, y);
                if (!cell.IsBlob)
                    continue;
                int tileFirst = first;
                first += grid;
                foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    if (!wallAt(x + dx, y + dy))
                        continue;
                    // the surface's vertices along that side, a to s, and the face's outward normal (x grows east, z south)
                    int Edge(int a) => tileFirst + (dx != 0 ? a * (s + 1) + (dx > 0 ? s : 0) : (dy > 0 ? s : 0) * (s + 1) + a);
                    var outward = new Vector3(dx, 0f, -dy);
                    int start = mesh.Positions.Count;
                    for (int a = 0; a <= s; a++)
                    {
                        Vector3 rim = mesh.Positions[Edge(a)] - outward * SkirtInset;
                        float along = (float)a / s;
                        // sway 1 marks the skirt: the shader lets it give only inward (Breath)
                        BlobCarpet.Add(mesh, new Vector3(rim.X, floorY, rim.Z), outward, new Vector2(along, 1f), cell, 1f);
                        BlobCarpet.Add(mesh, rim, outward, new Vector2(along, 0f), cell, 1f);
                    }
                    for (int a = 0; a < s; a++)
                    {
                        int b0 = start + 2 * a, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                        Facing(mesh, b0, b1, t1, outward);
                        Facing(mesh, b0, t1, t0, outward);
                    }
                }
            }
        }
        return mesh;
    }

    /// <summary>
    /// The C# twin of the jelly shader's rounded edge (blob_jelly.gdshaderinc, jelly_edge; keep the two the same): the share of a tile's shell
    /// height left at a point <paramref name="east"/>, <paramref name="north"/> metres into the tile, given its <see cref="BareSides"/>. As the
    /// surface rule (BlobCarpet.Surface): each bare neighbour, side or diagonal, lowers it by the quarter ellipse of the point's distance to that
    /// neighbour's square over <see cref="ShellEdge"/>, the shares multiplied, so an outer corner rounds by both sides and an inner corner dips.
    /// </summary>
    public static float EdgeShare(int bare, float east, float north)
    {
        const float tile = TileSpace.TileSize, round = ShellEdge * TileSpace.TileSize;
        static float Profile(float d)
        {
            float r = 1f - Math.Clamp(d / round, 0f, 1f);
            return MathF.Sqrt(1f - r * r);
        }
        float e = 1f, w = east, s = north, en = tile - east, nn = tile - north;
        if ((bare & BareNorth) != 0) e *= Profile(nn);
        if ((bare & BareEast) != 0) e *= Profile(en);
        if ((bare & BareSouth) != 0) e *= Profile(s);
        if ((bare & BareWest) != 0) e *= Profile(w);
        if ((bare & BareNorthEast) != 0) e *= Profile(MathF.Sqrt(en * en + nn * nn));
        if ((bare & BareSouthEast) != 0) e *= Profile(MathF.Sqrt(en * en + s * s));
        if ((bare & BareSouthWest) != 0) e *= Profile(MathF.Sqrt(w * w + s * s));
        if ((bare & BareNorthWest) != 0) e *= Profile(MathF.Sqrt(w * w + nn * nn));
        return e;
    }

    /// <summary>The slow waves running across the membrane (metres; blob_jelly.gdshaderinc's skin_peristalsis).</summary>
    public const float Peristalsis = 0.06f;

    /// <summary>
    /// The C# twin of the jelly shader's breathing (blob_jelly.gdshaderinc vertex(); keep the two the same): how far (metres, along its
    /// normal, outward positive) a shell vertex <paramref name="above"/> metres over its floor at <paramref name="world"/> moves at
    /// <paramref name="now"/>, a hit pushing it in by <paramref name="dent"/> (a ring can pull it out a little). On the skirt and near the top
    /// (under the ceiling's lining) it never moves outward, so it never passes the lining.
    /// </summary>
    public static float Breath(Vector3 world, float above, float now, float top, bool skirt, float dent = 0f)
    {
        float lift = Math.Clamp(above / 0.3f, 0f, 1f);
        float wave = MathF.Sin(world.X * 1.1f + world.Z * 0.7f + world.Y * 0.9f - now * 1.2f) + 0.6f * MathF.Sin(world.X * -0.6f + world.Z * 1.3f - now * 0.8f + 1.7f);
        float push = (0.03f * MathF.Sin(world.X * 1.3f + now * 0.9f) * MathF.Cos(world.Z * 1.1f - now * 0.7f) + Peristalsis * wave / 1.6f - dent) * lift;
        float t = Math.Clamp((above - (top - 0.35f)) / 0.2f, 0f, 1f);
        float room = skirt ? 0f : 1f - t * t * (3f - 2f * t);
        return MathF.Min(push, push * room);
    }

    /// <summary>A tile's shell height as the texture stores it (a byte share of <paramref name="top"/>), which the shader and <see cref="IsInside"/> both read.</summary>
    public static float StoredHeight(CarpetPart part, float top) => HeightByte(part, top) / 255f * top;

    private static byte HeightByte(CarpetPart part, float top) => (byte)MathF.Round(Math.Clamp(ShellHeightOf(part, top) / top, 0f, 1f) * 255f);

    /// <summary>How many tiles of jelly round a tile make it deep (<see cref="IsDeep"/>), and how many of its clumps' near tubes a deep tile keeps (every n-th, wider).</summary>
    public const int DeepReach = 2, DeepKeep = 2;

    /// <summary>
    /// Whether tile (<paramref name="x"/>, <paramref name="y"/>) lies deep in the jelly: every cell within <see cref="DeepReach"/> tiles is blob
    /// or wall, so from beside the blob at least two tiles of murk (85%) stand in front of its tendrils. A deep tile draws every
    /// <see cref="DeepKeep"/>-th near tube of a clump, as much wider (<see cref="BlobCarpet.Strands"/>), as the jelly hides the rest.
    /// </summary>
    public static bool IsDeep(Func<int, int, bool> isBlob, Func<int, int, bool> wallAt, int x, int y)
    {
        for (int dy = -DeepReach; dy <= DeepReach; dy++)
            for (int dx = -DeepReach; dx <= DeepReach; dx++)
                if (!isBlob(x + dx, y + dy) && !wallAt(x + dx, y + dy))
                    return false;
        return true;
    }

    // ---- the cell texture the shader reads ----

    /// <summary>The bits of a texel's blue channel: the neighbours of the tile that are bare floor (neither blob nor wall), where the shell rounds down; the sides, then the diagonals.</summary>
    public const int BareNorth = 1, BareEast = 2, BareSouth = 4, BareWest = 8, BareNorthEast = 16, BareSouthEast = 32, BareSouthWest = 64, BareNorthWest = 128;

    /// <summary>Bytes per texel (RGBA8).</summary>
    public const int TexelBytes = 4;

    /// <summary>The neighbours of tile (<paramref name="x"/>, <paramref name="y"/>) that are bare floor, as <see cref="BareNorth"/> and the others: the shell's rule (a special counts as blob).</summary>
    public static int BareSides(Func<int, int, bool> isBlob, Func<int, int, bool> wallAt, int x, int y)
    {
        bool Bare(int nx, int ny) => !isBlob(nx, ny) && !wallAt(nx, ny);
        return (Bare(x, y + 1) ? BareNorth : 0) | (Bare(x + 1, y) ? BareEast : 0) | (Bare(x, y - 1) ? BareSouth : 0) | (Bare(x - 1, y) ? BareWest : 0)
            | (Bare(x + 1, y + 1) ? BareNorthEast : 0) | (Bare(x + 1, y - 1) ? BareSouthEast : 0) | (Bare(x - 1, y - 1) ? BareSouthWest : 0) | (Bare(x - 1, y + 1) ? BareNorthWest : 0);
    }

    /// <summary>
    /// The cell texture: <paramref name="width"/> by <paramref name="height"/> × <paramref name="levels"/> texels of <see cref="TexelBytes"/>, level z
    /// in rows <c>(z - 1) × height</c> up, tile (x, y) at column x - 1, row y - 1 of its level. Per blob tile: red its shell's height as a share
    /// of <paramref name="top"/>, green 255 on a strong blob, blue its <see cref="BareSides"/>, alpha 255; everything else zero. Tiles off the
    /// map or its levels are left out. Written into <paramref name="into"/> (cleared first; a new array when it is null or the wrong size).
    /// </summary>
    public static byte[] PackCells(IEnumerable<KeyValuePair<(int X, int Y, int Z), CarpetCell>> cells, int width, int height, int levels,
        Func<int, int, int, bool> wallAt, float top, byte[] into = null)
    {
        int size = width * height * levels * TexelBytes;
        if (into == null || into.Length != size)
            into = new byte[size];
        else
            Array.Clear(into);
        var blob = new HashSet<(int X, int Y, int Z)>();
        foreach (KeyValuePair<(int X, int Y, int Z), CarpetCell> kv in cells)
        {
            if (kv.Value.IsBlob)
                blob.Add(kv.Key);
        }
        foreach (KeyValuePair<(int X, int Y, int Z), CarpetCell> kv in cells)
        {
            (int x, int y, int z) = kv.Key;
            CarpetCell cell = kv.Value;
            if (!cell.IsBlob || x < 1 || y < 1 || z < 1 || x > width || y > height || z > levels)
                continue;
            WriteTexel(into, x, y, z, width, height, cell, (nx, ny) => blob.Contains((nx, ny, z)), (nx, ny) => wallAt(nx, ny, z), top);
        }
        return into;
    }

    private static void WriteTexel(byte[] into, int x, int y, int z, int width, int height, CarpetCell cell, Func<int, int, bool> isBlob, Func<int, int, bool> wallAt, float top)
    {
        int at = (((z - 1) * height + (y - 1)) * width + (x - 1)) * TexelBytes;
        if (!cell.IsBlob)
        {
            Array.Clear(into, at, TexelBytes);
            return;
        }
        into[at] = HeightByte(cell.Part, top);
        into[at + 1] = cell.Part == CarpetPart.Ridge ? (byte)255 : (byte)0;
        into[at + 2] = (byte)BareSides(isBlob, wallAt, x, y);
        into[at + 3] = 255;
    }

    /// <summary>
    /// <see cref="PackCells"/> again for the cells that changed only: each changed cell's texel and its eight neighbours' (whose bare
    /// neighbours it is), read from <paramref name="cellAt"/>, written into <paramref name="into"/> (the same layout, already packed). Returns
    /// the levels written, the layers to send.
    /// </summary>
    public static HashSet<int> RepackCells(byte[] into, IEnumerable<(int X, int Y, int Z)> changed, Func<int, int, int, CarpetCell> cellAt, int width, int height, int levels,
        Func<int, int, int, bool> wallAt, float top)
    {
        var done = new HashSet<(int X, int Y, int Z)>();
        var touched = new HashSet<int>();
        foreach ((int cx, int cy, int z) in changed)
        {
            if (z < 1 || z > levels)
                continue;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x < 1 || y < 1 || x > width || y > height || !done.Add((x, y, z)))
                        continue;
                    WriteTexel(into, x, y, z, width, height, cellAt(x, y, z), (nx, ny) => cellAt(nx, ny, z).IsBlob, (nx, ny) => wallAt(nx, ny, z), top);
                    touched.Add(z);
                }
            }
        }
        return touched;
    }

    /// <summary>
    /// Whether a world point (metres) is inside the jelly, by the shader's columns: over a blob tile of its level, above the floor and under
    /// the tile's shell height as the texture stores it (<see cref="StoredHeight"/>), rounded down near bare floor (<see cref="EdgeShare"/>).
    /// <paramref name="cellAt"/> answers for a tile and level.
    /// </summary>
    public static bool IsInside(Func<int, int, int, CarpetCell> cellAt, Vector3 point, float levelHeight, Func<int, int, int, bool> wallAt = null)
    {
        int z = (int)MathF.Floor(point.Y / levelHeight) + 1;
        int x = (int)MathF.Floor(point.X / TileSpace.TileSize) + 1, y = (int)MathF.Floor(-point.Z / TileSpace.TileSize) + 1;
        CarpetCell cell = cellAt(x, y, z);
        if (!cell.IsBlob)
            return false;
        float above = point.Y - TileSpace.WorldY(z);
        int bare = BareSides((nx, ny) => cellAt(nx, ny, z).IsBlob, (nx, ny) => wallAt?.Invoke(nx, ny, z) ?? false, x, y);
        float east = point.X - (x - 1) * TileSpace.TileSize, north = -point.Z - (y - 1) * TileSpace.TileSize;
        return above < StoredHeight(cell.Part, ShellTop(levelHeight)) * EdgeShare(bare, east, north);
    }

    /// <summary>
    /// A cell's solidity changed (a door opened or closed, a window broke, a wall was built or taken down): the blocks whose shell and lining
    /// read it (those of the blob tiles beside it, and of the cell itself), so they are built again. Empty when no blob tile is beside it.
    /// </summary>
    public static IEnumerable<(int X, int Y, int Z)> BlocksAroundWallChange(int x, int y, int z, Func<int, int, int, bool> isBlob, Func<int, int> blockOf)
    {
        var blocks = new HashSet<(int X, int Y, int Z)>();
        // within DeepReach: the shell's rounding reads the diagonal neighbours, the deep tiles' tendrils (IsDeep) two tiles round
        for (int dy = -DeepReach; dy <= DeepReach; dy++)
            for (int dx = -DeepReach; dx <= DeepReach; dx++)
                if (isBlob(x + dx, y + dy, z))
                    blocks.Add((blockOf(x + dx), blockOf(y + dy), z));
        return blocks;
    }

    /// <summary>
    /// What the jelly last saw of the cells near it: whether each was a wall (a wall, closed door or standing window). The replica reports
    /// every cell change (solidity, but also a turf's look, flags and base light), so a change is acted on only when the cell's wall state
    /// really changed, or when it was not known (the blocks round it were built from whatever it was then). Only cells with blob tiles
    /// within <see cref="DeepReach"/> are remembered: a cell changing with no blob near is forgotten, so whatever it is when the blob comes
    /// back counts as new.
    /// </summary>
    public sealed class WallMemory
    {
        private readonly Dictionary<(int X, int Y, int Z), bool> _walls = new();

        /// <summary>
        /// The cells whose solidity or turf changed, read now (call it once the change has been taken in, so <paramref name="wallAt"/> answers
        /// for the new state): the blocks whose shell, lining and tendrils read them and must be built again (<see cref="BlocksAroundWallChange"/>).
        /// </summary>
        public HashSet<(int X, int Y, int Z)> Take(IEnumerable<(int X, int Y, int Z)> cells, Func<int, int, int, bool> isBlob, Func<int, int, int, bool> wallAt, Func<int, int> blockOf)
        {
            var blocks = new HashSet<(int X, int Y, int Z)>();
            foreach ((int X, int Y, int Z) cell in cells)
            {
                var near = new List<(int X, int Y, int Z)>(BlocksAroundWallChange(cell.X, cell.Y, cell.Z, isBlob, blockOf));
                if (near.Count == 0)
                {
                    _walls.Remove(cell);
                    continue;
                }
                bool wall = wallAt(cell.X, cell.Y, cell.Z);
                if (_walls.TryGetValue(cell, out bool was) && was == wall)
                    continue;
                _walls[cell] = wall;
                blocks.UnionWith(near);
            }
            return blocks;
        }
    }

    // ---- the lining ----

    /// <summary>How thick (metres) the flesh lining the walls and the ceiling of the blob's tiles is, and how lumpy (share of it).</summary>
    public const float LiningThickness = 0.1f, LiningLumps = 0.45f;

    /// <summary>
    /// The flesh lining the blob tiles' enclosing surfaces: the carpet's surface rule hung upside down under the ceiling
    /// (<paramref name="levelHeight"/> above the floor) over every blob tile, and on every side of a blob tile that faces a wall
    /// (<paramref name="wallAt"/>) a lumpy layer up the wall, its lumps fixed along the wall in world metres so neighbouring tiles' layers
    /// join. A wall layer tucks under the ceiling's (its lumps fade out toward its top, which stops at the ceiling layer's underside), and
    /// at an inner corner it stops at the other wall's layer, so the layers meet without poking through each other. tg's tile picture,
    /// tint and layer as the carpet's; fully grown (no rise).
    /// </summary>
    /// <remarks><paramref name="ceiling"/> and <paramref name="walls"/> choose the layers, so the ceiling's can be its own mesh (hidden with the ceiling).</remarks>
    public static CarpetMesh Lining(Func<int, int, CarpetCell> cellAt, int minX, int minY, int maxX, int maxY, float floorY, float levelHeight, Func<int, int, bool> wallAt,
        bool ceiling = true, bool walls = true)
    {
        CarpetCell Grown(int x, int y) => cellAt(x, y) with { Born = CarpetCell.Grown };
        CarpetMesh mesh = ceiling ? BlobCarpet.BuildSurface(Grown, minX, minY, maxX, maxY, floorY, part => part == CarpetPart.None ? 0f : LiningThickness, wallAt,
            BlobCarpet.EdgeRound, LiningLumps) : new CarpetMesh();
        if (!walls)
            minY = maxY + 1; // no tile walked below: the wall layers are left out
        float top = floorY + levelHeight;
        for (int i = 0; i < mesh.Positions.Count; i++)
        {
            Vector3 p = mesh.Positions[i], q = mesh.Normals[i];
            mesh.Positions[i] = new Vector3(p.X, top - (p.Y - floorY), p.Z);
            mesh.Normals[i] = new Vector3(q.X, -q.Y, q.Z);
        }
        // mirrored, so each triangle turns the other way to face down
        for (int k = 0; k < mesh.Indices.Count; k += 3)
            (mesh.Indices[k + 1], mesh.Indices[k + 2]) = (mesh.Indices[k + 2], mesh.Indices[k + 1]);
        const float tile = TileSpace.TileSize;
        const int s = BlobCarpet.Subdivisions;
        float step = tile / s;
        // the wall layer stops under the ceiling layer's thinnest (its lumps at their lowest)
        float wallTop = levelHeight - LiningThickness * (1f - LiningLumps);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                CarpetCell cell = Grown(x, y);
                if (!cell.IsBlob)
                    continue;
                foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    if (!wallAt(x + dx, y + dy))
                        continue;
                    bool alongNorth = dx != 0;
                    float line = alongNorth ? (dx > 0 ? x : x - 1) * tile : (dy > 0 ? y : y - 1) * tile;
                    float uMin = (alongNorth ? y - 1 : x - 1) * tile, inward = alongNorth ? -dx : -dy;
                    // an inner corner: the wall across either end; the layer starts (or stops) where the other wall's layer stands
                    bool lowWall = alongNorth ? wallAt(x, y - 1) : wallAt(x - 1, y), highWall = alongNorth ? wallAt(x, y + 1) : wallAt(x + 1, y);
                    float uLow = uMin + (lowWall ? LiningThickness : 0f), uHigh = uMin + tile - (highWall ? LiningThickness : 0f);
                    int key = (alongNorth ? 1 : 2) * 7919 + (int)MathF.Round(line / tile) * 31 + (inward > 0 ? 1 : 0);
                    // the normal into the tile (x grows east, z south)
                    Vector3 facing = alongNorth ? new Vector3(inward, 0f, 0f) : new Vector3(0f, 0f, -inward);
                    int first = mesh.Positions.Count;
                    for (int b = 0; b <= s; b++)
                    {
                        float up = (float)b / s;
                        for (int a = 0; a <= s; a++)
                        {
                            float u = uLow + (uHigh - uLow) * a / s;
                            // the lumps keyed by the lattice point along the wall (world metres), so the next tile's layer meets this one; they fade
                            // out over the top quarter, so the layer's top runs flat under the ceiling's
                            float lumps = LiningLumps * Math.Clamp((1f - up) * 4f, 0f, 1f);
                            float off = LiningThickness * (1f + lumps * (float)BlobCarpet.Lumps((int)MathF.Round((uMin + tile * a / s) / step) * 3 + key, b * 5 - key));
                            float across = line + inward * off;
                            var at = alongNorth ? new Vector3(across, floorY + up * wallTop, -u) : new Vector3(u, floorY + up * wallTop, -across);
                            BlobCarpet.Add(mesh, at, facing, new Vector2((float)a / s, 1f - up), cell, 0f);
                        }
                    }
                    for (int b = 0; b < s; b++)
                    {
                        for (int a = 0; a < s; a++)
                        {
                            int p00 = first + b * (s + 1) + a, p10 = p00 + 1, p01 = p00 + s + 1, p11 = p01 + 1;
                            Facing(mesh, p00, p10, p11, facing);
                            Facing(mesh, p00, p11, p01, facing);
                        }
                    }
                }
            }
        }
        return mesh;
    }

    // a triangle turned to face toward (Godot's front faces are clockwise seen from the front: their right-hand normal points away)
    private static void Facing(CarpetMesh mesh, int a, int b, int c, Vector3 toward)
    {
        Vector3 pa = mesh.Positions[a], cross = Vector3.Cross(mesh.Positions[b] - pa, mesh.Positions[c] - pa);
        if (Vector3.Dot(cross, toward) < 0f)
            BlobCarpet.Triangle(mesh, a, b, c);
        else
            BlobCarpet.Triangle(mesh, a, c, b);
    }

    // ---- the veins ----

    /// <summary>The mesh every vein is an instance of: a tube one unit long up +y, radius one, <paramref name="rings"/> sections; its sways are how far along it a vertex is (0..1).</summary>
    public static CarpetMesh VeinMesh(int rings, int sides)
    {
        var mesh = new CarpetMesh();
        for (int r = 0; r <= rings; r++)
        {
            float f = (float)r / rings;
            for (int k = 0; k <= sides; k++)
            {
                var around = new Vector3(MathF.Cos(MathF.Tau * k / sides), 0f, MathF.Sin(MathF.Tau * k / sides));
                BlobCarpet.Add(mesh, new Vector3(0f, f, 0f) + around, around, new Vector2((float)k / sides, f), default, f);
            }
        }
        for (int r = 0; r < rings; r++)
        {
            for (int k = 0; k < sides; k++)
            {
                int a = r * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1;
                BlobCarpet.Triangle(mesh, a, b, c);
                BlobCarpet.Triangle(mesh, b, d, c);
            }
        }
        return mesh;
    }

    /// <summary>
    /// The veins hung in the jelly over the blob tiles among the cells of a block: per normal or strong tile a few hashed arches (two, three on
    /// a strong blob) from the floor up to about 1.05-1.55 m, each to a spot in a neighbouring blob tile or within its own, and one high
    /// sagging vein to the east and to the north neighbour; none over a special.
    /// </summary>
    public static List<VeinInstance> Veins(Func<int, int, CarpetCell> cellAt, int minX, int minY, int maxX, int maxY, float floorY)
    {
        var veins = new List<VeinInstance>();
        const float tile = TileSpace.TileSize;
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                CarpetCell cell = cellAt(x, y);
                if (!cell.IsBlob || cell.Part == CarpetPart.Under)
                    continue;
                bool strong = cell.Part == CarpetPart.Ridge;
                float radius = strong ? 0.03f : 0.02f;
                Vector2 Spot(int cx, int cy, int n) => new(((cx - 1) + 0.2f + 0.6f * (float)BlobCarpet.Unit(BlobCarpet.Hash(cx * 71 + n, cy * 73 - n))) * tile,
                    ((cy - 1) + 0.2f + 0.6f * (float)BlobCarpet.Unit(BlobCarpet.Hash(cx * 79 - n * 3, cy * 83 + n))) * tile);
                int arches = strong ? 3 : 2;
                for (int a = 0; a < arches; a++)
                {
                    int pick = (int)(BlobCarpet.Unit(BlobCarpet.Hash(x * 89 + a, y * 97 - a)) * 8);
                    (int nx, int ny) = pick switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), 3 => (0, -1), 4 => (1, 1), 5 => (-1, 1), 6 => (1, -1), _ => (-1, -1) };
                    CarpetCell other = cellAt(x + nx, y + ny);
                    // a diagonal arch crosses the corner of the two cells beside both tiles: only through jelly (both blob), else it stays home
                    bool through = nx == 0 || ny == 0 || cellAt(x + nx, y).IsBlob && cellAt(x, y + ny).IsBlob;
                    Vector2 from = Spot(x, y, a), to = through && other.IsBlob && other.Part != CarpetPart.Under ? Spot(x + nx, y + ny, a + 5) : Spot(x, y, a + 11);
                    float high = 1.05f + 0.5f * (float)BlobCarpet.Unit(BlobCarpet.Hash(x * 101 - a, y * 103 + a));
                    Arch(veins, cell, from, to, high, radius * 1.3f, floorY);
                }
                foreach ((int nx, int ny) in new[] { (1, 0), (0, 1) })
                {
                    CarpetCell other = cellAt(x + nx, y + ny);
                    if (!other.IsBlob || other.Part == CarpetPart.Under)
                        continue;
                    Vector2 p = Spot(x, y, 20), q = Spot(x + nx, y + ny, 20);
                    float h1 = 1.35f + 0.25f * (float)BlobCarpet.Unit(BlobCarpet.Hash(x * 107, y * 109)), h2 = 1.35f + 0.25f * (float)BlobCarpet.Unit(BlobCarpet.Hash((x + nx) * 107, (y + ny) * 109));
                    veins.Add(new VeinInstance(new Vector3(p.X, floorY + h1, -p.Y), new Vector3(q.X, floorY + h2, -q.Y), radius, 0.12f, cell.Layer, cell.Rgba));
                }
            }
        }
        return veins;
    }

    /// <summary>How many straight pieces an arch is made of (few: the veins are thin and seen through the jelly).</summary>
    public const int ArchPieces = 4;

    // a half-sine arch from floor point `from` to `to` (east, north metres), `high` metres at its middle, as ArchPieces straight veins
    private static void Arch(List<VeinInstance> veins, CarpetCell cell, Vector2 from, Vector2 to, float high, float radius, float floorY)
    {
        const int pieces = ArchPieces;
        Vector3 At(float t)
        {
            Vector2 p = Vector2.Lerp(from, to, t);
            return new Vector3(p.X, floorY + high * MathF.Sin(MathF.PI * t), -p.Y);
        }
        for (int k = 0; k < pieces; k++)
            veins.Add(new VeinInstance(At((float)k / pieces), At((float)(k + 1) / pieces), radius, 0f, cell.Layer, cell.Rgba));
    }
}
