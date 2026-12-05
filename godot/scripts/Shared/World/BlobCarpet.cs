using System.Numerics;

namespace Anomaly.Client.Shared.World;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>What a blob structure is in the blob carpet (DEVIATION(DV916), docs/ai/specs/blob.md section 3 Q5).</summary>
public enum CarpetPart : byte
{
    /// <summary>Not a blob tile.</summary>
    None = 0,

    /// <summary>A normal blob: the low layer of flesh with its tendrils.</summary>
    Flat,

    /// <summary>A strong or reflective blob (<c>/obj/structure/blob/shield</c> and its subtypes): a thicker, raised ridge with denser, thicker tendrils.</summary>
    Ridge,

    /// <summary>The core, a node, a factory or a resource blob: the low layer under tg's own sprite, which stands on it, and no tendrils to hide it.</summary>
    Under,
}

/// <summary>
/// How one kind of blob tile is drawn: the carpet's mean height above the floor (metres); how many clumps of tendrils rise from the tile
/// (<paramref name="ClumpsMin"/> to <paramref name="ClumpsMax"/>, picked per tile) and how many strands each clump has
/// (<paramref name="PerClumpMin"/> to <paramref name="PerClumpMax"/>, picked per clump); the root radius of its tallest strands (metres;
/// shorter ones are thinner, <see cref="BlobCarpet.RadiusFor"/>); and the share of its clumps whose middle strand is a tall one.
/// </summary>
public readonly record struct CarpetShape(float Height, int ClumpsMin = 0, int ClumpsMax = 0, int PerClumpMin = 0, int PerClumpMax = 0, float Radius = 0f, float TallShare = 0f)
{
    /// <summary>The mean number of strands a tile of this kind has.</summary>
    public float MeanStrands => (ClumpsMin + ClumpsMax) / 2f * (PerClumpMin + PerClumpMax) / 2f;
}

/// <summary>
/// One tile of the carpet: what it is, its picture's first layer in the carpet's texture array (<see cref="BlobCarpet.Layer"/>), its tint
/// (<c>0xRRGGBBAA</c>) and when it grew on the client's carpet clock (its strands rise out of the carpet then; long ago for a grown one).
/// </summary>
public readonly record struct CarpetCell(CarpetPart Part, int Layer = 0, uint Rgba = 0xFFFFFFFF, float Born = CarpetCell.Grown)
{
    /// <summary>The <see cref="Born"/> of a tile that was there before the eye came: fully grown.</summary>
    public const float Grown = -1000f;

    public bool IsBlob => Part != CarpetPart.None;
}

/// <summary>A chunk of the carpet as plain arrays (Godot's frame: x east, y up, -z north), turned into a mesh by the client.</summary>
public sealed class CarpetMesh
{
    public readonly List<Vector3> Positions = new();
    public readonly List<Vector3> Normals = new();

    /// <summary>The place in the tile's picture, 0..1, north (or a tendril's root) at v = 1.</summary>
    public readonly List<Vector2> Uvs = new();

    /// <summary>The tile's first picture layer (its state and dir; the shader adds the animation frame).</summary>
    public readonly List<float> Layers = new();

    /// <summary>The tile's tint, <c>0xRRGGBBAA</c>.</summary>
    public readonly List<uint> Colours = new();

    /// <summary>How a vertex sways: 0 for the carpet; for a tendril one plus its strand's phase (a whole number, 0..63) plus how far up the strand it is (0..1).</summary>
    public readonly List<float> Sways = new();

    /// <summary>When the vertex's tile grew (<see cref="CarpetCell.Born"/>).</summary>
    public readonly List<float> Borns = new();

    /// <summary>Triangles, clockwise seen from outside (Godot's front faces).</summary>
    public readonly List<int> Indices = new();

    public int VertexCount => Positions.Count;
}

/// <summary>
/// A tendril's root on its tile and its look, from <see cref="BlobCarpet.TendrilsOf"/>: its lean (<paramref name="Bend"/> metres at its tip,
/// the way <paramref name="BendAngle"/>), its phase in the motion and the clump of its tile it belongs to (<paramref name="Clump"/>, 0 up).
/// </summary>
public readonly record struct Tendril(float East, float North, float Radius, float Top, float BendAngle, float Bend, int Phase, int Clump = 0)
{
    /// <summary>
    /// The strand's radius <paramref name="up"/> metres above its root: it keeps most of its width up to its last third, so it fills the view
    /// at eye height, and rounds off to a point at its top, a blunt tendril rather than a spike.
    /// </summary>
    public float RadiusAt(float up)
    {
        float u = Math.Max(0f, up) / Top;
        return u >= 1f ? 0f : Radius * MathF.Sqrt(1f - u * u * u);
    }
}

/// <summary>
/// One tendril as an instance of the strand mesh (<see cref="BlobCarpet.StrandMesh"/>): its root (world metres, on the floor), radius and
/// height, how far and which way its tip leans (the shader bends it, toward the tile's middle), its phase in the motion, and its tile's
/// picture layer, tint and growth time.
/// </summary>
public readonly record struct StrandInstance(Vector3 Root, float Radius, float Top, float Bend, float BendAngle, int Phase, int Layer, uint Rgba, float Born);

/// <summary>
/// The blob carpet's shape rules (DV916): every blob tile is a low, lumpy layer of flesh over the floor, one continuous surface across
/// neighbouring blob tiles, rounded down below the floor where it meets a tile with no blob (bare floor or a wall), with clumps of
/// tendrils rising from it, most of them short and a few tall, with bare flesh between the clumps, so the room shows across a few tiles of
/// blob (tg's blob is dense but not opaque, <c>_blob.dm</c>: "a thick wall of writhing tendrils"). The surface
/// is one height function of the map's lattice (<see cref="Subdivisions"/> points a tile), so the vertices two tiles or two chunks share
/// are the same point and the carpet has no gap from any side; a tile's tendrils are a function of the tile alone. Movement is not
/// touched: the tile stays tg's dense blob on the server, which stops crew and shots at its edge.
/// </summary>
public static class BlobCarpet
{
    /// <summary>Lattice points along a tile's side (a tile is <c>Subdivisions</c> x <c>Subdivisions</c> quads).</summary>
    public const int Subdivisions = 8;

    /// <summary>
    /// The look of each kind of tile, by <see cref="CarpetPart"/>, and the one place the tendrils' density is set: a normal blob is ankle
    /// deep with 3 or 4 clumps of 3 to 6 strands (about 16 a tile), a strong or reflective blob a shin-high ridge with 4 to 6 clumps of
    /// thicker ones (about 22); a special has the flat layer and none, so its sprite shows through its neighbours.
    /// </summary>
    // What the table costs to draw, measured by showing and hiding the carpet in turns of 2 s within one client (so the scene is the
    // same), taking the median of the shown-less-hidden differences over 13 turns a run, 3 runs a view, and the median of the runs
    // (439 to 467 tiles during the runs, MetaStation, 1600x900, vsync off, NVIDIA T550 laptop GPU, the server on the same PC):
    // first person at the blob's edge +1.78 ms GPU (runs +1.61, +1.78, +1.81), +139k to +176k primitives; orbit over the whole blob
    // (12 m up, 40 degrees down) +1.74 ms GPU (+1.28, +1.74, +2.01), +8k to +98k primitives; zoomed out (40 m straight down) +1.34 ms
    // GPU (+1.13, +1.34, +1.45), +62k to +104k primitives. The frames are bound by the client's own work (about 30 ms), so the frame
    // time moves by less than its noise (run medians -3.2 to +2.5 ms). No draw calls to speak of (a block of 16 tiles is at most three).
    // With every far strand drawn (before BlobCarpet.FarKeep) the orbit cost +2.85 to +3.55 ms GPU in four of five runs: thin far
    // strands a few pixels wide cost the GPU far more than wide ones covering as much; the near tubes cost about in proportion to the
    // share of the view they fill. Those numbers are the first table's (32 tall strands over 24 stubs a tile). The clump table, measured
    // the same way against it (136 to 340 tiles, the PC heavily loaded, five runs a view each, the two taking turns in two of them):
    // first person +1.44 ms GPU (runs +0.90 to +3.16) against +1.63 (+1.01 to +2.25), orbit +0.82 (+0.22 to +1.33) against +1.34
    // (+1.10 to +1.66), zoomed out +0.34 (-0.95 to +0.88) against +0.59 (-0.41 to +1.14); first-person primitives +9k to +54k against
    // +115k to +240k. Most of what is left is the carpet itself.
    private static readonly CarpetShape[] Shapes =
    {
        new(0f),
        new(0.2f, ClumpsMin: 3, ClumpsMax: 4, PerClumpMin: 3, PerClumpMax: 6, Radius: 0.075f, TallShare: 0.45f),
        new(0.32f, ClumpsMin: 4, ClumpsMax: 6, PerClumpMin: 3, PerClumpMax: 6, Radius: 0.085f, TallShare: 0.5f),
        new(0.2f),
    };

    /// <summary>How tall (metres) the short strands most of a tile's are: from ankle to thigh.</summary>
    public const float ShortMin = 0.25f, ShortMax = 0.8f;

    /// <summary>How tall (metres) a clump's tall middle strand is, kept under <see cref="TallCap"/> of the level's height.</summary>
    public const float TallMin = 0.95f, TallMax = 1.35f, TallCap = 0.7f;

    /// <summary>How far (metres) a clump's strands stand from its middle, and the least distance between two clumps' middles on a tile.</summary>
    public const float ClumpRadius = 0.2f, ClumpSpacing = 0.72f;

    /// <summary>How far the lumps move the surface up and down, as a share of the tile's height.</summary>
    public const float LumpShare = 0.25f;

    /// <summary>How far in from a tile with no blob the edge rounds up to the full height, in tiles.</summary>
    public const float EdgeRound = 0.3f;

    /// <summary>How far below the floor the carpet's outer edge goes (metres): it meets the floor in a clean line, with no gap and no flicker.</summary>
    public const float Sink = 0.01f;

    /// <summary>The strand mesh's rings from root to tip and the sides of each ring near the eye; far away a strand is a ribbon of <c>RibbonRows</c> rows.</summary>
    public const int TendrilRings = 5, TendrilSides = 5, RibbonRows = 3;

    /// <summary>
    /// Far away a clump draws every <c>FarKeep</c>-th of its strands (its middle first) as ribbons wide enough to keep its outline
    /// (<see cref="Strands"/>): the same share of the view in a third to a half of the instances, as thin strands a few pixels wide cost the
    /// GPU far more per pixel than wide ones.
    /// </summary>
    public const int FarKeep = 3;

    /// <summary>The carpet's meshes cover blocks of this many tiles a side, so the client can pick each block's detail by its distance.</summary>
    public const int Block = 4;

    /// <summary>The slack (metres) a root keeps from its tile's side beyond the strand's widest.</summary>
    public const float Waver = 0.03f;

    /// <summary>The animation frames of each carpet state in <c>blob.dmi</c> (tg's tiles animate over 12 frames of 0.3 s).</summary>
    public const int Frames = 12;

    /// <summary>The directions each state has in the texture array (a one-direction state repeats its frames).</summary>
    public const int Dirs = 4;

    /// <summary>The <c>blob.dmi</c> states the carpet draws, in the texture array's order; an unknown state is the first.</summary>
    public static readonly string[] States = { "blob", "blob_damaged", "blob_shield", "blob_shield_damaged", "blob_glow", "blob_glow_damaged" };

    /// <summary>What a type is in the carpet: every <c>/obj/structure/blob</c> (tg's <c>_blob.dm</c>) is part of it.</summary>
    public static CarpetPart PartOf(string typePath)
    {
        if (typePath == null || !PropKinds.Is(typePath, "/obj/structure/blob"))
            return CarpetPart.None;
        if (PropKinds.Is(typePath, "/obj/structure/blob/shield"))
            return CarpetPart.Ridge;
        if (PropKinds.Is(typePath, "/obj/structure/blob/special"))
            return CarpetPart.Under;
        return CarpetPart.Flat;
    }

    /// <summary>True when the carpet alone draws the type (no sprite of its own stands on the tile).</summary>
    public static bool DrawnAlone(string typePath) => PartOf(typePath) is CarpetPart.Flat or CarpetPart.Ridge;

    /// <summary>Two neighbouring tiles join into one surface when both are blob tiles, whatever their kind and strain.</summary>
    public static bool Joins(CarpetPart a, CarpetPart b) => a != CarpetPart.None && b != CarpetPart.None;

    /// <summary>The look of a kind of tile.</summary>
    public static CarpetShape ShapeOf(CarpetPart part) => Shapes[Math.Clamp((int)part, 0, Shapes.Length - 1)];

    /// <summary>A tile's mean carpet height above the floor (metres); 0 for no blob.</summary>
    public static float Height(CarpetPart part) => ShapeOf(part).Height;

    /// <summary>
    /// How high a click on the tile is the tile's (metres above the floor): up to its tendrils' tops, or the carpet's top where none rise
    /// (a special, whose sprite is picked as its own).
    /// </summary>
    public static float PickHeight(CarpetPart part, float levelHeight)
    {
        CarpetShape shape = ShapeOf(part);
        return shape.ClumpsMax > 0 ? MathF.Min(TallMax, TallCap * levelHeight) : shape.Height;
    }

    /// <summary>
    /// The index in <see cref="States"/> of the picture a tile shows: its own icon state when the carpet has it (a damaged tile, a shield,
    /// a reflective blob), else tg's plain <c>blob</c> (the flesh tg draws under the core and a node, and under a factory or a resource blob).
    /// </summary>
    public static int StateIndex(string iconState)
    {
        int i = iconState == null ? -1 : Array.IndexOf(States, iconState);
        return i < 0 ? 0 : i;
    }

    /// <summary>The first texture layer of a state and direction (<c>ByondDir.Index</c> order); the frames follow it.</summary>
    public static int Layer(int stateIndex, int dirIndex)
        => (Math.Clamp(stateIndex, 0, States.Length - 1) * Dirs + Math.Clamp(dirIndex, 0, Dirs - 1)) * Frames;

    /// <summary>The number of layers in the carpet's texture array.</summary>
    public static int LayerCount => States.Length * Dirs * Frames;

    /// <summary>
    /// The tendrils of tile (<paramref name="x"/>, <paramref name="y"/>), clump by clump, each clump's middle strand first. The clumps'
    /// middles stand at places hashed from the tile, at least <see cref="ClumpSpacing"/> apart where the tile has room, so bare flesh shows
    /// between them; a clump's strands stand round its middle on a sunflower spiral within about <see cref="ClumpRadius"/> and lean out
    /// from it like a sheaf. Most strands are short (<see cref="ShortMin"/> to <see cref="ShortMax"/>, shorter toward the clump's edge); a
    /// share of the clumps (<see cref="CarpetShape.TallShare"/>) has a tall middle strand (<see cref="TallMin"/> to <see cref="TallMax"/>,
    /// under <see cref="TallCap"/> of the level's height); thickness follows height (<see cref="RadiusFor"/>). A function of the tile alone,
    /// so it is the same whichever block builds it and whichever client draws it. East and north are metres from the tile's south-west
    /// corner; the top is metres above the floor.
    /// </summary>
    public static List<Tendril> TendrilsOf(CarpetPart part, int x, int y, float levelHeight)
    {
        CarpetShape shape = ShapeOf(part);
        var tendrils = new List<Tendril>();
        if (shape.ClumpsMax <= 0)
            return tendrils;
        const float tile = TileSpace.TileSize;
        // the roots keep off the tile's sides by the widest a strand gets and its waver
        float margin = shape.Radius * 1.2f + Waver + 0.005f, span = tile - 2 * margin;
        int clumps = shape.ClumpsMin + (int)(Unit(Hash(x * 3 + 1, y * 5 + 2)) * (shape.ClumpsMax - shape.ClumpsMin + 1));
        var middles = new List<Vector2>(clumps);
        for (int c = 0; c < clumps; c++)
        {
            // the first of a few hashed places that keeps ClumpSpacing from the clumps before, else the one farthest from them
            Vector2 middle = default;
            float roomiest = -1f;
            for (int attempt = 0; attempt < 16 && roomiest < ClumpSpacing; attempt++)
            {
                int n = c * 16 + attempt;
                var at = new Vector2(margin + (float)Unit(Hash(x * 7 + n, y * 11 - n * 3)) * span, margin + (float)Unit(Hash(x * 13 - n * 5, y * 17 + n)) * span);
                float room = float.MaxValue;
                foreach (Vector2 other in middles)
                    room = MathF.Min(room, Vector2.Distance(other, at));
                if (room > roomiest)
                    (middle, roomiest) = (at, room);
            }
            middles.Add(middle);
            int count = shape.PerClumpMin + (int)(Unit(Hash(x * 29 - c, y * 31 + c * 5)) * (shape.PerClumpMax - shape.PerClumpMin + 1));
            bool tall = Unit(Hash(x * 19 + c * 7, y * 23 - c * 11)) < shape.TallShare;
            float spin = (float)(Unit(Hash(x + c * 37, y - c * 41)) * Math.Tau);
            for (int k = 0; k < count; k++)
            {
                int n = c * 8 + k;
                double h1 = Unit(Hash(x * 43 + n, y * 47 - n)), h2 = Unit(Hash(x * 53 - n, y * 59 + n * 3)), h3 = Unit(Hash(x + n * 61, y - n * 67));
                // the middle strand at the middle, the others evenly round it, the outermost at about ClumpRadius
                float r = ClumpRadius * MathF.Sqrt(k / (float)Math.Max(1, count - 1)) * (float)(0.75 + 0.5 * h3), a = spin + k * 2.39996f;
                float east = Math.Clamp(middle.X + MathF.Cos(a) * r, margin, tile - margin), north = Math.Clamp(middle.Y + MathF.Sin(a) * r, margin, tile - margin);
                float top = k == 0 && tall ? TallMin + (TallMax - TallMin) * (float)h1 : ShortMin + (ShortMax - ShortMin) * (float)h1 * (1f - 0.4f * r / ClumpRadius);
                top = MathF.Min(top, TallCap * levelHeight);
                // x grows east and z south: out from the clump's middle (the middle strand its own way), give or take a sixteenth of a turn
                float outward = (k == 0 ? a : MathF.Atan2(-(north - middle.Y), east - middle.X)) + (float)((h2 - 0.5) * Math.PI / 4);
                tendrils.Add(new Tendril(east, north, RadiusFor(shape.Radius, top) * (float)(0.85 + 0.3 * h2), top, outward,
                    top * (float)(0.06 + 0.1 * h3), (int)(h2 * 63.999), c));
            }
        }
        return tendrils;
    }

    /// <summary>The root radius of a strand <paramref name="top"/> metres tall on a tile whose tallest strands are <paramref name="radius"/> thick: the shorter, the thinner.</summary>
    public static float RadiusFor(float radius, float top) => radius * (0.45f + 0.55f * MathF.Min(top / TallMax, 1f));

    /// <summary>
    /// The surface's height above the floor (metres) at lattice point (<paramref name="i"/>, <paramref name="j"/>): the point is <c>i / Subdivisions</c>
    /// tiles east and <c>j / Subdivisions</c> north of the map's south-west corner (tile x spans <c>x - 1</c> to <c>x</c>). Negative (<c>-Sink</c>) where
    /// there is no carpet. For the tests; the mesh builder reads a cached grid.
    /// </summary>
    public static float SurfaceAt(Func<int, int, CarpetPart> partAt, int i, int j)
    {
        int cx = FloorDiv(i, Subdivisions) + 1, cy = FloorDiv(j, Subdivisions) + 1;
        var grid = new HeightGrid(cx - 2, cy - 2, 5, 5);
        for (int y = 0; y < 5; y++)
            for (int x = 0; x < 5; x++)
                grid.Set(cx - 2 + x, cy - 2 + y, Height(partAt(cx - 2 + x, cy - 2 + y)));
        return Surface(i, j, grid, null, EdgeRound, LumpShare);
    }

    /// <summary>
    /// The mesh of the blob tiles among cells <paramref name="minX"/>..<paramref name="maxX"/>, <paramref name="minY"/>..<paramref name="maxY"/>
    /// (a block), whose floor is at height <paramref name="floorY"/>: the carpet alone (the tendrils are instances, <see cref="Strands"/>). <paramref name="cellAt"/>
    /// answers for any cell, also outside the range (the neighbours shape the edge), and for cells off the map (no blob).
    /// </summary>
    public static CarpetMesh Build(Func<int, int, CarpetCell> cellAt, int minX, int minY, int maxX, int maxY, float floorY)
        => BuildSurface(cellAt, minX, minY, maxX, maxY, floorY, Height, null, EdgeRound, LumpShare);

    /// <summary>
    /// <see cref="Build"/> with its own heights per kind of tile, edge rounding and lumps; a neighbour <paramref name="wallAt"/> calls a wall
    /// does not round the edge down, so the surface meets the wall at its full height (the jelly's shell and lining, BlobJelly.cs).
    /// </summary>
    internal static CarpetMesh BuildSurface(Func<int, int, CarpetCell> cellAt, int minX, int minY, int maxX, int maxY, float floorY,
        Func<CarpetPart, float> heightOf, Func<int, int, bool> wallAt, float edgeRound, float lumpShare)
    {
        var mesh = new CarpetMesh();
        // the tiles' heights with two cells round them: the edge rule reads a point's cell and its neighbours, the bilinear base the four nearest centres
        var grid = new HeightGrid(minX - 2, minY - 2, maxX - minX + 5, maxY - minY + 5);
        bool any = false;
        for (int y = minY - 2; y <= maxY + 2; y++)
        {
            for (int x = minX - 2; x <= maxX + 2; x++)
            {
                CarpetCell c = cellAt(x, y);
                grid.Set(x, y, heightOf(c.Part));
                any |= c.IsBlob && x >= minX && x <= maxX && y >= minY && y <= maxY;
            }
        }
        if (!any)
            return mesh;
        const int s = Subdivisions;
        // the surface once per lattice point a blob tile of the range uses, one point round it for the normals
        int i0 = (minX - 1) * s - 1, j0 = (minY - 1) * s - 1;
        int w = (maxX - minX + 1) * s + 3, h = (maxY - minY + 1) * s + 3;
        var heights = new float[w * h];
        var needed = new bool[w * h];
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (grid.Get(x, y) <= 0f)
                    continue;
                for (int b = 0; b <= s + 2; b++)
                    for (int a = 0; a <= s + 2; a++)
                        needed[((y - minY) * s + b) * w + (x - minX) * s + a] = true;
            }
        }
        for (int jj = 0; jj < h; jj++)
            for (int ii = 0; ii < w; ii++)
                if (needed[jj * w + ii])
                    heights[jj * w + ii] = Surface(i0 + ii, j0 + jj, grid, wallAt, edgeRound, lumpShare);
        float H(int i, int j) => heights[(j - j0) * w + (i - i0)];
        const float tile = TileSpace.TileSize, step = tile / s;
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                CarpetCell cell = cellAt(x, y);
                if (!cell.IsBlob)
                    continue;
                int first = mesh.Positions.Count, bi = (x - 1) * s, bj = (y - 1) * s;
                for (int b = 0; b <= s; b++)
                {
                    for (int a = 0; a <= s; a++)
                    {
                        int i = bi + a, j = bj + b;
                        float hy = H(i, j);
                        // the slope over two lattice steps east and north; x grows east, z grows south
                        float dEast = (H(i + 1, j) - H(i - 1, j)) / (2f * step), dNorth = (H(i, j + 1) - H(i, j - 1)) / (2f * step);
                        Add(mesh, new Vector3(i * step, floorY + hy, -j * step), Vector3.Normalize(new Vector3(-dEast, 1f, dNorth)),
                            new Vector2((float)a / s, 1f - (float)b / s), cell, 0f);
                    }
                }
                for (int b = 0; b < s; b++)
                {
                    for (int a = 0; a < s; a++)
                    {
                        int sw = first + b * (s + 1) + a, se = sw + 1, nw = sw + s + 1, ne = nw + 1;
                        Triangle(mesh, sw, ne, se);
                        Triangle(mesh, sw, nw, ne);
                    }
                }
            }
        }
        return mesh;
    }

    // ---- the tendrils ----

    /// <summary>
    /// The tendrils of the blob tiles among cells <paramref name="minX"/>..<paramref name="maxX"/>, <paramref name="minY"/>..<paramref name="maxY"/>
    /// as instances of the strand mesh: every strand for the tubes near the eye (<see cref="StrandMesh"/>, <paramref name="keep"/> 1), or for the
    /// ribbons far away (<see cref="RibbonMesh"/>, <paramref name="keep"/> <see cref="FarKeep"/>) every <paramref name="keep"/>-th strand of a
    /// clump from its middle, wider by as much as the clump's outline lost, so a far tile covers as much of the view with fewer, wider
    /// strands that move exactly as the near ones they stand for. Roots are world metres on the
    /// level's floor (<paramref name="floorY"/>). <paramref name="keepAt"/>, when given, overrides <paramref name="keep"/> per tile.
    /// </summary>
    public static List<StrandInstance> Strands(Func<int, int, CarpetCell> cellAt, int minX, int minY, int maxX, int maxY, float floorY, float levelHeight, int keep = 1,
        Func<int, int, int> keepAt = null)
    {
        int every = keep;
        var strands = new List<StrandInstance>();
        const float tile = TileSpace.TileSize;
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                CarpetCell cell = cellAt(x, y);
                if (!cell.IsBlob)
                    continue;
                List<Tendril> tendrils = TendrilsOf(cell.Part, x, y, levelHeight);
                keep = keepAt?.Invoke(x, y) ?? every;
                for (int start = 0, end; start < tendrils.Count; start = end)
                {
                    // a clump at a time: every keep-th strand from its middle, all as much wider as keeps the clump's outline (its strands'
                    // widths by their heights) as big
                    float all = 0f, kept = 0f;
                    for (end = start; end < tendrils.Count && tendrils[end].Clump == tendrils[start].Clump; end++)
                    {
                        float outline = tendrils[end].Radius * tendrils[end].Top;
                        all += outline;
                        kept += (end - start) % keep == 0 ? outline : 0f;
                    }
                    float widen = all / kept;
                    for (int k = start; k < end; k += keep)
                    {
                        Tendril t = tendrils[k];
                        strands.Add(new StrandInstance(new Vector3((x - 1) * tile + t.East, floorY, -((y - 1) * tile + t.North)), t.Radius * widen, t.Top, t.Bend, t.BendAngle, t.Phase, cell.Layer, cell.Rgba, cell.Born));
                    }
                }
            }
        }
        return strands;
    }

    /// <summary>
    /// The strand every tendril is an instance of: a tube <paramref name="rings"/> rings high and <paramref name="sides"/> sides round, one
    /// unit high, of radius one at its root tapering to a point at its tip (<see cref="Tendril.RadiusAt"/>); an instance scales it to its
    /// radius and height. Its <see cref="CarpetMesh.Sways"/> are how far up the strand a vertex is (0..1), which the shader bends by.
    /// </summary>
    public static CarpetMesh StrandMesh(int rings, int sides)
    {
        var mesh = new CarpetMesh();
        Vector3[] around = AroundOf(sides);
        var unit = new Tendril(0f, 0f, 1f, 1f, 0f, 0f, 0);
        for (int r = 0; r <= rings; r++)
        {
            float f = (float)r / rings, radius = unit.RadiusAt(f);
            for (int k = 0; k <= sides; k++)
                Add(mesh, new Vector3(0f, f, 0f) + around[k] * radius, around[k], new Vector2((float)k / sides, 1f - f), default, Math.Min(f, 0.999f));
        }
        for (int r = 0; r < rings; r++)
        {
            for (int k = 0; k < sides; k++)
            {
                int a = r * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1;
                // the angle grows from east towards south (+z): seen from outside, b is left of a and c above it, so a, b, c is clockwise
                Triangle(mesh, a, b, c);
                Triangle(mesh, b, d, c);
            }
        }
        return mesh;
    }

    /// <summary>
    /// The strand far from the eye: a flat ribbon <paramref name="rows"/> rows high, one unit high, as wide as the strand (its x is the half
    /// width, radius one at the root, <see cref="Tendril.RadiusAt"/>) and ending in one tip vertex: <c>2 * rows - 1</c> triangles against the
    /// tube's <c>2 * rings * sides</c>. The strand shader turns it about the strand to face the eye and shades it as round
    /// (blob_strands_far.gdshader), so it shows the tube's outline. Its <see cref="CarpetMesh.Sways"/> are how far up a vertex is (0..1).
    /// </summary>
    public static CarpetMesh RibbonMesh(int rows)
    {
        var mesh = new CarpetMesh();
        var unit = new Tendril(0f, 0f, 1f, 1f, 0f, 0f, 0);
        for (int r = 0; r < rows; r++)
        {
            float f = (float)r / rows, half = unit.RadiusAt(f);
            Add(mesh, new Vector3(-half, f, 0f), Vector3.UnitZ, new Vector2(0f, 1f - f), default, f);
            Add(mesh, new Vector3(half, f, 0f), Vector3.UnitZ, new Vector2(1f, 1f - f), default, f);
        }
        Add(mesh, new Vector3(0f, 1f, 0f), Vector3.UnitZ, new Vector2(0.5f, 0f), default, 0.999f);
        for (int r = 0; r < rows - 1; r++)
        {
            int a = 2 * r, b = a + 1, c = a + 2, d = a + 3;
            Triangle(mesh, a, c, b);
            Triangle(mesh, b, c, d);
        }
        Triangle(mesh, 2 * rows - 2, 2 * rows, 2 * rows - 1);
        return mesh;
    }

    // the unit directions round a ring of each side count (the seam twice), made once
    private static readonly Vector3[][] Around = new Vector3[8][];

    private static Vector3[] AroundOf(int sides)
    {
        if (Around[sides] is { } known)
            return known;
        var ring = new Vector3[sides + 1];
        for (int k = 0; k <= sides; k++)
            ring[k] = new Vector3(MathF.Cos(MathF.PI * 2f * k / sides), 0f, MathF.Sin(MathF.PI * 2f * k / sides));
        return Around[sides] = ring;
    }

    internal static void Add(CarpetMesh mesh, Vector3 position, Vector3 normal, Vector2 uv, CarpetCell cell, float sway)
    {
        mesh.Positions.Add(position);
        mesh.Normals.Add(normal);
        mesh.Uvs.Add(uv);
        mesh.Layers.Add(cell.Layer);
        mesh.Colours.Add(cell.Rgba);
        mesh.Sways.Add(sway);
        mesh.Borns.Add(cell.Born);
    }

    internal static void Triangle(CarpetMesh mesh, int a, int b, int c)
    {
        mesh.Indices.Add(a);
        mesh.Indices.Add(b);
        mesh.Indices.Add(c);
    }

    // ---- the surface ----

    private sealed class HeightGrid
    {
        private readonly int _x0, _y0, _w, _h;
        private readonly float[] _heights;

        public HeightGrid(int x0, int y0, int w, int h)
        {
            (_x0, _y0, _w, _h) = (x0, y0, w, h);
            _heights = new float[w * h];
        }

        public void Set(int x, int y, float height) => _heights[(y - _y0) * _w + (x - _x0)] = height;

        public float Get(int x, int y)
        {
            int dx = x - _x0, dy = y - _y0;
            return dx < 0 || dy < 0 || dx >= _w || dy >= _h ? 0f : _heights[dy * _w + dx];
        }
    }

    private static float Surface(int i, int j, HeightGrid grid, Func<int, int, bool> wallAt, float edgeRound, float lumpShare)
    {
        const int s = Subdivisions;
        double u = (double)i / s, v = (double)j / s;
        // the base height: the tiles' heights blended between their centres (tile x's centre is at x - 0.5), only blob tiles counted, so a
        // ridge rises out of the flat carpet as a smooth mound and a run of ridges as one ridge
        double fu = u + 0.5, fv = v + 0.5;
        int xa = (int)Math.Floor(fu), ya = (int)Math.Floor(fv);
        double wx = fu - xa, wy = fv - ya, weights = 0, sum = 0;
        for (int b = 0; b <= 1; b++)
        {
            for (int a = 0; a <= 1; a++)
            {
                float c = grid.Get(xa + a, ya + b);
                if (c <= 0f)
                    continue;
                double weight = (a == 0 ? 1 - wx : wx) * (b == 0 ? 1 - wy : wy);
                weights += weight;
                sum += weight * c;
            }
        }
        if (weights <= 1e-9)
            return -Sink;
        // the rounded edge: each tile with no blob next to the point's tile lowers the surface by how near the point is to it, down to the
        // floor on the shared border; the product rounds the outer corners, a missing diagonal rounds the inner ones
        int cx = FloorDiv(i, s) + 1, cy = FloorDiv(j, s) + 1;
        double edge = 1;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int x = cx + dx, y = cy + dy;
                if (grid.Get(x, y) > 0f || wallAt != null && wallAt(x, y))
                    continue;
                double gx = Math.Max(0, Math.Max(x - 1 - u, u - x)), gy = Math.Max(0, Math.Max(y - 1 - v, v - y));
                double d = Math.Sqrt(gx * gx + gy * gy);
                if (d < edgeRound)
                    edge *= Profile(d / edgeRound);
            }
        }
        if (edge <= 0)
            return -Sink;
        return (float)(sum / weights * (1 + lumpShare * Lumps(i, j)) * edge - Sink);
    }

    /// <summary>A quarter ellipse: steep at the floor, level at the top.</summary>
    private static double Profile(double t)
    {
        double r = 1 - Math.Clamp(t, 0, 1);
        return Math.Sqrt(1 - r * r);
    }

    /// <summary>The lumps, -1..1: smooth half-tile value noise plus a little grain, a function of the lattice point alone.</summary>
    internal static double Lumps(int i, int j)
    {
        const int g = Subdivisions / 2;
        int gi = FloorDiv(i, g), gj = FloorDiv(j, g);
        double fx = (double)(i - gi * g) / g, fy = (double)(j - gj * g) / g;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        double south = Signed(gi, gj) + (Signed(gi + 1, gj) - Signed(gi, gj)) * fx;
        double north = Signed(gi, gj + 1) + (Signed(gi + 1, gj + 1) - Signed(gi, gj + 1)) * fx;
        double smooth = south + (north - south) * fy;
        return (smooth + 0.4 * Signed(i * 7 + 3, j * 13 + 5)) / 1.4;
    }

    private static double Signed(int x, int y) => Unit(Hash(x, y)) * 2 - 1;

    internal static double Unit(uint h) => (h & 0xFFFFFF) / (double)0x1000000;

    internal static uint Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)x * 0x8DA6B343u ^ (uint)y * 0xD8163841u;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            h *= 0x297A2D39u;
            h ^= h >> 15;
            return h;
        }
    }

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);
}
