using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tests.Tg.M3Maps.T2;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.TurfElements;

/// <summary>
/// The structures' elements: elevation (elevation.dm) on the tables, racks, crates, safes, canisters and tanks with the traits it
/// gives (what lava, foam and swimming read), the offset kept at zero on a solid tile where the client stands a climber on the
/// model (DV818) and drawn elsewhere; the tables' turf traits (give_turf_traits.dm) and their removal by a flip; the soapbox
/// crate's loud speech; the indestructible mainframe's blocked tools; the shove into a locker and the knock that unlocks closets
/// and airlocks; the loot crate's maintenance loot; the spraycan's slapcrafting; the shuttle ceiling a plated shuttle tile asks for.
/// </summary>
public class StructureElementTests
{
    private static AudioRoom Room(ulong seed)
    {
        var r = new AudioRoom(12, 10, seed: seed);
        r.In(() => (get_area(locate(5, 5, 1)) as area).requires_power = FALSE);
        r.Step(2);
        return r;
    }

    private static float ElevationLift(mob_living who)
    {
        DmList z = who.offsets?[PIXEL_Z_OFFSET] as DmList;
        float lift = 0;
        foreach (object key in Dm.each(z))
            if (key is string s && s.StartsWith("elevation_", StringComparison.Ordinal))
                lift += Dm.num(z[key]);
        return lift;
    }

    [Fact]
    public void ATableElevatesItsTileAndGivesItsTraitsUntilItIsFlipped()
    {
        var r = Room(15611);
        var table = r.In(() => Dm.@new<obj_structure_table>(locate(5, 5, 1)));
        var bob = r.Dummy(5, 5);
        r.In(() =>
        {
            turf tile = locate(5, 5, 1);
            Assert.True(HAS_TRAIT(tile, TRAIT_ELEVATED_TURF));
            Assert.True(HAS_TRAIT(tile, TRAIT_TURF_IGNORE_SLOWDOWN));
            Assert.True(HAS_TRAIT(tile, TRAIT_TURF_IGNORE_SLIPPERY));
            Assert.True(HAS_TRAIT(tile, TRAIT_IMMERSE_STOPPED));
            Assert.True(HAS_TRAIT(bob, TRAIT_MOB_ELEVATED));
            // DEVIATION(DV818): on the table's solid tile the client stands him on its top; the offset stays at zero
            Assert.Equal(0f, ElevationLift(bob));
            Waiting.NoSleep(bob.forceMove(locate(6, 5, 1)));
            Assert.False(HAS_TRAIT(bob, TRAIT_MOB_ELEVATED));
            Waiting.NoSleep(table.flip_table(EAST));
            Assert.False(HAS_TRAIT(tile, TRAIT_ELEVATED_TURF));
            Assert.False(HAS_TRAIT(tile, TRAIT_TURF_IGNORE_SLOWDOWN));
            Waiting.NoSleep(table.unflip_table());
            Assert.True(HAS_TRAIT(tile, TRAIT_ELEVATED_TURF));
            Assert.True(HAS_TRAIT(tile, TRAIT_TURF_IGNORE_SLIPPERY));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheOtherStructuresElevateTheirTilesAndAGlassTableIsAvoided()
    {
        var r = Room(15612);
        r.In(() =>
        {
            Dm.@new<obj_structure_rack>(locate(3, 3, 1));
            Dm.@new<obj_structure_safe>(locate(4, 3, 1));
            Dm.@new<obj_machinery_portable_atmospherics_canister>(locate(5, 3, 1));
            Dm.@new<obj_structure_reagent_dispensers_watertank>(locate(6, 3, 1));
            Dm.@new<obj_structure_closet_crate>(locate(7, 3, 1));
            Dm.@new<obj_structure_table_optable>(locate(8, 3, 1));
            Dm.@new<obj_structure_table_glass>(locate(9, 3, 1));
            for (int x = 3; x <= 9; x++)
                Assert.True(HAS_TRAIT(locate(x, 3, 1), TRAIT_ELEVATED_TURF), "the structure at x " + x);
            Assert.True(HAS_TRAIT(locate(9, 3, 1), TRAIT_AI_AVOID_TURF));
            Assert.False(HAS_TRAIT(locate(5, 3, 1), TRAIT_AI_AVOID_TURF));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheShiftIsDrawnOnlyOffASolidTile()
    {
        var r = Room(15613);
        var crate = r.In(() => Dm.@new<obj_structure_closet_crate>(locate(5, 5, 1)));
        r.In(() => Waiting.NoSleep(crate.open()));
        r.In(() => Dm.@new<obj_structure_lattice_catwalk_boulder>(locate(7, 5, 1)));
        var bob = r.Dummy(5, 5);
        var tom = r.Dummy(7, 5);
        r.In(() =>
        {
            // an open crate stays dense (dense_when_open): the client stands him on its top, the offset is zero
            Assert.True(Dm.truthy(crate.density));
            Assert.True(HAS_TRAIT(bob, TRAIT_MOB_ELEVATED));
            Assert.Equal(0f, ElevationLift(bob));
            // a boulder platform is no solid tile: the client draws no structure top there, so tg's 8 pixels are drawn
            Assert.True(HAS_TRAIT(tom, TRAIT_MOB_ELEVATED));
            Assert.Equal(8f, ElevationLift(tom));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void WhoStandsOnACratesTileSpeaksFromASoapbox()
    {
        var r = Room(15614);
        r.In(() => Dm.@new<obj_structure_closet_crate>(locate(5, 5, 1)));
        var bob = r.Dummy(4, 5);
        r.In(() =>
        {
            DmList args = Dm.list();
            for (int i = 0; i < 10; i++)
                args.Add(null);
            args[SPEECH_SPANS] = Dm.list();
            if (Dm.truthy(bob._listen_lookup?[COMSIG_MOB_SAY])) // SEND_SIGNAL: nobody listens yet
                bob._SendSignal(COMSIG_MOB_SAY, Dm.list(bob, args));
            Assert.False(Dm.@in(SPAN_SOAPBOX, (DmList)args[SPEECH_SPANS]));
            Waiting.NoSleep(bob.forceMove(locate(5, 5, 1)));
            args[SPEECH_SPANS] = Dm.list();
            bob._SendSignal(COMSIG_MOB_SAY, Dm.list(bob, args));
            Assert.True(Dm.@in(SPAN_SOAPBOX, (DmList)args[SPEECH_SPANS]));
            Waiting.NoSleep(bob.forceMove(locate(6, 5, 1)));
            Assert.False(Dm.truthy(bob._listen_lookup?[COMSIG_MOB_SAY]), "the soapbox lets go of him");
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheIndestructibleMainframeBlocksTheScrewdriverAndTheCrowbar()
    {
        var r = Room(15615);
        r.In(() =>
        {
            var mainframe = Dm.@new<obj_machinery_telecomms_allinone_indestructible>(locate(5, 5, 1));
            Assert.True(Dm.truthy(mainframe._listen_lookup?[COMSIG_ATOM_TOOL_ACT(TOOL_SCREWDRIVER)]));
            Assert.True(Dm.truthy(mainframe._listen_lookup?[COMSIG_ATOM_TOOL_ACT(TOOL_CROWBAR)]));
            Assert.False(Dm.truthy(mainframe._listen_lookup?[COMSIG_ATOM_TOOL_ACT(TOOL_WRENCH)]));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AShoveIntoALockerShutsTheTargetInOrBurstsItOpenOnHim()
    {
        var r = Room(15616);
        var open = r.In(() => Dm.@new<obj_structure_closet>(locate(5, 5, 1)));
        var shut = r.In(() => Dm.@new<obj_structure_closet>(locate(5, 7, 1)));
        r.In(() => Waiting.NoSleep(open.open()));
        var alice = r.Dummy(3, 5);
        var bob = r.Dummy(5, 5); // shoved onto the open locker's tile (the shove moved him: not blocked)
        var tom = r.Dummy(4, 7); // shoved against the shut one (blocked)
        r.In(() =>
        {
            turf tile = locate(5, 5, 1);
            tile._SendSignal(COMSIG_LIVING_DISARM_COLLIDE, Dm.list(tile, alice, bob, 0, null));
            Assert.False(Dm.truthy(open.opened));
            Assert.Same(open, bob.loc);

            turf shutTile = locate(5, 7, 1);
            object handled = shutTile._SendSignal(COMSIG_LIVING_DISARM_COLLIDE, Dm.list(shutTile, alice, tom, SHOVE_BLOCKED, null));
            Assert.Equal((float)COMSIG_LIVING_SHOVE_HANDLED, Dm.num(handled));
            Assert.True(Dm.truthy(shut.opened));
            Assert.True(Dm.num(tom.AmountKnockdown()) > 0);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheKnockUnlocksAndOpensALockedLockerAndABoltedAirlock()
    {
        var r = Room(15617);
        var locker = r.In(() => Dm.@new<obj_structure_closet_secure_closet>(locate(5, 5, 1)));
        var door = r.In(() => Dm.@new<obj_machinery_door_airlock>(locate(7, 5, 1)));
        r.In(() =>
        {
            Assert.True(Dm.truthy(locker.locked));
            door.locked = TRUE;
            foreach (turf tile in new[] { (turf)locate(5, 5, 1), (turf)locate(7, 5, 1) })
                tile._SendSignal(COMSIG_ATOM_MAGICALLY_UNLOCKED, Dm.list(tile, null, null));
        });
        r.Step(Second * 2);
        Assert.False(Dm.truthy(locker.locked));
        Assert.True(Dm.truthy(locker.opened));
        Assert.False(Dm.truthy(door.locked));
        Assert.False(Dm.truthy(door.density), "the airlock opened");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheLootCratesSpawnerFillsItsCrateAtItsFirstOpen()
    {
        var r = Room(15618);
        r.In(() =>
        {
            for (int x = 2; x <= 9; x++)
                Dm.@new<obj_effect_spawner_random_structure_closet_empty_crate_with_loot>(locate(x, 5, 1));
        });
        r.Step(2);
        r.In(() =>
        {
            int filled = 0;
            for (int x = 2; x <= 9; x++)
            {
                var crate = Dm.locate<obj_structure_closet>(locate(x, 5, 1));
                Assert.NotNull(crate);
                // tg's closet_empty spawner opens half of its crates before the loot one registers, so those come empty (kept)
                if (Dm.truthy(crate.opened))
                    continue;
                Assert.True(Dm.truthy(crate._listen_lookup?[COMSIG_CLOSET_CONTENTS_INITIALIZED]), "the crate waits for its first open");
                Waiting.NoSleep(crate.open());
                // populate_with_random_maint_loot ran and let go of the signal
                Assert.False(Dm.truthy(crate._listen_lookup?[COMSIG_CLOSET_CONTENTS_INITIALIZED]));
                filled++;
            }
            Assert.True(filled > 0, "no crate came shut");
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSpraycanIsSlapcraftedIntoImprovisedCoolant()
    {
        var r = Room(15619);
        r.In(() =>
        {
            var can = Dm.@new<obj_item_toy_crayon_spraycan>(locate(5, 5, 1));
            Assert.True(Dm.truthy(can._listen_lookup?[COMSIG_ATOM_ATTACKBY]));
            Assert.True(Dm.truthy(can._listen_lookup?[COMSIG_ATOM_EXAMINE_TAGS]));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void PlatingPutOnAShuttleKeepsItsSkipoverAndRoofsTheOpenSpaceAbove()
    {
        World world = T2Maps.Boot("multiz", out TgTestWorld.Log log);
        using (world.Enter())
        {
            var shuttle = Dm.@new<area_shuttle>();
            DmList baseturfs = Dm.list(typeof(turf_open_space));
            object flags = shuttle.place_on_top_react(baseturfs, typeof(turf_open_floor_plating), 0);
            Assert.True(Dm.truthy(Dm.bitand(flags, CHANGETURF_GENERATE_SHUTTLE_CEILING)));
            Assert.True(Dm.@in(typeof(turf_baseturf_skipover_shuttle), baseturfs));

            Assert.IsType<turf_open_openspace>(locate(3, 3, 2));
            Waiting.NoSleep(((turf)locate(3, 3, 1)).ChangeTurf(typeof(turf_open_floor_plating), null, CHANGETURF_GENERATE_SHUTTLE_CEILING));
            Assert.IsType<turf_open_floor_engine_hull_ceiling>(locate(3, 3, 2));
            Assert.Empty(log.Runtimes);
        }
    }
}
