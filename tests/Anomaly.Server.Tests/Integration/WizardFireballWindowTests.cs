using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

public class WizardFireballWindowTests(ITestOutputHelper output)
{
    [Fact]
    public void Full_penetration_fireball_skips_the_armor_rating_lookup_on_reinforced_glass()
    {
        using var world = new RealHeadlessWorld(strict: false);
        using (world.World.Enter())
        {
            var tile = locate(9, 12, 1);
            var pane = Dm.@new<obj_structure_window_reinforced_fulltile>(tile);
            var bolt = Dm.@new<obj_projectile_magic_fireball>(tile);
            Assert.True(Dm.truthy(pane.uses_integrity));
            Assert.Equal(100f, bolt.armour_penetration);
            Assert.Equal(0f, Dm.num(pane.check_projectile_armor(impacting_projectile: bolt)));
        }
    }

    [Theory]
    [InlineData("fulltile", 0, 9)]
    [InlineData("bridge stack", 0, 9, 7, 14, 7, true)]
    [InlineData("bridge pane", 0, 9, 7, 14, 7, true)]
    [InlineData("reinforced fulltile", 0, 9)]
    [InlineData("reinforced plasma fulltile", 0, 9)]
    [InlineData("directional", Dm.WEST, 9)]
    [InlineData("directional", Dm.EAST, 9)]
    [InlineData("directional", Dm.NORTH, 12)]
    [InlineData("removed", Dm.WEST, 12)]
    [InlineData("empty", 0, 12)]
    [InlineData("directional", Dm.EAST, 9, 9, 12)]
    [InlineData("directional", Dm.WEST, 9, 9, 5)]
    [InlineData("directional", Dm.EAST, 9, 10, 5)]
    [InlineData("directional", Dm.WEST, 9, 8, 12)]
    [InlineData("glass airlock", 0, 9, 8, 12)]
    [InlineData("open glass airlock", 0, 12, 8, 12)]
    [InlineData("windoor", Dm.EAST, 9, 9, 12)]
    [InlineData("reinforced fulltile", 0, 9, 5, 10, 7, true)]
    [InlineData("reinforced fulltile", 0, 9, 5, 10, 8, true)]
    [InlineData("reinforced fulltile", 0, 9, 5, 10, 9, true)]
    [InlineData("reinforced fulltile", 0, 9, 5, 10, 10, true)]
    [InlineData("reinforced plasma fulltile", 0, 9, 5, 10, 7, true)]
    [InlineData("reinforced plasma fulltile", 0, 9, 5, 10, 8, true)]
    [InlineData("reinforced plasma fulltile", 0, 9, 5, 10, 9, true)]
    [InlineData("reinforced plasma fulltile", 0, 9, 5, 10, 10, true)]
    [InlineData("reinforced fulltile", 0, 9, 5, 12, 7, true)]
    [InlineData("empty", 0, 10, 5, 10, 7, true)]
    public void A_learned_fireball_impacts_the_pane_only_when_it_crosses_a_closed_edge(
        string fixture, int direction, int impactX, int casterX = 5, int targetX = 12, int seed = 7, bool observeBlast = false)
    {
        using var world = new RealHeadlessWorld(config: new ServerConfig { Seed = (ulong)seed, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f }, strict: false);
        var caster = world.Join("Wizard");
        var alice = (mob_living_carbon_human)world.MobOf(caster);
        var victim = world.Join("Target");
        var bob = (mob_living_carbon_human)world.MobOf(victim);
        // Rotate the fixture line south to match Bridge: 144 caster, 142 and 140 panes,
        // 141 lattice gap, 139 console, 137 target. Normalize the coordinates to the test room.
        bool bridge = fixture is "bridge stack" or "bridge pane";
        turf At(int along) => bridge ? locate(12, 23 - along, 1) : locate(along, 12, 1);
        obj_item_spellbook book;
        atom_movable pane;
        atom clicked = bob;
        float initialIntegrity;
        float initialBurn;
        float initialBrute;
        turf originalTargetTile;
        using (world.World.Enter())
        {
            Waiting.NoSleep(alice.forceMove(At(casterX)));
            Waiting.NoSleep(bob.forceMove(At(targetX)));
            if (alice.get_active_held_item() is obj_item held)
                Waiting.NoSleep(alice.dropItemToGround(held));
            book = Dm.@new<obj_item_spellbook>(alice.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(alice.put_in_active_hand(book))));
            var paneTile = At(9);
            pane = fixture switch
            {
                "fulltile" => Dm.@new<obj_structure_window_fulltile>(paneTile),
                "reinforced fulltile" => Dm.@new<obj_structure_window_reinforced_fulltile>(paneTile),
                "reinforced plasma fulltile" => Dm.@new<obj_structure_window_reinforced_plasma_fulltile>(paneTile),
                "directional" or "removed" => Dm.@new<obj_structure_window_reinforced>(paneTile),
                "glass airlock" or "open glass airlock" => Dm.@new<obj_machinery_door_airlock_public_glass>(paneTile),
                "windoor" => Dm.@new<obj_machinery_door_window>(paneTile),
                _ => null
            };
            if (bridge)
            {
                Dm.@new<obj_machinery_holopad>(At(8));
                Dm.@new<obj_effect_spawner_structure_window_reinforced>(paneTile);
                pane = Dm.locate<obj_structure_window_reinforced_fulltile>(paneTile);
                Assert.NotNull(pane);
                if (fixture == "bridge pane")
                    clicked = pane;
                var gap = (turf)Waiting.NoSleep(At(10).ChangeTurf(typeof(turf_open_space_basic)));
                Dm.@new<obj_structure_lattice>(gap);
                Dm.@new<obj_effect_spawner_structure_window_reinforced>(At(11));
                Assert.NotNull(Dm.locate<obj_structure_window_reinforced_fulltile>(At(11)));
                Dm.@new<obj_machinery_door_poddoor_preopen>(At(11));
                Dm.@new<obj_machinery_computer_monitor>(At(12));
            }
            if (pane != null && direction != 0)
                Waiting.NoSleep(pane.setDir(direction));
            if (fixture == "open glass airlock")
                pane.set_density(Dm.FALSE);
            if (fixture == "removed")
                qdel(pane);
            initialIntegrity = Dm.num(pane?.atom_integrity);
            initialBurn = Dm.num(bob.get_fire_loss());
            initialBrute = Dm.num(bob.get_brute_loss());
            originalTargetTile = get_turf(bob);
        }

        caster.Session.Keybinding(KeybindingCode.ActivateInhand);
        world.Run(10);
        Assert.Same(alice.mind, book.owner);
        caster.Session.Keybinding(KeybindingCode.ActivateInhand);
        world.Run(10);
        var windows = new TguiWindows { SendAct = (id, act, args) => caster.Session.UiAct(id, act, args) };
        windows.Sync(caster.Session.Replica.UiWindows, 1280, 720, 1);
        var shop = windows.Open.Single(window => window.Interface == "Spellbook");
        shop.Content.Walk().Single(node => node.Text == "Learn Fireball (2)").OnClick();
        world.Run(10);
        Assert.Equal(8f, book.uses);
        caster.Session.UiClose(shop.Index);

        long button;
        datum_test_bridge_fireball_probe probe = null;
        using (world.World.Enter())
        {
            if (bridge)
            {
                probe = Dm.@new<datum_test_bridge_fireball_probe>();
                probe.RegisterSignal(alice, COMSIG_MOB_SPELL_PROJECTILE, nameof(probe.OnCast));
                probe.RegisterSignal(SSdcs, COMSIG_GLOB_EXPLOSION, nameof(probe.OnExplosion));
            }
            var spell = Assert.Single(Dm.each<datum_action_cooldown_spell_pointed_projectile_fireball>(alice.actions));
            button = Dm.each<atom_movable_screen_movable_action_button>(alice.client.screen).Single(b => b.linked_action == spell).dm_id;
        }
        Assert.True(caster.Session.Click(new ClickTarget(TargetKind.Screen, button, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        world.Run(3);
        ShotAim? aim = probe == null ? null : new ShotAim(12 * 256, 16 * 256, 1640, 32768, 0);
        Assert.True(caster.Session.Click(new ClickTarget(TargetKind.Entity, clicked.dm_id, 0, 0, 0, 16, 16),
            ClickButton.Left, ClickModifiers.None, aim));

        obj_projectile_magic_fireball projectile = null;
        atom firer = null;
        turf impact = null;
        var positions = new List<float>();
        var replicaSamples = new List<(double Tick, double North)>();
        for (int i = 0; i < 25; i++)
        {
            world.Run(1);
            if (probe?.ShotId is > 0 && caster.Session.Replica.TryGet(probe.ShotId, out var entity) && entity.SampleCount > 0)
            {
                var sample = entity.Sample(0);
                caster.Session.Replica.TryGetAppearance(sample.Appearance, out var look);
                if (replicaSamples.Count == 0 || replicaSamples[^1].Tick != sample.Tick)
                    replicaSamples.Add((sample.Tick, sample.Y + (look?.PixelY ?? 0) / 32.0));
            }
            using (world.World.Enter())
            {
                if (projectile == null)
                {
                    projectile = probe?.Projectile ?? Dm.each<obj_projectile_magic_fireball>().SingleOrDefault();
                    firer = projectile?.firer;
                }
                if (projectile == null)
                    continue;
                impact ??= projectile.last_impact_turf;
                if (QDELETED(projectile))
                    break;
                positions.Add(projectile.y + projectile.pixel_y / 32);
            }
        }
        Assert.NotNull(projectile);
        Assert.Same(alice, firer);
        if (probe != null)
            world.Run(4);
        using (world.World.Enter())
        {
            Assert.Same(At(impactX), impact);
            Assert.True(QDELETED(projectile), "The bolt must be deleted following impact.");
            if (probe != null)
            {
                output.WriteLine($"bolt {probe.ShotId}; sampled server north [{string.Join(", ", positions)}]; server movement tiles [{string.Join(", ", probe.MovementTiles.Select(tile => tile.y))}]; first impact north {impact?.y}; hits [{string.Join(", ", probe.DirectHits.Select(hit => hit.Target.GetType().Name))}]; explosion north [{string.Join(", ", probe.Blasts.Select(tile => tile.y))}]; deleted {QDELETED(projectile)}; target fire {Dm.truthy(bob.on_fire)}");
                Assert.Equal(projectile.dm_id, probe.ShotId);
                var hit = Assert.Single(probe.DirectHits);
                Assert.True(hit.Target is obj_structure_window_reinforced_fulltile or obj_structure_grille);
                Assert.Same(At(9), hit.Tile);
                Assert.All(probe.MovementTiles, tile => Assert.True(tile.y >= 14, "The server moved the bolt beyond the first pane."));
                Assert.Same(At(9), Assert.Single(probe.Blasts));
                Assert.All(positions, y => Assert.True(y >= 13.5f, $"Bolt {probe.ShotId} sampled beyond the far face of the first pane at {y}."));
                Assert.False(Dm.truthy(bob.on_fire), "A target five tiles beyond the first pane must not ignite immediately.");
                Assert.False(caster.Session.Replica.TryGet(probe.ShotId, out _), "The client replica must retire the bolt.");
                double? lateNorth = replicaSamples.Count == 0 ? null
                    : ShotLook.AlongAt(replicaSamples.ToArray(), replicaSamples[^1].Tick + 1);
                output.WriteLine($"replica samples [{string.Join(", ", replicaSamples)}]; hypothetical one-tick north {lateNorth}; despawn received");
                output.WriteLine($"bolt {probe.ShotId} sampled north coordinates [{string.Join(", ", positions)}]; first-pane assembly impact on {hit.Target.GetType().Name} and one detonation; deleted; far target did not ignite immediately");
            }
        }

        if (!observeBlast)
            return;

        bool sawHotspot = false;
        bool sawIgnition = false;
        for (int i = 0; i < 100; i++)
        {
            world.Run(1);
            using (world.World.Enter())
            {
                sawHotspot |= Dm.each<obj_effect_hotspot>(originalTargetTile.contents).Any();
                sawIgnition |= Dm.truthy(bob.on_fire);
            }
        }
        using (world.World.Enter())
        {
            bool intact = pane != null && !QDELETED(pane) && Dm.truthy(pane.density);
            output.WriteLine($"impact {impactX},12,1; target {targetX},12,1; pane before {initialIntegrity}; pane after {Dm.num(pane?.atom_integrity)}; intact {intact}; hotspot {sawHotspot}; ignition {sawIgnition}; burn {Dm.num(bob.get_fire_loss()) - initialBurn}; brute {Dm.num(bob.get_brute_loss()) - initialBrute}");
        }
    }
}

public class datum_test_bridge_fireball_probe : datum
{
    public obj_projectile_magic_fireball Projectile;
    public long ShotId;
    public readonly List<(atom Target, turf Tile)> DirectHits = new();
    public readonly List<turf> MovementTiles = new();
    public readonly List<turf> Blasts = new();

    [SignalHandler]
    public void OnCast(mob_living source = null, datum_action_cooldown_spell spell = null, atom target = null, obj_projectile shot = null)
    {
        if (shot is not obj_projectile_magic_fireball bolt)
            return;
        Projectile = bolt;
        ShotId = bolt.dm_id;
        RegisterSignal(bolt, COMSIG_PROJECTILE_SELF_ON_HIT, nameof(OnHit));
        RegisterSignal(bolt, COMSIG_PROJECTILE_MOVE_PROCESS_STEP, nameof(OnStep));
    }

    [SignalHandler]
    public void OnHit(datum source = null, mob firer = null, atom target = null)
    {
        DirectHits.Add((target, get_turf(target)));
    }

    [SignalHandler]
    public void OnStep(obj_projectile source = null)
    {
        if (get_turf(source) is { } tile)
            MovementTiles.Add(tile);
    }

    [SignalHandler]
    public void OnExplosion(datum source = null, turf epicenter = null, object devastation = null, object heavy = null,
        object light = null, object took = null, object originalDevastation = null, object originalHeavy = null,
        object originalLight = null, atom cause = null)
    {
        if (cause == Projectile)
            Blasts.Add(epicenter);
    }
}
