using System.IO;
using System.Numerics;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.World;

namespace Anomaly.Server.Tests.Client.World;

/// <summary>
/// DV916 (BlobJelly): the jelly blob's data and geometry. The cell texture holds every level, each tile's height share, strength and bare
/// sides where the shader reads them; a door or window changing beside the blob rebuilds the blocks that read it; the shell fills the tile
/// to the ceiling with pillowy sides the shader's rounded columns follow; the lining covers walls and ceiling without its layers poking
/// through each other; the shaders declare what the layer hands them.
/// </summary>
public class BlobJellyTests
{
    private const float Level = 2f;
    private static readonly float Top = BlobJelly.ShellTop(Level);

    private static CarpetCell Blob(CarpetPart part = CarpetPart.Flat) => new(part, BlobCarpet.Layer(0, 0), 0xFF8800FF);

    private static Func<int, int, CarpetCell> Cells(params (int X, int Y, CarpetPart Part)[] cells)
        => (x, y) => cells.FirstOrDefault(c => c.X == x && c.Y == y) is { Part: not CarpetPart.None } c ? Blob(c.Part) : default;

    private static readonly Func<int, int, int, bool> NoWalls = (_, _, _) => false;

    private static int At(int x, int y, int z, int width, int height) => (((z - 1) * height + (y - 1)) * width + (x - 1)) * BlobJelly.TexelBytes;

    [Fact]
    public void TheCellTextureHoldsEachTilesHeightStrengthAndBareSides()
    {
        // a row of three: a normal blob, a strong one, a special; walls north of the strong one
        var cells = new Dictionary<(int X, int Y, int Z), CarpetCell>
        {
            [(2, 2, 1)] = Blob(CarpetPart.Flat),
            [(3, 2, 1)] = Blob(CarpetPart.Ridge),
            [(4, 2, 1)] = Blob(CarpetPart.Under),
        };
        Func<int, int, int, bool> walls = (x, y, _) => x == 3 && y == 3;
        byte[] t = BlobJelly.PackCells(cells, 6, 5, 1, walls, Top);
        Assert.Equal(6 * 5 * BlobJelly.TexelBytes, t.Length);

        int flat = At(2, 2, 1, 6, 5), ridge = At(3, 2, 1, 6, 5), special = At(4, 2, 1, 6, 5);
        // the sides and the diagonals that are bare floor; the wall at (3, 3) is its north-east diagonal, not bare
        Assert.Equal(new byte[] { 255, 0, (byte)(BlobJelly.BareNorth | BlobJelly.BareSouth | BlobJelly.BareWest | BlobJelly.BareSouthEast | BlobJelly.BareSouthWest | BlobJelly.BareNorthWest), 255 }, t[flat..(flat + 4)]);
        // the wall to its north is no bare side: the shell meets it at its full height
        Assert.Equal(new byte[] { 255, 255, (byte)(BlobJelly.BareSouth | BlobJelly.BareNorthEast | BlobJelly.BareSouthEast | BlobJelly.BareSouthWest | BlobJelly.BareNorthWest), 255 }, t[ridge..(ridge + 4)]);
        // a special's jelly is a low dip, and it counts as blob for its neighbours' sides
        Assert.Equal((byte)MathF.Round(BlobJelly.ShellUnder / Top * 255f), t[special]);
        Assert.Equal(BlobJelly.BareNorth | BlobJelly.BareEast | BlobJelly.BareSouth | BlobJelly.BareNorthEast | BlobJelly.BareSouthEast | BlobJelly.BareSouthWest, t[special + 2]);
        // every other texel is empty
        Assert.Equal(10, t.Count(b => b != 0));
    }

    [Fact]
    public void EveryLevelHasItsOwnRowsOfTheCellTexture()
    {
        // the same column holds a blob on level 1 and level 3, another on level 2 elsewhere: each lands in its level's rows only
        var cells = new Dictionary<(int X, int Y, int Z), CarpetCell>
        {
            [(1, 1, 1)] = Blob(),
            [(4, 3, 2)] = Blob(CarpetPart.Ridge),
            [(1, 1, 3)] = Blob(),
        };
        const int w = 4, h = 3, levels = 3;
        byte[] t = BlobJelly.PackCells(cells, w, h, levels, NoWalls, Top);
        Assert.Equal(w * h * levels * BlobJelly.TexelBytes, t.Length);
        var lit = Enumerable.Range(0, w * h * levels).Where(i => t[i * BlobJelly.TexelBytes + 3] == 255).ToArray();
        Assert.Equal(new[] { At(1, 1, 1, w, h), At(4, 3, 2, w, h), At(1, 1, 3, w, h) }.Select(a => a / BlobJelly.TexelBytes), lit);
        // level 1's lone tile is bare all round although level 3 has a blob in the same column: neighbours are of its own level
        Assert.Equal(255, t[At(1, 1, 1, w, h) + 2]);
        Assert.Equal(255, t[At(4, 3, 2, w, h) + 1]);
        // level 2 starts right after level 1 (row h of the packed rows), the slice the layer sends as its texture layer
        Assert.Equal((2 - 1) * h + (3 - 1), At(4, 3, 2, w, h) / BlobJelly.TexelBytes / w);
    }

    [Fact]
    public void TilesOffTheMapOrItsLevelsAreLeftOutAndAReusedBufferIsCleared()
    {
        var first = new Dictionary<(int X, int Y, int Z), CarpetCell> { [(2, 2, 1)] = Blob() };
        byte[] buffer = BlobJelly.PackCells(first, 3, 3, 2, NoWalls, Top);
        var second = new Dictionary<(int X, int Y, int Z), CarpetCell>
        {
            [(0, 1, 1)] = Blob(), [(4, 1, 1)] = Blob(), [(1, 4, 1)] = Blob(), [(1, 1, 3)] = Blob(), [(1, 1, 0)] = Blob(), [(3, 3, 2)] = Blob(),
        };
        byte[] again = BlobJelly.PackCells(second, 3, 3, 2, NoWalls, Top, buffer);
        Assert.Same(buffer, again);
        // the first tile is gone, only the one on the map is there
        Assert.Equal(0, again[At(2, 2, 1, 3, 3) + 3]);
        Assert.Equal(new[] { At(3, 3, 2, 3, 3) + 3 }, Enumerable.Range(0, again.Length).Where(i => again[i] == 255 && i % 4 == 3));
        // a buffer of the wrong size is replaced
        Assert.NotSame(buffer, BlobJelly.PackCells(second, 4, 3, 2, NoWalls, Top, buffer));
    }

    [Fact]
    public void TheEyeIsInTheJellyOverABlobTileUnderItsTop()
    {
        Func<int, int, int, CarpetCell> cells = (x, y, z) => (x, y, z) switch
        {
            (5, 5, 2) => Blob(),
            (6, 5, 2) => Blob(CarpetPart.Under),
            _ => default,
        };
        float floor = TileSpace.WorldY(2);
        Vector3 Point(int x, int y, float up) => new(TileSpace.WorldX(x), floor + up, TileSpace.WorldZ(y));
        Assert.True(BlobJelly.IsInside(cells, Point(5, 5, 1.6f), Level));
        Assert.False(BlobJelly.IsInside(cells, Point(5, 5, Top + 0.01f), Level));
        // over a special only its low dip is jelly, as tall as the texture stores it (a byte share of the top), which the shader reads too
        Assert.True(BlobJelly.IsInside(cells, Point(6, 5, 0.2f), Level));
        float stored = BlobJelly.StoredHeight(CarpetPart.Under, Top);
        Assert.Equal(MathF.Round(BlobJelly.ShellUnder / Top * 255f) / 255f * Top, stored, 5);
        Assert.True(BlobJelly.IsInside(cells, Point(6, 5, stored - 0.001f), Level));
        Assert.False(BlobJelly.IsInside(cells, Point(6, 5, stored + 0.001f), Level));
        // near bare floor the column rounds down as the shell does: at the tile's open side, a metre up, it is air
        Assert.False(BlobJelly.IsInside(cells, Point(5, 5, 1f) + new Vector3(0f, 0f, 0.95f), Level));
        Assert.False(BlobJelly.IsInside(cells, Point(6, 5, 1.6f), Level));
        // beside it, and the same tile a level down, are not
        Assert.False(BlobJelly.IsInside(cells, Point(4, 5, 1.6f), Level));
        Assert.False(BlobJelly.IsInside(cells, Point(5, 5, 1.6f) - new Vector3(0f, Level, 0f), Level));
    }

    [Fact]
    public void ADoorOrWindowChangingBesideTheBlobRebuildsTheBlocksThatReadIt()
    {
        static int BlockOf(int cell) => Math.Max(0, cell - 1) / BlobCarpet.Block;
        // blob tiles at (4, 5) and (5, 6) on level 1: (4, 5) is the last column of block 0, (5, 6) the first of block 1
        var blob = new HashSet<(int, int, int)> { (4, 5, 1), (5, 6, 1) };
        bool IsBlob(int x, int y, int z) => blob.Contains((x, y, z));
        // a door at (5, 5) sits beside both (one side, one corner: the shell's rounding reads the diagonals too)
        Assert.Equal(new[] { (0, 1, 1), (1, 1, 1) }.ToHashSet(), BlobJelly.BlocksAroundWallChange(5, 5, 1, IsBlob, BlockOf).ToHashSet());
        // a door far from it, or the same cell on another level, rebuilds nothing
        Assert.Empty(BlobJelly.BlocksAroundWallChange(9, 9, 1, IsBlob, BlockOf));
        Assert.Empty(BlobJelly.BlocksAroundWallChange(5, 5, 2, IsBlob, BlockOf));
        // and the layer hands every cell change to its wall memory at the next Flush, once the renderer has taken the change in
        string layer = File.ReadAllText(RepoFile("godot", "scripts", "Render", "BlobCarpetLayer.cs"));
        Assert.Contains("_replica.CellsChanged += WallsChanged;", layer);
        Assert.Contains("_replica.CellsChanged -= WallsChanged;", layer);
        Assert.Contains("_wallsSeen.Take(_wallsPending, (x, y, z) => _byCell.ContainsKey((x, y, z)), WallAt3, BlockOf)", layer);
        // an open door or a broken window stops being a wall to the jelly: the map renderer's test asks whether the cell is still solid
        string renderer = File.ReadAllText(RepoFile("godot", "scripts", "MapRenderer.cs"));
        Assert.Contains("(_plan.Index.Windows.Contains((x, y, z)) || _plan.Index.Doors.Contains((x, y, z))) && _replica.IsSolidServer(x, y, z)", renderer);
    }

    // the block of a cell (BlobCarpetLayer.BlockOf)
    private static int BlockOf(int cell) => Math.Max(0, cell - 1) / BlobCarpet.Block;

    [Fact]
    public void AWallBuiltOrTornDownBesideTheBlobRebuildsItsBlockAfterOtherCellChanges()
    {
        // a blob tile at (4, 5); the cell east of it, (5, 5), changes: first only its light (reported all the same), then a wall is built
        // there, then torn down. Each change is read once the renderer has taken it in, so the wall test answers for the new state.
        var blob = new HashSet<(int, int, int)> { (4, 5, 1) };
        bool wall = false;
        var memory = new BlobJelly.WallMemory();
        HashSet<(int X, int Y, int Z)> Change() => memory.Take(new[] { (5, 5, 1) }, (x, y, z) => blob.Contains((x, y, z)), (x, y, z) => wall && (x, y, z) == (5, 5, 1), BlockOf);
        // the first report of a cell counts (the block was built from whatever it was then); the light changing again does not
        Assert.Equal(new[] { (0, 1, 1) }.ToHashSet(), Change());
        Assert.Empty(Change());
        Assert.Empty(Change());
        wall = true;
        Assert.Equal(new[] { (0, 1, 1) }.ToHashSet(), Change());
        Assert.Empty(Change());
        wall = false;
        Assert.Equal(new[] { (0, 1, 1) }.ToHashSet(), Change());
    }

    [Fact]
    public void ADoorChangingWhileTheBlobIsGoneStillRebuildsItsBlockWhenItChangesBack()
    {
        // a door at (5, 5) beside a blob tile at (4, 5): seen closed; the blob dies back, the door opens; the blob grows again (its block is
        // built with the door open), then the door closes: the block must be rebuilt, although the memory last saw the door closed
        var blob = new HashSet<(int, int, int)> { (4, 5, 1) };
        bool closed = true;
        var memory = new BlobJelly.WallMemory();
        HashSet<(int X, int Y, int Z)> Change() => memory.Take(new[] { (5, 5, 1) }, (x, y, z) => blob.Contains((x, y, z)), (x, y, z) => closed && (x, y, z) == (5, 5, 1), BlockOf);
        Assert.NotEmpty(Change());
        blob.Clear();
        closed = false;
        Assert.Empty(Change()); // nothing near to rebuild, and the cell is forgotten
        blob.Add((4, 5, 1));
        closed = true;
        Assert.Equal(new[] { (0, 1, 1) }.ToHashSet(), Change());
    }

    [Fact]
    public void TheShellFillsTheTileToTheCeilingAndRoundsDownOnlyAtBareFloor()
    {
        // a 3 x 3 blob, a wall along its west side, a special in its middle
        var cells = Cells((2, 2, CarpetPart.Flat), (3, 2, CarpetPart.Flat), (4, 2, CarpetPart.Flat), (2, 3, CarpetPart.Flat), (3, 3, CarpetPart.Under),
            (4, 3, CarpetPart.Flat), (2, 4, CarpetPart.Flat), (3, 4, CarpetPart.Flat), (4, 4, CarpetPart.Flat));
        Func<int, int, bool> wall = (x, _) => x == 1;
        CarpetMesh shell = BlobJelly.Shell(cells, 1, 1, 5, 5, 0f, wall, Top);
        const float tile = TileSpace.TileSize;
        float HeightAt(float east, float north) => shell.Positions.Where(p => MathF.Abs(p.X - east) < 1e-3f && MathF.Abs(-p.Z - north) < 1e-3f).Max(p => p.Y);
        // a corner tile's middle is at the top (no lumps), the special's middle is its low dip
        Assert.Equal(Top - BlobCarpet.Sink, HeightAt(1.5f * tile, 3.5f * tile), 3);
        Assert.Equal(BlobJelly.ShellUnder - BlobCarpet.Sink, HeightAt(2.5f * tile, 2.5f * tile), 3);
        // at bare floor (the south side) it comes down to the floor; against the wall (the west side) it stays at its full height
        Assert.True(HeightAt(1.5f * tile, 1f * tile) <= 0f);
        Assert.Equal(Top - BlobCarpet.Sink, HeightAt(1f * tile, 2.5f * tile), 3);
        // where it meets the wall it has a skirt from the floor up to its edge, facing the wall (the face the view leaves the jelly through
        // from inside, or enters it through a window); bare sides have none
        var skirt = Enumerable.Range(0, shell.VertexCount).Where(i => MathF.Abs(shell.Normals[i].Y) < 1e-6f).ToList();
        Assert.Equal(3 * 2 * (BlobCarpet.Subdivisions + 1), skirt.Count);
        Assert.All(skirt, i => Assert.Equal(new Vector3(-1f, 0f, 0f), shell.Normals[i]));
        Assert.All(skirt, i => Assert.Equal(1f * tile + BlobJelly.SkirtInset, shell.Positions[i].X, 4));
        // in front of the wall's lining at its thickest (from inside, the lining's depth would hide a face behind it)
        Assert.True(BlobJelly.SkirtInset > BlobJelly.LiningThickness * (1f + BlobJelly.LiningLumps));
        Assert.Equal(3 * (BlobCarpet.Subdivisions + 1), skirt.Count(i => shell.Positions[i].Y == 0f));
        Assert.Equal(Top - BlobCarpet.Sink, skirt.Max(i => shell.Positions[i].Y), 3);
        // each skirt top vertex stands at the height of the surface's edge vertex SkirtInset behind it
        Assert.All(skirt.Where(i => shell.Positions[i].Y > 0.01f), i => Assert.Contains(Enumerable.Range(0, shell.VertexCount),
            j => MathF.Abs(shell.Normals[j].Y) > 1e-6f && Vector3.Distance(shell.Positions[j], shell.Positions[i] + new Vector3(-BlobJelly.SkirtInset, 0f, 0f)) < 1e-5f));
        // and the jelly's top stays under the ceiling's lining at its thickest
        Assert.True(BlobJelly.ShellTop(Level) < Level - BlobJelly.LiningThickness * (1f + BlobJelly.LiningLumps));
    }

    [Fact]
    public void TheShadersRoundedColumnsEndWhereTheShellDoes()
    {
        // the shell's surface heights at the lattice points inside a tile against the shader's rule (BlobJelly.EdgeShare, its twin) at a
        // bare side, an outer corner (two sides and their diagonal) and an inner corner (only a diagonal bare)
        const float tile = TileSpace.TileSize;
        const int s = BlobCarpet.Subdivisions;
        void Check(Func<int, int, bool> isBlob, int x, int y, string what)
        {
            Func<int, int, CarpetCell> cells = (cx, cy) => isBlob(cx, cy) ? Blob() : default;
            CarpetMesh shell = BlobJelly.Shell(cells, x, y, x, y, 0f, (_, _) => false, Top);
            int bare = BlobJelly.BareSides(isBlob, (_, _) => false, x, y);
            int checkedPoints = 0;
            for (int b = 1; b < s; b++)
            {
                for (int a = 1; a < s; a++)
                {
                    float east = tile * a / s, north = tile * b / s;
                    Vector3 p = shell.Positions[b * (s + 1) + a];
                    Assert.Equal((x - 1) * tile + east, p.X, 3);
                    float expected = Top * BlobJelly.EdgeShare(bare, east, north) - BlobCarpet.Sink;
                    Assert.True(MathF.Abs(expected - p.Y) < 0.01f || expected < 0f && p.Y <= 0f, $"{what} at ({a}, {b}): the shell {p.Y}, the rule {expected}");
                    checkedPoints++;
                }
            }
            Assert.Equal((s - 1) * (s - 1), checkedPoints);
        }
        Check((cx, cy) => cx is >= 1 and <= 8 && cy is >= 1 and <= 8, 4, 1, "a side");
        Check((cx, cy) => cx is >= 1 and <= 8 && cy is >= 1 and <= 8, 8, 8, "an outer corner");
        Check((cx, cy) => cx is >= 1 and <= 8 && cy is >= 1 and <= 8 && !(cx == 5 && cy == 5), 4, 4, "an inner corner");
        // the outer corner is lower than either side alone, and the inner corner dips where no side does
        Assert.True(BlobJelly.EdgeShare(BlobJelly.BareNorth | BlobJelly.BareEast | BlobJelly.BareNorthEast, 1.8f, 1.8f) < BlobJelly.EdgeShare(BlobJelly.BareNorth, 1.8f, 1.8f));
        Assert.True(BlobJelly.EdgeShare(BlobJelly.BareNorthEast, 1.9f, 1.9f) < 0.9f);
        // and the shader has the same rule
        string shader = File.ReadAllText(RepoFile("godot", "shaders", "blob_jelly.gdshaderinc"));
        foreach (string line in new[] { "if ((bare & 1) != 0) { e *= jelly_profile(g.y); }", "if ((bare & 16) != 0) { e *= jelly_profile(length(g)); }",
            "if ((bare & 64) != 0) { e *= jelly_profile(length(f)); }", "float r = 1.0 - clamp(d / edge_round, 0.0, 1.0);",
            "if (q.y - floor_y < h * jelly_edge(bare, f)) {" })
            Assert.Contains(line, shader);
        // Godot's shading language needs a function defined before it is called
        Assert.True(shader.IndexOf("float jelly_edge(int bare, vec2 f) {", StringComparison.Ordinal) < shader.IndexOf("jelly_edge(int(", StringComparison.Ordinal));
        Assert.True(shader.IndexOf("float jelly_profile(float d) {", StringComparison.Ordinal) < shader.IndexOf("float jelly_edge(int bare, vec2 f) {", StringComparison.Ordinal));
    }

    [Fact]
    public void RepackingTheChangedCellsGivesWhatPackingItAllGives()
    {
        var cells = new Dictionary<(int X, int Y, int Z), CarpetCell>();
        for (int x = 3; x <= 9; x++)
            for (int y = 2; y <= 6; y++)
                cells[(x, y, 2)] = Blob(x == 5 ? CarpetPart.Ridge : CarpetPart.Flat);
        Func<int, int, int, bool> walls = (x, _, _) => x == 2;
        const int w = 12, h = 8, levels = 3;
        byte[] packed = BlobJelly.PackCells(cells, w, h, levels, walls, Top);
        // a tile goes, one appears on another level, one becomes a special
        cells.Remove((6, 4, 2));
        cells[(1, 1, 3)] = Blob();
        cells[(8, 5, 2)] = Blob(CarpetPart.Under);
        HashSet<int> touched = BlobJelly.RepackCells(packed, new[] { (6, 4, 2), (1, 1, 3), (8, 5, 2) },
            (x, y, z) => cells.TryGetValue((x, y, z), out CarpetCell c) ? c : default, w, h, levels, walls, Top);
        Assert.Equal(BlobJelly.PackCells(cells, w, h, levels, walls, Top), packed);
        Assert.Equal(new HashSet<int> { 2, 3 }, touched);
    }

    [Fact]
    public void TheShellNeverBreathesPastTheLining()
    {
        // the skirt and the top only give inward however the waves and a hit's ring add up (BlobJelly.Breath, the shader's twin), so the
        // skirt stays SkirtInset from the wall and the top under the ceiling's lining at its thickest
        float liningMost = BlobJelly.LiningThickness * (1f + BlobJelly.LiningLumps);
        Assert.True(BlobJelly.SkirtInset > liningMost);
        Assert.True(BlobJelly.ShellTop(Level) < Level - liningMost);
        float mostOut = 0f;
        for (float now = 0f; now < 30f; now += 0.37f)
        {
            for (float x = 0f; x < 12f; x += 0.53f)
            {
                for (float z = -12f; z < 0f; z += 0.61f)
                {
                    foreach (float dent in new[] { -0.07f, 0f, 0.3f })
                    {
                        for (float above = 0f; above <= Top; above += 0.2f)
                            Assert.True(BlobJelly.Breath(new Vector3(x, above, z), above, now, Top, skirt: true, dent) <= 0f);
                        Assert.True(BlobJelly.Breath(new Vector3(x, Top, z), Top, now, Top, skirt: false, dent) <= 0f);
                        mostOut = MathF.Max(mostOut, BlobJelly.Breath(new Vector3(x, 1f, z), 1f, now, Top, skirt: false, dent));
                    }
                }
            }
        }
        // elsewhere (the pillowy sides at bare floor) it still breathes out
        Assert.True(mostOut > 0.05f, $"{mostOut}");
        // the skirt's vertices carry the mark the shader reads (UV2.y, the sway), and the shader has the same rule
        CarpetMesh shell = BlobJelly.Shell(Cells((2, 2, CarpetPart.Flat)), 2, 2, 2, 2, 0f, (x, _) => x == 1, Top);
        Assert.All(Enumerable.Range(0, shell.VertexCount).Where(i => MathF.Abs(shell.Normals[i].Y) < 1e-6f), i => Assert.Equal(1f, shell.Sways[i]));
        Assert.All(Enumerable.Range(0, shell.VertexCount).Where(i => MathF.Abs(shell.Normals[i].Y) > 1e-6f), i => Assert.Equal(0f, shell.Sways[i]));
        string shader = File.ReadAllText(RepoFile("godot", "shaders", "blob_jelly.gdshaderinc"));
        Assert.Contains("float room = UV2.y > 0.5 ? 0.0 : 1.0 - smoothstep(shell_top - 0.35, shell_top - 0.15, VERTEX.y);", shader);
        Assert.Contains("VERTEX += NORMAL * min(push, push * room);", shader);
        Assert.Contains("uniform float skin_peristalsis = 0.06;", shader);
    }

    [Fact]
    public void ADiagonalVeinCrossesOnlyThroughJelly()
    {
        // a checkerboard: every tile's diagonal neighbours are blob, its sides bare: no vein may leave its own tile
        Func<int, int, CarpetCell> board = (x, y) => x is >= 1 and <= 8 && y is >= 1 and <= 8 && (x + y) % 2 == 0 ? Blob() : default;
        List<VeinInstance> veins = BlobJelly.Veins(board, 1, 1, 8, 8, 0f);
        const float tile = TileSpace.TileSize;
        bool InBlob(Vector3 p) => board((int)MathF.Floor(p.X / tile) + 1, (int)MathF.Floor(-p.Z / tile) + 1).IsBlob;
        Assert.NotEmpty(veins);
        Assert.All(veins, v => Assert.True(InBlob(v.From) && InBlob(v.To) && InBlob((v.From + v.To) / 2f), $"{v}"));
        // with both cells beside a diagonal pair blob the arch may cross
        Func<int, int, CarpetCell> square = (x, y) => x is >= 1 and <= 2 && y is >= 1 and <= 2 ? Blob() : default;
        Assert.All(BlobJelly.Veins(square, 1, 1, 2, 2, 0f), v => Assert.True(MathF.Abs(v.To.X - v.From.X) < 2f * tile));
    }

    [Fact]
    public void TheLiningCoversWallsAndCeilingWithoutItsLayersPokingThroughEachOther()
    {
        // one blob tile in a corner: walls west and south of it
        var cells = Cells((2, 2, CarpetPart.Flat));
        Func<int, int, bool> wall = (x, y) => x == 1 || y == 1;
        CarpetMesh lining = BlobJelly.Lining(cells, 2, 2, 2, 2, 0f, Level, wall);
        const float tile = TileSpace.TileSize;
        // the ceiling layer hangs under the ceiling, facing down
        var ceiling = Enumerable.Range(0, lining.VertexCount).Where(i => lining.Normals[i].Y < -0.5f).ToList();
        Assert.NotEmpty(ceiling);
        Assert.All(ceiling, i => Assert.InRange(lining.Positions[i].Y, Level - BlobJelly.LiningThickness * (1f + BlobJelly.LiningLumps) - 0.02f, Level + BlobCarpet.Sink + 1e-4f));
        // two wall layers (west, south; their normals level, unlike any of the ceiling layer's), none on the bare north and east sides
        var walls = Enumerable.Range(0, lining.VertexCount).Where(i => MathF.Abs(lining.Normals[i].Y) < 1e-6f).ToList();
        var west = walls.Where(i => lining.Normals[i].X > 0.5f).ToList();
        var south = walls.Where(i => lining.Normals[i].Z < -0.5f).ToList();
        Assert.NotEmpty(west);
        Assert.NotEmpty(south);
        Assert.Equal(walls.Count, west.Count + south.Count);
        // a wall layer's top stays under the ceiling layer's thinnest, so the two never cross
        float wallTop = Level - BlobJelly.LiningThickness * (1f - BlobJelly.LiningLumps);
        Assert.All(west.Concat(south), i => Assert.True(lining.Positions[i].Y <= wallTop + 1e-4f, $"{lining.Positions[i]}"));
        // at the inner corner each wall layer stops at the other's: the west layer starts LiningThickness north of the south wall, the
        // south layer LiningThickness east of the west wall
        Assert.Equal(1f * tile + BlobJelly.LiningThickness, west.Min(i => -lining.Positions[i].Z), 3);
        Assert.Equal(1f * tile + BlobJelly.LiningThickness, south.Min(i => lining.Positions[i].X), 3);
        // the ceiling's layer and the walls' can be built apart (the ceiling's is hidden with the ceiling): together they are the whole
        CarpetMesh onlyCeiling = BlobJelly.Lining(cells, 2, 2, 2, 2, 0f, Level, wall, walls: false);
        CarpetMesh onlyWalls = BlobJelly.Lining(cells, 2, 2, 2, 2, 0f, Level, wall, ceiling: false);
        Assert.Equal(lining.VertexCount, onlyCeiling.VertexCount + onlyWalls.VertexCount);
        Assert.All(onlyWalls.Normals, q => Assert.Equal(0f, q.Y));
        Assert.DoesNotContain(onlyCeiling.Normals, q => q.Y == 0f);
        string layerText = File.ReadAllText(RepoFile("godot", "scripts", "Render", "BlobCarpetLayer.cs"));
        Assert.Contains("block.Ceiling.Visible = visible;", layerText);
        Assert.Contains("_carpet?.SetCeilingVisible(visible);", File.ReadAllText(RepoFile("godot", "scripts", "MapRenderer.cs")));
        // and both reach the far, open end of their side
        Assert.Equal(2f * tile, west.Max(i => -lining.Positions[i].Z), 3);
        Assert.Equal(2f * tile, south.Max(i => lining.Positions[i].X), 3);
    }

    [Fact]
    public void DeepInTheJellyATileKeepsFewerWiderNearTubes()
    {
        // a 7 x 7 blob with a wall along its west side: only tiles with two tiles of blob (or wall) all round are deep
        bool IsBlob(int x, int y) => x is >= 1 and <= 7 && y is >= 1 and <= 7;
        bool Wall(int x, int y) => x == 0;
        Assert.True(BlobJelly.IsDeep(IsBlob, Wall, 4, 4));
        Assert.True(BlobJelly.IsDeep(IsBlob, Wall, 2, 4)); // the wall counts: nothing is seen from behind it
        Assert.False(BlobJelly.IsDeep(IsBlob, Wall, 6, 4)); // one tile from bare floor
        Assert.False(BlobJelly.IsDeep(IsBlob, Wall, 4, 2));
        // the deep tile's clumps keep every DeepKeep-th strand, wider by as much as the clump's outline lost
        Func<int, int, CarpetCell> cells = (x, y) => IsBlob(x, y) ? Blob() : default;
        List<StrandInstance> all = BlobCarpet.Strands(cells, 4, 4, 4, 4, 0f, Level);
        List<StrandInstance> deep = BlobCarpet.Strands(cells, 4, 4, 4, 4, 0f, Level, keepAt: (_, _) => BlobJelly.DeepKeep);
        Assert.InRange(deep.Count, all.Count / BlobJelly.DeepKeep, all.Count / BlobJelly.DeepKeep + 4);
        Assert.Equal(all.Sum(s => s.Radius * s.Top), deep.Sum(s => s.Radius * s.Top), 2);
        // a wall coming or going two tiles away rebuilds the deep tile's block too
        Assert.Contains((1, 1, 1), BlobJelly.BlocksAroundWallChange(3, 6, 1, (x, y, _) => x == 5 && y == 6, c => Math.Max(0, c - 1) / BlobCarpet.Block));
    }

    [Fact]
    public void VeinsHangOverNormalAndStrongTilesButNotOverSpecials()
    {
        var cells = Cells((2, 2, CarpetPart.Flat), (3, 2, CarpetPart.Ridge), (4, 2, CarpetPart.Under));
        List<VeinInstance> veins = BlobJelly.Veins(cells, 1, 1, 5, 5, 0f);
        const float tile = TileSpace.TileSize;
        // two arches of four pieces and one high vein east on the normal tile, three arches on the strong one (none toward the special)
        Assert.Equal(4, BlobJelly.ArchPieces);
        Assert.Equal(2 * 4 + 1 + 3 * 4, veins.Count);
        // none reaches over the special (tile 4, from 6 m east)
        Assert.All(veins, v => Assert.True(MathF.Max(v.From.X, v.To.X) < 3f * tile, $"{v}"));
        Assert.All(veins, v => Assert.InRange(MathF.Max(v.From.Y, v.To.Y), 0f, 1.6f));
    }

    [Fact]
    public void TheShadersDeclareWhatTheLayerHandsThem()
    {
        string include = File.ReadAllText(RepoFile("godot", "shaders", "blob_jelly.gdshaderinc")).Replace("\r", "");
        string outside = File.ReadAllText(RepoFile("godot", "shaders", "blob_jelly.gdshader")).Replace("\r", "");
        string inside = File.ReadAllText(RepoFile("godot", "shaders", "blob_jelly_inside.gdshader")).Replace("\r", "");
        string layer = File.ReadAllText(RepoFile("godot", "scripts", "Render", "BlobCarpetLayer.cs"));
        foreach (string uniform in new[] { "uniform sampler2DArray cells", "uniform vec3 cells_size", "uniform float shell_top", "uniform float level_height",
            "uniform float edge_round", "uniform vec4 glows[16]", "uniform int glow_count", "uniform float tile_size", "hint_depth_texture" })
            Assert.Contains(uniform, include);
        Assert.Contains("_cellsTexture.UpdateLayer(Level(z - 1), z - 1);", layer);
        foreach (string set in new[] { "Set(\"cells\", _cellsTexture);", "Set(\"cells_size\", new Vector3(w, h, levels));", "(\"shell_top\", JellyTop)",
            "(\"level_height\", TileSpace.LevelHeight)", "(\"edge_round\", BlobJelly.ShellEdge * TileSpace.TileSize)", "Set(\"glows\", _glows);", "Set(\"glow_count\", n);" })
            Assert.Contains(set, layer);
        Assert.Contains("private const int MaxGlows = 16;", layer);
        // the texel layout: the bare-side bits as BlobJelly packs them, a texture layer a level (the packed levels one after another)
        Assert.Equal((1, 2, 4, 8), (BlobJelly.BareNorth, BlobJelly.BareEast, BlobJelly.BareSouth, BlobJelly.BareWest));
        Assert.Equal((16, 32, 64, 128), (BlobJelly.BareNorthEast, BlobJelly.BareSouthEast, BlobJelly.BareSouthWest, BlobJelly.BareNorthWest));
        foreach (string bit in new[] { "if ((bare & 2) != 0) { e *= jelly_profile(g.x); }", "if ((bare & 4) != 0) { e *= jelly_profile(f.y); }",
            "if ((bare & 8) != 0) { e *= jelly_profile(f.x); }", "if ((bare & 32) != 0) { e *= jelly_profile(length(vec2(g.x, f.y))); }",
            "if ((bare & 128) != 0) { e *= jelly_profile(length(vec2(f.x, g.y))); }",
            "texelFetch(cells, ivec3(c, level), 0)" })
            Assert.Contains(bit, include);
        // from outside only the front faces are drawn; inside both, with the inside walk
        Assert.Contains("cull_back", outside);
        Assert.Contains("cull_disabled", inside);
        Assert.Contains("#define JELLY_INSIDE\n#include \"res://shaders/blob_jelly.gdshaderinc\"", inside);
        Assert.DoesNotContain("JELLY_INSIDE", outside);
        // the layer swaps both while the eye is in the jelly: the shell's inside material and the tendrils that dissolve by the eye (their
        // discard costs the opaque pass, so the plain tubes are drawn from outside)
        Assert.Contains("block.Shell.MaterialOverride = inside ? _jellyInsideMaterial : _jellyMaterial;", layer);
        Assert.Contains("block.Near.MaterialOverride = inside ? _strandInsideMaterial : _strandMaterial;", layer);
        string strands = File.ReadAllText(RepoFile("godot", "shaders", "blob_strands.gdshader"));
        string strandsInside = File.ReadAllText(RepoFile("godot", "shaders", "blob_strands_inside.gdshader")).Replace("\r", "");
        Assert.DoesNotContain("BLOB_NEAR_FADE", strands);
        Assert.Contains("#define BLOB_NEAR_FADE\n#include \"res://shaders/blob_strands.gdshaderinc\"", strandsInside);
        // the lining and the veins are lit by the light grid alone (no scene light loop), the lining's picture without anisotropic taps
        string lining = File.ReadAllText(RepoFile("godot", "shaders", "blob_lining.gdshader")).Replace("\r", "");
        string veins = File.ReadAllText(RepoFile("godot", "shaders", "blob_veins.gdshader"));
        Assert.Contains("render_mode unshaded, cull_back, shadows_disabled;", lining);
        Assert.Contains("#define BLOB_PLAIN_PICTURES\n#include \"res://shaders/blob_carpet.gdshaderinc\"", lining);
        Assert.Contains("render_mode unshaded,", veins);
        Assert.Contains("MaterialOverride = _liningMaterial", layer);
        // a glow of another level never shows
        Assert.Contains("if (abs(at.y - glow_y) > 0.5) { continue; }", include);
    }

    private static string RepoFile(params string[] parts)
    {
        string dir = AppContext.BaseDirectory;
        while (dir != null)
        {
            string candidate = Path.Combine(new[] { dir }.Concat(parts).ToArray());
            if (File.Exists(candidate))
                return candidate;
            dir = Path.GetDirectoryName(dir);
        }
        throw new FileNotFoundException(string.Join("/", parts));
    }
}
