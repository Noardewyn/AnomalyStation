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
    }

    [Fact]
    public void TheStrandsSenseTheOwnMobAndTheNearestOthersByTheBlob()
    {
        var eye = new Vector3(0f, 1.3f, 0f);
        var mobs = new List<(Vector3, bool)>
        {
            (new Vector3(30f, 0f, 0f), false),
            (new Vector3(1f, 0f, 0f), false),
            (new Vector3(9f, 0f, 0f), true), // the own mob, farther from the eye (a third-person camera)
            (new Vector3(2f, 0f, 0f), false),
            (new Vector3(3f, 0f, 0f), false),
            (new Vector3(4f, 0f, 0f), false),
            (new Vector3(0.5f, 0f, 0f), false), // nearest to the eye but nowhere near the blob
        };
        bool NearBlob(Vector3 p) => p.X >= 1f;
        List<Vector3> picked = CarpetSenses.Pick(mobs, eye, NearBlob);
        Assert.Equal(CarpetSenses.Capacity, picked.Count);
        Assert.Equal(9f, picked[0].X);
        Assert.Equal(new[] { 1f, 2f, 3f }, picked.Skip(1).Select(p => p.X));
        Assert.Empty(CarpetSenses.Pick(mobs, eye, _ => false));
    }

    [Fact]
    public void TheMotionsNumbersKeepTheStrandsInReach()
    {
        CarpetMotion m = CarpetMotion.Default;
        // a hit moves the strands within about a tile and a quarter, a mob within two tiles, and both settle within their time
        Assert.InRange(m.HitRadius, 2f, 3f);
        Assert.InRange(m.SenseRadius, 3.5f, 4.5f);
        Assert.InRange(m.HitSeconds, 0.5f, 1.5f);
        Assert.InRange(m.RiseSeconds, 0.3f, 1f);
        Assert.InRange(m.Contain, 0.1f, 0.25f);
    }

    [Fact]
    public void HoweverTheMotionAddsUpTheTwinKeepsAStrandsSurfaceWithinAQuarterMetreOfItsTile()
    {
        // CarpetMotion.ContainAxis is the C# twin of the strand shader's clamp. The repo cannot run a shader, so this proves the twin only; the
        // next test (a check of the shader's text) is what ties the twin to the shader that ships
        CarpetMotion m = CarpetMotion.Default;
        const float tile = TileSpace.TileSize;
        // every pull at its strongest at once (lean, waves, both swarm terms, a hit and a mob) is more than half a metre
        float most = 0.16f + m.WaveAmplitude * 1.5f + m.SwarmAmplitude * 1.4f * 1.5f + m.HitStrength + m.SenseLean;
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
                    var shift = new Vector2(MathF.Cos(k * MathF.PI / 8f), MathF.Sin(k * MathF.PI / 8f)) * most * up * up;
                    Vector2 axis = m.ContainAxis(root, shift, tile, radius);
                    for (int a = 0; a < 16; a++)
                    {
                        Vector2 surface = axis + new Vector2(MathF.Cos(a * MathF.PI / 8f), MathF.Sin(a * MathF.PI / 8f)) * radius;
                        Assert.InRange(surface.X, min.X - m.Contain - 1e-4f, min.X + tile + m.Contain + 1e-4f);
                        Assert.InRange(surface.Y, min.Y - m.Contain - 1e-4f, min.Y + tile + m.Contain + 1e-4f);
                    }
                    // clamping the axis alone (no radius) lets the surface past the quarter metre: the radius term is what holds it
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
    public void TheShippedStrandShaderClampsAsItsTwinWithTheMotionsContain()
    {
        // the link between the twin above and the shipped shader (which the repo cannot run): the shader's clamp is the twin's expression,
        // and the client sets its `contain` from CarpetMotion.Default, the one source of the number
        string layer = File.ReadAllText(RepoFile("godot", "scripts", "Render", "BlobCarpetLayer.cs"));
        Assert.Contains("private readonly CarpetMotion _motion = CarpetMotion.Default;", layer);
        Assert.Contains("(\"contain\", m.Contain)", layer);
        Assert.Contains("(\"tile_size\", TileSpace.TileSize)", layer);
        // the shader (near tubes and far ribbons share it) clamps the axis by contain less the strand's radius at that height, which is
        // Tendril.RadiusAt of the instance's root radius (its x scale, BlobCarpetLayer.StrandBuffer)
        string shader = File.ReadAllText(RepoFile("godot", "shaders", "blob_strands.gdshaderinc"));
        Assert.Contains("float radius = length(MODEL_MATRIX[0].xyz) * sqrt(max(1.0 - up * up * up, 0.0));", shader);
        Assert.Contains("vec2 tile_min = floor(root.xz / tile_size) * tile_size;", shader);
        Assert.Contains("vec2 axis = clamp(root.xz + offset * bend, tile_min - (contain - radius), tile_min + tile_size + (contain - radius));", shader);
        Assert.Contains("VERTEX.xz += axis - root.xz;", shader);
        Assert.Contains("v[0] = s.Radius;", layer);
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
