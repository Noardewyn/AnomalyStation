using System.Reflection;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using Anomaly.Core.Tests.Gaps;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Blob;

/// <summary>
/// The blob B1 (docs/ai/specs/blob.md section 4): the structures, the overmind's server half, the strain framework with its five live
/// strains, the antagonist and the blob_act sweep, in a booted toy room that counts as a station level. Numbers are tg's
/// (code/__DEFINES/blob_defines.dm).
/// </summary>
public class BlobB1Tests
{
    private const int W = 21, H = 15;

    private static (AudioRoom R, Feed Feed) Room(ulong seed)
    {
        var r = new AudioRoom(W, H, seed: seed);
        Feed feed = Listen(r);
        // the toy room's level and area are the station's, and an idle emergency shuttle docks off the room (as CommsCM1Tests sets
        // them up): the overmind holds the shuttle, and the blob's victory covers the station's areas
        r.In(() =>
        {
            GLOB.station_levels_cache.len = 1;
            GLOB.station_levels_cache[1] = TRUE;
            SSmapping.z_list = Dm.list(Dm.@new<datum_space_level>(1, "station", Dm.list(Dm.kv(ZTRAIT_STATION, TRUE))));
            var room = (area)get_area(locate(2, 2, 1));
            room.area_flags = Dm.bitor(room.area_flags, BLOBS_ALLOWED);
            GLOB.the_station_areas = Dm.list(room.type);
            SSshuttle.emergency = Dm.@new<obj_docking_port_mobile_emergency>(locate(1, H - 1, 1));
        });
        r.Step(Second);
        return (r, feed);
    }

    private static mob_eye_blob Overmind(AudioRoom r, int x, int y, Type strain = null)
    {
        mob_eye_blob om = r.In(() => Dm.@new<mob_eye_blob>(locate(x, y, 1)));
        if (strain != null)
            r.In(() => Waiting.NoSleep(om.set_strain(strain)));
        return om;
    }

    /// <summary>An overmind whose core stands placed (tg's forced placement) on (x, y).</summary>
    private static mob_eye_blob Placed(AudioRoom r, int x, int y, Type strain)
    {
        mob_eye_blob om = Overmind(r, x, y, strain);
        r.In(() => Waiting.NoSleep(om.place_blob_core(BLOB_FORCE_PLACEMENT, TRUE)));
        Assert.NotNull(r.In(() => om.blob_core));
        return om;
    }

    private static T Blob<T>(AudioRoom r, int x, int y, mob_eye_blob om) where T : obj_structure_blob
        => r.In(() => Dm.@new<T>(locate(x, y, 1), om));

    private static float Hp(AudioRoom r, atom a) => r.In(() => Dm.num(a.get_integrity()));

    /// <summary>tg's own runtime only: a blob's reagent has no holder, so the base expose_mob raises at holder.chem_temp
    /// (reagents.dm:140) when its vapour reaches a mob with reagents; _reagent.cs reports it and goes on, as DM does.</summary>
    private static void AssertOnlyTheHolderlessReagentRuntime(AudioRoom r)
        => Assert.True(r.Room.Runtimes.All(e => e is NullReferenceException && e.StackTrace.Contains("datum_reagent.expose_mob", StringComparison.Ordinal)), string.Join("\n", r.Room.RuntimeText));

    private static int Blobs(AudioRoom r) => (int)r.In(() => GLOB.blobs.len);

    /// <summary>A receiver on the status displays' frequency: the last signal posted to them.</summary>
    private static obj_test_support_signal_listener StatusDisplays(AudioRoom r) => r.In(() =>
    {
        var made = Dm.@new<obj_test_support_signal_listener>(locate(18, 12, 1));
        SSradio.add_object(made, FREQ_STATUS_DISPLAYS);
        return made;
    });

    /// <summary>The overmind's expand power (expand_blob, powers.dm:278) clicked on the free open tile nearest its core that touches a
    /// blob, until it counts <paramref name="legit"/> tiles; the test pays each click and waits out its cooldown (CLICK_CD_RAPID).</summary>
    private static void GrowByHand(AudioRoom r, mob_eye_blob om, int legit)
    {
        for (int i = 0; i < 400 && r.In(() => om.blobs_legit.len) < legit; i++)
        {
            r.In(() =>
            {
                turf next = Dm.each<turf_open>(range(6, om.blob_core))
                    .Where(t => Dm.locate<obj_structure_blob>(t) == null
                        && new float[] { NORTH, SOUTH, EAST, WEST }.Any(d => get_step(t, d) is turf n && Dm.locate<obj_structure_blob>(n) != null))
                    .OrderBy(t => get_dist(t, om.blob_core)).First();
                om.add_points(BLOB_EXPAND_COST);
                Waiting.NoSleep(om.expand_blob(next));
            });
            r.Step(CLICK_CD_RAPID * 2 + 1);
        }
        Assert.True(r.In(() => om.blobs_legit.len) >= legit, "the overmind's clicks grew the blob to " + r.In(() => om.blobs_legit.len));
    }

    [Fact]
    public void TheBlobsTypesAreLiveAndTheOvermindRollsOnlyTheFiveLiveStrains()
    {
        Type[] live =
        {
            typeof(obj_structure_blob), typeof(obj_structure_blob_normal), typeof(obj_structure_blob_special), typeof(obj_structure_blob_special_core),
            typeof(obj_structure_blob_special_node), typeof(obj_structure_blob_special_factory), typeof(obj_structure_blob_special_resource),
            typeof(obj_structure_blob_shield), typeof(obj_structure_blob_shield_core), typeof(obj_structure_blob_shield_reflective),
            typeof(obj_structure_blob_shield_reflective_core), typeof(mob_eye_blob), typeof(datum_antagonist_blob), typeof(datum_blobstrain),
            typeof(datum_blobstrain_reagent), typeof(datum_reagent_blob),
            typeof(datum_blobstrain_reagent_reactive_spines), typeof(datum_blobstrain_reagent_replicating_foam), typeof(datum_blobstrain_reagent_synchronous_mesh),
            typeof(datum_blobstrain_reagent_networked_fibers), typeof(datum_blobstrain_reagent_shifting_fragments),
            typeof(datum_reagent_blob_reactive_spines), typeof(datum_reagent_blob_replicating_foam), typeof(datum_reagent_blob_synchronous_mesh),
            typeof(datum_reagent_blob_networked_fibers), typeof(datum_reagent_blob_shifting_fragments),
        };
        Assert.Empty(live.Where(t => t.IsDefined(typeof(DmInertAttribute), inherit: false)).Select(t => t.Name));

        var (r, _) = Room(9101);
        var strains = r.In(() => Dm.each_cast<Type>(GLOB.valid_blobstrains).ToHashSet());
        Assert.Equal(new HashSet<Type>
        {
            typeof(datum_blobstrain_reagent_reactive_spines), typeof(datum_blobstrain_reagent_replicating_foam), typeof(datum_blobstrain_reagent_synchronous_mesh),
            typeof(datum_blobstrain_reagent_networked_fibers), typeof(datum_blobstrain_reagent_shifting_fragments),
        }, strains);
        mob_eye_blob om = Overmind(r, 10, 7);
        Assert.Contains(r.In(() => om.blobstrain.type), strains);
        // the overmind's colour is its strain's complementary colour, and it holds the shuttle
        Assert.True(r.In(() => Dm.eq(om.color, om.blobstrain.complementary_color)));
        Assert.True(r.In(() => Dm.@in(om, SSshuttle.hostile_environments)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void EachStructureHasTgsHealthRegenerationResistancesAndRefund()
    {
        var (r, _) = Room(9102);
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_networked_fibers));
        void Check<T>(int x, float maxHp, float regen, float brute, float refund, float fire, float acid, float laser, float explosionBlock) where T : obj_structure_blob
        {
            T b = Blob<T>(r, x, 3, om);
            r.In(() =>
            {
                Assert.Equal(maxHp, b.max_integrity);
                Assert.Equal(regen, b.health_regen);
                Assert.Equal(brute, b.brute_resist);
                Assert.Equal(1f, b.fire_resist);
                Assert.Equal(refund, b.point_return);
                Assert.Equal(fire, Dm.num(b.get_armor_rating(FIRE)));
                Assert.Equal(acid, Dm.num(b.get_armor_rating(ACID)));
                Assert.Equal(laser, Dm.num(b.get_armor_rating(LASER)));
                Assert.Equal(explosionBlock, b.explosion_block);
                // tg's movement rule: dense, never blocking sight, passable by PASSBLOB, below the mobs, air by its own proc
                Assert.Equal(1f, b.density);
                Assert.Equal(0f, Dm.num(b.opacity));
                Assert.Equal((float)PASSBLOB, b.pass_flags_self);
                Assert.Equal(BELOW_MOB_LAYER, b.layer);
                Assert.Equal((float)ATMOS_PASS_PROC, b.can_atmos_pass);
            });
        }
        Check<obj_structure_blob_normal>(2, 25, 1, 0.25f, 0, 80, 70, 50, 0);
        Check<obj_structure_blob_shield>(3, 150, 2, 0.25f, 4, 90, 90, 25, 3);
        Check<obj_structure_blob_shield_core>(4, 150, 2, 0.25f, 0, 90, 90, 25, 3);
        Check<obj_structure_blob_shield_reflective>(5, 150, 2, 0.25f, 8, 90, 90, 25, 2);
        Check<obj_structure_blob_shield_reflective_core>(6, 150, 2, 0.25f, 0, 90, 90, 25, 2);
        Check<obj_structure_blob_special_node>(8, 200, 3, 0.5f, 25, 65, 90, 25, 0);
        Check<obj_structure_blob_special_factory>(10, 200, 1, 0.5f, 25, 80, 70, 25, 0);
        Check<obj_structure_blob_special_resource>(12, 60, 1, 0.5f, 15, 80, 70, 25, 0);
        // a normal blob grows in at 21 of its 25
        obj_structure_blob_normal normal = r.In(() => Dm.locate<obj_structure_blob_normal>(locate(2, 3, 1)));
        Assert.Equal(21f, Hp(r, normal));
        // the strong blob blocks air and heat; a normal one does not
        Assert.True(r.In(() => Dm.truthy(Dm.locate<obj_structure_blob_shield>(locate(3, 3, 1)).block_superconductivity())));
        Assert.False(r.In(() => Dm.truthy(normal.block_superconductivity())));
        Assert.False(r.In(() => Dm.truthy(Dm.locate<obj_structure_blob_shield>(locate(3, 3, 1)).can_atmos_pass__proc(null))));
        Assert.True(r.In(() => Dm.truthy(normal.can_atmos_pass__proc(null))));

        // the core: 400, a refund of -1 (it cannot be removed), explosion block 6, tg's ranges
        obj_structure_blob_special_core core = Placed(r, 16, 10, typeof(datum_blobstrain_reagent_networked_fibers)).blob_core;
        r.In(() =>
        {
            Assert.Equal(400f, core.max_integrity);
            Assert.Equal(-1f, core.point_return);
            Assert.Equal(6f, core.explosion_block);
            Assert.Equal(75f, Dm.num(core.get_armor_rating(FIRE)));
            Assert.Equal(90f, Dm.num(core.get_armor_rating(ACID)));
            Assert.Equal((12f, 4f, 3f, 1f, 0f), (core.claim_range, core.pulse_range, core.expand_range, core.strong_reinforce_range, core.reflector_reinforce_range));
            Assert.True(Dm.@in(core, GLOB.blob_cores));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheOvermindStartsWithSixtyPointsHoldsAHundredAndItsCoreGivesTwoPointsEachProcess()
    {
        var (r, _) = Room(9103);
        float start = r.In(() => world.time);
        mob_eye_blob om = Overmind(r, 10, 7, typeof(datum_blobstrain_reagent_synchronous_mesh));
        r.In(() =>
        {
            Assert.Equal(60f, om.blob_points);
            Assert.Equal(100f, om.max_blob_points);
            // manual placement from 1 minute, automatic at 6
            Assert.Equal(start + 600, om.manualplace_min_time);
            Assert.Equal(start + 3600, om.autoplace_max_time);
            Assert.Equal(400f, om.blobwincount);
            Assert.Equal(75f, om.announcement_size);
        });
        // a price check: 15 by default
        Assert.True(r.In(() => Dm.truthy(om.can_buy())));
        Assert.Equal(45f, r.In(() => om.blob_points));
        r.In(() => om.add_points(-45));
        Assert.False(r.In(() => Dm.truthy(om.can_buy(4))));
        r.In(() => om.add_points(60));

        r.In(() => Waiting.NoSleep(om.place_blob_core(BLOB_FORCE_PLACEMENT, TRUE)));
        r.Step(Second);
        // the strain gives 2 points on each of the core's processes (resource_delay 1 s; SSobj fires every 2 s)
        float p0 = r.In(() => om.blob_points);
        float f0 = r.In(() => SSobj.times_fired);
        r.Step(10 * Second);
        float gained = r.In(() => om.blob_points) - p0;
        float fires = r.In(() => SSobj.times_fired) - f0;
        Assert.True(fires >= 4, "SSobj fired " + fires);
        Assert.InRange(gained, 2 * fires - 2, 2 * fires + 2);
        // the store is capped at 100
        r.Step(30 * Second);
        Assert.Equal(100f, r.In(() => om.blob_points));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AResourceBlobGivesAPointEveryFourSecondsPlusAQuarterSecondPerResourceBlob()
    {
        var (r, feed) = Room(9104);
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_networked_fibers));
        var res = Blob<obj_structure_blob_special_resource>(r, 5, 5, om);
        r.In(() => res.creation_action());
        Assert.Equal(1f, r.In(() => om.resource_blobs.len));
        float p0 = r.In(() => om.blob_points);
        float t0 = r.In(() => world.time);
        r.In(() => Waiting.NoSleep(res.Be_Pulsed()));
        Assert.Equal(p0 + 1, r.In(() => om.blob_points));
        // 4 s plus 0.25 s for the one resource blob
        Assert.Equal(t0 + 40 + 2.5f, r.In(() => res.resource_delay));
        // a pulse before the delay is over gives nothing
        r.Step(Second);
        r.In(() => Waiting.NoSleep(res.Be_Pulsed()));
        Assert.Equal(p0 + 1, r.In(() => om.blob_points));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ANormalBlobRegeneratesOneWhenPulsedAtMostEveryTwoSeconds()
    {
        var (r, _) = Room(9105);
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_networked_fibers));
        var b = Blob<obj_structure_blob_normal>(r, 5, 5, om);
        Assert.Equal(21f, Hp(r, b));
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(b.Be_Pulsed()))));
        Assert.Equal(22f, Hp(r, b));
        // the pulse cooldown is a second, the heal cooldown two
        Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(b.Be_Pulsed()))));
        r.Step(Second + 1);
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(b.Be_Pulsed()))));
        Assert.Equal(22f, Hp(r, b));
        r.Step(Second + 1);
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(b.Be_Pulsed()))));
        Assert.Equal(23f, Hp(r, b));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCoreGrowsTheBlobOverTicksAndReinforcesItsNeighboursIntoStrongBlobs()
    {
        var (r, _) = Room(9106);
        mob_eye_blob om = Placed(r, 10, 7, typeof(datum_blobstrain_reagent_reactive_spines));
        Assert.Equal(1, Blobs(r));
        r.Step(60 * Second);
        int grown = Blobs(r);
        Assert.True(grown > 4, "blobs after a minute: " + grown);
        // they belong to the overmind and count for critical mass on the station
        Assert.True(r.In(() => om.blobs_legit.len) > 1);
        // every blob is tinted by the strain
        Assert.True(r.In(() => Dm.each<obj_structure_blob_normal>(GLOB.blobs).All(b => Dm.eq(((DmList)((DmList)b.atom_colours)[FIXED_COLOUR_PRIORITY])[1], om.blobstrain.color) && Dm.eq(b.color, om.blobstrain.color))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCoreReinforcesTheNormalBlobsBesideItIntoStrongBlobs()
    {
        var (r, _) = Room(9120);
        // networked fibers grows only by hand, so the blobs here are the test's own
        mob_eye_blob om = Placed(r, 10, 7, typeof(datum_blobstrain_reagent_networked_fibers));
        Blob<obj_structure_blob_normal>(r, 11, 7, om);
        Blob<obj_structure_blob_normal>(r, 9, 8, om);
        Blob<obj_structure_blob_normal>(r, 12, 7, om);
        Blob<obj_structure_blob_shield>(r, 10, 8, om);
        bool Normal(int x, int y) => r.In(() => Dm.locate<obj_structure_blob_normal>(locate(x, y, 1)) != null);
        bool Strong(int x, int y) => r.In(() => Dm.locate<obj_structure_blob_shield_core>(locate(x, y, 1)) != null);
        // each normal blob within strong_reinforce_range (1) turns strong with SPT_PROB(BLOB_REINFORCE_CHANCE, seconds_per_tick), 2.5%
        // a second: a tick of no time never does it, and over 10000 s the chance is 100%
        r.In(() => om.blob_core.reinforce_area(0f));
        Assert.True(Normal(11, 7) && Normal(9, 8) && Normal(12, 7));
        r.In(() => om.blob_core.reinforce_area(10000f));
        Assert.True(Strong(11, 7), "the cardinal neighbour turned strong");
        Assert.True(Strong(9, 8), "the diagonal neighbour turned strong");
        Assert.True(Normal(12, 7), "two tiles out is beyond the reinforce range");
        // the strong blob is not turned again: the reflector range of a core is 0
        Assert.Null(r.In(() => Dm.locate<obj_structure_blob_shield_core>(locate(10, 8, 1))));
        Assert.NotNull(r.In(() => Dm.locate<obj_structure_blob_shield>(locate(10, 8, 1))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCoreIsPlacedAutomaticallyAtSixMinutesOnABlobstart()
    {
        var (r, _) = Room(9107);
        Place<obj_effect_landmark_blobstart>(r, 15, 9);
        mob_eye_blob om = Overmind(r, 3, 3, typeof(datum_blobstrain_reagent_networked_fibers));
        r.Step(60 * Second);
        Assert.False(r.In(() => Dm.truthy(om.placed)));
        r.Step(5 * 60 * Second + 2 * Second);
        Assert.True(r.In(() => Dm.truthy(om.placed)));
        Assert.Same(r.In(() => locate(15, 9, 1)), r.In(() => om.blob_core.loc));
        // the biohazard alert waits 10 minutes from the placement
        Assert.InRange(r.In(() => Dm.num(om.announcement_time) - world.time), 5900f, 6000f);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheBiohazardAlertComesAtSeventyFiveTilesAndUnlocksTheTombstone()
    {
        var (r, feed) = Room(9108);
        r.Join(2, 2, "Bob");
        obj_test_support_signal_listener displays = StatusDisplays(r);
        mob_eye_blob om = Placed(r, 10, 7, typeof(datum_blobstrain_reagent_reactive_spines));
        float due = r.In(() => Dm.num(om.announcement_time));
        r.Step(2 * Second);
        Assert.False(r.In(() => Dm.truthy(om.has_announced)));
        Assert.Null(r.In(() => displays.Last));
        // 75 counted tiles (the overmind counts itself, as tg adds src to blobs_legit at placement, plus every tile grown on the
        // station), grown by the overmind's clicks; the core reinforces the tiles beside it into strong blobs, which tg's change_to
        // leaves out of the count, so the core's own growth rarely gets there. A reinforcement can also take the count back under
        // 75 before the overmind's next process (SSobj, every 2 s) reads it, so the clicks top it up until a process finds 75.
        for (int round = 0; round < 5 && !r.In(() => Dm.truthy(om.has_announced)); round++)
        {
            GrowByHand(r, om, 75);
            r.Step(2 * Second + 1);
        }
        Assert.True(r.In(() => Dm.truthy(om.has_announced)));
        Assert.True(r.In(() => world.time) < due, "the alert came by size, before the 10-minute timer");
        Assert.True(feed.Any("Confirmed outbreak of level 5 biohazard aboard"));
        Assert.True(r.In(() => Dm.truthy(SSshuttle.shuttle_purchase_requirements_met[SHUTTLE_UNLOCK_TOMBSTONE])));
        // the status displays show the biohazard picture
        r.In(() =>
        {
            Assert.Equal("alert", displays.Last.data["command"]);
            Assert.Equal("biohazard", displays.Last.data["picture_state"]);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheBiohazardAlertComesTenMinutesAfterThePlacementOfASmallBlob()
    {
        var (r, feed) = Room(9109);
        r.Join(2, 2, "Bob");
        mob_eye_blob om = Placed(r, 10, 7, typeof(datum_blobstrain_reagent_networked_fibers));
        // networked fibers only grows by hand, so the blob stays far below 75 tiles and only the timer can raise the alert
        float due = r.In(() => Dm.num(om.announcement_time));
        r.Step((int)((due - r.In(() => world.time)) / 0.5f) - 1);
        Assert.False(r.In(() => Dm.truthy(om.has_announced)));
        // the overmind checks the timer in its process(), and SSobj processes it every 2 s (processing/obj.dm:5), so the alert
        // comes on the first SSobj fire at or after the 10-minute mark
        r.Step(2 * Second + 1);
        Assert.True(r.In(() => Dm.truthy(om.has_announced)));
        Assert.True(r.In(() => om.blobs_legit.len) < 75);
        Assert.True(feed.Any("Confirmed outbreak of level 5 biohazard aboard"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void CriticalMassRaisesDeltaAndThenTheBlobWinsAndKillsTheCrewOnTheStation()
    {
        var (r, feed) = Room(9110);
        mob_living_carbon_human bob = r.Join(2, 2, "Bob");
        mob_eye_blob om = Placed(r, 10, 7, typeof(datum_blobstrain_reagent_networked_fibers));
        // a mind with the antagonist, as tg's ruleset makes the overmind
        r.In(() =>
        {
            Waiting.NoSleep(om.mind_initialize());
        });
        r.Step(2);
        Assert.NotNull(r.In(() => om.mind?.has_antag_datum(typeof(datum_antagonist_blob))));
        r.In(() => om.blobwincount = 3);
        // the overmind and two tiles of its clicks
        GrowByHand(r, om, 3);
        r.Step(2 * Second);
        Assert.True(r.In(() => Dm.truthy(om.victory_in_progress)));
        Assert.True(feed.Any("Biohazard has reached critical mass. Station loss is imminent."));
        Assert.Equal((float)SEC_LEVEL_DELTA, r.In(() => Dm.num(SSsecurity_level.get_current_level_as_number())));
        Assert.Equal(INFINITY, r.In(() => om.blob_points));
        // 45 seconds later the blob wins: the objective, the news, the round's end; 10 seconds after that the station's crew dies
        r.Step(46 * Second);
        Assert.True(r.In(() => Dm.eq(SSticker.news_report, BLOB_WIN)));
        Assert.True(r.In(() => Dm.truthy(Dm.locate<datum_objective_blob_takeover>(((datum_antagonist_blob)om.mind.has_antag_datum(typeof(datum_antagonist_blob))).objectives).completed)));
        r.Step(11 * Second);
        Assert.Equal((float)DEAD, r.In(() => bob.stat));
        AssertOnlyTheHolderlessReagentRuntime(r);
    }

    [Fact]
    public void WithoutItsCoreTheOvermindDiesAndTheNewsReportTheBlobDestroyed()
    {
        var (r, _) = Room(9111);
        obj_test_support_signal_listener displays = StatusDisplays(r);
        mob_eye_blob om = Placed(r, 10, 7, typeof(datum_blobstrain_reagent_networked_fibers));
        obj_structure_blob_normal other = Blob<obj_structure_blob_normal>(r, 3, 3, om);
        r.In(() => qdel(om.blob_core));
        r.Step(3 * Second);
        Assert.True(r.In(() => QDELETED(om)));
        Assert.True(r.In(() => Dm.eq(SSticker.news_report, BLOB_DESTROYED)));
        // the status displays drop the biohazard picture
        r.In(() =>
        {
            Assert.Equal("clear_emergency", displays.Last.data["command"]);
            Assert.Equal("biohazard", displays.Last.data["emergency_type"]);
        });
        Assert.False(r.In(() => Dm.@in(om, SSshuttle.hostile_environments)));
        // its blobs live on without an overmind: dead blobs
        r.Step(2);
        Assert.Null(r.In(() => other.overmind));
        Assert.StartsWith("dead ", r.In(() => Dm.str(other.name)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void BlobsResistBruteTakeFullBurnAndSoundTheirHits()
    {
        var (r, _) = Room(9112);
        mob_living_carbon_human bob = r.Join(6, 5, "Bob");
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_networked_fibers));
        var b = Blob<obj_structure_blob_shield>(r, 5, 5, om);
        // brute: times the brute resist (0.25 for a strong blob), melee armour 0
        Assert.Equal(2.5f, r.In(() => Dm.num(Waiting.NoSleep(b.run_atom_armor(10, BRUTE, MELEE)))));
        // burn: full, then the armour of the flag (fire 90)
        Assert.Equal(10f, r.In(() => Dm.num(Waiting.NoSleep(b.run_atom_armor(10, BURN, MELEE)))));
        Assert.Equal(1f, r.In(() => Dm.num(Waiting.NoSleep(b.run_atom_armor(10, BURN, FIRE)))));
        // other damage does nothing
        Assert.Equal(0f, r.In(() => Dm.num(Waiting.NoSleep(b.run_atom_armor(10, TOX, MELEE)))));

        // tg's air rule for a strong blob (shield.dm:43): it blocks air and heat at full health, a hit that leaves it at half or more
        // lets them through, and below half it blocks them again
        bool Blocks() => r.In(() => !Dm.truthy(b.can_atmos_pass__proc(null)) && Dm.truthy(b.block_superconductivity()));
        bool Passes() => r.In(() => Dm.truthy(b.can_atmos_pass__proc(null)) && !Dm.truthy(b.block_superconductivity()));
        Assert.True(Blocks(), "a whole strong blob blocks air");
        r.In(() => Waiting.NoSleep(b.take_damage(10, BRUTE, MELEE)));
        Assert.Equal(147.5f, Hp(r, b));
        Assert.True(Passes(), "a strong blob hit but at half or more lets air through");
        Assert.NotEmpty(r.Sounds.Of(bob, "sound/effects/blob/attackblob.ogg"));
        r.In(() => Waiting.NoSleep(b.take_damage(10, BURN, MELEE)));
        Assert.NotEmpty(r.Sounds.Of(bob, "sound/items/tools/welder.ogg"));
        r.In(() => b.play_attack_sound(0, BRUTE));
        Assert.NotEmpty(r.Sounds.Of(bob, "sound/items/weapons/tap.ogg"));
        // 137.5 - 70 = 67.5, below half of 150: weakened, and blocking air again
        r.In(() => Waiting.NoSleep(b.take_damage(70, BURN, MELEE)));
        Assert.Equal(67.5f, Hp(r, b));
        Assert.True(Blocks(), "a strong blob below half health blocks air again");
        Assert.StartsWith("weakened ", r.In(() => Dm.str(b.name)));
        r.In(() => Waiting.NoSleep(b.take_damage(300, BURN, MELEE)));
        Assert.True(r.In(() => QDELETED(b)), "a strong blob burnt past its health is destroyed");
        Assert.NotEmpty(r.Sounds.Of(bob, "sound/effects/splat.ogg"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ReactiveSpinesLashOutAtEveryoneInReachWhenHurt()
    {
        var (r, feed) = Room(9113);
        mob_living_carbon_human bob = r.Join(6, 5, "Bob");
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_reactive_spines));
        var b = Blob<obj_structure_blob_shield>(r, 5, 5, om);
        r.In(() => Waiting.NoSleep(b.take_damage(10, BRUTE, MELEE)));
        Assert.True(feed.Any("The blob retaliates, lashing out!"));
        // 25 units of reactive spines: 25 brute through armour and bio protection
        Assert.Equal(25f, r.In(() => Dm.num(bob.get_brute_loss())));
        Assert.True(feed.Any("The blob stabs you!"));
        // the next hit within 2.5 s does not retaliate again
        r.In(() => Waiting.NoSleep(b.take_damage(10, BRUTE, MELEE)));
        Assert.Equal(25f, r.In(() => Dm.num(bob.get_brute_loss())));
        AssertOnlyTheHolderlessReagentRuntime(r);
    }

    [Fact]
    public void ReplicatingFoamTakesDoubleBruteAndGrowsWhenBurnt()
    {
        var (r, _) = Room(9114);
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_replicating_foam));
        var b = Blob<obj_structure_blob_shield>(r, 10, 7, om);
        Assert.Equal(5f, r.In(() => Dm.num(Waiting.NoSleep(b.run_atom_armor(10, BRUTE, MELEE)))));
        int before = Blobs(r);
        // a burn that the blob survives grows it with prob(60); its four sides are free, so a roll that hits always grows a tile.
        // Forty burns all missing has a chance of 0.4^40, about 1e-16, so the test does not rest on its seed's rolls
        int burns = 0;
        for (; burns < 40 && Blobs(r) == before; burns++)
            r.In(() => Waiting.NoSleep(b.take_damage(1, BURN, MELEE)));
        Assert.True(Blobs(r) == before + 1, "the burnt foam grew one tile, after " + burns + " burns");
        // the new tile starts at the burnt blob's health less the burn (newB.update_integrity)
        float burntHp = Hp(r, b);
        obj_structure_blob grown = r.In(() => Dm.each<obj_structure_blob_normal>(range(1, b)).Single());
        Assert.Equal(burntHp, Hp(r, grown));
        // a burn that would destroy the blob grows nothing
        r.In(() => Waiting.NoSleep(om.blobstrain.damage_reaction(b, Dm.num(b.get_integrity()) + 1, BURN, MELEE)));
        Assert.Equal(before + 1, Blobs(r));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void SynchronousMeshSplitsAHitBetweenItsNeighboursAndStrikesWithEveryBlobAroundItsTarget()
    {
        var (r, _) = Room(9115);
        mob_living_carbon_human bob = r.Join(12, 7, "Bob");
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_synchronous_mesh));
        var hit = Blob<obj_structure_blob_shield>(r, 10, 7, om);
        var left = Blob<obj_structure_blob_shield>(r, 9, 7, om);
        var up = Blob<obj_structure_blob_shield>(r, 10, 8, om);
        // three blobs share the melee hit: 30 brute is 7.5 after the resist, a third of it (2.5) for the hit blob; each neighbour takes
        // its third as a flagless hit through its own resist, 0.6 (tg rounds to 0.1)
        r.In(() => Waiting.NoSleep(hit.take_damage(30, BRUTE, MELEE)));
        Assert.Equal(147.5f, Hp(r, hit));
        Assert.Equal(149.4f, Hp(r, left), 0.001f);
        Assert.Equal(149.4f, Hp(r, up), 0.001f);
        // fire and bombs are not split but take 1.25 times
        Assert.Equal(12.5f, r.In(() => Dm.num(Waiting.NoSleep(om.blobstrain.damage_reaction(hit, 10, BURN, FIRE)))));
        // the attack: 0.2 of the volume, plus 0.3 for each blob within a tile of the target
        Blob<obj_structure_blob_shield>(r, 11, 7, om);
        r.In(() => Waiting.NoSleep(om.blobstrain.attack_living(bob)));
        Assert.Equal(25f * 0.2f + 25f * 0.3f, r.In(() => Dm.num(bob.get_brute_loss())), 0.01f);
        AssertOnlyTheHolderlessReagentRuntime(r);
    }

    [Fact]
    public void NetworkedFibersOnlyGrowsByHandAndCarriesTheCoreAlong()
    {
        var (r, _) = Room(9116);
        mob_eye_blob om = Placed(r, 10, 7, typeof(datum_blobstrain_reagent_networked_fibers));
        // the automatic growth turns into points
        r.In(() => om.add_points(-30));
        r.Step(20 * Second);
        Assert.Equal(1, Blobs(r));
        // a hand expansion next to the core moves the core into the new tile
        turf target = r.In(() => locate(11, 7, 1));
        r.In(() => Waiting.NoSleep(om.blob_core.expand(target, om)));
        Assert.Same(target, r.In(() => om.blob_core.loc));
        Assert.NotNull(r.In(() => Dm.locate<obj_structure_blob_normal>(locate(10, 7, 1))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ShiftingFragmentsSwapPlacesWhenTheyGrow()
    {
        var (r, _) = Room(9117);
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_shifting_fragments));
        var b = Blob<obj_structure_blob_normal>(r, 10, 7, om);
        turf target = r.In(() => locate(11, 7, 1));
        var grown = r.In(() => Waiting.NoSleep(b.expand(target, om)) as obj_structure_blob);
        Assert.NotNull(grown);
        // the old blob moved into the new tile and the new one took its place
        Assert.Same(target, r.In(() => b.loc));
        Assert.Same(r.In(() => locate(10, 7, 1)), r.In(() => grown.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheAnalyzerAndTheExamineReportTheBlob()
    {
        var (r, feed) = Room(9118);
        mob_living_carbon_human bob = r.Join(6, 5, "Bob");
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_reactive_spines));
        var b = Blob<obj_structure_blob_normal>(r, 5, 5, om);
        var analyzer = Place<obj_item_analyzer>(r, 6, 5);
        Assert.True(r.In(() => Dm.eq(b.analyzer_act(bob, analyzer), ITEM_INTERACT_SUCCESS)));
        Assert.True(feed.Any("The analyzer beeps once, then reports:"));
        Assert.True(feed.Any("Progress to Critical Mass:"));
        Assert.True(feed.Any("Reactive Spines"));
        Assert.True(feed.Any("NORMAL BLOB"));
        Assert.True(feed.Any("21/25"));
        Assert.NotEmpty(r.Sounds.Of(bob, "sound/machines/ping.ogg"));
        var examine = r.In(() => Dm.each(Waiting.NoSleep(b.examine(bob))).Select(Dm.str).ToList());
        Assert.Contains(examine, l => l.Contains("It seems to be made of Reactive Spines.", StringComparison.Ordinal));
        // the overmind sees the screentips of its own structures
        DmList context = r.In(() => Dm.list());
        r.In(() => b.add_context(b, context, null, om));
        Assert.Equal("Create strong blob", r.In(() => Dm.str(context[SCREENTIP_CONTEXT_CTRL_LMB])));
        Assert.Equal("Remove blob", r.In(() => Dm.str(context[SCREENTIP_CONTEXT_ALT_LMB])));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheBlobActsOnWhatItCovers()
    {
        var (r, feed) = Room(9119);
        mob_living_carbon_human bob = r.Join(6, 5, "Bob");
        mob_eye_blob om = Overmind(r, 1, 1, typeof(datum_blobstrain_reagent_networked_fibers));
        var item = Place<obj_item_crowbar>(r, 8, 8);
        var decal = Place<obj_effect_decal_cleanable_dirt>(r, 8, 8);
        var b = Blob<obj_structure_blob_normal>(r, 8, 8, om);
        // the blob growing onto a tile destroys the items and decals under it
        // an item: obj/item/blob_act (items.dm:370) calls atom_destruction(MELEE), which deconstructs it
        Assert.True(r.In(() => QDELETED(item)));
        Assert.True(r.In(() => QDELETED(decal)));
        // a human hit by a blob takes 5 brute; a dead one is left alone
        r.In(() => Waiting.NoSleep(bob.blob_act(b)));
        Assert.Equal(5f, r.In(() => Dm.num(bob.get_brute_loss())), 0.01f);
        Assert.True(feed.Any("The blob attacks you!"));
        // the phased and the incorporeal cannot be attacked
        r.In(() => bob.incorporeal_move = 1);
        Assert.False(r.In(() => Dm.truthy(bob.can_blob_attack())));
        Assert.False(r.In(() => Dm.truthy(Dm.@new<obj_effect_dummy_phased_mob>(locate(3, 3, 1)).can_blob_attack())));
        // the blob itself and its overmind shrug a blob attack off
        Assert.Null(r.In(() => Waiting.NoSleep(b.blob_act(b))));
        Assert.Null(r.In(() => Waiting.NoSleep(om.blob_act(b))));
        AssertOnlyTheHolderlessReagentRuntime(r);
    }

    [Fact]
    public void TheRerollMenuOffersTheFourOtherLiveStrains()
    {
        var (r, _) = Room(9121);
        mob_eye_blob om = Placed(r, 10, 7, typeof(datum_blobstrain_reagent_reactive_spines));
        // tg offers BLOB_POWER_REROLL_CHOICES (6) strains; with the five live ones (DV926) the menu holds the four besides the current
        // one. The menu is built before the radial waits for the player's pick.
        r.In(() => Waiting.Detach(om.open_reroll_menu()));
        var offered = r.In(() => Dm.each(om.strain_choices).Select(Dm.str).ToHashSet());
        var expected = r.In(() => Dm.each_cast<Type>(GLOB.valid_blobstrains).Where(t => t != typeof(datum_blobstrain_reagent_reactive_spines))
            .Select(t => Dm.str(Dm.initial(t, (datum_blobstrain p) => p.name))).ToHashSet());
        Assert.Equal(4, expected.Count);
        Assert.Equal(expected, offered);
        Assert.True(r.In(() => Dm.each(om.strain_choices).All(k => om.strain_choices[k] is datum_radial_menu_choice c && c.image != null && Dm.truthy(c.info))));
        r.AssertNoRuntimes();
    }
}
