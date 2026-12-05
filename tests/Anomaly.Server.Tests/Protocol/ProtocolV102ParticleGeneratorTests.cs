using System.Text.Json;
using Anomaly.Client.Shared.Play;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Anomaly.Server.Replication;
using Anomaly.Server.Tests.Integration;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 102 (DV687, DV688; docs/ai/specs/protocol.md section 105): a particle set's generators are written as JSON objects and
/// read back into the client's set, whose particles draw their values inside the generators' bounds; a light's fade round trips and a fade
/// of no time is refused; the client's fade follows tg's spark curve.
/// </summary>
public class ProtocolV102ParticleGeneratorTests
{
    [Fact]
    public void TheVersionIsAtLeastOneHundredAndTwo() => Assert.True(ProtocolVersion.Current >= 102);

    [Fact]
    public void ALightsFadeRoundTripsAndAFadeOfNoTimeIsRefused()
    {
        MapGrid grid = Msg.FlatMap(1, 1);
        grid.FlagRuns.Add(new TurfRun(1, 0));
        grid.BaseLightRuns.Add(new TurfRun(1, 0));
        grid.Starlight = new LightState(1.5f, 2f, 0xFFA040FFu, true, 360f, 0, 1f, 0f, 0f, 2, Flicker: true, Fade: 20);
        byte[] bytes = Codec.Encode(grid);
        Assert.True(Codec.TryDecode(bytes, out MapGrid back, out ProtocolError error), error.ToString());
        Assert.Equal((byte)20, back.Starlight.Fade);
        Assert.True(back.Starlight.Flicker);

        // the same light with its fade byte zeroed: bit 2 says a fade follows, and one of no time is not a fade
        grid.Starlight = grid.Starlight with { Fade = 0 };
        byte[] plain = Codec.Encode(grid);
        Assert.Equal(bytes.Length - 1, plain.Length);
        int at = IndexOfFadeByte(bytes, plain);
        byte[] zeroed = (byte[])bytes.Clone();
        zeroed[at] = 0;
        Assert.False(Codec.TryDecode(zeroed, out MapGrid _, out ProtocolError _));
    }

    // where the two encodings first differ: the flags byte, followed in the faded one by its fade byte
    private static int IndexOfFadeByte(byte[] faded, byte[] plain)
    {
        for (int i = 0; i < plain.Length; i++)
            if (faded[i] != plain[i])
                return i + 1;
        throw new InvalidOperationException("no difference");
    }

    [Fact]
    public void TheSparksFadeFollowsTgsCurve()
    {
        Assert.Equal(1, LightFade.At(0, 2), 6);
        Assert.Equal(220.0 / 255.0, LightFade.At(0.4, 2), 3); // 220 after 0.4 s
        Assert.True(LightFade.At(1.0, 2) > LightFade.At(1.6, 2)); // circular ease in: slow, then fast
        Assert.True(LightFade.At(1.0, 2) > 0.5 * 220.0 / 255.0, "a circular ease in stays high through its first half");
        Assert.Equal(0, LightFade.At(2, 2), 6);
        Assert.Equal(0.5, LightFade.At(0.25, 0.5), 6); // a short decay falls straight to 0
    }

    [Fact]
    public void TheServerWritesGeneratorsAndTheClientsParticlesDrawInsideThem()
    {
        using var w = new RealHeadlessWorld(config: new ServerConfig { Seed = 15461, RoomWidth = 8, RoomHeight = 8, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f });
        string json;
        using (w.World.Enter())
            json = ParticleSets.Text(Dm.@new<particles_acid>());
        Assert.NotNull(json);
        using (JsonDocument document = JsonDocument.Parse(json))
        {
            JsonElement position = document.RootElement.GetProperty("position");
            Assert.Equal("sphere", position.GetProperty("gen").GetString());
            Assert.Equal(16, position.GetProperty("b").GetDouble());
            JsonElement spin = document.RootElement.GetProperty("spin");
            Assert.Equal("num", spin.GetProperty("gen").GetString());
            Assert.Equal(-15, spin.GetProperty("a").GetDouble());
        }

        ParticleSet set = ParticleSet.Parse(json);
        Assert.Equal(new[] { "goop_1", "goop_2", "goop_3" }, set.States.Select(s => s.State).ToArray());
        var random = new Random(15462);
        var picked = new int[3];
        for (int i = 0; i < 3000; i++)
        {
            ParticleSeed seed = set.Spawn(random.NextDouble);
            double r = Math.Sqrt(seed.Position.X * seed.Position.X + seed.Position.Y * seed.Position.Y + seed.Position.Z * seed.Position.Z);
            Assert.InRange(r, 0, 16 + 1e-6);
            Assert.InRange(seed.Spin, -15 - 1e-6, 15 + 1e-6);
            picked[seed.StateIndex]++;
        }
        // tg's weights 6, 2 and 1
        Assert.True(picked[0] > picked[1] && picked[1] > picked[2], string.Join(", ", picked));

        // the box generators of a micromissile's impact, made by its spawn_particles at run time, travel too
        string impact;
        using (w.World.Enter())
        {
            var set2 = Dm.@new<particles_micromissile_impact>();
            set2.position = Dm.generator("box", Dm.list(-2, -2), Dm.list(2, 2), Dm.NORMAL_RAND);
            impact = ParticleSets.Text(set2);
        }
        ParticleSet missile = ParticleSet.Parse(impact);
        for (int i = 0; i < 500; i++)
        {
            ParticleSeed seed = missile.Spawn(random.NextDouble);
            Assert.InRange(seed.Position.X, -2 - 1e-6, 2 + 1e-6);
            Assert.InRange(seed.Position.Y, -2 - 1e-6, 2 + 1e-6);
        }
    }

    [Fact]
    public void ABurstSpawnsItsCountAndDiesWithItsLifespan()
    {
        // tg's bile splash: ten at once (count 10, spawning 10), each living 1.5 s
        var set = ParticleSet.Parse("{\"count\":10,\"spawning\":10,\"lifespan\":15,\"fade\":10,\"gravity\":[0,0.15],"
            + "\"velocity\":{\"gen\":\"box\",\"a\":[-2,2],\"b\":[2,4],\"rand\":1}}");
        var sim = new ParticleSim(set, 15463);
        for (int frame = 0; frame < 6; frame++)
            sim.Step(1 / 60.0, (0, 0, 0));
        Assert.Equal(10, sim.Particles.Count);
        sim.Emitting = false;
        for (int frame = 0; frame < 120; frame++)
            sim.Step(1 / 60.0, (0, 0, 0));
        Assert.Empty(sim.Particles);
        Assert.False(sim.Busy);
    }

    [Fact]
    public void ParticlesStayInsideTheirImage()
    {
        // tg's pollen (particles/plant.dm:2): its upward gravity would carry it some 4 tiles up in its life; BYOND draws only its 100 x 100 image
        var set = ParticleSet.Parse("{\"width\":100,\"height\":100,\"count\":1000,\"spawning\":4,\"lifespan\":7,\"fade\":10,\"gravity\":[0,0.95]}");
        var sim = new ParticleSim(set, 2);
        double highest = 0;
        for (int frame = 0; frame < 120; frame++)
        {
            sim.Step(1 / 60.0, (0, 0, 0));
            foreach (ParticleSim.Particle p in sim.Particles)
                highest = Math.Max(highest, p.Y / ParticleSet.PixelMetres);
        }
        Assert.NotEmpty(sim.Particles);
        Assert.InRange(highest, 1, 50);
    }
}
