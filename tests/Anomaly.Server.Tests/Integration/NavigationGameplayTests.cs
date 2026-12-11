using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's Navigate verb through a real server and a headless client: the navigate button on the HUD (the client's Navigate key clicks it) opens
/// tg's list of destinations, and the one picked is lined on the floor for the navigator's client alone (private images of navigation.dmi on
/// their tiles, which the client lays flat and shines). The same for a cyborg, whose HUD has the button too. The human's HUD has the area
/// creator button.
/// </summary>
public class NavigationGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // A tile three to five steps from the mob in a straight line of open, unblocked floor, with a destination named "Bridge" on it.
    private static turf PlaceBridge(RealHeadlessWorld w, mob m) => In(w, () =>
    {
        turf start = get_turf(m);
        foreach (float dir in new[] { NORTH, SOUTH, EAST, WEST })
        {
            turf t = start;
            int steps = 0;
            while (steps < 5 && get_step(t, dir) is turf next && next is turf_open && !Dm.truthy(next.density)
                && !Dm.each<atom_movable>(next.contents).Any(a => Dm.truthy(a.density)))
            {
                t = next;
                steps++;
            }
            if (steps >= 3)
            {
                Dm.@new<obj_effect_landmark_navigate_destination_bridge>(t);
                return t;
            }
        }
        throw new InvalidOperationException("no open line of floor around the mob");
    });

    private static List<(string State, int X, int Y)> LineOf(RealHeadlessWorld.Player p)
    {
        ReplicaWorld replica = p.Session.Replica;
        var line = new List<(string, int, int)>();
        foreach (ImageEntry image in replica.Images.Values.OrderBy(i => i.Id))
            if (replica.TryGetAppearance(image.Appearance, out AppearanceEntry look) && NavigationShine.IsLine(replica.ResolveResource(look.Icon)))
                line.Add((replica.ResolveString(look.IconState), image.TurfX, image.TurfY));
        return line;
    }

    private static void Navigate(RealHeadlessWorld w, RealHeadlessWorld.Player p, mob m)
    {
        long button = In(w, () => Dm.each<atom_movable_screen_navigate>(m.client.screen).Single().dm_id);
        Assert.Contains(p.Session.Replica.Screen.Values, e => e.Id == button);
        Assert.True(p.Session.Click(new ClickTarget(TargetKind.Screen, button, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        UiWindowState list = Assert.Single(p.Session.Replica.UiWindows.Values, v => v.Interface == "ListInputWindow");
        Assert.Contains("Bridge", list.StaticData.Arr("items").Select(v => v.Text));
        Assert.True(p.Session.UiAct(list.Window, "submit", UiValue.ObjectOf(new[] { new KeyValuePair<string, UiValue>("entry", UiValue.Of("Bridge")) })));
        w.Run(2 * Second);
    }

    [Fact]
    public void A_human_navigates_to_a_destination_and_sees_the_line_on_the_floor()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19184, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(Second);
        Assert.True(In(w, () => Dm.each<atom_movable_screen_area_creator>(body.client.screen).Any()));
        turf bridge = PlaceBridge(w, body);

        Navigate(w, alice, body);
        List<(string State, int X, int Y)> line = LineOf(alice);
        Assert.True(line.Count >= 4, "the line: " + string.Join(" ", line));
        (int bx, int by) = In(w, () => ((int)bridge.x, (int)bridge.y));
        Assert.Equal((bx, by), (line[^1].X, line[^1].Y));
        Assert.StartsWith("0-", line[0].State);
        Assert.StartsWith("0-", line[^1].State);
        Assert.All(line.Skip(1).SkipLast(1), s => Assert.DoesNotContain("0-", s.State));
        Assert.Empty(LineOf(bob)); // the line is the navigator's alone

        // the button again takes the line away
        long button = In(w, () => Dm.each<atom_movable_screen_navigate>(body.client.screen).Single().dm_id);
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Screen, button, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Empty(LineOf(alice));
    }

    [Fact]
    public void A_cyborg_navigates_too()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19185, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(Second);
        In(w, () => Waiting.NoSleep(body.Robotize()));
        w.Run(2 * Second);
        mob borg = In(w, () => Dm.each<client>(GLOB.clients).First(c => c.key as string == "Alice").mob);
        Assert.IsType<mob_living_silicon_robot>(borg);
        turf bridge = PlaceBridge(w, borg);

        Navigate(w, alice, borg);
        List<(string State, int X, int Y)> line = LineOf(alice);
        Assert.True(line.Count >= 4, "the line: " + string.Join(" ", line));
        (int bx, int by) = In(w, () => ((int)bridge.x, (int)bridge.y));
        Assert.Equal((bx, by), (line[^1].X, line[^1].Y));
    }
}
