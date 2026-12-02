using System.IO;
using System.Text.Json;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.M5.FurnitureTests;

namespace Anomaly.Core.Tests.Silicons;

/// <summary>
/// tg's exosuit construction (datums/components/construction.dm, mecha_construction_paths.dm): the limbs go on a chassis in any
/// order (each shows as an overlay), then the frame takes its tools, boards, stock parts and plating step by step, each step with its
/// own sprite from mech_construction.dmi and the tool's sound; a step can be undone with its back key, which gives back what it
/// took; the last step turns the chassis into the exosuit, fitted with the parts it was given and marked as built by the crew
/// (TRAIT_MECHA_CREATED_NORMALLY, which the exosuit scanning experiment checks, random_scanning.dm:33).
/// </summary>
public class MechConstructionTests
{
    private const int Second = 20;
    private const int X = 5, Y = 4;

    private static bool Heard(AudioRoom r, string file) => r.Sounds.Heard.Any(h => h.File == file);

    private static string IconState(AudioRoom r, atom a) => r.In(() => Dm.str(a.icon_state));

    private static List<string> Overlays(AudioRoom r, atom a) => r.In(() => Dm.each(a.overlays).Select(o => o switch
    {
        string t => t,
        mutable_appearance m => m.icon_state,
        DmAppearance d => d.icon_state,
        _ => null,
    }).Where(s => s != null).ToList());

    // the step's key in Bob's hand, then a click on the chassis
    private static void Use<T>(AudioRoom r, mob_living_carbon_human bob, atom chassis, float? amount = null) where T : obj_item
    {
        Hold<T>(r, bob, amount);
        Click(r, bob, chassis, Left, 1);
    }

    private static float Index(AudioRoom r, obj_item_mecha_parts_chassis chassis)
        => r.In(() => Dm.num(chassis.GetComponent(typeof(datum_component_construction_mecha)) is datum_component_construction_mecha c ? c.index : -1));

    // the states mech_construction.dmi holds (the converted sheet's index)
    private static HashSet<string> ConstructionStates()
    {
        string dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "godot", "assets", "tg")))
            dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "godot", "assets", "tg", "icons", "mob", "rideables", "mech_construction.json")));
        return doc.RootElement.GetProperty("states").EnumerateArray().Select(s => s.GetProperty("name").GetString()).ToHashSet();
    }

    private static obj_item_mecha_parts_chassis_ripley RipleyFrame(AudioRoom r, mob_living_carbon_human bob)
    {
        var chassis = Place<obj_item_mecha_parts_chassis_ripley>(r, X, Y);
        r.Step(Second);
        Use<obj_item_mecha_parts_part_ripley_torso>(r, bob, chassis);
        Use<obj_item_mecha_parts_part_ripley_left_arm>(r, bob, chassis);
        Use<obj_item_mecha_parts_part_ripley_right_arm>(r, bob, chassis);
        Use<obj_item_mecha_parts_part_ripley_left_leg>(r, bob, chassis);
        Use<obj_item_mecha_parts_part_ripley_right_leg>(r, bob, chassis);
        return chassis;
    }

    [Fact]
    public void TheRipleysLimbsGoOnInAnyOrderAndShowAsOverlaysThenTheFrameStands()
    {
        var (r, bob) = Room(16706);
        var chassis = Place<obj_item_mecha_parts_chassis_ripley>(r, X, Y);
        r.Step(Second);
        r.In(() =>
        {
            Assert.False(InertSeam.IsInert(chassis));
            Assert.NotNull(chassis.GetComponent(typeof(datum_component_construction_unordered_mecha_chassis_ripley)));
            Assert.Equal("backbone", Dm.str(chassis.icon_state));
        });

        // a part of another exosuit does not fit
        var stray = Use2<obj_item_mecha_parts_part_gygax_torso>(r, bob, chassis);
        Assert.False(r.In(() => QDELETED(stray)));
        Assert.Empty(Overlays(r, chassis));

        // the legs first, the torso last: each part is taken and drawn on the chassis
        Use<obj_item_mecha_parts_part_ripley_right_leg>(r, bob, chassis);
        Assert.Contains("ripley_r_leg+o", Overlays(r, chassis));
        Use<obj_item_mecha_parts_part_ripley_left_leg>(r, bob, chassis);
        Use<obj_item_mecha_parts_part_ripley_left_arm>(r, bob, chassis);
        Use<obj_item_mecha_parts_part_ripley_right_arm>(r, bob, chassis);
        Assert.Equal(new[] { "ripley_l_arm+o", "ripley_l_leg+o", "ripley_r_arm+o", "ripley_r_leg+o" }, Overlays(r, chassis).OrderBy(s => s));
        Assert.False(r.In(() => Dm.truthy(chassis.density)));
        Use<obj_item_mecha_parts_part_ripley_torso>(r, bob, chassis);

        // the frame now stands on its own sprite sheet and takes the construction steps
        r.In(() =>
        {
            Assert.Null(chassis.GetComponent(typeof(datum_component_construction_unordered_mecha_chassis_ripley)));
            Assert.NotNull(chassis.GetComponent(typeof(datum_component_construction_mecha_ripley)));
            Assert.Equal("icons/mob/rideables/mech_construction.dmi", Dm.str(chassis.icon));
            Assert.Equal("ripley0", Dm.str(chassis.icon_state));
            Assert.True(Dm.truthy(chassis.density));
            Assert.Empty(Dm.each(chassis.overlays));
            var examine = Dm.each((DmList)Waiting.NoSleep(chassis.examine(bob))).Select(Dm.str).ToList();
            Assert.Contains("The hydraulic systems can be connected with a <b>wrench</b>.", examine);
        });
        Assert.Empty(r.Room.RuntimeText);
    }

    // the item in Bob's hand clicked on the chassis, returned
    private static T Use2<T>(AudioRoom r, mob_living_carbon_human bob, atom chassis) where T : obj_item
    {
        T item = Hold<T>(r, bob);
        Click(r, bob, chassis, Left, 1);
        return item;
    }

    [Fact]
    public void ARipleyIsBuiltStepByStepWithItsSpritesAndSoundsAndAStepUndoneGivesItsBoardBack()
    {
        var (r, bob) = Room(16707);
        var chassis = RipleyFrame(r, bob);
        HashSet<string> states = ConstructionStates();
        var seen = new List<string> { IconState(r, chassis) };
        void Step<T>(float? amount = null) where T : obj_item
        {
            Use<T>(r, bob, chassis, amount);
            seen.Add(IconState(r, chassis));
        }

        // the frame: the hydraulics and the wiring
        Step<obj_item_wrench>();
        Assert.True(Heard(r, "sound/items/tools/ratchet.ogg"), r.Sounds.Dump());
        Assert.Equal("ripley1", IconState(r, chassis));
        // the wrench is the second step's back key: the hydraulics come apart again
        Step<obj_item_wrench>();
        Assert.Equal(1f, Index(r, chassis));
        Assert.Equal("ripley0", IconState(r, chassis));
        Step<obj_item_wrench>();
        Step<obj_item_screwdriver>();
        Step<obj_item_stack_cable_coil>(5);
        Step<obj_item_wirecutters>();
        Assert.Equal("ripley4", IconState(r, chassis));

        // the boards: the central board goes in, the crowbar takes it back out onto the floor, and it goes in again
        Step<obj_item_circuitboard_mecha_ripley_main>();
        Assert.Empty(On<obj_item_circuitboard_mecha_ripley_main>(r, X, Y));
        Step<obj_item_crowbar>();
        Assert.Equal(5f, Index(r, chassis));
        var board = On<obj_item_circuitboard_mecha_ripley_main>(r, X, Y).Single();
        Hand(r, bob, board);
        Click(r, bob, chassis, Left, 1);
        Assert.True(r.In(() => QDELETED(board)));
        Step<obj_item_screwdriver>();
        Step<obj_item_circuitboard_mecha_ripley_peripherals>();
        Step<obj_item_screwdriver>();

        // the stock parts stay inside the frame
        Step<obj_item_stock_parts_scanning_module>();
        Step<obj_item_screwdriver>();
        Step<obj_item_stock_parts_capacitor>();
        Step<obj_item_screwdriver>();
        Step<obj_item_stock_parts_servo>();
        Step<obj_item_screwdriver>();
        var cell = Hold<obj_item_stock_parts_power_store_cell_high>(r, bob);
        Click(r, bob, chassis, Left, 1);
        seen.Add(IconState(r, chassis));
        Assert.Same(chassis, r.In(() => cell.loc));
        Step<obj_item_screwdriver>();

        // the plating: five iron sheets, the wrench, the welder, ten rods for the cockpit, the welder
        Step<obj_item_stack_sheet_iron>(5);
        Step<obj_item_wrench>();
        Step<obj_item_weldingtool>();
        Assert.True(Heard(r, "sound/items/tools/welder.ogg") || Heard(r, "sound/items/tools/welder2.ogg"), r.Sounds.Dump());
        Step<obj_item_stack_rods>(10);
        Assert.Equal("ripley20", IconState(r, chassis));
        Assert.Empty(r.Room.RuntimeText);
        Use<obj_item_weldingtool>(r, bob, chassis);

        // the last weld makes the exosuit where the chassis stood, with the parts it was given
        Assert.True(r.In(() => QDELETED(chassis)));
        var mech = r.In(() => Dm.each_cast<atom>(locate(X, Y, 1).contents).OfType<obj_vehicle_sealed_mecha_ripley>().Single());
        r.In(() =>
        {
            Assert.IsType<obj_vehicle_sealed_mecha_ripley>(mech);
            Assert.Same(cell, mech.cell);
            Assert.Same(mech, cell.loc);
            Assert.NotNull(mech.scanmod);
            Assert.NotNull(mech.capacitor);
            Assert.NotNull(mech.servo);
            Assert.Same(mech, mech.servo.loc);
            Assert.True(HAS_TRAIT(mech, TRAIT_MECHA_CREATED_NORMALLY), "a built exosuit is marked as the crew's");
        });
        Assert.False(r.In(() => HAS_TRAIT(Dm.@new<obj_vehicle_sealed_mecha_ripley>(locate(X + 2, Y, 1)), TRAIT_MECHA_CREATED_NORMALLY)),
            "a spawned exosuit is not");

        // every step drew one of tg's sprites, ripley0 to ripley20 in order
        var expected = Enumerable.Range(0, 21).Select(i => "ripley" + i).ToList();
        Assert.Equal(expected, seen.Distinct().ToList());
        Assert.All(expected, s => Assert.Contains(s, states));
        Assert.Empty(r.Room.RuntimeText);
    }

    // puts the item in Bob's active hand (his other items are deleted)
    private static void Hand(AudioRoom r, mob_living_carbon_human bob, obj_item item) => r.In(() =>
    {
        foreach (object held in Dm.each(bob.held_items.Copy()))
            if (held is obj_item old && old != item)
                qdel(old);
        Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_active_hand(item))), "the item reaches the hand");
    });

    [Fact]
    public void TheHonkersFrameHonksAtEveryHornAndGygaxsTakesItsWeaponBoard()
    {
        var (r, bob) = Room(16708);
        var honker = Place<obj_item_mecha_parts_chassis>(r, X, Y);
        var gygax = Place<obj_item_mecha_parts_chassis>(r, X, Y + 1); // beside Bob too
        r.In(() =>
        {
            Waiting.NoSleep(honker.AddComponent(typeof(datum_component_construction_mecha_honker)));
            Waiting.NoSleep(gygax.AddComponent(typeof(datum_component_construction_mecha_gygax)));
        });
        r.Step(Second);
        r.In(() =>
        {
            Assert.Equal("icons/mob/rideables/mech_construct.dmi", Dm.str(honker.icon));
            Assert.Equal("honker_chassis", Dm.str(honker.icon_state));
            Assert.Equal("gygax0", Dm.str(gygax.icon_state));
        });

        Use<obj_item_bikehorn>(r, bob, honker);
        Assert.True(Heard(r, "sound/items/bikehorn.ogg"), r.Sounds.Dump());
        Assert.Equal(2f, r.In(() => Dm.num((honker.GetComponent(typeof(datum_component_construction_mecha_honker)) as datum_component_construction_mecha_honker).index)));
        var board = Use2<obj_item_circuitboard_mecha_honker_main>(r, bob, honker);
        Assert.True(r.In(() => QDELETED(board)));

        // the Gygax's frame: wired, boarded, then the weapon board (the combat exosuits' extra steps)
        Use<obj_item_wrench>(r, bob, gygax);
        Use<obj_item_screwdriver>(r, bob, gygax);
        Use<obj_item_stack_cable_coil>(r, bob, gygax, 5);
        Use<obj_item_wirecutters>(r, bob, gygax);
        Use<obj_item_circuitboard_mecha_gygax_main>(r, bob, gygax);
        Use<obj_item_screwdriver>(r, bob, gygax);
        Use<obj_item_circuitboard_mecha_gygax_peripherals>(r, bob, gygax);
        Use<obj_item_screwdriver>(r, bob, gygax);
        Use<obj_item_circuitboard_mecha_gygax_targeting>(r, bob, gygax);
        r.In(() =>
        {
            Assert.Equal("gygax9", Dm.str(gygax.icon_state));
            var examine = Dm.each((DmList)Waiting.NoSleep(gygax.examine(bob))).Select(Dm.str).ToList();
            Assert.Contains("Weapon control module is installed, and can be <b>screwed</b> into place.", examine);
        });
        Assert.Empty(r.Room.RuntimeText);
    }

    public static IEnumerable<object[]> Chassis() => new[]
    {
        typeof(obj_item_mecha_parts_chassis_ripley), typeof(obj_item_mecha_parts_chassis_gygax), typeof(obj_item_mecha_parts_chassis_clarke),
        typeof(obj_item_mecha_parts_chassis_honker), typeof(obj_item_mecha_parts_chassis_durand), typeof(obj_item_mecha_parts_chassis_phazon),
        typeof(obj_item_mecha_parts_chassis_savannah_ivanov), typeof(obj_item_mecha_parts_chassis_odysseus),
    }.Select(t => new object[] { t });

    // every chassis and both of its construction components are made, start on their first step and are destroyed cleanly
    [Theory]
    [MemberData(nameof(Chassis))]
    public void EveryChassisAndItsConstructionAreMadeAndDestroyed(Type type)
    {
        var (r, _) = Room(16709);
        r.In(() =>
        {
            var chassis = (obj_item_mecha_parts_chassis)Dm.@new(type, locate(X, Y, 1));
            var unordered = chassis.GetComponent(chassis.construct_type) as datum_component_construction_unordered_mecha_chassis;
            Assert.NotNull(unordered);
            Assert.False(InertSeam.IsInertType(unordered.GetType()));
            Type pathType = unordered.result;
            Waiting.NoSleep(unordered.spawn_result());
            var path = chassis.GetComponent(pathType) as datum_component_construction_mecha;
            Assert.NotNull(path);
            Assert.False(InertSeam.IsInertType(path.GetType()));
            Assert.Null(chassis.GetComponent(chassis.construct_type));
            Assert.Equal(1f, Dm.num(path.index));
            Assert.True(path.steps.len > 10);
            Assert.True(Dm.truthy(path.desc));
            if (path is not datum_component_construction_mecha_honker)
                Assert.Equal(Dm.str(path.base_icon) + "0", Dm.str(chassis.icon_state));
            qdel(chassis);
            Assert.True(QDELETED(path));
        });
        r.Step(Second);
        Assert.Empty(r.Room.RuntimeText);
    }
}
