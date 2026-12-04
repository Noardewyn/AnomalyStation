using System.Numerics;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.World;

namespace Anomaly.Server.Tests.Client.World;

/// <summary>
/// DV916 (BlobCarpet): blob tiles are drawn as one low, lumpy carpet of flesh that joins its blob neighbours with no gap and rounds down
/// below the floor where it meets a tile with no blob; strong and reflective blobs are raised ridges; the specials stand on it.
/// </summary>
public class BlobCarpetTests
{
    private const int S = BlobCarpet.Subdivisions;

    private static Func<int, int, CarpetPart> Parts(params (int X, int Y, CarpetPart Part)[] cells)
        => (x, y) => cells.FirstOrDefault(c => c.X == x && c.Y == y) is { Part: not CarpetPart.None } c ? c.Part : CarpetPart.None;

    private static Func<int, int, CarpetCell> Cells(params (int X, int Y, CarpetPart Part)[] cells)
    {
        Func<int, int, CarpetPart> parts = Parts(cells);
        return (x, y) => new CarpetCell(parts(x, y), BlobCarpet.Layer(0, 0), 0xFF8800FF);
    }

    // the lattice point at a tile's centre (tile x spans x - 1 to x)
    private static (int I, int J) Centre(int x, int y) => ((x - 1) * S + S / 2, (y - 1) * S + S / 2);

    private static readonly Func<int, int, CarpetPart> FlatField = (x, y) => x is >= 1 and <= 20 && y is >= 1 and <= 20 ? CarpetPart.Flat : CarpetPart.None;

    // how much of a wide flat field's height the layout keeps at a point: the edge's rounding alone, the lumps (the same at the same point) divided out
    private static float EdgeShare(Func<int, int, CarpetPart> parts, int i, int j)
        => (BlobCarpet.SurfaceAt(parts, i, j) + BlobCarpet.Sink) / (BlobCarpet.SurfaceAt(FlatField, i, j) + BlobCarpet.Sink);

    [Fact]
    public void EveryBlobStructureIsPartOfTheCarpetAndOnlyTheSpecialsKeepTheirSprite()
    {
        Assert.Equal(CarpetPart.Flat, BlobCarpet.PartOf("/obj/structure/blob/normal"));
        Assert.Equal(CarpetPart.Ridge, BlobCarpet.PartOf("/obj/structure/blob/shield"));
        Assert.Equal(CarpetPart.Ridge, BlobCarpet.PartOf("/obj/structure/blob/shield/core"));
        Assert.Equal(CarpetPart.Ridge, BlobCarpet.PartOf("/obj/structure/blob/shield/reflective"));
        Assert.Equal(CarpetPart.Ridge, BlobCarpet.PartOf("/obj/structure/blob/shield/reflective/core"));
        foreach (string special in new[] { "core", "node", "factory", "resource" })
        {
            Assert.Equal(CarpetPart.Under, BlobCarpet.PartOf("/obj/structure/blob/special/" + special));
            Assert.False(BlobCarpet.DrawnAlone("/obj/structure/blob/special/" + special));
        }
        Assert.True(BlobCarpet.DrawnAlone("/obj/structure/blob/normal"));
        Assert.True(BlobCarpet.DrawnAlone("/obj/structure/blob/shield/reflective"));
        // not blob tiles: a whole path segment, and the blob's mobs wade in it rather than being part of it
        Assert.Equal(CarpetPart.None, BlobCarpet.PartOf("/obj/structure/blobber"));
        Assert.Equal(CarpetPart.None, BlobCarpet.PartOf("/mob/living/basic/blob_minion/spore"));
        Assert.Equal(CarpetPart.None, BlobCarpet.PartOf(null));
    }

    [Fact]
    public void AnyTwoBlobTilesJoinAndNothingJoinsBareFloor()
    {
        CarpetPart[] blobs = { CarpetPart.Flat, CarpetPart.Ridge, CarpetPart.Under };
        foreach (CarpetPart a in blobs)
        {
            foreach (CarpetPart b in blobs)
                Assert.True(BlobCarpet.Joins(a, b));
            Assert.False(BlobCarpet.Joins(a, CarpetPart.None));
            Assert.False(BlobCarpet.Joins(CarpetPart.None, a));
        }
    }

    [Fact]
    public void TheCarpetIsAnkleToShinDeepAndTheRidgesAreThicker()
    {
        Assert.InRange(BlobCarpet.Height(CarpetPart.Flat), 0.15f, 0.35f);
        Assert.InRange(BlobCarpet.Height(CarpetPart.Ridge), 0.15f, 0.35f);
        Assert.True(BlobCarpet.Height(CarpetPart.Ridge) > BlobCarpet.Height(CarpetPart.Flat));
        Assert.Equal(BlobCarpet.Height(CarpetPart.Flat), BlobCarpet.Height(CarpetPart.Under));
        Assert.Equal(0f, BlobCarpet.Height(CarpetPart.None));
        // the lumps keep every point of a field of flat carpet ankle to shin deep, never down to the floor
        Func<int, int, CarpetPart> field = (x, y) => x is >= 1 and <= 9 && y is >= 1 and <= 9 ? CarpetPart.Flat : CarpetPart.None;
        float low = float.MaxValue, high = float.MinValue;
        for (int i = 3 * S; i <= 7 * S; i++)
        {
            for (int j = 3 * S; j <= 7 * S; j++)
            {
                float h = BlobCarpet.SurfaceAt(field, i, j);
                low = Math.Min(low, h);
                high = Math.Max(high, h);
            }
        }
        Assert.InRange(low, 0.13f, 0.2f);
        Assert.InRange(high, 0.2f, 0.27f);
        Assert.True(high - low > 0.03f, "the top is lumpy, not flat");
    }

    [Fact]
    public void AStrongBlobIsARidgeRisingOutOfTheFlatCarpet()
    {
        // a row of normal blobs with a strong one in the middle
        Func<int, int, CarpetPart> row = (x, y) => y == 5 && x is >= 1 and <= 9 ? x == 5 ? CarpetPart.Ridge : CarpetPart.Flat : CarpetPart.None;
        Func<int, int, CarpetPart> flatRow = (x, y) => y == 5 && x is >= 1 and <= 9 ? CarpetPart.Flat : CarpetPart.None;
        (int ci, int cj) = Centre(5, 5);
        // at the strong tile's centre the carpet is a ridge's height over the same lumps
        float rise = BlobCarpet.SurfaceAt(row, ci, cj) - BlobCarpet.SurfaceAt(flatRow, ci, cj);
        Assert.True(rise > 0.08f, $"the ridge rises {rise} m");
        // three tiles away the carpet is flat again
        Assert.Equal(BlobCarpet.SurfaceAt(flatRow, ci - 3 * S, cj), BlobCarpet.SurfaceAt(row, ci - 3 * S, cj), 5);
        // and it rises smoothly, with no step: half way to the neighbour's centre it has risen about half
        float half = BlobCarpet.SurfaceAt(row, ci - S / 2, cj) - BlobCarpet.SurfaceAt(flatRow, ci - S / 2, cj);
        Assert.InRange(half, rise * 0.25f, rise * 0.9f);
    }

    [Fact]
    public void JoinedTilesShareTheirBorderAboveTheFloor()
    {
        Func<int, int, CarpetPart> pair = Parts((4, 4, CarpetPart.Flat), (5, 4, CarpetPart.Flat));
        // along the shared border, away from the open sides, the surface stays up: no dip between the tiles
        for (int j = 3 * S + 3; j <= 4 * S - 3; j++)
            Assert.True(BlobCarpet.SurfaceAt(pair, 4 * S, j) > 0.1f, $"the border between joined tiles at j={j}");
        // a lone tile's side drops to below the floor
        Func<int, int, CarpetPart> lone = Parts((4, 4, CarpetPart.Flat));
        Assert.True(BlobCarpet.SurfaceAt(lone, 4 * S, 3 * S + S / 2) < 0f);
    }

    [Fact]
    public void TheEdgeRoundsDownBelowTheFloorAtBareFloorAndWalls()
    {
        Func<int, int, CarpetPart> lone = Parts((4, 4, CarpetPart.Flat));
        (int ci, int cj) = Centre(4, 4);
        // every point on the tile's outline is just under the floor: the carpet meets the floor in a line, with no gap under it
        for (int k = 0; k <= S; k++)
        {
            Assert.Equal(-BlobCarpet.Sink, BlobCarpet.SurfaceAt(lone, 3 * S + k, 3 * S), 4);
            Assert.Equal(-BlobCarpet.Sink, BlobCarpet.SurfaceAt(lone, 3 * S + k, 4 * S), 4);
            Assert.Equal(-BlobCarpet.Sink, BlobCarpet.SurfaceAt(lone, 3 * S, 3 * S + k), 4);
            Assert.Equal(-BlobCarpet.Sink, BlobCarpet.SurfaceAt(lone, 4 * S, 3 * S + k), 4);
        }
        // rounded: from the edge inward it rises steeply and then levels (each step adds less than the one before), full height in the middle
        float edge = EdgeShare(lone, 3 * S, cj), one = EdgeShare(lone, 3 * S + 1, cj), two = EdgeShare(lone, 3 * S + 2, cj), three = EdgeShare(lone, 3 * S + 3, cj);
        Assert.Equal(0f, edge, 4);
        Assert.True(one > 0.5f && two > one && three >= two, $"{one} {two} {three}");
        Assert.True(one - edge > two - one, "a rounded edge: steep at the floor, level on top");
        Assert.Equal(1f, EdgeShare(lone, ci, cj), 4);
        // an outer corner is rounded too: one step in from the corner is lower than one step in from the middle of a side
        float corner = EdgeShare(lone, 3 * S + 1, 3 * S + 1), side = EdgeShare(lone, 3 * S + 1, cj);
        Assert.True(corner < side - 0.05f, $"corner {corner}, side {side}");
    }

    [Fact]
    public void AnInnerCornerRoundsDownToTheMissingDiagonal()
    {
        // an L of three tiles: the point where they meet the empty tile is under the floor, and the surface near it is lowered
        Func<int, int, CarpetPart> ell = Parts((4, 4, CarpetPart.Flat), (5, 4, CarpetPart.Flat), (4, 5, CarpetPart.Flat));
        Assert.Equal(-BlobCarpet.Sink, BlobCarpet.SurfaceAt(ell, 4 * S, 4 * S), 4);
        Assert.InRange(EdgeShare(ell, 4 * S - 1, 4 * S - 1), 0.5f, 0.97f);
        // away from that corner the joined tiles keep their full height across their shared borders
        Assert.Equal(1f, EdgeShare(ell, 4 * S, 4 * S - S / 2 - 1), 4);
        Assert.Equal(1f, EdgeShare(ell, 4 * S - S / 2 - 1, 4 * S), 4);
    }

    // the carpet's vertices with their normals
    private static List<(Vector3 Position, Vector3 Normal)> CarpetOf(CarpetMesh mesh) => mesh.Positions.Zip(mesh.Normals).ToList();

    private const float Level = 2f;
    private static readonly int FlatStrands = BlobCarpet.ShapeOf(CarpetPart.Flat).Tendrils + BlobCarpet.ShapeOf(CarpetPart.Flat).Stubs;
    private static readonly int RidgeStrands = BlobCarpet.ShapeOf(CarpetPart.Ridge).Tendrils + BlobCarpet.ShapeOf(CarpetPart.Ridge).Stubs;

    [Fact]
    public void TheMeshOfAFieldHasNoGapBetweenTilesOrChunks()
    {
        // a 4 x 3 field across the border of two chunks (x 16 is chunk 0's last column, x 17 chunk 1's first)
        var field = new List<(int, int, CarpetPart)>();
        for (int x = 15; x <= 18; x++)
            for (int y = 5; y <= 7; y++)
                field.Add((x, y, x == 17 && y == 6 ? CarpetPart.Ridge : CarpetPart.Flat));
        Func<int, int, CarpetCell> cells = Cells(field.ToArray());
        CarpetMesh west = BlobCarpet.Build(cells, 1, 1, 16, 16, 0f), east = BlobCarpet.Build(cells, 17, 1, 32, 16, 0f);
        Assert.Equal(6 * (S + 1) * (S + 1), west.VertexCount);
        Assert.Equal(6 * (S + 1) * (S + 1), east.VertexCount);
        // each chunk draws the tendrils of its own tiles only
        Assert.Equal(6 * FlatStrands, BlobCarpet.Strands(cells, 1, 1, 16, 16, 0f, Level).Count);
        Assert.Equal(5 * FlatStrands + RidgeStrands, BlobCarpet.Strands(cells, 17, 1, 32, 16, 0f, Level).Count);
        // every place two tiles share (in either chunk) has the same height and normal in both, so the surface is closed across tiles and
        // chunks and shades with no seam
        var all = CarpetOf(west).Concat(CarpetOf(east)).ToList();
        var shared = all.GroupBy(p => (MathF.Round(p.Position.X, 3), MathF.Round(p.Position.Z, 3))).Where(g => g.Count() >= 2).ToList();
        foreach (var place in shared)
        {
            var twins = place.ToList();
            Assert.All(twins, t => Assert.Equal(twins[0].Position.Y, t.Position.Y));
            Assert.All(twins, t => Assert.True(Vector3.Distance(twins[0].Normal, t.Normal) < 1e-5f));
        }
        // 4 x 3 tiles share 9 + 8 inner borders of S + 1 points each; each of the 6 inner crossings ends four of them
        Assert.Equal(17 * (S + 1) - 3 * 6, shared.Count);
        // the chunk border (x = 32 m) is in both chunks, point for point, and well up in the middle of the field (row 6, z = -11 m)
        const float tile = TileSpace.TileSize;
        var westEdge = west.Positions.Where(p => Math.Abs(p.X - 16 * tile) < 1e-4f).OrderBy(p => p.Z).ToList();
        var eastEdge = east.Positions.Where(p => Math.Abs(p.X - 16 * tile) < 1e-4f).OrderBy(p => p.Z).ToList();
        Assert.Equal(3 * (S + 1), westEdge.Count);
        Assert.Equal(westEdge, eastEdge);
        Assert.True(westEdge.Single(p => Math.Abs(p.Z + 11f) < 1e-4f).Y > 0.1f);
        // the outline of the field is under the floor all round
        Assert.Equal(-BlobCarpet.Sink, all.Where(p => Math.Abs(p.Position.X - 14 * tile) < 1e-4).Max(p => p.Position.Y), 4);
        Assert.Equal(-BlobCarpet.Sink, all.Where(p => Math.Abs(p.Position.Z + 7 * tile) < 1e-4).Max(p => p.Position.Y), 4);
    }

    // each triangle is clockwise seen from outside (Godot's front face): its winding normal agrees with its vertices' normals
    private static void AssertFacesOutward(CarpetMesh mesh)
    {
        int checkedTriangles = 0;
        for (int t = 0; t < mesh.Indices.Count; t += 3)
        {
            int ia = mesh.Indices[t], ib = mesh.Indices[t + 1], ic = mesh.Indices[t + 2];
            Vector3 a = mesh.Positions[ia], b = mesh.Positions[ib], c = mesh.Positions[ic];
            Vector3 winding = Vector3.Cross(c - a, b - a);
            if (winding.Length() < 1e-9f)
                continue; // a strand's pointed tip
            Assert.True(Vector3.Dot(winding, mesh.Normals[ia] + mesh.Normals[ib] + mesh.Normals[ic]) > 0f, $"triangle {t / 3} faces outward");
            checkedTriangles++;
        }
        Assert.True(checkedTriangles > mesh.Indices.Count / 3 / 2);
    }

    [Fact]
    public void TheMeshSitsOnItsLevelAndFacesOutward()
    {
        CarpetMesh mesh = BlobCarpet.Build(Cells((3, 3, CarpetPart.Flat)), 1, 1, 16, 16, 4f);
        Assert.All(mesh.Positions, p => Assert.InRange(p.Y, 4f - BlobCarpet.Sink - 1e-4f, 4f + 0.3f));
        // the tile's footprint: x 4..6 m, z -4..-6 m
        Assert.Equal(4f, mesh.Positions.Min(p => p.X), 4);
        Assert.Equal(6f, mesh.Positions.Max(p => p.X), 4);
        Assert.Equal(-6f, mesh.Positions.Min(p => p.Z), 4);
        Assert.Equal(-4f, mesh.Positions.Max(p => p.Z), 4);
        Assert.All(mesh.Normals, n => Assert.True(n.Y > 0f));
        AssertFacesOutward(mesh);
        // the tile's tint, picture and growth ride on every vertex; the picture's north is at the top
        Assert.All(mesh.Colours, c => Assert.Equal(0xFF8800FFu, c));
        Assert.All(mesh.Borns, b => Assert.Equal(CarpetCell.Grown, b));
        Assert.Equal(0f, mesh.Uvs[^1].Y);
        Assert.Equal(1f, mesh.Uvs[0].Y);
    }

    [Fact]
    public void TheStrandMeshIsAClosedTaperedTubeFacingOutward()
    {
        foreach ((int rings, int sides) in new[] { (BlobCarpet.TendrilRings, BlobCarpet.TendrilSides), (3, 4) })
        {
            CarpetMesh strand = BlobCarpet.StrandMesh(rings, sides);
            Assert.Equal((rings + 1) * (sides + 1), strand.VertexCount);
            Assert.Equal(rings * sides * 6, strand.Indices.Count);
            // one unit high, radius one at the root, a point at the tip; the sway is how far up a vertex is
            Assert.Equal(0f, strand.Positions.Min(p => p.Y), 5);
            Assert.Equal(1f, strand.Positions.Max(p => p.Y), 5);
            Assert.Equal(1f, strand.Positions.Where(p => p.Y == 0f).Max(p => new Vector2(p.X, p.Z).Length()), 4);
            Assert.All(strand.Positions.Where(p => p.Y == 1f), p => Assert.True(new Vector2(p.X, p.Z).Length() < 1e-5f));
            Assert.All(strand.Positions.Zip(strand.Sways), v => Assert.Equal(Math.Min(v.First.Y, 0.999f), v.Second, 5));
            AssertFacesOutward(strand);
        }
    }

    [Fact]
    public void NoBlobInTheChunkBuildsNothing()
    {
        // a blob just outside the chunk shapes its neighbours' edges but is drawn by its own chunk
        Func<int, int, CarpetCell> cells = Cells((17, 3, CarpetPart.Flat));
        Assert.Equal(0, BlobCarpet.Build(cells, 1, 1, 16, 16, 0f).VertexCount);
        Assert.Empty(BlobCarpet.Strands(cells, 1, 1, 16, 16, 0f, Level));
    }

    [Fact]
    public void TendrilsRiseFromEveryTileButTheSpecialsAndTheStrongBlobsHaveMoreAndThicker()
    {
        CarpetShape flat = BlobCarpet.ShapeOf(CarpetPart.Flat), ridge = BlobCarpet.ShapeOf(CarpetPart.Ridge), under = BlobCarpet.ShapeOf(CarpetPart.Under);
        Assert.True(flat.Tendrils > 0 && flat.Stubs > 0);
        Assert.True(ridge.Tendrils > flat.Tendrils && ridge.Stubs > flat.Stubs);
        Assert.True(ridge.TendrilRadius > flat.TendrilRadius && ridge.StubRadius > flat.StubRadius);
        // the stubs are the lower mass: thicker and shorter than the tall strands
        Assert.True(flat.StubRadius > flat.TendrilRadius && flat.StubReach < flat.TendrilReach);
        // the core, a node, a factory and a resource blob raise none, so their sprite shows through the strands round them
        Assert.Equal(0, under.Tendrils + under.Stubs);
        Assert.Empty(BlobCarpet.TendrilsOf(CarpetPart.Under, 5, 5, Level));
        Assert.Empty(BlobCarpet.TendrilsOf(CarpetPart.None, 5, 5, Level));
        Assert.Empty(BlobCarpet.Strands(Cells((3, 3, CarpetPart.Under)), 1, 1, 16, 16, 0f, Level));
        // a click on a tile is the tile's up to its tendrils' tops; on a special only on its carpet (its sprite is picked as its own)
        Assert.Equal(flat.TendrilReach * Level, BlobCarpet.PickHeight(CarpetPart.Flat, Level), 4);
        Assert.Equal(under.Height, BlobCarpet.PickHeight(CarpetPart.Under, Level), 4);
        Assert.Equal(0f, BlobCarpet.PickHeight(CarpetPart.None, Level));
    }

    [Fact]
    public void TendrilsReachNearlyToTheCeilingAndStayInTheirTile()
    {
        foreach (CarpetPart part in new[] { CarpetPart.Flat, CarpetPart.Ridge })
        {
            foreach (float level in new[] { 2f, 3f })
            {
                List<StrandInstance> strands = BlobCarpet.Strands(Cells((3, 3, part)), 1, 1, 16, 16, 4f, level);
                Assert.All(strands, s => Assert.Equal(4f, s.Root.Y));
                Assert.True(strands.Max(s => s.Top) < level, "under the ceiling");
                Assert.True(strands.Max(s => s.Top) > 0.75f * level, "nearly up to it");
                foreach (StrandInstance s in strands)
                {
                    // the root and its widest stay inside the tile (x 4..6 m, z -4..-6 m), and the tip leans inward, so no strand stands over a free neighbour
                    Assert.InRange(s.Root.X - s.Radius, 4f, 6f);
                    Assert.InRange(s.Root.X + s.Radius, 4f, 6f);
                    Assert.InRange(s.Root.Z - s.Radius, -6f, -4f);
                    Assert.InRange(s.Root.Z + s.Radius, -6f, -4f);
                    var lean = new Vector2(MathF.Cos(s.BendAngle), MathF.Sin(s.BendAngle));
                    var inward = new Vector2(5f - s.Root.X, -5f - s.Root.Z);
                    Assert.True(Vector2.Dot(lean, inward) >= 0f, "leans toward the tile's middle");
                }
            }
        }
    }

    [Fact]
    public void FarAwayATileDrawsAThirdOfItsStrandsThreeTimesAsWideAndCoversAsMuch()
    {
        Assert.Equal(3, BlobCarpet.FarKeep);
        foreach (CarpetPart part in new[] { CarpetPart.Flat, CarpetPart.Ridge })
        {
            Func<int, int, CarpetCell> cells = Cells((3, 3, part));
            List<StrandInstance> near = BlobCarpet.Strands(cells, 1, 1, 16, 16, 0f, Level), far = BlobCarpet.Strands(cells, 1, 1, 16, 16, 0f, Level, BlobCarpet.FarKeep);
            Assert.Equal((near.Count + 2) / 3, far.Count);
            // every far strand is a near one (the same root, height, lean and phase), three times as wide
            Assert.All(far, f => Assert.Contains(near, n => n.Root == f.Root && n.Top == f.Top && n.BendAngle == f.BendAngle && n.Phase == f.Phase
                && MathF.Abs(n.Radius * 3 - f.Radius) < 1e-5f));
            // the tall strands and the stubs each cover as much of the view as near the eye, within a tenth
            foreach (bool tall in new[] { true, false })
            {
                float Width(List<StrandInstance> s) => s.Where(x => x.Top > 0.65f * Level == tall).Sum(x => x.Radius);
                Assert.InRange(Width(far) / Width(near), 0.9f, 1.1f);
            }
        }
    }

    // the strands' widths added at a height above the floor (overlaps count twice)
    private static float Covered(List<Tendril> strands, float up) => strands.Sum(t => 2 * t.RadiusAt(up));

    // how much of the tile's width the strands hide seen from the south (along east) or the west, at a height: their widths' union
    private static float Hidden(List<Tendril> strands, float up, bool alongEast)
    {
        var spans = strands.Select(t => (Mid: alongEast ? t.East : t.North, Half: t.RadiusAt(up))).Where(s => s.Half > 0f)
            .Select(s => (From: s.Mid - s.Half, To: s.Mid + s.Half)).OrderBy(s => s.From).ToList();
        float hidden = 0f, reach = float.MinValue;
        foreach ((float from, float to) in spans)
        {
            float start = Math.Max(from, reach);
            if (to > start)
                hidden += to - start;
            reach = Math.Max(reach, to);
        }
        return hidden;
    }

    [Fact]
    public void ATileReadsAsAWallOfFleshWithGlimpsesThrough()
    {
        const float tile = TileSpace.TileSize;
        float eye = WorldScale.DefaultEyeHeight, knee = 0.5f;
        for (int x = 1; x <= 12; x++)
        {
            for (int y = 1; y <= 12; y++)
            {
                List<Tendril> flat = BlobCarpet.TendrilsOf(CarpetPart.Flat, x, y, Level), ridge = BlobCarpet.TendrilsOf(CarpetPart.Ridge, x, y, Level);
                foreach (bool alongEast in new[] { true, false })
                {
                    // looked at straight, a normal tile is mostly hidden at eye height, with glimpses through
                    float flatEye = Hidden(flat, eye, alongEast), ridgeEye = Hidden(ridge, eye, alongEast);
                    Assert.InRange(flatEye, 0.4f * tile, 0.85f * tile);
                    // the lower half is a heavier mass of flesh than the top
                    Assert.True(Hidden(flat, knee, alongEast) > flatEye, $"({x},{y}) knee {Hidden(flat, knee, alongEast)} eye {flatEye}");
                    Assert.True(Covered(flat, knee) > 1.5f * Covered(flat, eye), $"({x},{y}) knee {Covered(flat, knee)} eye {Covered(flat, eye)}");
                    // a strong or reflective blob is denser again, close to solid
                    Assert.True(ridgeEye > flatEye, $"({x},{y}) ridge {ridgeEye} flat {flatEye}");
                    Assert.True(Hidden(ridge, knee, alongEast) > 0.75f * tile);
                    foreach (List<Tendril> strands in new[] { flat, ridge })
                    {
                        // no gap between the roots is wide enough to read as a way through, and the strands spread over the whole tile
                        var spans = strands.Select(t => alongEast ? t.East : t.North).OrderBy(v => v).ToList();
                        float widest = spans.Zip(spans.Skip(1), (a, b) => b - a).Max();
                        Assert.True(widest < 0.3f, $"({x},{y}) has a {widest} m gap");
                        Assert.True(spans[^1] - spans[0] > 0.6f * tile);
                    }
                }
            }
        }
    }

    [Fact]
    public void FarAwayATileKeepsEveryStrandAsARibbonOfFarFewerFaces()
    {
        int tubeFaces = BlobCarpet.StrandMesh(BlobCarpet.TendrilRings, BlobCarpet.TendrilSides).Indices.Count / 3;
        CarpetMesh ribbon = BlobCarpet.RibbonMesh(BlobCarpet.RibbonRows);
        int ribbonFaces = ribbon.Indices.Count / 3;
        Assert.Equal(2 * BlobCarpet.RibbonRows - 1, ribbonFaces);
        Assert.True(ribbonFaces * 5 < tubeFaces, $"a ribbon of {ribbonFaces} triangles against a tube of {tubeFaces}");
        // the ribbon is the tube's outline: one unit high, as wide as the tube at each height (its x is the half width), a point at the tip
        Assert.Equal(0f, ribbon.Positions.Min(p => p.Y), 5);
        Assert.Equal(1f, ribbon.Positions.Max(p => p.Y), 5);
        var unit = new Tendril(0f, 0f, 1f, 1f, 0f, 0f, 0);
        Assert.All(ribbon.Positions, p => Assert.Equal(unit.RadiusAt(p.Y), MathF.Abs(p.X), 4));
        Assert.All(ribbon.Positions, p => Assert.Equal(0f, p.Z));
        Assert.All(ribbon.Positions.Zip(ribbon.Sways), v => Assert.Equal(Math.Min(v.First.Y, 0.999f), v.Second, 5));
        AssertFacesOutward(ribbon);
    }

    [Fact]
    public void ATilesTendrilsAreItsOwnWhicheverChunkBuildsThem()
    {
        Assert.Equal(BlobCarpet.TendrilsOf(CarpetPart.Flat, 40, 9, Level), BlobCarpet.TendrilsOf(CarpetPart.Flat, 40, 9, Level));
        Assert.NotEqual(BlobCarpet.TendrilsOf(CarpetPart.Flat, 40, 9, Level), BlobCarpet.TendrilsOf(CarpetPart.Flat, 41, 9, Level));
        // the same tile in a chunk alone and in a field: the same strands
        Func<int, int, CarpetCell> alone = Cells((40, 9, CarpetPart.Ridge)), field = Cells((39, 9, CarpetPart.Flat), (40, 9, CarpetPart.Ridge), (40, 10, CarpetPart.Flat));
        List<StrandInstance> a = BlobCarpet.Strands(alone, 33, 1, 48, 16, 0f, Level), b = BlobCarpet.Strands(field, 33, 1, 48, 16, 0f, Level);
        Assert.All(a, s => Assert.Contains(s, b));
    }

    [Fact]
    public void ATileShowsItsOwnStateAndDirOfTgsSheet()
    {
        Assert.Equal(0, BlobCarpet.StateIndex("blob"));
        Assert.Equal(1, BlobCarpet.StateIndex("blob_damaged"));
        Assert.Equal(3, BlobCarpet.StateIndex("blob_shield_damaged"));
        Assert.Equal(4, BlobCarpet.StateIndex("blob_glow"));
        // the core and the node (blank_blob with tg's blob overlay), the factory and the resource blob show tg's plain flesh under them
        Assert.Equal(0, BlobCarpet.StateIndex("blank_blob"));
        Assert.Equal(0, BlobCarpet.StateIndex("blob_factory"));
        Assert.Equal(0, BlobCarpet.StateIndex(null));
        Assert.Equal(0, BlobCarpet.Layer(0, 0));
        Assert.Equal(BlobCarpet.Frames, BlobCarpet.Layer(0, 1));
        Assert.Equal((2 * BlobCarpet.Dirs + 3) * BlobCarpet.Frames, BlobCarpet.Layer(2, 3));
        Assert.Equal(BlobCarpet.LayerCount - BlobCarpet.Frames, BlobCarpet.Layer(BlobCarpet.States.Length - 1, BlobCarpet.Dirs - 1));
    }

    [Fact]
    public void TheLumpsAreAFunctionOfThePlaceAlone()
    {
        // the same lattice point gives the same lump whichever tile or chunk asks, which keeps the shared borders closed
        Assert.Equal(BlobCarpet.Lumps(123, -45), BlobCarpet.Lumps(123, -45));
        var values = Enumerable.Range(0, 200).Select(k => BlobCarpet.Lumps(k * 3, k * 5)).ToList();
        Assert.All(values, v => Assert.InRange(v, -1.0, 1.0));
        Assert.True(values.Max() - values.Min() > 0.8);
    }
}
