using System.Text.Json;
using Anomaly.Client.Shared.Play;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Anomaly.Server.Replication;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's particle holders on a real server: a body burnt badly by a shock carries the burning smoke in the picture a joined player sees,
/// and a brewing coffee maker's steam reaches the player with its drift generator (protocol version 102), which the client's set draws
/// each particle's drift from.
/// </summary>
public class ParticleGameplayTests
{
    private static RealHeadlessWorld World(ulong seed)
        => new(config: new ServerConfig { Seed = seed, RoomWidth = 16, RoomHeight = 16, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f });

    private static IEnumerable<AppearanceEntry> Tree(ReplicaWorld replica, TableRef root, int depth = 0)
    {
        if (depth > 12 || !replica.TryGetAppearance(root, out AppearanceEntry e))
            yield break;
        yield return e;
        foreach (TableRef child in e.Underlays.Concat(e.Overlays))
            foreach (AppearanceEntry below in Tree(replica, child, depth + 1))
                yield return below;
    }

    private static List<string> SetsSeen(ReplicaWorld replica, long id)
    {
        Assert.True(replica.TryGet(id, out ReplicaEntity seen), "the player sees it");
        return Tree(replica, seen.State.Appearance).Where(e => !e.Particles.IsNone).Select(e => replica.ResolveString(e.Particles)).ToList();
    }

    [Fact]
    public void ABodyBurntBadlyByAShockCarriesTheBurningSmoke()
    {
        using RealHeadlessWorld w = World(15451);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(20);
        mob_living bobs = w.MobOf(bob);
        string json;
        using (w.World.Enter())
        {
            Waiting.NoSleep(bobs.adjust_fire_loss(120));
            Waiting.NoSleep(bobs.electrocute_act(10, "a test"));
            var holder = Dm.each(bobs.vis_contents).OfType<obj_effect_abstract_shared_particle_holder>()
                .Single(h => h.particles is particles_smoke_burning);
            json = ParticleSets.Text(holder.particles);
        }
        Assert.NotNull(json);
        w.Run(20);
        Assert.Contains(json, SetsSeen(alice.Session.Replica, bobs.dm_id));

        // tg's burning smoke: its drift a normal sphere generator of radius 0 to 2 (smoke.dm:13)
        ParticleSet set = ParticleSet.Parse(json);
        Assert.NotNull(set);
        Assert.True(set.DriftVaries);
        Assert.Equal("sphere", set.Generators["drift"].Type);
        Assert.Equal(4, set.Spawning);

        // ten seconds on, the smoke is taken away (living_defense.dm:632)
        w.Run(10 * 20 + 20);
        Assert.DoesNotContain(json, SetsSeen(alice.Session.Replica, bobs.dm_id));
    }

    [Fact]
    public void ABrewingCoffeeMakersSteamReachesAPlayerWithItsGenerator()
    {
        using RealHeadlessWorld w = World(15452);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(20);
        mob_living alices = w.MobOf(alice);
        obj_machinery_coffeemaker maker;
        using (w.World.Enter())
        {
            (get_area(alices.loc) as area).requires_power = FALSE;
            maker = Dm.@new<obj_machinery_coffeemaker>(get_step(alices, EAST));
        }
        w.Run(20);
        Assert.Empty(SetsSeen(alice.Session.Replica, maker.dm_id));
        using (w.World.Enter())
            Waiting.NoSleep(maker.operate_for(20 * SECONDS, silent: TRUE));
        w.Run(20);

        List<string> sets = SetsSeen(alice.Session.Replica, maker.dm_id);
        string steam = Assert.Single(sets);
        using (JsonDocument document = JsonDocument.Parse(steam))
        {
            JsonElement root = document.RootElement;
            Assert.Equal("icons/effects/particles/smoke.dmi", root.GetProperty("icon").GetString());
            Assert.Equal(-6, root.GetProperty("position")[0].GetDouble()); // over the pot (coffeemaker.dm:418)
            JsonElement drift = root.GetProperty("drift");
            Assert.Equal("sphere", drift.GetProperty("gen").GetString());
            Assert.Equal(0, drift.GetProperty("a").GetDouble());
            Assert.Equal(2, drift.GetProperty("b").GetDouble());
            Assert.Equal(1, drift.GetProperty("rand").GetInt32()); // NORMAL_RAND
        }

        // the client's set draws each particle's drift from it, and its particles rise from the pot as tg's steam does
        ParticleSet set = ParticleSet.Parse(steam);
        var sim = new ParticleSim(set, 15453);
        for (int frame = 0; frame < 60; frame++)
            sim.Step(1 / 60.0, (0, 0, 0));
        Assert.NotEmpty(sim.Particles);
        Assert.True(sim.Particles.Max(p => p.Y) > 0, "the steam rises");
        foreach (ParticleSim.Particle p in sim.Particles)
            Assert.InRange(p.Age, 0, p.Lifespan);

        // the brew ends: the steam is gone from its picture
        w.Run(20 * 20 + 20);
        Assert.Empty(SetsSeen(alice.Session.Replica, maker.dm_id));
    }
}
