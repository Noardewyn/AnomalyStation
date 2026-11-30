using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's screentips for doors, atmos devices and the tracking beacon, ported: through a real server and a headless client, a human looks at each
/// and the server's answer carries tg's lines; where a line names a click, the click does what it says.
/// </summary>
public class ScreentipsGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // clears the human's tile and the next one east to iron floor, empties her hands, and builds the thing to look at on the east tile
    private static T Beside<T>(RealHeadlessWorld w, mob_living_carbon_human body, int x, int y, Func<turf, T> make) => In(w, () =>
    {
        int z = (int)Dm.num(body.z);
        for (int cx = x; cx <= x + 1; cx++)
        {
            turf cell = locate(cx, y, z);
            foreach (obj thing in Dm.each_cast<obj>(cell).ToList())
                qdel(thing);
            if (cell is not turf_open_floor_iron)
                Waiting.NoSleep(cell.ChangeTurf(typeof(turf_open_floor_iron)));
        }
        foreach (obj_item item in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
            if (item != null)
                qdel(item);
        Waiting.NoSleep(body.forceMove(locate(x, y, z)));
        return make(locate(x + 1, y, z));
    });

    // tg's door context (door.dm:155, airlock.dm:751): an airlock names the hand's open, a crowbar's pry and a welder's weld and repair
    [Fact]
    public void An_airlock_names_tgs_tool_lines()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4604, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        const int X = 10, Y = 10;
        obj_machinery_door_airlock door = Beside(w, body, X, Y, at => Dm.@new<obj_machinery_door_airlock>(at));
        w.Run(Second);
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        var target = new ClickTarget(TargetKind.Entity, In(w, () => door.dm_id), 0, 0, 0, 16, 16);
        List<ContextHint> With(Func<obj_item> make)
        {
            In(w, () =>
            {
                if (body.get_active_held_item() is obj_item old)
                    qdel(old);
                return make is null ? null : Waiting.NoSleep(body.put_in_active_hand(make()));
            });
            Assert.True(alice.Session.Hover(new ClickTarget(TargetKind.Turf, 0, X, Y + 1, z), w.Now));
            w.Run(4);
            int before = hints.Count;
            Assert.True(alice.Session.Hover(target, w.Now));
            w.Run(4);
            Assert.True(hints.Count > before, "the server answered the look");
            return hints.Last().Hints.Where(h => h.Action == ContextHintAction.Click).ToList();
        }

        Assert.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, "Open"), With(null));
        Assert.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, "Pry open"), With(() => Dm.@new<obj_item_crowbar>(body.loc)));
        List<ContextHint> welder = With(() => Dm.@new<obj_item_weldingtool>(body.loc));
        Assert.Contains(new ContextHint(ClickButton.Right, ClickModifiers.None, "Weld shut"), welder);
        Assert.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, "Repair"), welder);
    }

    // tg's pump context (pump.dm:31): the pump names its Ctrl click and its Alt click, and the Ctrl click the hint names turns it on
    [Fact]
    public void A_pump_names_its_ctrl_and_alt_clicks_and_the_ctrl_click_turns_it_on()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4605, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        var pump = Beside(w, body, 10, 10, at => Dm.@new<obj_machinery_atmospherics_components_binary_pump>(at));
        w.Run(Second);
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        var target = new ClickTarget(TargetKind.Entity, In(w, () => pump.dm_id), 0, 0, 0, 16, 16);
        Assert.True(alice.Session.Hover(target, w.Now));
        w.Run(4);
        List<ContextHint> lines = hints.Last(h => h.Target == target.Id).Hints;
        string seen = string.Join(" | ", lines.Select(h => $"{h.Button} {h.Modifiers} {h.Label} {h.Action}"));
        Assert.False(In(w, () => Dm.truthy(pump.on)));
        Assert.True(lines.Contains(new ContextHint(ClickButton.Left, ClickModifiers.Ctrl, "Turn on")), seen);
        Assert.True(lines.Contains(new ContextHint(ClickButton.Left, ClickModifiers.Alt, "Maximize target pressure")), seen);

        Assert.True(alice.Session.Click(target, ClickButton.Left, ClickModifiers.Ctrl));
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(pump.on)), "the Ctrl click the hint names turned the pump on");
    }

    // tg's beacon context (beacon.dm:26): an empty hand's right click is named "Toggle beacon", and the click turns the beacon off
    [Fact]
    public void A_tracking_beacon_names_its_right_click_and_the_click_toggles_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4606, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        var beacon = Beside(w, body, 10, 10, at => Dm.@new<obj_item_beacon>(at));
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        var target = new ClickTarget(TargetKind.Entity, In(w, () => beacon.dm_id), 0, 0, 0, 16, 16);
        Assert.True(alice.Session.Hover(target, w.Now));
        w.Run(4);
        Assert.Contains(new ContextHint(ClickButton.Right, ClickModifiers.None, "Toggle beacon"), hints.Last(h => h.Target == target.Id).Hints);

        Assert.True(In(w, () => Dm.truthy(beacon.enabled)));
        Assert.True(alice.Session.Click(target, ClickButton.Right, ClickModifiers.None));
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(beacon.enabled)), "the right click the hint names turned the beacon off");
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
