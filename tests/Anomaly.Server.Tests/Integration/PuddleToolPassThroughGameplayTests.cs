using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Render;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.World;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Client.Interaction;
using Anomaly.Tools.Icons;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV976 through a real server: a tool the floor puddle has no use for acts on what lies under it (the crowbar pries the floor, tiles and cable
/// are laid, wirecutters cut the pointed-at cable), while the puddle's own uses and a modified click keep the puddle.
/// </summary>
public class PuddleToolPassThroughGameplayTests
{
    private const int Second = 20;

    private readonly ITestOutputHelper _output;

    public PuddleToolPassThroughGameplayTests(ITestOutputHelper output) => _output = output;

    private static datum_reagents Holder(atom a) => (datum_reagents)a.reagents;

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    // 20 u of orange juice (it does not dry) splashed on the bench's floor, then combat mode off for the tool clicks
    private static obj_effect_decal_cleanable_mixed_spill Spill(FloorPuddleGameplayTests.Bench b)
    {
        using (b.World.World.Enter())
            b.Me.set_combat_mode(Dm.TRUE);
        b.Beaker((typeof(datum_reagent_consumable_orangejuice), 20));
        b.Splash();
        var puddle = b.Puddle();
        Assert.NotNull(puddle);
        using (b.World.World.Enter())
        {
            Assert.Equal(20, Holder(puddle).total_volume, 1);
            b.Me.set_combat_mode(Dm.FALSE);
        }
        return puddle;
    }

    // Use the pinned DMI frames with the same compositor, placement and pixel picker as the play client.
    private sealed class PinnedIcons : IIconFiles
    {
        private readonly string _root = TgStrings.Locate(AppContext.BaseDirectory, Directory.GetCurrentDirectory());

        public bool TryRead(string relativePath, out byte[] bytes)
        {
            bytes = null;
            if (_root == null || Path.GetExtension(relativePath) is not (".png" or ".json")) return false;
            string file = Path.Combine(_root, Path.ChangeExtension(relativePath, ".dmi"));
            if (!File.Exists(file)) return false;
            bytes = File.ReadAllBytes(file);
            if (relativePath.EndsWith(".json", StringComparison.Ordinal))
                bytes = System.Text.Encoding.UTF8.GetBytes(DmiJson.Write(DmiReader.Read(bytes)));
            return true;
        }
    }

    private static readonly IconLibrary Icons = new(new PinnedIcons());

    private static WorldPicker Scene(ReplicaWorld replica, params atom[] decals)
    {
        var world = new PickFixture { Width = 20, Height = 20 };
        var tables = new ReplicaTables(replica);
        var compositor = new AppearanceCompositor(Icons);
        foreach (atom decal in decals)
        {
            Assert.True(replica.TryGet(decal.dm_id, out ReplicaEntity entity));
            EntityState e = entity.State;
            Assert.True(replica.TryGetAppearance(e.Appearance, out AppearanceEntry a));
            var plan = new PlanEntity(e.Id, entity.TypePath, e.X, e.Y, e.Z, e.Dir, e.Appearance, a.PixelX, a.PixelY, e.Light,
                replica.ResolveString(a.IconState), a.Plane, a.Layer);
            Assert.True(ChunkPlanner.TryPlace(plan, world.IsWallCell, out Placed placed));
            Assert.Equal(PlacedKind.FloorDecal, placed.Kind);
            Assert.True(compositor.TryCompose(tables, e.Appearance, e.Dir, 0, out ComposedRaster flat), string.Join(", ", Icons.Problems));
            world.AddStatic(PickShape.FloorDecal(placed, PickFixture.CentreOf(e.X), PickFixture.CentreOf(e.Y), flat, entity.TypePath, a));
        }
        return new WorldPicker(world);
    }

    private static PickRay AtPixel(Func<PickRay, bool> matches)
    {
        // Near the middle first, then out to all 32x32 pixel centres on the bench tile.
        foreach (int y in Enumerable.Range(0, 32).OrderBy(i => Math.Abs(i - 16)))
            foreach (int x in Enumerable.Range(0, 32).OrderBy(i => Math.Abs(i - 16)))
            {
                PickRay ray = PickFixture.RayTo(10, 10, 20 + (x + 0.5) / 16, 18 + (y + 0.5) / 16, 0);
                if (matches(ray)) return ray;
            }
        throw new Xunit.Sdk.XunitException("The requested pixels do not occur on the replicated bench sprites.");
    }

    private static void Use(FloorPuddleGameplayTests.Bench b, obj_effect_decal_cleanable puddle, ClickModifiers modifiers = ClickModifiers.None)
    {
        b.World.Run(Second);
        var replica = b.Player.Session.Replica;
        WorldPicker picker = Scene(replica, puddle);
        PickRay ray = AtPixel(r => picker.Pick(r, 0).Id == puddle.dm_id);
        PickHit selected = picker.SpillTarget(picker.Pick(ray, 0), ray, 0, replica, ClickButton.Left, modifiers, false);
        Assert.True(b.Player.Session.Click(ClickTarget.Of(selected), ClickButton.Left, modifiers));
        b.World.Run(Second);
    }

    private static turf Tile => locate(11, 10, 1);

    private static bool Plating => Tile is turf_open_floor_plating;

    // The bench with its puddle tile an iron floor laid on plating (the test room's own base is indestructible plating, which takes no tiles)
    private static FloorPuddleGameplayTests.Bench Bench(ulong seed, ServerConfig config = null)
    {
        var b = FloorPuddleGameplayTests.Bench.Start(seed, pen: false, config: config);
        using (b.World.World.Enter())
        {
            var plating = (turf)Waiting.NoSleep(Tile.ChangeTurf(typeof(turf_open_floor_plating)));
            Waiting.NoSleep(plating.place_on_top(typeof(turf_open_floor_iron)));
            b.Floor = Tile;
        }
        return b;
    }

    [Fact]
    public void A_tool_the_puddle_does_not_use_acts_on_the_floor_or_the_cable_under_it()
    {
        var b = Bench(951);
        using var w = b.World;
        int runtimes = w.World.RuntimeErrorCount;
        var puddle = Spill(b);

        // T1: a crowbar pries the floor tile from under the puddle; the puddle keeps its 20 u
        b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        Use(b, puddle);
        using (w.World.Enter())
        {
            Assert.True(Plating, Tile.type.ToString());
            Assert.NotEmpty(Dm.each<obj_item_stack_tile>(Tile.contents));
            Assert.Same(puddle, FloorPuddle.On(Tile));
            Assert.Equal(20, Holder(puddle).total_volume, 1);
        }

        // T2: a stack of iron floor tiles lays an iron floor under it
        b.Hold(loc => Dm.@new<obj_item_stack_tile_iron>(loc, 5));
        Use(b, puddle);
        using (w.World.Enter())
        {
            Assert.IsType<turf_open_floor_iron>(Tile);
            Assert.Same(puddle, FloorPuddle.On(Tile));
            Assert.Equal(20, Holder(puddle).total_volume, 1);
        }

        // T3: pried again, a cable coil lays a cable on the plating
        b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        Use(b, puddle);
        b.Hold(loc => Dm.@new<obj_item_stack_cable_coil>(loc));
        Use(b, puddle);
        obj_structure_cable cable;
        using (w.World.Enter())
        {
            Assert.True(Plating, Tile.type.ToString());
            cable = Dm.each<obj_structure_cable>(Tile.contents).Single();
        }

        // Directly targeting the residue still reaches its plating; a cable needs a hit on its own pixels.
        b.Hold(loc => Dm.@new<obj_item_wirecutters>(loc));
        w.Run(Second);
        Assert.True(b.Player.Session.Click(On(puddle), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        using (w.World.Enter())
            Assert.Null(cable.gc_destroyed);

        var replica = b.Player.Session.Replica;
        var scene = Scene(replica, puddle, cable);
        var below = Scene(replica, cable);
        PickRay aim = AtPixel(r => scene.Pick(r, 0).Id == puddle.dm_id && below.Pick(r, 0).Id == cable.dm_id);
        PickHit selected = scene.SpillTarget(scene.Pick(aim, 0), aim, 0, replica, ClickButton.Left, ClickModifiers.None, false);
        Assert.Equal(cable.dm_id, selected.Id);
        Assert.True(b.Player.Session.Click(ClickTarget.Of(selected), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        using (w.World.Enter())
        {
            Assert.NotNull(cable.gc_destroyed);
            Assert.Empty(Dm.each<obj_structure_cable>(Tile.contents));
            Assert.NotEmpty(Dm.each<obj_item_stack_cable_coil>(Tile.contents));
            Assert.Equal(20, Holder(puddle).total_volume, 1);
        }

        // T7: a shift-click with a crowbar in hand examines the puddle
        var chat = new List<ServerText>();
        b.Player.Client.ServerTextReceived += chat.Add;
        b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        Use(b, puddle, ClickModifiers.Shift);
        Assert.Contains(chat, t => t.Html.Contains("puddle", StringComparison.Ordinal));
        using (w.World.Enter())
            Assert.True(Plating, Tile.type.ToString());
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_partial_spill_previews_and_cuts_only_the_selected_cable(bool selectBlue)
    {
        var b = Bench(958, selectBlue ? null : new ServerConfig { NoInterest = true, RoomWidth = 24, RoomHeight = 24 });
        using var w = b.World;
        var puddle = Spill(b);
        b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        Use(b, puddle);
        obj_structure_cable red, blue;
        using (w.World.Enter())
        {
            Assert.True(Plating);
            red = Dm.@new<obj_structure_cable_layer1>(Tile);
            blue = Dm.@new<obj_structure_cable_layer3>(Tile);
            red.linked_dirs = blue.linked_dirs = Dm.EAST + Dm.WEST;
            red.update_appearance();
            blue.update_appearance();
        }
        b.Hold(loc => Dm.@new<obj_item_wirecutters>(loc));
        w.Run(Second);
        var session = b.Player.Session;
        var replica = session.Replica;
        var scene = Scene(replica, puddle, red, blue);
        var cables = Scene(replica, red, blue);
        var intended = selectBlue ? blue : red;
        var other = selectBlue ? red : blue;
        PickRay wet = AtPixel(r => scene.Pick(r, 0).Id == puddle.dm_id && cables.Pick(r, 0).Id == intended.dm_id);
        PickRay exposed = AtPixel(r => scene.Pick(r, 0).Id == other.dm_id);
        PickRay dry = AtPixel(r => scene.Pick(r, 0).Kind == TargetKind.Turf);
        PickHit Target(PickRay ray, ClickModifiers modifiers = ClickModifiers.None) =>
            scene.SpillTarget(scene.Pick(ray, 0), ray, 0, replica, ClickButton.Left, modifiers, false);

        Assert.Equal((TargetKind.Turf, 11, 10), (Target(dry).Kind, Target(dry).X, Target(dry).Y));
        Assert.Equal(other.dm_id, Target(exposed, ClickModifiers.Shift).Id);
        if (selectBlue)
        {
            var second = w.Join("Observer");
            using (w.World.Enter())
                Waiting.NoSleep(w.MobOf(second).forceMove(locate(10, 10, 1)));
            w.Run(Second);
            var secondView = Scene(second.Session.Replica, puddle, red, blue);
            Assert.Equal(puddle.dm_id, secondView.SpillTarget(secondView.Pick(wet, 0), wet, 0, second.Session.Replica,
                ClickButton.Left, ClickModifiers.None, false).Id);
        }
        var chat = new List<ServerText>();
        b.Player.Client.ServerTextReceived += chat.Add;
        Assert.Equal(puddle.dm_id, Target(wet, ClickModifiers.Shift).Id);
        Assert.True(session.Click(ClickTarget.Of(Target(wet, ClickModifiers.Shift)), ClickButton.Left, ClickModifiers.Shift));
        w.Run(Second);
        Assert.Contains(chat, t => t.Html.Contains("puddle", StringComparison.Ordinal));
        var pick = ClickTarget.Of(Target(wet));
        Assert.Equal(intended.dm_id, pick.Id);
        var hints = new List<ContextHintsMessage>();
        b.Player.Client.ContextHintsReceived += hints.Add;
        Assert.True(session.Hover(pick, w.Now));
        w.Run(Second);
        Assert.Contains(hints, h => h.TargetKind == pick.Kind && h.Target == intended.dm_id && !string.IsNullOrEmpty(h.Name));
        using (w.World.Enter())
            Waiting.NoSleep(b.Me.forceMove(locate(7, 10, 1)));
        w.Run(Second);
        Assert.True(session.Click(pick, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        using (w.World.Enter())
        {
            Assert.Null(intended.gc_destroyed);
            Waiting.NoSleep(b.Me.forceMove(locate(10, 10, 1)));
        }
        w.Run(Second);
        Assert.True(session.Click(pick, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        using (w.World.Enter())
        {
            Assert.NotNull(intended.gc_destroyed);
            Assert.Null(other.gc_destroyed);
            Assert.Same(other, Assert.Single(Dm.each<obj_structure_cable>(Tile.contents)));
            Assert.Equal(20, Holder(puddle).total_volume, 1);
        }
        var cup = b.Hold(loc => Dm.@new<obj_item_reagent_containers_cup_beaker>(loc));
        w.Run(Second);
        scene = Scene(replica, puddle, other);
        Assert.Equal(puddle.dm_id, Target(wet).Id);
        Assert.True(session.Click(ClickTarget.Of(Target(wet)), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        using (w.World.Enter())
            Assert.Equal(20, Holder(cup).total_volume, 1);
        _output.WriteLine($"Selected {intended.cable_color} cable {pick.Id}; {other.cable_color} remained. Wet aim {wet}, exposed {exposed}, dry {dry}.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_pile_that_fills_after_the_pick_protects_its_floor_and_cable(bool cableTarget)
    {
        var b = Bench(959);
        using var w = b.World;
        obj_structure_cable cable = null;
        if (cableTarget)
        {
            using (w.World.Enter())
            {
                Waiting.NoSleep(Tile.ChangeTurf(typeof(turf_open_floor_plating)));
                cable = Dm.@new<obj_structure_cable_layer1>(Tile);
            }
            b.Hold(loc => Dm.@new<obj_item_wirecutters>(loc));
        }
        else b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        var pile = Heap(b, 20);
        var replica = b.Player.Session.Replica;
        var scene = Scene(replica, cableTarget ? [pile, cable] : [pile]);
        var lower = Scene(replica, cableTarget ? [cable] : []);
        PickRay aim = AtPixel(r => scene.Pick(r, 0).Id == pile.dm_id && lower.Pick(r, 0).Id == (cable?.dm_id ?? 0));
        PickHit thin = scene.SpillTarget(scene.Pick(aim, 0), aim, 0, replica, ClickButton.Left, ClickModifiers.None, false);
        Assert.Equal(cableTarget ? TargetKind.Entity : TargetKind.Turf, thin.Kind);
        Assert.Equal(cable?.dm_id ?? 0, thin.Id);
        // Queue the ordinary hover and click, then add a neighbour's powder before the next server command phase.
        var hints = new List<ContextHintsMessage>();
        b.Player.Client.ContextHintsReceived += hints.Add;
        Assert.True(b.Player.Session.Hover(ClickTarget.Of(thin), w.Now));
        Assert.True(b.Player.Session.Click(ClickTarget.Of(thin), ClickButton.Left, ClickModifiers.None));
        using (w.World.Enter())
        {
            var more = Dm.@new<datum_reagents>(100);
            Waiting.NoSleep(more.add_reagent(typeof(datum_reagent_consumable_sugar), 100));
            Waiting.NoSleep(PowderPile.Receive(Tile, more, null));
            Assert.True(pile.Covers);
        }
        w.Run(Second);
        Assert.Contains(hints, h => h.TargetKind == TargetKind.Entity && h.Target == pile.dm_id && !string.IsNullOrEmpty(h.Name));
        using (w.World.Enter())
        {
            if (cableTarget) Assert.Null(cable.gc_destroyed);
            else Assert.IsType<turf_open_floor_iron>(Tile);
            Assert.Equal(120, Holder(pile).total_volume, 1);
        }
    }

    // T6: the puddle's own uses keep it. A syringe's draw (PuddleSyringeGameplayTests), a drink (PuddleDrinkGameplayTests), a lit welder's heat and an
    // extinguisher's cooling (PuddleHeldFlameGameplayTests) click the puddle through the same path and are asserted there.
    [Fact]
    public void An_empty_beaker_scoops_the_puddle_and_a_mop_cleans_it()
    {
        var b = FloorPuddleGameplayTests.Bench.Start(952, pen: false);
        using var w = b.World;
        int runtimes = w.World.RuntimeErrorCount;
        var puddle = Spill(b);
        var beaker = b.Hold(loc => Dm.@new<obj_item_reagent_containers_cup_beaker>(loc));
        Use(b, puddle);
        using (w.World.Enter())
        {
            Assert.Equal(20, Holder(beaker).total_volume, 1);
            Assert.IsType<turf_open_floor_iron>(Tile);
        }

        puddle = Spill(b);
        var mop = b.Hold(loc => Dm.@new<obj_item_mop>(loc));
        using (w.World.Enter())
            Waiting.NoSleep(Holder(mop).add_reagent(typeof(datum_reagent_water), 10));
        Use(b, puddle);
        w.Run(5 * Second); // the mop's do_after
        using (w.World.Enter())
        {
            Assert.NotNull(puddle.gc_destroyed);
            Assert.IsType<turf_open_floor_iron>(Tile);
        }
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    // T8: the floor pried from under the puddle, does a barefoot step still take DV958's touch?
    [Fact]
    public void A_barefoot_step_after_the_floor_is_pried_still_touches_the_puddle()
    {
        var b = Bench(953);
        using var w = b.World;
        var puddle = Spill(b);
        b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        Use(b, puddle);
        using (w.World.Enter())
        {
            Assert.True(Plating, Tile.type.ToString());
            Waiting.NoSleep(b.Me.drop_all_held_items());
            if (b.Me.shoes != null)
                Waiting.NoSleep(b.Me.dropItemToGround(b.Me.shoes));
            Waiting.NoSleep(b.Me.forceMove(Tile));
        }
        w.Run(Second);
        using (w.World.Enter())
            Assert.Equal(20 - obj_effect_decal_cleanable_mixed_spill.Touch, Holder(puddle).total_volume, 1);
    }

    // A powder pile of <paramref name="units"/> u of sugar on the bench's floor, then combat mode off for the tool clicks
    private static obj_effect_decal_cleanable_powder_pile Heap(FloorPuddleGameplayTests.Bench b, float units)
    {
        obj_effect_decal_cleanable_powder_pile pile;
        using (b.World.World.Enter())
        {
            var source = Dm.@new<datum_reagents>(units);
            Waiting.NoSleep(source.add_reagent(typeof(datum_reagent_consumable_sugar), units));
            Waiting.NoSleep(PowderPile.Receive(Tile, source, null));
            pile = PowderPile.On(Tile);
            b.Me.set_combat_mode(Dm.FALSE);
        }
        b.World.Run(Second);
        return pile;
    }

    [Fact]
    public void An_item_above_a_full_pile_still_gets_its_own_hover_and_examine()
    {
        var b = Bench(8395);
        using var w = b.World;
        var pile = Heap(b, 120);
        b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        obj_item_wrench wrench;
        using (w.World.Enter())
            wrench = Dm.@new<obj_item_wrench>(Tile);
        w.Run(Second);
        var hints = new List<ContextHintsMessage>();
        var chat = new List<ServerText>();
        b.Player.Client.ContextHintsReceived += hints.Add;
        b.Player.Client.ServerTextReceived += chat.Add;
        Assert.True(b.Player.Session.Hover(On(wrench), w.Now));
        w.Run(Second);
        Assert.Contains(hints, h => h.Target == wrench.dm_id && !string.IsNullOrEmpty(h.Name));
        Assert.True(b.Player.Session.Click(On(wrench), ClickButton.Left, ClickModifiers.Shift));
        w.Run(Second);
        Assert.Contains(chat, t => t.Html.Contains("wrench", StringComparison.OrdinalIgnoreCase));
        using (w.World.Enter())
            Assert.Equal(120, Holder(pile).total_volume, 1);
    }

    // DV983 (PF6 G3): a crowbar reaches through a 20 u sugar pile to pry the floor; the pile keeps its sugar.
    [Fact]
    public void PF6_G3_a_crowbar_pries_the_floor_under_a_small_powder_pile()
    {
        var b = Bench(8393);
        using var w = b.World;
        int runtimes = w.World.RuntimeErrorCount;
        var pile = Heap(b, 20);
        b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        Use(b, pile);
        using (w.World.Enter())
        {
            _output.WriteLine($"PF6 G3: floor {Tile.type.Name}; pile {Holder(pile).total_volume} u");
            Assert.True(Plating, Tile.type.ToString());
            Assert.Same(pile, PowderPile.On(Tile));
            Assert.Equal(20, Holder(pile).total_volume, 1);
        }
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_ordinary_dry_pour_adds_to_the_existing_full_pile(bool staleTurfTarget)
    {
        var b = Bench(8396);
        using var w = b.World;
        int runtimes = w.World.RuntimeErrorCount;
        var pile = Heap(b, 120);
        using (w.World.Enter())
            b.Me.set_combat_mode(Dm.TRUE);
        var cup = b.Beaker((typeof(datum_reagent_consumable_blackpepper), 20));
        var session = b.Player.Session;
        var replica = session.Replica;
        var scene = Scene(replica, pile);
        var corner = PickFixture.RayTo(10, 10, 20 + 0.5 / 16, 18 + 0.5 / 16, 0);
        var aim = ClickTarget.Of(scene.SpillTarget(scene.Pick(corner, 0), corner, 0, replica, ClickButton.Right, ClickModifiers.None, false));
        Assert.Equal((pile.dm_id, (byte)1, (byte)1), (aim.Id, aim.IconX, aim.IconY));
        b.Splash(staleTurfTarget ? b.Tile : aim);
        using (w.World.Enter())
        {
            Assert.Same(pile, PowderPile.On(Tile));
            Assert.Equal(140, Holder(pile).total_volume, 1);
            Assert.Equal(0, Holder(cup).total_volume, 1);
            Assert.Null(FloorPuddle.On(Tile));
            Assert.IsType<turf_open_floor_iron>(Tile);
        }
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    // DV983 (PF6 G4): a 120 u pile covers its tile and keeps the crowbar's click; scooped down to 90 u, the crowbar reaches the floor again.
    [Fact]
    public void PF6_G4_a_full_powder_pile_keeps_the_crowbar_until_it_is_scooped_below_full()
    {
        var b = Bench(8394);
        using var w = b.World;
        int runtimes = w.World.RuntimeErrorCount;
        var pile = Heap(b, 120);
        b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        Use(b, pile); // a pixel in the flour itself
        var session = b.Player.Session;
        var scene = Scene(session.Replica, pile);
        int clearPixels = 0;
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            // Sample every pixel centre of the pinned flour frame from directly above.
            var ray = new PickRay(20 + (x + 0.5) / 16, 18 + (y + 0.5) / 16, 1.3, 1, 0, 0, -1, 4);
            PickHit hit = scene.SpillTarget(scene.Pick(ray, 0), ray, 0, session.Replica, ClickButton.Left, ClickModifiers.None, false);
            Assert.Equal(pile.dm_id, hit.Id);
            if (!scene.LastShape.TryHit(ray, ray.MaxMetres, out _, out _, out _, out _, out _, out _)) clearPixels++;
        }
        _output.WriteLine($"Full pile blocked all 1024 tile pixels, including {clearPixels} transparent flour pixels.");
        Assert.InRange(clearPixels, 1, 1023);
        // An ordinary adjacent player's aim and hover/click at the first transparent corner, icon (1,1).
        PickRay corner = PickFixture.RayTo(10, 10, 20 + 0.5 / 16, 18 + 0.5 / 16, 0);
        ClickTarget Corner() => ClickTarget.Of(scene.SpillTarget(scene.Pick(corner, 0), corner, 0, session.Replica, ClickButton.Left, ClickModifiers.None, false));
        var full = Corner();
        Assert.Equal((pile.dm_id, (byte)1, (byte)1), (full.Id, full.IconX, full.IconY));
        var hints = new List<ContextHintsMessage>();
        b.Player.Client.ContextHintsReceived += hints.Add;
        Assert.True(session.Hover(full, w.Now));
        w.Run(Second);
        Assert.Contains(hints, h => h.TargetKind == TargetKind.Entity && h.Target == pile.dm_id && !string.IsNullOrEmpty(h.Name));
        Assert.True(session.Click(full, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        using (w.World.Enter())
        {
            _output.WriteLine($"PF6 G4: 120 u pile, crowbar: floor {Tile.type.Name}; pile {Holder(pile).total_volume} u");
            Assert.IsType<turf_open_floor_iron>(Tile);
            Assert.Equal(120, Holder(pile).total_volume, 1);
        }
        var beaker = b.Hold(loc =>
        {
            var cup = Dm.@new<obj_item_reagent_containers_cup_beaker>(loc);
            Holder(cup).maximum_volume = 30; // a scoop of 30 u
            return cup;
        });
        w.Run(Second);
        scene = Scene(session.Replica, pile);
        var scoop = Corner();
        Assert.Equal((pile.dm_id, (byte)1, (byte)1), (scoop.Id, scoop.IconX, scoop.IconY));
        Assert.True(session.Click(scoop, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        using (w.World.Enter())
        {
            Assert.Equal(30, Holder(beaker).total_volume, 1);
            Assert.Equal(90, Holder(pile).total_volume, 1);
        }
        b.Hold(loc => Dm.@new<obj_item_crowbar>(loc));
        w.Run(Second);
        scene = Scene(session.Replica, pile);
        var exposed = Corner();
        Assert.Equal((TargetKind.Turf, 11, 10, 1), (exposed.Kind, exposed.X, exposed.Y, exposed.Z));
        hints.Clear();
        Assert.True(session.Hover(exposed, w.Now));
        w.Run(Second);
        var floorHint = Assert.Single(hints, h => KeyChips.AnswerFor(h, exposed) != null);
        string mapName = KeyChips.TurfName(session.Replica.TurfTypeAt(exposed.X, exposed.Y, exposed.Z), KeyChips.ServerName(floorHint));
        Assert.Equal("floor (floor/iron)", KeyChips.PromptName(floorHint, realServer: true, mapName));
        Assert.True(session.Click(exposed, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        using (w.World.Enter())
        {
            _output.WriteLine($"PF6 G4: scooped {Holder(beaker).total_volume} u; pile {Holder(pile).total_volume} u; crowbar again: floor {Tile.type.Name}");
            Assert.True(Plating, Tile.type.ToString());
        }
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
