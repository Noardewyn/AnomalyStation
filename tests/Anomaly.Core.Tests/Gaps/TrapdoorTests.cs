using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The trapdoor (tg's datums/components/trapdoor.dm): a remote with a trapdoor controller links to a trapdoor four tiles off, drops
/// it open to the level below and lets it shut again by itself, unless its autoclose is off; a lattice on the hole jams it; a mapped
/// trapdoor placer hides its trapdoor (no border, no examine hint).
/// </summary>
public class TrapdoorTests
{
    private const int Ty = 4;
    private const int Tx = 6;

    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, Ty, "Bob");
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T thing = r.In(() => Dm.@new<T>(who.loc));
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(who.put_in_active_hand(thing)))));
        return thing;
    }

    // An iron floor over plating at (Tx, Ty), as a station's floor is stacked.
    private static turf Floor(AudioRoom r)
    {
        r.In(() => Waiting.NoSleep(((turf)locate(Tx, Ty, 1)).ChangeTurf(typeof(turf_open_floor_iron), Dm.list(typeof(turf_baseturf_bottom), typeof(turf_open_floor_plating)))));
        r.Step(2);
        return r.In(() => (turf)locate(Tx, Ty, 1));
    }

    private static turf Here(AudioRoom r) => r.In(() => (turf)locate(Tx, Ty, 1));

    private static bool HasTrapdoor(AudioRoom r) => r.In(() => Here(r).GetComponent(typeof(datum_component_trapdoor)) != null);

    private static List<string> Overlays(AudioRoom r, atom a) => r.In(() => Dm.each(a.overlays).Select(o => o is IDmAppearance x ? x.icon_state : Dm.str(o)).ToList());

    private static bool Heard(AudioRoom r, string file) => r.Sounds.Heard.Any(h => h.File == file);

    [Fact]
    public void ARemoteLinksAndTheTrapdoorDropsOpenThenShutsByItself()
    {
        var (r, feed, bob) = Room(16913);
        turf floor = Floor(r);
        r.In(() => Waiting.NoSleep(floor.AddComponent(typeof(datum_component_trapdoor))));
        r.Step(2);
        Assert.True(HasTrapdoor(r));
        Assert.Contains("border_black", Overlays(r, floor));
        Assert.NotNull(r.In(() => floor.depth_to_find_baseturf(typeof(turf_baseturf_skipover_trapdoor))));
        var seen = r.In(() => Waiting.NoSleep(floor.examine(bob)) as DmList);
        Assert.Contains(r.In(() => Dm.each(seen).Select(o => Dm.str(o)).ToList()), line => line.Contains("pulse with a <b>multitool</b>", StringComparison.Ordinal));

        var remote = Hold<obj_item_trapdoor_remote_preloaded>(r, bob);
        Assert.NotNull(r.In(() => remote.internals));

        // the first use links the controller to the trapdoor three tiles off
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.Step(2);
        Assert.Equal(1f, r.In(() => Dm.num(remote.internals.linked)));
        Assert.True(Heard(r, "sound/machines/chime.ogg"), "the link's chime");
        Assert.True(feed.Any("linked 1 trapdoors"), "the link's balloon");
        Assert.False(r.In(() => isgroundlessturf(Here(r))), "linking does not open it");

        // the second drops it open: the floor goes, down to what lies under its plating
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.Step(2);
        Assert.True(r.In(() => isgroundlessturf(Here(r))), "the trapdoor swings open");
        Assert.True(HasTrapdoor(r), "the open hole keeps the trapdoor");
        Assert.True(Heard(r, "sound/machines/trapdoor/trapdoor_open.ogg"));
        Assert.True(Heard(r, "sound/machines/terminal/terminal_prompt_confirm.ogg"));
        Assert.Equal("trapdoor_pressed", r.In(() => remote.icon_state));

        // five seconds on it shuts by itself, back to the iron floor with its border
        r.Step(6 * Second);
        turf shut = Here(r);
        Assert.IsType<turf_open_floor_iron>(shut);
        Assert.True(HasTrapdoor(r));
        Assert.Contains("border_black", Overlays(r, shut));
        Assert.True(Heard(r, "sound/machines/trapdoor/trapdoor_shut.ogg"));
        Assert.Equal("trapdoor_remote", r.In(() => remote.icon_state));

        // and it opens again on the next press
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.Step(2);
        Assert.True(r.In(() => isgroundlessturf(Here(r))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void WithAutocloseOffItStaysOpenAndALatticeJamsIt()
    {
        var (r, feed, bob) = Room(16914);
        turf floor = Floor(r);
        r.In(() => Waiting.NoSleep(floor.AddComponent(typeof(datum_component_trapdoor))));
        var remote = Hold<obj_item_trapdoor_remote_preloaded>(r, bob);
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.Step(2);

        r.In(() => Waiting.NoSleep(remote.item_ctrl_click(bob)));
        Assert.False(r.In(() => Dm.truthy(remote.internals.autoclose)));
        Assert.True(feed.Any("autoclose disabled"));

        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.Step(10 * Second);
        Assert.True(r.In(() => isgroundlessturf(Here(r))), "it stays open with autoclose off");

        var lattice = r.In(() => Dm.@new<obj_structure_lattice>(Here(r)));
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.Step(2);
        Assert.True(r.In(() => isgroundlessturf(Here(r))), "the lattice jams it");
        Assert.True(feed.Any("is jammed by"));

        r.In(() => qdel(lattice));
        r.Step(3 * Second);
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.Step(2);
        Assert.IsType<turf_open_floor_iron>(Here(r));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMappedPlacerHidesItsTrapdoorAndAnUnlinkedRemoteFindsNone()
    {
        var (r, feed, bob) = Room(16915);
        turf floor = Floor(r);
        r.In(() => Dm.@new<obj_effect_mapping_helpers_trapdoor_placer>(floor));
        r.Step(2);
        Assert.True(HasTrapdoor(r));
        Assert.DoesNotContain("border_black", Overlays(r, Here(r)));
        var seen = r.In(() => Waiting.NoSleep(Here(r).examine(bob)) as DmList);
        Assert.DoesNotContain(r.In(() => Dm.each(seen).Select(o => Dm.str(o)).ToList()), line => line.Contains("multitool", StringComparison.Ordinal));
        Assert.Empty(r.In(() => Dm.each<obj_effect_mapping_helpers_trapdoor_placer>(Here(r).contents).ToList()));

        // the placer's trapdoor links like any; a remote with no controller does nothing
        var empty = Hold<obj_item_trapdoor_remote>(r, bob);
        r.In(() => Waiting.NoSleep(empty.attack_self(bob)));
        Assert.True(feed.Any("no device!"));
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(empty)));

        // a controller too far off fails to link, and its search waits ten seconds
        var remote = Hold<obj_item_trapdoor_remote_preloaded>(r, bob);
        r.In(() => Waiting.NoSleep(Here(r).ChangeTurf(typeof(turf_open_floor_iron), Dm.list(typeof(turf_baseturf_bottom), typeof(turf_open_floor_plating)))));
        r.Step(2);
        Assert.False(HasTrapdoor(r), "a floor changed by other means breaks the trapdoor");
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.Step(2);
        Assert.Equal(0f, r.In(() => Dm.num(remote.internals.linked)));
        Assert.True(Heard(r, "sound/machines/buzz/buzz-sigh.ogg"));
        Assert.True(feed.Any("link failed!"));
        r.AssertNoRuntimes();
    }
}

/// <summary>
/// The machines' small leftovers: the flasher button flashes the mounted flashers of its id, a machine remote keeps the window of the
/// machine it controls open at any range, and a bluespace crystal jammed into a weak laser pointer blinks the user or the pointer away.
/// </summary>
public class MachineButtonLeftoverTests
{
    private const int Ty = 4;

    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, Ty, "Bob");
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Mapped<T>(AudioRoom r, int x, int y, DmList edits) where T : atom => r.In(() =>
    {
        float previous = SSatoms.initialized;
        SSatoms.initialized = INITIALIZATION_INNEW_MAPLOAD;
        world.preloader_setup(edits, typeof(T));
        T made = Dm.@new<T>(locate(x, y, 1));
        SSatoms.initialized = previous;
        return made;
    });

    [Fact]
    public void TheFlasherButtonFlashesOnlyTheFlashersOfItsId()
    {
        var (r, _, _) = Room(16917);
        var mine = Mapped<obj_machinery_flasher>(r, 8, 5, Dm.list(Dm.kv("id", "Cell 1")));
        var other = Mapped<obj_machinery_flasher>(r, 10, 5, Dm.list(Dm.kv("id", "Cell 2")));
        r.Step(2);
        var controller = r.In(() => Dm.@new<obj_item_assembly_control_flasher>(locate(3, Ty, 1)));
        r.In(() => controller.id = "Cell 1");

        r.In(() => Waiting.NoSleep(controller.activate(null)));
        r.Step(2);
        Assert.Single(r.Sounds.Heard, h => h.File == "sound/items/weapons/flash.ogg");
        Assert.True(r.In(() => mine.flash_cooldown > 0), "the flasher of the button's id flashes");
        Assert.Equal(0f, r.In(() => other.flash_cooldown));
        Assert.True(r.In(() => Dm.truthy(controller.cooldown)));

        r.Step(6 * Second);
        Assert.False(r.In(() => Dm.truthy(controller.cooldown)), "the button is ready again after five seconds");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMachineRemoteKeepsItsMachinesWindowOpenAtAnyRange()
    {
        var (r, _, bob) = Room(16918);
        var machine = r.In(() => Dm.@new<obj_machinery_flasher>(locate(11, Ty, 1)));
        r.Step(2);
        Assert.Equal((float)UI_CLOSE, r.In(() => Dm.num(bob.shared_living_ui_distance(machine))));

        var remote = r.In(() => Dm.@new<obj_item_machine_remote>(bob.loc));
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_active_hand(remote)))));
        Assert.Equal((float)UI_CLOSE, r.In(() => Dm.num(bob.shared_living_ui_distance(machine))));
        r.In(() => remote.controlling_machine_or_bot = machine);
        Assert.Equal((float)UI_INTERACTIVE, r.In(() => Dm.num(bob.shared_living_ui_distance(machine))));
    }

    [Fact]
    public void ACrystalJammedIntoAWeakPointerBlinksSomethingAway()
    {
        var (r, feed, bob) = Room(16919);
        var pointer = r.In(() => Dm.@new<obj_item_laser_pointer>(bob.loc));
        var crystals = r.In(() => Dm.@new<obj_item_stack_ore_bluespace_crystal>(bob.loc, 3));
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_active_hand(crystals)))));
        Assert.Equal(1f, r.In(() => pointer.diode.rating));

        r.In(() => Waiting.Detach(pointer.item_interaction(bob, crystals)));
        r.Step(3 * Second);
        Assert.True(feed.Any("too hard"), "the bad fit's warning");
        Assert.True(r.Sounds.Heard.Any(h => h.File == "sound/effects/phasein.ogg"), "the blink's sound");
        Assert.Equal(2f, r.In(() => crystals.amount));
        Assert.Null(r.In(() => pointer.crystal_lens));
        r.AssertNoRuntimes();
    }
}
