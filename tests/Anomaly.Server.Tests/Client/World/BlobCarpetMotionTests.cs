using System.IO;
using System.Numerics;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.World;

namespace Anomaly.Server.Tests.Client.World;

/// <summary>DV916 (BlobCarpetMotion): the hits the blob's strands recoil from and the mobs they lean toward.</summary>
public class BlobCarpetMotionTests
{
    [Fact]
    public void TheShaderSeesTheLastEightHitsWhileTheyLast()
    {
        var impacts = new CarpetImpacts();
        Assert.All(impacts.Live(0f, 1f), s => Assert.Equal(CarpetImpacts.None, s));
        Assert.False(impacts.AnyLive(0f, 1f));
        for (int i = 0; i < 10; i++)
            impacts.Add(new Vector3(i, 0f, 0f), 5f + i * 0.01f);
        Vector4[] live = impacts.Live(5.2f, 1f);
        Assert.Equal(CarpetImpacts.Capacity, live.Length);
        // the ring keeps the newest eight: the first two hits were replaced
        Assert.Equal(Enumerable.Range(2, 8).Select(i => (float)i).OrderBy(v => v), live.Select(v => v.X).OrderBy(v => v));
        Assert.True(impacts.AnyLive(5.2f, 1f));
        // a second after the last, none is live; the slots read as far away and long ago
        Assert.All(impacts.Live(6.2f, 1f), s => Assert.Equal(CarpetImpacts.None, s));
        Assert.False(impacts.AnyLive(6.2f, 1f));
    }

    [Fact]
    public void OnlyTheSoundsOfABlobTileBeingHitCount()
    {
        Assert.True(CarpetImpacts.IsHitSound("sound/effects/blob/attackblob.ogg"));
        Assert.True(CarpetImpacts.IsHitSound("sound/items/weapons/tap.ogg"));
        Assert.True(CarpetImpacts.IsHitSound("sound/items/tools/welder.ogg"));
        Assert.False(CarpetImpacts.IsHitSound("sound/effects/splat.ogg"));
        Assert.False(CarpetImpacts.IsHitSound("sound/effects/blob/blobattack.ogg"));
        Assert.False(CarpetImpacts.IsHitSound(null));
        // a shot plays no hit sound at the tile: its impact effect on the tile's turf is the hit (a bullet's, a laser's, a hitscan beam's end)
        bool Blob(int x, int y, int z) => (x, y, z) == (5, 6, 1);
        Assert.True(CarpetImpacts.IsShot("/obj/effect/temp_visual/impact_effect", 5, 6, 1, Blob));
        Assert.True(CarpetImpacts.IsShot("/obj/effect/temp_visual/impact_effect/red_laser", 5, 6, 1, Blob));
        Assert.True(CarpetImpacts.IsShot("/obj/effect/projectile/impact/laser", 5, 6, 1, Blob));
        // not beside the blob, not the projectile itself, not the blob's own effects
        Assert.False(CarpetImpacts.IsShot("/obj/effect/temp_visual/impact_effect/red_laser", 5, 5, 1, Blob));
        Assert.False(CarpetImpacts.IsShot("/obj/projectile/beam/laser", 5, 6, 1, Blob));
        Assert.False(CarpetImpacts.IsShot("/obj/effect/temp_visual/blob", 5, 6, 1, Blob));
        Assert.False(CarpetImpacts.IsShot(null, 5, 6, 1, Blob));
        // the layer hears both: every sound batch and every entity that appears
        string layer = File.ReadAllText(RepoFile("godot", "scripts", "Render", "BlobCarpetLayer.cs"));
        Assert.Contains("if (CarpetImpacts.IsHit(sound, (x, y, z) => _byCell.ContainsKey((x, y, z))))", layer);
        Assert.Contains("if (CarpetImpacts.IsShot(e.TypePath, s.X, s.Y, s.Z, (x, y, z) => _byCell.ContainsKey((x, y, z))))", layer);
        Assert.Contains("_replica.Spawned += Spawn;", layer);
    }

    [Fact]
    public void TheStrandsSenseTheOwnMobAndTheNearestOthersByTheBlob()
    {
        var eye = new Vector3(0f, 1.3f, 0f);
        var mobs = new List<(Vector3, bool, long)>
        {
            (new Vector3(30f, 0f, 0f), false, 30),
            (new Vector3(1f, 0f, 0f), false, 1),
            (new Vector3(9f, 0f, 0f), true, 9), // the own mob, farther from the eye (a third-person camera)
            (new Vector3(2f, 0f, 0f), false, 2),
            (new Vector3(3f, 0f, 0f), false, 3),
            (new Vector3(4f, 0f, 0f), false, 4),
            (new Vector3(0.5f, 0f, 0f), false, 5), // nearest to the eye but nowhere near the blob
        };
        bool NearBlob(Vector3 p) => p.X >= 1f;
        List<(Vector3 Place, long Id)> picked = CarpetSenses.Pick(mobs, eye, NearBlob);
        Assert.Equal(CarpetSenses.Capacity, picked.Count);
        Assert.Equal((new Vector3(9f, 0f, 0f), 9L), picked[0]);
        Assert.Equal(new[] { 1L, 2L, 3L }, picked.Skip(1).Select(p => p.Id));
        Assert.Equal(new[] { 1f, 2f, 3f }, picked.Skip(1).Select(p => p.Place.X));
        Assert.Empty(CarpetSenses.Pick(mobs, eye, _ => false));
    }

    [Fact]
    public void TheStrandsFollowAMobSmoothlyFromTileToTile()
    {
        // tg steps a mob a whole tile (2 m) at a time; the strands' idea of it eases after it frame by frame, never past it, about there in a
        // quarter second
        var from = new Vector3(0f, 0f, 0f);
        var to = new Vector3(2f, 0f, 0f);
        Vector3 drawn = from;
        float last = 0f;
        for (int frame = 1; frame <= 15; frame++)
        {
            drawn = CarpetSenses.Follow(drawn, to, 1f / 60f);
            Assert.True(drawn.X > last && drawn.X < 2f);
            Assert.True(drawn.X - last < 0.35f, $"a frame moves it {drawn.X - last} m"); // no jump of a tile
            last = drawn.X;
        }
        Assert.InRange(drawn.X, 1.75f, 2f);
        Assert.True(Vector3.Distance(to, CarpetSenses.Follow(drawn, to, 10f)) < 1e-5f);
        // a jump farther than SnapDistance (a teleport) is taken at once; no time, no move
        Assert.Equal(new Vector3(20f, 0f, 0f), CarpetSenses.Follow(from, new Vector3(20f, 0f, 0f), 1f / 60f));
        Assert.Equal(from, CarpetSenses.Follow(from, to, 0f));
        // the layer eases the shader's mobs every frame toward the tiles it picks every tick
        string layer = File.ReadAllText(RepoFile("godot", "scripts", "Render", "BlobCarpetLayer.cs"));
        Assert.Contains("CarpetSenses.Follow(was, target, seconds)", layer);
        Assert.Contains("StepMobs(now - _lastStep);", layer);
    }

    [Fact]
    public void TheMotionsNumbersKeepTheStrandsInReach()
    {
        CarpetMotion m = CarpetMotion.Default;
        // the sway is slow: its wave 0.3 to 0.6 a second for every strand (20% either way), its field slower still; a hit eases in over a
        // fifth of a second or so, never in a frame or two
        Assert.InRange(m.WaveSpeed * 0.8f, 0.3f, 0.6f);
        Assert.InRange(m.WaveSpeed * 1.2f, 0.3f, 0.6f);
        Assert.True(m.SwarmSpeed < m.WaveSpeed);
        Assert.InRange(m.SwarmScale, 2f, 3f);
        Assert.InRange(m.HitRise, 0.15f, 0.3f);
        Assert.InRange(m.DetailFade, 2f, m.DetailDistance / 2f);
        // a hit bristles the strands within about 2 m, fully within about 1.2 m; it holds about 0.35 s and eases back over about 0.6 s; a
        // mob draws the strands within two tiles
        Assert.InRange(m.HitRadius, 1.8f, 2.2f);
        Assert.InRange(m.HitCore, 1f, 1.4f);
        Assert.InRange(m.HitHold, 0.3f, 0.4f);
        Assert.InRange(m.HitRelax, 0.5f, 0.7f);
        Assert.InRange(m.SenseRadius, 3.5f, 4.5f);
        Assert.InRange(m.RiseSeconds, 0.3f, 1f);
        // a bristling strand splays 20 to 25 degrees out, pulls 15 to 20% taller, shivers 4 to 6 cm at the tip and darkens 20 to 25%; a
        // mob stretches the strands by up to about half; a strand's surface stays inside its tile, within the jelly's rounded shell
        Assert.InRange(m.HitSplay * 180f / MathF.PI, 20f, 25f);
        Assert.InRange(m.HitTense, 0.15f, 0.2f);
        Assert.InRange(m.HitShiver * MathF.Sqrt(2f), 0.04f, 0.06f);
        Assert.InRange(m.HitShade, 0.2f, 0.25f);
        Assert.InRange(m.SenseStretch, 0.4f, 0.5f);
        Assert.InRange(m.Contain, -0.45f, -0.15f);
        Assert.Equal(m.HitRise + m.HitHold + m.HitRelax, m.ImpactSeconds, 5);
    }

    // the tip of a strand's idle sway, sampled 60 times a second for `seconds` from `from`
    private static List<Vector2> TipPath(CarpetMotion m, Vector2 root, float top, float phase, float seconds, float from = 10f, float up = 1f, float lean = 0f, float leanAngle = 0f)
        => Enumerable.Range(0, (int)(seconds * 60f)).Select(i => m.Idle(root, up, top, phase, lean, leanAngle, from + i / 60f)).ToList();

    [Fact]
    public void EachStrandSwaysAsOneSlowSmoothCurveWithItsRootPlanted()
    {
        CarpetMotion m = CarpetMotion.Default;
        var root = new Vector2(7.3f, -4.1f);
        float top = BlobCarpet.TallMax;
        // the most the sway moves a tip: its lean, its own wave at its biggest and the field's two waves at their peaks
        float most = 0.2f * top + (m.WaveAmplitude * 1.3f * MathF.Sqrt(1.25f) + m.SwarmAmplitude * MathF.Sqrt(2f)) * top;
        for (int phase = 0; phase < 64; phase++)
        {
            foreach (float now in new[] { 3f, 47.5f, 900f })
            {
                // the root stays put; the sway grows with the square of the height, never past `most`
                Assert.Equal(Vector2.Zero, m.Idle(root, 0f, top, phase, 0.2f * top, 1f, now));
                for (int h = 1; h <= 10; h++)
                    Assert.True(m.Idle(root, h / 10f, top, phase, 0.2f * top, 1f, now).Length() <= most * (h / 10f) * (h / 10f) + 1e-4f);
                // one smooth curve from root to tip: the bend along the strand stays within what a wave of under half a turn over its height
                // gives (the old writhe ran waves of most of a turn up it, with an S in it, about five times as sharp)
                float sharpest = 0f;
                for (int h = 1; h < 10; h++)
                {
                    Vector2 below = m.Idle(root, (h - 1) / 10f, top, phase, 0f, 0f, now), at = m.Idle(root, h / 10f, top, phase, 0f, 0f, now), above = m.Idle(root, (h + 1) / 10f, top, phase, 0f, 0f, now);
                    sharpest = MathF.Max(sharpest, (above - 2f * at + below).Length() / 0.01f);
                }
                float k = m.WaveLag, size = (m.WaveAmplitude * 1.3f * MathF.Sqrt(1.25f) + m.SwarmAmplitude * MathF.Sqrt(2f)) * top;
                Assert.True(sharpest <= (2f + 4f * k + k * k) * size, $"phase {phase} at {now}: {sharpest}");
            }
            // slow in time: the tip's speeding up and slowing down (60 frames a second) stays within a sway of 0.6 a second over its full
            // size; the hit's shiver (17 a second) would be hundreds of times that
            List<Vector2> path = TipPath(m, root, top, phase, 20f);
            float hardest = Enumerable.Range(1, path.Count - 2).Max(i => (path[i + 1] - 2f * path[i] + path[i - 1]).Length() * 3600f);
            Assert.True(hardest <= MathF.Pow(MathF.Tau * 0.6f, 2f) * most, $"phase {phase}: {hardest} m/s2");
        }
    }

    [Fact]
    public void AStrandsWaveRunsFromRootToTipAtItsOwnSlowPace()
    {
        // the wave alone (no field, no lean): along its way the tip goes as sin(wave), so its crossings of the middle count its frequency
        CarpetMotion m = CarpetMotion.Default with { SwarmAmplitude = 0f };
        var root = new Vector2(1f, 1f);
        var rates = new List<float>();
        var sizes = new List<float>();
        for (int phase = 0; phase < 64; phase++)
        {
            var way = new Vector2(MathF.Cos(phase * 2.39996f), MathF.Sin(phase * 2.39996f));
            List<float> along = TipPath(m, root, 1f, phase, 60f).Select(p => Vector2.Dot(p, way)).ToList();
            int crossings = Enumerable.Range(1, along.Count - 1).Count(i => MathF.Sign(along[i]) != MathF.Sign(along[i - 1]));
            float rate = crossings / 2f / 60f;
            Assert.InRange(rate, 0.3f, 0.6f);
            rates.Add(rate);
            sizes.Add(along.Max());
            // the middle of the strand peaks before its tip: the wave runs up it, the tip WaveLag behind the root
            List<float> middle = TipPath(m, root, 1f, phase, 60f, up: 0.5f).Select(p => Vector2.Dot(p, way)).ToList();
            int tipPeak = along.IndexOf(along.Take(240).Max()), middlePeak = middle.IndexOf(middle.Take(240).Max());
            float period = 1f / (m.WaveSpeed * (0.8f + 0.4f * CarpetMotion.Fract(phase * 0.618034f)));
            float lag = ((tipPeak - middlePeak) / 60f % period + period) % period, expected = m.WaveLag * 0.5f / MathF.Tau * period;
            Assert.True(MathF.Abs(lag - expected) < 2.5f / 60f || MathF.Abs(lag - expected) > period - 2.5f / 60f, $"phase {phase}: the tip peaks {lag} s after the middle, not {expected}");
        }
        // every strand its own pace and size: 20% either side of WaveSpeed, and the biggest sway about twice the smallest
        Assert.True(rates.Min() < 0.9f * m.WaveSpeed && rates.Max() > 1.1f * m.WaveSpeed, $"{rates.Min()}..{rates.Max()}");
        Assert.True(sizes.Max() > 1.6f * sizes.Min(), $"{sizes.Min()}..{sizes.Max()}");
    }

    [Fact]
    public void TheFieldLeansNeighboursTogetherAndTilesApartTheirOwnWay()
    {
        CarpetMotion m = CarpetMotion.Default;
        float near = 0f, far = 0f;
        int samples = 0;
        for (float now = 0f; now < 120f; now += 0.5f)
        {
            for (int i = 0; i < 8; i++)
            {
                var a = new Vector2(i * 1.7f, i * -2.3f);
                Vector2 here = m.Field(a, now);
                Assert.InRange(here.X, -1f, 1f);
                Assert.InRange(here.Y, -1f, 1f);
                // a clump's strands, a hand apart, lean almost as one; strands three tiles apart each their own way
                near = MathF.Max(near, Vector2.Distance(here, m.Field(a + new Vector2(0.2f, 0.1f), now)));
                far += Vector2.Distance(here, m.Field(a + new Vector2(6f, 0f), now));
                samples++;
                // and it turns slowly: a frame moves it a hair
                Assert.True(Vector2.Distance(here, m.Field(a, now + 1f / 60f)) < 0.05f);
            }
        }
        Assert.True(near < 0.2f, $"{near}");
        Assert.True(far / samples > 0.5f, $"{far / samples}");
    }

    [Fact]
    public void NearTubesAndFarRibbonsMoveAlike()
    {
        // a far ribbon is the same strand as a near tube (root, height, lean, phase), only wider: its idle sway and its bend are the same
        // wherever the strand is not pressed against its tile's bounds, so nothing jumps where a block switches from tubes to ribbons
        CarpetMotion m = CarpetMotion.Default;
        CarpetCell CellAt(int x, int y) => (x, y) switch { (3, 2) => new CarpetCell(CarpetPart.Flat), (4, 2) => new CarpetCell(CarpetPart.Ridge), _ => default };
        List<StrandInstance> near = BlobCarpet.Strands(CellAt, 1, 1, 6, 3, 0f, TileSpace.LevelHeight), far = BlobCarpet.Strands(CellAt, 1, 1, 6, 3, 0f, TileSpace.LevelHeight, BlobCarpet.FarKeep);
        Vector4[] mobs = { new(7f, 0f, -3f, 1f) };
        Vector4[] impacts = { new(6.5f, 1f, -3.5f, 9.9f) };
        int compared = 0;
        foreach (StrandInstance f in far)
        {
            StrandInstance n = near.Single(s => s.Root == f.Root && s.Phase == f.Phase);
            var root = new Vector2(f.Root.X, f.Root.Z);
            for (float now = 10f; now < 12f; now += 0.25f)
            {
                StrandReaction r = m.React(root, impacts, mobs, now, 8f);
                for (int h = 0; h <= 10; h++)
                {
                    float up = h / 10f;
                    Vector2 idle = m.Idle(root, up, n.Top, n.Phase, n.Bend, n.BendAngle, now);
                    Assert.Equal(idle, m.Idle(root, up, f.Top, f.Phase, f.Bend, f.BendAngle, now));
                    (Vector2 Axis, float Height) a = m.Bend(root, up, n.Top, 0f, idle, r, n.Phase, now, 1f, 1000f, Ceiling, ReadOnlySpan<Vector4>.Empty);
                    (Vector2 Axis, float Height) b = m.Bend(root, up, f.Top, 0f, idle, r, f.Phase, now, 1f, 1000f, Ceiling, ReadOnlySpan<Vector4>.Empty);
                    Assert.Equal(a, b);
                    compared++;
                }
            }
        }
        Assert.True(compared > 100);
        // the far shader is the near one's body with BLOB_FAR (which only lays the ribbon flat to the eye), and nothing of the motion reads the
        // strand's width before the clamp
        string ribbons = File.ReadAllText(RepoFile("godot", "shaders", "blob_strands_far.gdshader"));
        Assert.Contains("#define BLOB_FAR\n#include \"res://shaders/blob_strands.gdshaderinc\"", ribbons.Replace("\r", ""));
        string shader = File.ReadAllText(RepoFile("godot", "shaders", "blob_strands.gdshaderinc"));
        Assert.True(shader.IndexOf("MODEL_MATRIX[0]", StringComparison.Ordinal) > shader.IndexOf("vec2 sway =", StringComparison.Ordinal));
    }

    [Fact]
    public void ABristleEasesInAndOutAndTurnsSmoothlyFromHitToHit()
    {
        CarpetMotion m = CarpetMotion.Default;
        // the stiffening has no step: a millisecond changes it by no more than its steepest ease allows
        for (float age = -0.05f; age < m.ImpactSeconds + 0.1f; age += 0.001f)
            Assert.True(MathF.Abs(m.Stiffen(age + 0.001f) - m.Stiffen(age)) <= 1.5f * 0.001f / MathF.Min(m.HitRise, m.HitRelax) + 1e-5f, $"at {age} s");
        Assert.Equal(0f, m.Stiffen(0f));
        Assert.Equal(1f, m.Stiffen(m.HitRise), 5);
        // a hit from the west, then while it relaxes one from the east: the splay swings over to the east without a jump in any frame
        var root = new Vector2(10f, 10f);
        Vector4[] impacts = { new(9f, 1f, 10f, 5f), new(11f, 1f, 10f, 5.7f) };
        Vector2 was = m.React(root, impacts, ReadOnlySpan<Vector4>.Empty, 5f).Away;
        for (float now = 5f; now < 7f; now += 1f / 60f)
        {
            StrandReaction r = m.React(root, impacts, ReadOnlySpan<Vector4>.Empty, now);
            Assert.True(r.Away.Length() <= 1f + 1e-5f);
            // (taking the strongest hit's way alone, it swung the whole way over, a change of 2, in one frame)
            Assert.True(Vector2.Distance(r.Away, was) < 0.2f, $"at {now} s the splay jumps {Vector2.Distance(r.Away, was)}");
            was = r.Away;
        }
        Assert.True(m.React(root, impacts, ReadOnlySpan<Vector4>.Empty, 5.3f).Away.X > 0.9f);
        Assert.True(m.React(root, impacts, ReadOnlySpan<Vector4>.Empty, 6.1f).Away.X < -0.9f);
        // hits in a row from one side keep the splay at its full size, never past it
        Vector4[] row = { new(9f, 1f, 10f, 5f), new(9f, 1f, 10f, 5.3f), new(9f, 1f, 10f, 5.6f) };
        Assert.Equal(1f, m.React(root, row, ReadOnlySpan<Vector4>.Empty, 5.9f).Away.Length(), 4);
    }

    [Fact]
    public void TheHitsAndMobsFadeOutTowardTheDetailDistance()
    {
        // past DetailDistance from the eye the shader skips the hits and the mobs; they fade out before it, so a strand at the edge of it
        // does not pop as the eye moves
        CarpetMotion m = CarpetMotion.Default;
        var root = new Vector2(10f, 10f);
        Vector4[] impacts = { new(10.5f, 1f, 10f, 5f) };
        Vector4[] mobs = { new(11f, 0f, 10f, 1f) };
        StrandReaction close = m.React(root, impacts, mobs, 5.4f, 1f);
        Assert.Equal(close, m.React(root, impacts, mobs, 5.4f, m.DetailDistance - m.DetailFade));
        Assert.Equal(new StrandReaction(Vector2.Zero, Vector2.Zero, 0f, Vector2.Zero, 0f), m.React(root, impacts, mobs, 5.4f, m.DetailDistance));
        float last = close.Stiff;
        for (float eye = m.DetailDistance - m.DetailFade; eye <= m.DetailDistance; eye += 0.05f)
        {
            float stiff = m.React(root, impacts, mobs, 5.4f, eye).Stiff;
            Assert.True(stiff <= last + 1e-6f && last - stiff < 0.03f, $"at {eye} m the stiffness steps from {last} to {stiff}");
            last = stiff;
        }
    }

    // the strands the motion tests bend: the tallest a tile has (BlobCarpet.TallMax) and one a metre tall
    private static readonly float Tall = BlobCarpet.TallMax, Stub = 0.5f * TileSpace.LevelHeight;
    private const float Ceiling = 1.9f, Free = 1000f; // the client's ceiling (LevelHeight less 0.1 m); a tile so big nothing is contained

    // a point of the strand with the idle sway `idle` at its tip (none by default), no contain or keep-out: the shape the reaction alone gives
    private static (Vector2 Axis, float Height) Tip(CarpetMotion m, Vector2 root, float top, ReadOnlySpan<Vector4> impacts, ReadOnlySpan<Vector4> mobs, float now, float up = 1f, Vector2 idle = default)
        => m.Bend(root, up, top, 0f, idle * (up * up), m.React(root, impacts, mobs, now), 0.3f, now, 1f, Free, Ceiling, ReadOnlySpan<Vector4>.Empty);

    // the angle (degrees) from upright of the line from the root to a point of the strand
    private static float Lean(Vector2 root, (Vector2 Axis, float Height) at) => MathF.Atan2(Vector2.Distance(at.Axis, root), at.Height) * 180f / MathF.PI;

    [Fact]
    public void AHitBristlesTheNearStrandsAtOnceAndTheyRelaxWithoutAWobble()
    {
        CarpetMotion m = CarpetMotion.Default;
        var hit = new Vector4(10f, 1f, 10f, 5f); // a hit at (10, 10) on the floor, at 5 s
        Vector4[] impacts = { hit };
        var idle = new Vector2(-0.4f, -0.3f); // the strand's writhing at its tip at that moment
        float shiver = m.HitShiver * MathF.Sqrt(2f); // the most the shiver moves a tip
        foreach (float d in new[] { 0.4f, 1f })
        {
            var root = new Vector2(10f + d, 10f);
            // before the hit it writhes as ever
            (Vector2 Axis, float Height) before = Tip(m, root, Stub, impacts, ReadOnlySpan<Vector4>.Empty, hit.W - 0.01f, idle: idle);
            Assert.Equal(idle.Length(), Vector2.Distance(before.Axis, root), 4);
            Assert.Equal(Stub, before.Height, 4);
            // bristling from the end of its rise to the end of its hold: its sway gone, splayed HitSplay out from the hit (east) give or
            // take its shiver, dead straight (its middle on the line from root to tip), 18% longer
            for (float t = m.HitRise; t <= m.HitRise + m.HitHold; t += 0.01f)
            {
                (Vector2 Axis, float Height) tip = Tip(m, root, Stub, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + t, idle: idle);
                float length = Stub * (1f + m.HitTense);
                var splayed = new Vector2(root.X + MathF.Sin(m.HitSplay) * length, root.Y);
                Assert.True(Vector2.Distance(tip.Axis, splayed) <= shiver + 1e-4f, $"at {t} s the tip is {Vector2.Distance(tip.Axis, splayed)} m from its bristled place");
                Assert.Equal(MathF.Cos(m.HitSplay) * length, tip.Height, 3);
                (Vector2 Axis, float Height) middle = Tip(m, root, Stub, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + t, 0.5f, idle);
                Assert.True(Vector2.Distance((middle.Axis - root) * 2f, tip.Axis - root) < 1e-3f && MathF.Abs(middle.Height * 2f - tip.Height) < 1e-3f);
            }
            // the patch eases into its bristle, with no pop: no frame (60 a second) moves the tip more than a sixth of the way it goes, and
            // by the end of the rise it has gone well over a hand's width
            float way = Vector2.Distance(Tip(m, root, Stub, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + m.HitRise, idle: idle).Axis, before.Axis);
            Assert.True(way > 0.3f, $"{way}");
            Vector2 was = before.Axis;
            for (float t = 0f; t <= m.HitRise + 0.05f; t += 1f / 60f)
            {
                Vector2 at = Tip(m, root, Stub, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + t, idle: idle).Axis;
                Assert.True(Vector2.Distance(at, was) < way / 6f + 2f * shiver, $"at {t} s a frame moves the tip {Vector2.Distance(at, was)} m of {way}");
                was = at;
            }
            // the tall strand bristles as far as the ceiling lets it: taller than it stands at rest, never past the ceiling
            (Vector2 Axis, float Height) tall = Tip(m, root, Tall, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + m.HitRise + 0.1f);
            Assert.True(tall.Height <= Ceiling + 1e-4f && tall.Height > Tall, $"{tall.Height}");
            Assert.InRange(Lean(root, tall), m.HitSplay * 180f / MathF.PI - 2f, m.HitSplay * 180f / MathF.PI + 2f);
            // and it shivers: the tip is not at one place through the hold
            var tips = Enumerable.Range(0, 20).Select(i => Tip(m, root, Stub, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + m.HitRise + 0.05f + i * 0.01f).Axis).ToList();
            Assert.True(tips.Max(a => Vector2.Distance(a, tips[0])) > 0.03f);
            // it relaxes back into its sway over about 0.6 s and never past it: its slack grows steadily from the hold's end until it is
            // whole ImpactSeconds after the hit
            float last = 0f;
            for (float t = m.HitRise + m.HitHold; t <= m.ImpactSeconds + 0.2f; t += 0.01f)
            {
                float slack = 1f - m.React(root, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + t).Stiff;
                Assert.True(slack >= last - 1e-5f && slack <= 1f, $"at {t} s the strand is {slack} slack after {last}");
                last = slack;
            }
            Assert.Equal(1f, last, 5);
            Assert.Equal(idle.Length(), Vector2.Distance(Tip(m, root, Stub, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + m.ImpactSeconds + 0.01f, idle: idle).Axis, root), 4);
        }
        // full strength within HitCore, half way between it and HitRadius partly, past HitRadius untouched
        Assert.Equal(1f, m.React(new Vector2(10f + m.HitCore, 10f), impacts, ReadOnlySpan<Vector4>.Empty, hit.W + m.HitRise + 0.1f).Stiff, 4);
        Assert.InRange(m.React(new Vector2(10f + (m.HitCore + m.HitRadius) / 2f, 10f), impacts, ReadOnlySpan<Vector4>.Empty, hit.W + m.HitRise + 0.1f).Stiff, 0.3f, 0.7f);
        var far = new Vector2(10f + m.HitRadius + 0.05f, 10f);
        for (float t = 0f; t < 1.5f; t += 0.05f)
            Assert.Equal(new StrandReaction(Vector2.Zero, Vector2.Zero, 0f, Vector2.Zero, 0f), m.React(far, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + t));
        // strands all round the hit splay out from it: north of it north, west of it west
        Assert.True(Tip(m, new Vector2(10f, 9.5f), Stub, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + m.HitRise + 0.1f).Axis.Y < 9.5f - 0.3f);
        Assert.True(Tip(m, new Vector2(9.5f, 10f), Stub, impacts, ReadOnlySpan<Vector4>.Empty, hit.W + m.HitRise + 0.1f).Axis.X < 9.5f - 0.3f);
        // the stiffening never goes past slack or above stiff, and is spent after HitHold + HitRelax
        for (float age = -0.1f; age < 1.5f; age += 0.005f)
            Assert.InRange(m.Stiffen(age), 0f, 1f);
        Assert.Equal(0f, m.Stiffen(m.ImpactSeconds), 5);
    }

    [Fact]
    public void ATileHitTwiceASecondStaysBristled()
    {
        // a laser every half second at the same tile: the strand beside it stays bristled (about 80% stiff or more, its sway held at under a
        // fifth of itself, splayed out) and never swings back past it
        CarpetMotion m = CarpetMotion.Default;
        var impacts = new CarpetImpacts();
        var root = new Vector2(10.5f, 10f);
        var idle = new Vector2(0f, 0.4f);
        for (int shot = 0; shot < 6; shot++)
        {
            float at = 5f + shot * 0.5f;
            impacts.Add(new Vector3(10f, 1f, 10f), at);
            for (float t = shot == 0 ? m.HitRise : 0f; t < 0.5f; t += 0.01f)
            {
                StrandReaction r = m.React(root, impacts.Live(at + t, m.ImpactSeconds), ReadOnlySpan<Vector4>.Empty, at + t);
                Assert.True(r.Stiff >= 0.78f, $"after shot {shot} at {t} s the strand is only {r.Stiff} stiff");
                (Vector2 Axis, float Height) tip = Tip(m, root, Stub, impacts.Live(at + t, m.ImpactSeconds), ReadOnlySpan<Vector4>.Empty, at + t, idle: idle);
                Assert.True(MathF.Abs(tip.Axis.Y - root.Y) < 0.25f * idle.Length() + m.HitShiver * MathF.Sqrt(2f));
                Assert.True(tip.Axis.X > root.X + 0.25f);
            }
        }
    }

    [Fact]
    public void ABristlingStrandIsDarkerAndNeverBrighterAndTheCarpetIsUntouched()
    {
        // the shipped shaders: a bristling strand's colour is multiplied by 1 - HitShade times its stiffness (at most a quarter darker, never
        // brighter); nothing is added to its light, and the carpet has no hit term at all
        CarpetMotion m = CarpetMotion.Default;
        Assert.InRange(1f - m.HitShade, 0.75f, 0.8f);
        string shader = File.ReadAllText(RepoFile("godot", "shaders", "blob_strands.gdshaderinc"));
        Assert.Contains("vec3 albedo = blob_albedo(UV, COLOR.rgb) * (1.0 - hit_shade * v_stiff);", shader);
        Assert.Contains("EMISSION = albedo * v_light;", shader);
        Assert.Contains("v_stiff = stiff;", shader);
        string carpet = File.ReadAllText(RepoFile("godot", "shaders", "blob_carpet.gdshaderinc"));
        string flesh = File.ReadAllText(RepoFile("godot", "shaders", "blob_carpet.gdshader"));
        foreach (string gone in new[] { "shock", "ring_", "flash", "spring", "impacts[i]" })
            Assert.DoesNotContain(gone, carpet + flesh);
        Assert.DoesNotContain("shock", shader);
    }

    [Fact]
    public void TheStrandsNearAMobLeanTowardItStretchAndCurlTheirTipsAtIt()
    {
        CarpetMotion m = CarpetMotion.Default;
        Vector4[] mobs = { new(12f, 0f, 10f, 1f) }; // a mob at (12, 10)
        var root = new Vector2(11f, 10f); // the nearest strands, a metre from it
        foreach (float top in new[] { Tall, Stub })
        {
            (Vector2 Axis, float Height) tip = Tip(m, root, top, ReadOnlySpan<Vector4>.Empty, mobs, 5f);
            // 35 to 40 degrees toward it, east
            Assert.InRange(Lean(root, tip), 35f, 41f);
            Assert.True(tip.Axis.X > root.X && MathF.Abs(tip.Axis.Y - root.Y) < 1e-4f);
            // the tip curls at it: the strand's last tenth leans further than the strand as a whole
            (Vector2 Axis, float Height) below = Tip(m, root, top, ReadOnlySpan<Vector4>.Empty, mobs, 5f, 0.9f);
            float last = MathF.Atan2(tip.Axis.X - below.Axis.X, tip.Height - below.Height) * 180f / MathF.PI;
            Assert.True(last > Lean(root, tip) + 5f, $"the tip's last tenth leans {last} degrees");
            // stretched: the stub by half, the tall strand as far as the ceiling lets it, higher than it stands at rest
            float length = MathF.Sqrt(Vector2.DistanceSquared(tip.Axis, root) + tip.Height * tip.Height);
            if (top == Stub)
                Assert.InRange(length / top, 1.45f, 1.501f);
            else
                Assert.True(tip.Height <= Ceiling + 1e-4f && tip.Height > 0.95f * top && length > 1.15f * top, $"{tip.Height} {length}");
        }
        // farther off the pull is weaker, and past two tiles nothing
        Assert.True(Lean(new Vector2(9f, 10f), Tip(m, new Vector2(9f, 10f), Tall, ReadOnlySpan<Vector4>.Empty, mobs, 5f)) < 30f);
        Assert.Equal(new StrandReaction(Vector2.Zero, Vector2.Zero, 0f, Vector2.Zero, 0f), m.React(new Vector2(12f - m.SenseRadius - 0.1f, 10f), ReadOnlySpan<Vector4>.Empty, mobs, 5f));
        // it follows the mob smoothly: the mob a few centimetres on, the tip a few centimetres on
        Vector4[] on = { new(12f, 0f, 10.05f, 1f) };
        Assert.True(Vector2.Distance(Tip(m, root, Tall, ReadOnlySpan<Vector4>.Empty, mobs, 5f).Axis, Tip(m, root, Tall, ReadOnlySpan<Vector4>.Empty, on, 5f).Axis) < 0.1f);
    }

    [Fact]
    public void NoStrandReachingForAMobPassesThroughItOrLeavesItsTile()
    {
        // a mob walking along the blob's edge: the blob fills x 0..6, z 0..2 (tiles of 2 m), the mob goes along z = 3 (the free row's
        // middle); every strand of the edge tiles, every height, every place on its walk, also stiffened by a hit
        CarpetMotion m = CarpetMotion.Default;
        const float tile = TileSpace.TileSize;
        float closest = float.MaxValue;
        for (float walk = 0f; walk <= 6f; walk += 0.25f)
        {
            Vector4[] mobs = { new(walk, 0f, 3f, 1f) };
            foreach (Vector4[] impacts in new[] { Array.Empty<Vector4>(), new[] { new Vector4(walk, 1f, 1f, 4.95f) } })
            {
                for (float x = 0.1f; x < 6f; x += 0.3f)
                {
                    for (float z = 0.1f; z < 2f; z += 0.3f)
                    {
                        var root = new Vector2(x, z);
                        StrandReaction r = m.React(root, impacts, mobs, 5f);
                        var min = new Vector2(MathF.Floor(x / tile), MathF.Floor(z / tile)) * tile;
                        foreach (float top in new[] { Tall, Stub })
                        {
                            for (int h = 0; h <= 10; h++)
                            {
                                float up = h / 10f, radius = 0.07f * MathF.Sqrt(1f - up * up * up);
                                (Vector2 axis, float height) = m.Bend(root, up, top, radius, new Vector2(0.2f, 0.2f) * up * up, r, x, 5f, 1f, tile, Ceiling, mobs);
                                float off = Vector2.Distance(axis, new Vector2(walk, 3f)) - radius;
                                Assert.True(off >= m.Keep - 1e-4f, $"a strand at ({x}, {z}) passes {off} m from the mob's middle at {walk}");
                                closest = MathF.Min(closest, off);
                                // within its tile and contain, but where the keep-out pushed it on toward the free row
                                Assert.InRange(axis.X, min.X - m.Contain - 0.2f, min.X + tile + m.Contain + 0.2f);
                                Assert.InRange(axis.Y, min.Y - m.Contain, min.Y + tile + m.Contain + 0.2f);
                                Assert.True(height <= Ceiling + 1e-4f);
                            }
                        }
                    }
                }
            }
        }
        // and the nearest strands reach toward it as far as the jelly holds them: their tips come to the containment line nearest it (the
        // mob walks outside the blob, beyond the jelly's shell, which the strands stay inside)
        float held = 3f - (tile + m.Contain);
        Assert.True(held > m.Keep);
        Assert.True(closest < held + 0.05f, $"the nearest strand stays {closest} m from the mob's middle, the jelly holds them {held} m from it");
    }

    [Fact]
    public void HoweverTheMotionAddsUpTheTwinKeepsAStrandsSurfaceWithinContainOfItsTile()
    {
        // CarpetMotion.ContainAxis is the C# twin of the strand shader's clamp. The repo cannot run a shader, so this proves the twin only; the
        // next test (a check of the shader's text) is what ties the twin to the shader that ships
        CarpetMotion m = CarpetMotion.Default;
        const float tile = TileSpace.TileSize;
        // every pull at its strongest at once (the lean, the wave, the field, and a strand stretched to the ceiling and tilted flat) is more
        // than half a metre
        float most = (0.16f + m.WaveAmplitude * 1.3f * 1.2f + m.SwarmAmplitude * 1.5f) * BlobCarpet.TallMax + TileSpace.LevelHeight;
        Assert.True(most > 0.5f);
        // the real strands of a flat tile (3, 2) and a ridge (5, 2), every one pushed every way at every height
        CarpetCell CellAt(int x, int y) => (x, y) switch
        {
            (3, 2) => new CarpetCell(CarpetPart.Flat),
            (5, 2) => new CarpetCell(CarpetPart.Ridge),
            _ => default,
        };
        // the near tubes and the far ribbons (fewer, wider strands)
        List<StrandInstance> strands = BlobCarpet.Strands(CellAt, 1, 1, 6, 3, 0f, TileSpace.LevelHeight);
        strands.AddRange(BlobCarpet.Strands(CellAt, 1, 1, 6, 3, 0f, TileSpace.LevelHeight, BlobCarpet.FarKeep));
        Assert.NotEmpty(strands);
        bool overshotWithoutRadius = false;
        foreach (StrandInstance s in strands)
        {
            var root = new Vector2(s.Root.X, s.Root.Z);
            var min = new Vector2(MathF.Floor(root.X / tile), MathF.Floor(root.Y / tile)) * tile;
            var unit = new Tendril(0f, 0f, s.Radius, 1f, 0f, 0f, 0);
            for (int h = 0; h <= 10; h++)
            {
                float up = h / 10f, radius = unit.RadiusAt(up);
                for (int k = 0; k < 16; k++)
                {
                    var shift = new Vector2(MathF.Cos(k * MathF.PI / 8f), MathF.Sin(k * MathF.PI / 8f)) * most * up;
                    Vector2 axis = m.ContainAxis(root, shift, tile, radius);
                    for (int a = 0; a < 16; a++)
                    {
                        Vector2 surface = axis + new Vector2(MathF.Cos(a * MathF.PI / 8f), MathF.Sin(a * MathF.PI / 8f)) * radius;
                        Assert.InRange(surface.X, min.X - m.Contain - 1e-4f, min.X + tile + m.Contain + 1e-4f);
                        Assert.InRange(surface.Y, min.Y - m.Contain - 1e-4f, min.Y + tile + m.Contain + 1e-4f);
                    }
                    // clamping the axis alone (no radius) lets the surface past contain: the radius term is what holds it
                    Vector2 bare = m.ContainAxis(root, shift, tile, 0f);
                    overshotWithoutRadius |= radius > 0.01f && (bare.X + radius > min.X + tile + m.Contain + 0.005f || bare.X - radius < min.X - m.Contain - 0.005f);
                }
            }
        }
        Assert.True(overshotWithoutRadius);
        // a small sway inside the tile is left as it is
        Assert.True(Vector2.Distance(new Vector2(5.1f, -2.9f), m.ContainAxis(new Vector2(5f, -3f), new Vector2(0.1f, 0.1f), tile, 0.06f)) < 1e-5f);
    }

    [Fact]
    public void TheShippedShadersBendAsTheirTwinWithTheMotionsNumbers()
    {
        // the link between the twins above and the shipped shaders (which the repo cannot run): each step of the shaders' motion is the
        // twin's expression, and the client sets every number from CarpetMotion.Default, the one source of them
        string layer = File.ReadAllText(RepoFile("godot", "scripts", "Render", "BlobCarpetLayer.cs"));
        Assert.Contains("private readonly CarpetMotion _motion = CarpetMotion.Default;", layer);
        foreach ((string uniform, string field) in new[] { ("wave_speed", "WaveSpeed"), ("wave_amplitude", "WaveAmplitude"), ("wave_lag", "WaveLag"),
            ("swarm_scale", "SwarmScale"), ("swarm_speed", "SwarmSpeed"), ("swarm_amplitude", "SwarmAmplitude"), ("hit_rise", "HitRise"),
            ("detail_distance", "DetailDistance"), ("detail_fade", "DetailFade"), ("contain", "Contain"), ("hit_core", "HitCore"), ("hit_radius", "HitRadius"), ("hit_hold", "HitHold"),
            ("hit_relax", "HitRelax"), ("hit_splay", "HitSplay"), ("hit_tense", "HitTense"), ("hit_shiver", "HitShiver"), ("hit_shade", "HitShade"), ("sense_radius", "SenseRadius"),
            ("sense_tilt", "SenseTilt"), ("sense_curl", "SenseCurl"), ("sense_stretch", "SenseStretch"), ("keep", "Keep"), ("max_tilt", "MaxTilt") })
            Assert.Contains($"(\"{uniform}\", m.{field})", layer);
        Assert.Contains("(\"tile_size\", TileSpace.TileSize)", layer);
        Assert.Contains("(\"ceiling\", TileSpace.LevelHeight - 0.1f)", layer);
        Assert.Contains("Set(\"impacts\", ToGodot(_impacts.Live(now, _motion.ImpactSeconds)));", layer);
        string shader = File.ReadAllText(RepoFile("godot", "shaders", "blob_strands.gdshaderinc"));
        // Stiffen
        Assert.Contains("return smoothstep(0.0, hit_rise, age) * (1.0 - smoothstep(hit_rise + hit_hold, hit_rise + hit_hold + hit_relax, age));", shader);
        // Field and Idle
        Assert.Contains("vec2 cell = root.xz / swarm_scale;", shader);
        Assert.Contains("float t = now * swarm_speed * TAU;", shader);
        Assert.Contains("vec2 field = vec2(sin(cell.x * 0.8 + cell.y * 0.6 - t) + 0.5 * sin(cell.y * 1.3 - cell.x * 0.4 - t * 1.3 + 1.7),", shader);
        Assert.Contains("sin(cell.y * 0.9 - cell.x * 0.5 - t * 0.9 + 0.6) + 0.5 * sin(cell.x * 1.1 + cell.y * 0.7 - t * 1.2 + 2.9)) / 1.5;", shader);
        Assert.Contains("float speed = 0.8 + 0.4 * fract(phase * 0.618034);", shader);
        Assert.Contains("float size = 0.7 + 0.6 * fract(phase * 0.414214);", shader);
        Assert.Contains("float wave = now * wave_speed * TAU * speed - wave_lag * up + phase;", shader);
        Assert.Contains("vec2 way = vec2(cos(phase * 2.39996), sin(phase * 2.39996));", shader);
        Assert.Contains("vec2 swing = way * sin(wave) + vec2(-way.y, way.x) * (0.5 * cos(wave));", shader);
        Assert.Contains("vec2 offset = vec2(cos(INSTANCE_CUSTOM.z), sin(INSTANCE_CUSTOM.z)) * INSTANCE_CUSTOM.y + (swing * (wave_amplitude * size) + field * swarm_amplitude) * top;", shader);
        Assert.Contains("float bend = up * up;", shader);
        // no other motion: the old writhe (waves of several turns up the strand, a fast second swarm term) is gone, and the only fast term
        // left is the hit's shiver
        foreach (string gone in new[] { "up * 5.0", "up * 4.0", "cell.y * 2.3", "cell.x * 2.1" })
            Assert.DoesNotContain(gone, shader);
        // every term of the clock is the wave's, the field's or the shiver's, which only a hit's stiffness lets in
        Assert.Equal(new[] { "107.0", "97.0", "swarm_speed", "wave_speed" },
            System.Text.RegularExpressions.Regex.Matches(shader, @"now \* ([\w.]+)").Select(x => x.Groups[1].Value).Distinct().OrderBy(v => v, StringComparer.Ordinal));
        // React
        Assert.Contains("float eye = length(root - CAMERA_POSITION_WORLD);", shader);
        Assert.Contains("if (age < 0.0 || age > hit_rise + hit_hold + hit_relax) { continue; }", shader);
        Assert.Contains("float s = blob_stiffen(age) * (1.0 - smoothstep(hit_core, hit_radius, d));", shader);
        Assert.Contains("stiff = max(stiff, s);", shader);
        Assert.Contains("away += outward / max(d, 0.05) * s;", shader);
        Assert.Contains("away /= max(length(away), 1.0);", shader);
        Assert.Contains("float near = 1.0 - smoothstep(detail_distance - detail_fade, detail_distance, eye);", shader);
        foreach (string faded in new[] { "tilt", "curl", "stiff", "away", "stretch" })
            Assert.Contains($"{faded} *= near;", shader);
        Assert.Contains("float g = 1.0 - smoothstep(0.25 * sense_radius, sense_radius, d);", shader);
        Assert.Contains("tilt += toward / d * g * sense_tilt;", shader);
        Assert.Contains("curl += toward / d * g * sense_curl;", shader);
        Assert.Contains("stretch = max(stretch, g);", shader);
        // Bend, with Shiver
        Assert.Contains("float slack = 1.0 - stiff;", shader);
        Assert.Contains("tilt *= slack;", shader);
        Assert.Contains("curl *= slack;", shader);
        Assert.Contains("vec2 splay = away * hit_splay;", shader);
        Assert.Contains("vec2 angle = tilt * (0.4 + 0.6 * up) + curl * (up * up * up) + splay;", shader);
        Assert.Contains("float theta = min(length(angle), max_tilt);", shader);
        Assert.Contains("float tip = min(length(tilt + curl + splay), max_tilt);", shader);
        Assert.Contains("float grow = min((1.0 + hit_tense * stiff) * (1.0 + sense_stretch * stretch * slack), ceiling / (top * cos(tip)));", shader);
        Assert.Contains("float h = up * top * grow * blob_rise(born_epoch + INSTANCE_CUSTOM.w);", shader);
        Assert.Contains("vec2 sway = offset * bend * slack + vec2(sin(now * 107.0 + phase * 7.0), cos(now * 97.0 + phase * 5.0)) * (hit_shiver * stiff * up);", shader);
        Assert.Equal(new Vector2(MathF.Sin(2f * 107f + 0.5f * 7f), MathF.Cos(2f * 97f + 0.5f * 5f)), CarpetMotion.Shiver(2f, 0.5f));
        Assert.Contains("VERTEX.y = floor_y + cos(theta) * h;", shader);
        // ContainAxis: the axis is clamped by contain less the strand's radius at that height, which is Tendril.RadiusAt of the instance's
        // root radius (its x scale, BlobCarpetLayer.StrandBuffer); the strand's height is its y scale
        Assert.Contains("float radius = length(MODEL_MATRIX[0].xyz) * sqrt(max(1.0 - up * up * up, 0.0));", shader);
        Assert.Contains("float top = length(MODEL_MATRIX[1].xyz);", shader);
        Assert.Contains("vec2 tile_min = floor(root.xz / tile_size) * tile_size;", shader);
        Assert.Contains("vec2 axis = clamp(root.xz + sway + dir * sin(theta) * h, tile_min - (contain - radius), tile_min + tile_size + (contain - radius));", shader);
        // KeepOut, after the clamp
        Assert.Contains("if (mobs[i].w > 0.5 && r < keep + radius) { axis = mobs[i].xz + off / max(r, 1e-4) * (keep + radius); }", shader);
        Assert.True(shader.IndexOf("vec2 axis = clamp(", StringComparison.Ordinal) < shader.IndexOf("axis = mobs[i].xz + off", StringComparison.Ordinal));
        Assert.Contains("VERTEX.xz += axis - root.xz;", shader);
        Assert.Contains("v[0] = s.Radius;", layer);
        Assert.Contains("v[4] = s.Top;", layer);
        Assert.Contains("(v[16], v[17], v[18], v[19]) = (s.Phase, s.Bend, s.BendAngle, s.Born - epoch);", layer);
        var unit = new Tendril(0f, 0f, 1f, 1f, 0f, 0f, 0);
        Assert.Equal(MathF.Sqrt(1f - 0.6f * 0.6f * 0.6f), unit.RadiusAt(0.6f), 5);
    }

    [Fact]
    public void OnlyATileMadeInTheLastHalfSecondRisesAndAReplacementStandsGrown()
    {
        const double rate = 20.0;
        const float rise = 0.5f, now = 100f;
        // made this tick (a blob tile never moves: its LastMoveTick is when it was made): it rises from now; made 4 ticks (0.2 s) ago, as the
        // interest's spawn budget may hold it back: it is 0.2 s into its rise
        Assert.Equal(now, CarpetRise.BornOf(now, 500, 500, rate, false, rise));
        Assert.Equal(now - 0.2f, CarpetRise.BornOf(now, 496, 500, rate, false, rise), 4);
        // made half a second or more ago (one only now in view: its interest range, a door, the join): grown
        Assert.Equal(CarpetCell.Grown, CarpetRise.BornOf(now, 490, 500, rate, false, rise));
        Assert.Equal(CarpetCell.Grown, CarpetRise.BornOf(now, 0, 500, rate, false, rise));
        // made now in place of a blob tile that just left its cell (tg's change_to): grown
        Assert.Equal(CarpetCell.Grown, CarpetRise.BornOf(now, 500, 500, rate, true, rise));
        // the client a tick behind the record: no rise from the future
        Assert.Equal(now, CarpetRise.BornOf(now, 501, 500, rate, false, rise));

        // a replacement: the old tile went in the tick the new one was made, the tick before, or later (an interest budget held its despawn)
        Assert.True(CarpetRise.Replaces(500, 500));
        Assert.True(CarpetRise.Replaces(499, 500));
        Assert.True(CarpetRise.Replaces(503, 500));
        // a tile that grows again two ticks or more after the old one was destroyed rises
        Assert.False(CarpetRise.Replaces(498, 500));
        Assert.False(CarpetRise.Replaces(480, 500));

        // the layer decides by the spawn record's LastMoveTick and the server ticks a tile left its cell in, with no guess from the clock
        string layer = File.ReadAllText(RepoFile("godot", "scripts", "Render", "BlobCarpetLayer.cs"));
        Assert.Contains("CarpetRise.BornOf(now, at.LastMoveTick, _replica.Tick, TileSpace.TickRate,", layer);
        Assert.Contains("_left.Remove((at.X, at.Y, at.Z), out long left) && CarpetRise.Replaces(left, at.LastMoveTick), _motion.RiseSeconds);", layer);
        Assert.Contains("_left[tracked.Cell] = _replica.Tick;", layer);
        Assert.Contains("long stale = _replica.Tick - CarpetRise.LeftTicks;", layer);
        Assert.DoesNotContain("JoinSeconds", layer);
        Assert.DoesNotContain("_firstTrack", layer);
    }

    [Fact]
    public void AStrandsGrowthTimeTravelsAsSecondsFromItsBlocksBuild()
    {
        // the Compatibility renderer keeps MultiMesh custom data as half floats: a growth time on the layer clock is sent relative to the
        // block's build (a 32-bit instance uniform), small enough for a half to keep to a millisecond
        string layer = File.ReadAllText(RepoFile("godot", "scripts", "Render", "BlobCarpetLayer.cs"));
        Assert.Contains("(v[16], v[17], v[18], v[19]) = (s.Phase, s.Bend, s.BendAngle, s.Born - epoch);", layer);
        Assert.Contains("nodes.Near.SetInstanceShaderParameter(\"born_epoch\", epoch);", layer);
        Assert.Contains("nodes.Far.SetInstanceShaderParameter(\"born_epoch\", epoch);", layer);
        string shader = File.ReadAllText(RepoFile("godot", "shaders", "blob_strands.gdshaderinc"));
        Assert.Contains("instance uniform float born_epoch", shader);
        Assert.Contains("blob_rise(born_epoch + INSTANCE_CUSTOM.w)", shader);
        // a growth time a second from the build survives a half to a millisecond; a picture layer (at most 287) exactly
        Assert.Equal(-0.35f, (float)(Half)(-0.35f), 3);
        Assert.Equal(BlobCarpet.LayerCount - 1, (float)(Half)(float)(BlobCarpet.LayerCount - 1));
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
