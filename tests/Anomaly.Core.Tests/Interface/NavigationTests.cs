using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// tg's Navigate verb (mob/living/navigation.dm): the path to a destination is laid as a line of images on its tiles for the navigator's
/// client alone (navigation.dmi's "[dir_1]-[dir_2]" states, cyan, on the game plane at HIGH_PIPE_LAYER), with tg's cooldowns; the verb
/// again, or death, takes the line away; a way up or down is the nearest ladder or staircase going there; a navigate destination landmark
/// names its tile in GLOB.navigate_destinations.
/// </summary>
public class NavigationTests
{
    private const int Second = 20;

    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static List<image> Line(AudioRoom r, mob_living bob) => r.In(() => Dm.each<image>(bob.client.navigation_images).ToList());

    private static void LayPath(AudioRoom r, mob_living bob, int x, int y)
    {
        r.In(() => bob.create_navigation_line(locate(x, y, 1)));
        r.Step(Second);
    }

    [Fact]
    public void A_path_east_is_lined_with_tgs_icon_states_on_the_navigators_client()
    {
        (AudioRoom r, mob_living_carbon_human bob) = Room(19180);
        float before = r.In(() => world.time);
        LayPath(r, bob, 8, 4);

        List<image> line = Line(r, bob);
        // the start tile to the target's: the first image points east only, the last west only, the others both ways
        Assert.Equal(new[] { "0-4", "4-8", "4-8", "4-8", "4-8", "0-8" }, line.Select(i => i.icon_state as string).ToArray());
        Assert.Equal(Enumerable.Range(3, 6), line.Select(i => (int)((turf)i.loc).x));
        Assert.All(line, i =>
        {
            Assert.EndsWith("icons/effects/navigation.dmi", Dm.str(i.icon));
            Assert.Equal(HIGH_PIPE_LAYER, Dm.num(i.layer));
            Assert.Equal(GAME_PLANE, Dm.num(i.plane));
            Assert.Equal(150f, Dm.num(i.alpha)); // the shine's loop ends where its fade in did
            Assert.Equal("#00ffff", Dm.str(i.color), ignoreCase: true);
        });
        Assert.True(r.In(() => line.All(i => bob.client.images.Contains(i))));
        Assert.False(r.In(() => Dm.truthy(bob.navigating)));
        Assert.Equal(before + 15 * SECONDS, r.In(() => bob.navigate_cooldown), 1f);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_verb_again_takes_the_line_away_and_death_does_too()
    {
        (AudioRoom r, mob_living_carbon_human bob) = Room(19181);
        LayPath(r, bob, 3, 7);
        List<image> line = Line(r, bob);
        Assert.Equal(new[] { "0-1", "1-2", "1-2", "0-2" }, line.Select(i => i.icon_state as string).ToArray());

        r.In(() => bob.navigate());
        r.Step(2);
        Assert.Empty(Line(r, bob));
        Assert.False(r.In(() => line.Any(i => bob.client.images.Contains(i))));

        // on cooldown the verb lays nothing (the line is gone, so it does not remove one either)
        r.In(() => bob.navigate());
        r.Step(Second);
        Assert.Empty(Line(r, bob));

        LayPath(r, bob, 8, 4);
        Assert.NotEmpty(Line(r, bob));
        r.In(() => Waiting.NoSleep(bob.death()));
        r.Step(2);
        Assert.Empty(Line(r, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_way_up_is_the_nearest_ladder_going_up_and_none_going_down_lays_nothing()
    {
        (AudioRoom r, mob_living_carbon_human bob) = Room(19182);
        (obj_structure_ladder far, obj_structure_ladder near, obj_structure_ladder flat) = r.In(() =>
        {
            var partner = Dm.@new<obj_structure_ladder>(locate(9, 7, 1));
            var a = Dm.@new<obj_structure_ladder>(locate(9, 2, 1));
            var b = Dm.@new<obj_structure_ladder>(locate(5, 5, 1));
            var c = Dm.@new<obj_structure_ladder>(locate(4, 4, 1));
            a.up = partner;
            b.up = partner;
            return (a, b, c);
        });
        Assert.Same(near, r.In(() => bob.find_nearest_stair_or_ladder(UP)));
        Assert.Null(r.In(() => bob.find_nearest_stair_or_ladder(DOWN)));
        Assert.Null(r.In(() => bob.find_nearest_stair_or_ladder(NORTH)));
        Assert.NotSame(far, near);
        Assert.NotNull(flat);

        float before = r.In(() => world.time);
        r.In(() => bob.create_navigation_line(DOWN));
        r.Step(Second);
        Assert.Empty(Line(r, bob));
        Assert.Equal(before + 5 * SECONDS, r.In(() => bob.navigate_cooldown), 1f); // a way up or down: the shorter cooldown

        r.In(() => bob.navigate_cooldown = 0);
        r.In(() => bob.create_navigation_line(UP));
        r.Step(Second);
        List<image> line = Line(r, bob);
        Assert.NotEmpty(line);
        Assert.Same(r.In(() => get_turf(near)), line[^1].loc);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_navigate_destination_names_its_tile_by_its_area()
    {
        var r = new AudioRoom(11, 9, seed: 19183);
        turf spot = r.In(() => locate(6, 6, 1) as turf);
        r.In(() => Dm.@new<obj_effect_landmark_navigate_destination>(spot));
        r.Step(2);
        Assert.Equal(r.In(() => get_area_name(spot, format_text: TRUE)), r.In(() => GLOB.navigate_destinations[spot]));
        Assert.Empty(r.In(() => Dm.each<obj_effect_landmark_navigate_destination>(spot.contents).ToList()));
        r.AssertNoRuntimes();
    }
}
