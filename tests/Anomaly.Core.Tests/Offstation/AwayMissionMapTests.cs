using System.IO;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tests.Tg.M3Maps.P2;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// The away missions (tg's _maps/RandomZLevels, converted to maps/RandomZLevels): each loads as a new away level through
/// load_new_z_level with only live types on it, the round start loads an enabled one (createRandomZlevel), and the away start
/// landmarks make the gateway's point destinations with tg's delays.
/// </summary>
public class AwayMissionMapTests
{
    private static readonly string[] MapNames =
        ["Academy", "TheBeach", "moonoutpost19", "undergroundoutpost45", "research", "SnowCabin", "heretic", "museum"];

    public static readonly TheoryData<string> Maps = new(MapNames);

    /// <summary>The types on the away maps that are not live: the antagonists' (the cult's constructs, runes, runed metal, archives
    /// and construct shell, the heretics' summons, rune, organs, painting and Hand of Midas, the abductors' gland and posters), which
    /// wait for their antagonist. A type not listed here must be live.</summary>
    private static readonly HashSet<string> NotYetLive = new(StringComparer.Ordinal)
    {
        "mob_living_basic_construct_artificer_noncult", "mob_living_basic_construct_harvester", "mob_living_basic_construct_harvester_heretic",
        "mob_living_basic_construct_juggernaut_angelic", "mob_living_basic_construct_wraith", "mob_living_basic_heretic_summon_ash_spirit",
        "mob_living_basic_heretic_summon_fire_shark", "mob_living_basic_heretic_summon_fire_shark_wild", "mob_living_basic_heretic_summon_maid_in_the_mirror",
        "mob_living_basic_heretic_summon_raw_prophet", "mob_living_basic_heretic_summon_stalker", "obj_effect_heretic_rune_big",
        "obj_effect_temp_visual_drawing_heretic_rune", "obj_item_organ_appendix_corrupt", "obj_item_organ_eyes_corrupt",
        "obj_structure_sign_painting_eldritch_weeping", "obj_item_gun_magic_midas_hand", "obj_effect_rune_apocalypse",
        "obj_effect_rune_malformed", "obj_item_stack_sheet_runed_metal", "obj_item_stack_sheet_runed_metal_five",
        "obj_structure_destructible_cult_item_dispenser_archives", "obj_structure_constructshell", "obj_item_organ_heart_gland",
        "obj_structure_sign_poster_abductor_ayy_piping_directional_east", "obj_structure_sign_poster_abductor_ayy_recruitment_directional_south"
    };

    private static string Converted(string map) => Path.Combine(MapFixtures.RepoRoot(), "maps", "RandomZLevels", map + MapText.Extension);

    /// <summary>The small fixture station in a world of tg's 255 x 255 (the away maps are that size), with the away maps mounted at tg's paths.</summary>
    private static World Boot(out TgTestWorld.Log log, ulong seed, Action<DmWorldState> files = null)
    {
        string folder = Path.Combine(MapFixtures.FixtureFolder(), "p2load");
        return TgTestWorld.Boot(out log, seed, configure: w =>
        {
            MapSeam.Select(w, new MapSelection(folder, "p2load"));
            DmWorldState state = DmWorldState.Of(w);
            foreach (string map in MapNames)
                state.Files.WriteText("_maps/RandomZLevels/" + map + ".dmm", File.ReadAllText(Converted(map)));
            files?.Invoke(state);
        }, compiledMap: _ =>
        {
            Dm.world.maxx = 255;
            Dm.world.maxy = 255;
        }, maxTicks: 2000);
    }

    /// <summary>
    /// No runtime but these known ones:
    /// - the fixture's own: a station this small in a world of tg's size gets tg's space ruin levels, whose seeding finds no ruin
    ///   templates in the fixture's maps folder;
    /// - tg's Academy maps two <c>/obj/effect/baseturf_helper/beach</c>, a type no file declares (only its sand and water
    ///   subtypes set a baseturf), so its <c>place_on_bottom(null)</c> reads <c>initial()</c> of null, a runtime in tg too.
    /// </summary>
    private static void AssertNoRuntimes(TgTestWorld.Log log)
    {
        string[][] known = [["seedRuins"], ["initial(): cannot read a var of null", "place_on_bottom"]];
        var runtimes = log.Runtimes.Where(e => !known.Any(k => k.All(part => e.ToString().Contains(part, StringComparison.Ordinal)))).ToList();
        Assert.True(runtimes.Count == 0, string.Join("\n---\n", runtimes.Take(4).Select(e => e.ToString()[..Math.Min(1200, e.ToString().Length)])));
    }

    private static object Run(World world, Func<DmTask<object>> call, int maxTicks = 2000)
    {
        DmTask<object> task = default;
        using (world.Enter())
        {
            task = call();
            Waiting.Detach(task);
        }
        for (int t = 0; t < maxTicks; t++)
        {
            using (world.Enter())
            {
                if (task.IsCompleted)
                    return task.TryGetResult(out object value) ? value : throw task.Exception;
            }
            world.Step();
        }
        throw new TimeoutException("the load did not finish");
    }

    [Theory]
    [MemberData(nameof(Maps))]
    public void Each_away_mission_loads_on_a_new_away_level(string map)
    {
        int seed = 18720 + Array.IndexOf(MapNames, map);
        World world = Boot(out TgTestWorld.Log log, (ulong)seed);
        float before = 0;
        using (world.Enter())
            before = Dm.world.maxz;
        object loaded = Run(world, () => load_new_z_level("_maps/RandomZLevels/" + map + ".dmm", "Away Mission", FALSE));
        Assert.Equal(TRUE, loaded);
        world.Step(10);
        using (world.Enter())
        {
            float z = Dm.world.maxz;
            Assert.Equal(before + 1, z);
            var level = (datum_space_level)SSmapping.z_list[z];
            Assert.Equal("Away Mission", level.name);
            Assert.Equal(TRUE, SSmapping.level_trait(z, ZTRAIT_AWAY));

            var inert = new SortedSet<string>(StringComparer.Ordinal);
            int atoms = 0;
            for (int x = 1; x <= Dm.world.maxx; x++)
            {
                for (int y = 1; y <= Dm.world.maxy; y++)
                {
                    turf t = locate(x, y, (int)z);
                    foreach (atom a in new atom[] { t, t.loc as atom }.Concat(t.contents.Items().OfType<atom>()))
                    {
                        atoms++;
                        if (InertSeam.IsInertType(a.GetType()))
                            inert.Add(a.GetType().Name);
                        foreach (atom inner in a is turf or area ? [] : a.contents.Items().OfType<atom>())
                        {
                            if (InertSeam.IsInertType(inner.GetType()))
                                inert.Add(inner.GetType().Name);
                        }
                    }
                }
            }
            Assert.True(atoms > 255 * 255, "the level holds " + atoms + " atoms");
            inert.ExceptWith(NotYetLive);
            Assert.True(inert.Count == 0, map + " has inert types: " + string.Join(", ", inert));
        }
        AssertNoRuntimes(log);
    }

    [Fact]
    public void The_round_start_loads_an_enabled_away_mission_whose_landmark_waits_the_beachs_delay()
    {
        World world = Boot(out TgTestWorld.Log log, 18730, state =>
        {
            state.Files.WriteText("config/config.txt", "ROUNDSTART_AWAY\nFORBID_STATION_TRAITS\n");
            state.Files.WriteText("config/awaymissionconfig.txt", "#_maps/RandomZLevels/Academy.dmm\n_maps/RandomZLevels/TheBeach.dmm\n");
        });
        using (world.Enter())
        {
            // pick_n_take took the one enabled map
            Assert.Equal(0f, GLOB.potentialRandomZlevels.len);
            float z = Dm.world.maxz;
            var away = Enumerable.Range(1, (int)SSmapping.z_list.len).Select(i => (datum_space_level)SSmapping.z_list[i])
                .Where(l => Dm.eq(l.name, "Away Mission")).ToList();
            Assert.Single(away);
            Assert.Equal(TRUE, SSmapping.level_trait(away[0].z_value, ZTRAIT_AWAY));

            // the beach's away start landmarks made one point destination, waiting tg's 5 minutes for the beach
            var points = GLOB.gateway_destinations.Items().OfType<datum_gateway_destination_point>().ToList();
            var beach = Assert.Single(points, p => Dm.eq(p.id, AWAYSTART_BEACH));
            Assert.Equal(3000f, beach.wait);
            Assert.NotEmpty(beach.target_turfs.Items());
            Assert.All(beach.target_turfs.Items(), t => Assert.Equal(away[0].z_value, ((turf)t).z));
            Assert.Empty(locate(1, 1, (int)away[0].z_value).contents.Items().OfType<obj_effect_landmark_awaystart>());
        }
        AssertNoRuntimes(log);
    }

    [Fact]
    public void Without_an_enabled_map_the_round_start_loads_no_away_level()
    {
        World world = Boot(out TgTestWorld.Log log, 18731, state =>
            state.Files.WriteText("config/config.txt", "ROUNDSTART_AWAY\nFORBID_STATION_TRAITS\n"));
        using (world.Enter())
        {
            // tg's shipped awaymissionconfig.txt enables nothing
            Assert.Equal(0f, GLOB.potentialRandomZlevels.len);
            Assert.DoesNotContain(Enumerable.Range(1, (int)SSmapping.z_list.len), i => Dm.eq(((datum_space_level)SSmapping.z_list[i]).name, "Away Mission"));
        }
        AssertNoRuntimes(log);
    }

    [Fact]
    public void An_away_start_landmark_without_a_listed_delay_waits_the_configured_gateway_delay_and_nodelay_none()
    {
        var r = new AudioRoom(9, 7, seed: 18732);
        turf a = r.In(() => locate(3, 3, 1));
        turf b = r.In(() => locate(4, 3, 1));
        r.In(() =>
        {
            var first = Dm.@new<obj_effect_landmark_awaystart_research>(a);
            var second = Dm.@new<obj_effect_landmark_awaystart_research>(b);
            var nodelay = Dm.@new<obj_effect_landmark_awaystart_nodelay>(b);
            Assert.True(Dm.truthy(QDELETED(first)) && Dm.truthy(QDELETED(second)) && Dm.truthy(QDELETED(nodelay)));
            var research = Assert.Single(GLOB.gateway_destinations.Items().OfType<datum_gateway_destination_point>(), p => Dm.eq(p.id, AWAYSTART_RESEARCH));
            Assert.Equal("research outpost away spawn", research.name);
            Assert.Equal(18000f, research.wait); // tg's gateway_delay default, 30 minutes
            Assert.Equal(new object[] { a, b }, research.target_turfs.Items().ToArray());
            var plain = Assert.Single(GLOB.gateway_destinations.Items().OfType<datum_gateway_destination_point>(), p => p.id == null);
            Assert.Equal(0f, plain.wait);
        });
        r.AssertNoRuntimes();
    }
}
