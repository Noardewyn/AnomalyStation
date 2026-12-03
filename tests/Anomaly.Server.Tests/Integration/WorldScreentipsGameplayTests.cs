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
/// tg's screentips of the world's machines, structures and turfs, ported: through a real server and a headless client, a human
/// looks at a conveyor switch, a ChemMaster, a wall and a table with an empty hand or a held tool, and the server's answer carries
/// tg's lines; where a line names a click, the click does what it says.
/// </summary>
public class WorldScreentipsGameplayTests
{
    private const int Second = 20;
    private const int X = 10, Y = 10;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // clears the human's tile and the next one east to iron floor, empties her hands, and builds the thing to look at on the east tile
    private static T Beside<T>(RealHeadlessWorld w, mob_living_carbon_human body, Func<turf, T> make) => In(w, () =>
    {
        int z = (int)Dm.num(body.z);
        for (int cx = X; cx <= X + 1; cx++)
        {
            turf cell = locate(cx, Y, z);
            foreach (obj thing in Dm.each_cast<obj>(cell).ToList())
                qdel(thing);
            if (cell is not turf_open_floor_iron)
                Waiting.NoSleep(cell.ChangeTurf(typeof(turf_open_floor_iron)));
        }
        foreach (obj_item item in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
            if (item != null)
                qdel(item);
        Waiting.NoSleep(body.forceMove(locate(X, Y, z)));
        return make(locate(X + 1, Y, z));
    });

    // puts a fresh item made by make (none for null) in the human's active hand, looks away and back at target, and returns the click lines
    private static List<ContextHint> Look(RealHeadlessWorld w, RealHeadlessWorld.Player player, mob_living_carbon_human body, List<ContextHintsMessage> hints,
        ClickTarget target, Func<obj_item> make)
    {
        int z = (int)In(w, () => Dm.num(body.z));
        In(w, () =>
        {
            if (body.get_active_held_item() is obj_item old)
                qdel(old);
            return make is null ? null : Waiting.NoSleep(body.put_in_active_hand(make()));
        });
        Assert.True(player.Session.Hover(new ClickTarget(TargetKind.Turf, 0, X, Y + 1, z), w.Now));
        w.Run(4);
        int before = hints.Count;
        Assert.True(player.Session.Hover(target, w.Now));
        w.Run(4);
        Assert.True(hints.Count > before, "the server answered the look");
        return hints.Last().Hints.Where(h => h.Action == ContextHintAction.Click).ToList();
    }

    private static string Seen(List<ContextHint> lines) => string.Join(" | ", lines.Select(h => $"{h.Button} {h.Modifiers} {h.Label}"));

    // tg's switch context (conveyor.dm:479): an empty hand toggles forwards and backwards, and the left click the hint names sets the belts going
    [Fact]
    public void A_conveyor_switch_names_its_toggles_and_the_left_click_turns_it_forwards()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15211, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        var lever = Beside(w, body, at => Dm.@new<obj_machinery_conveyor_switch>(at));
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        var target = new ClickTarget(TargetKind.Entity, In(w, () => lever.dm_id), 0, 0, 0, 16, 16);

        List<ContextHint> hand = Look(w, alice, body, hints, target, null);
        Assert.True(hand.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, "Toggle forwards")), Seen(hand));
        Assert.True(hand.Contains(new ContextHint(ClickButton.Right, ClickModifiers.None, "Toggle backwards")), Seen(hand));
        List<ContextHint> multitool = Look(w, alice, body, hints, target, () => Dm.@new<obj_item_multitool>(body.loc));
        Assert.True(multitool.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, "Set speed")), Seen(multitool));

        Look(w, alice, body, hints, target, null);
        Assert.Equal(0f, In(w, () => Dm.num(lever.position)));
        Assert.True(alice.Session.Click(target, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Equal(1f, In(w, () => Dm.num(lever.position))); // forwards, the click the hint named
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    // tg's ChemMaster context (chem_master.dm:58): an empty hand's right click removes the beaker, a screwdriver opens the panel
    [Fact]
    public void A_chem_master_names_its_beaker_and_panel_lines()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15212, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        var master = Beside(w, body, at => Dm.@new<obj_machinery_chem_master>(at));
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        var target = new ClickTarget(TargetKind.Entity, In(w, () => master.dm_id), 0, 0, 0, 16, 16);

        List<ContextHint> hand = Look(w, alice, body, hints, target, null);
        Assert.True(hand.Contains(new ContextHint(ClickButton.Right, ClickModifiers.None, "Remove beaker")), Seen(hand));
        List<ContextHint> screwdriver = Look(w, alice, body, hints, target, () => Dm.@new<obj_item_screwdriver>(body.loc));
        Assert.True(screwdriver.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, "Open panel")), Seen(screwdriver));
        List<ContextHint> beaker = Look(w, alice, body, hints, target, () => Dm.@new<obj_item_reagent_containers_cup_beaker>(body.loc));
        Assert.True(beaker.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, "Insert beaker")), Seen(beaker));

        Assert.True(alice.Session.Click(target, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.NotNull(In(w, () => master.beaker)); // the beaker went in, as the hint said
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    // tg's wall context (walls.dm:63) names rods' wall support and nothing for a welder; a table's (tables_racks.dm:183) a wrench's
    // deconstruction and, through its bare-hand element, the flip
    [Fact]
    public void A_wall_and_a_table_name_tgs_tool_lines()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15213, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        var table = Beside(w, body, at => Dm.@new<obj_structure_table>(at));
        In(w, () => Waiting.NoSleep(locate(X, Y - 1, z).ChangeTurf(typeof(turf_closed_wall))));
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;

        var wall = new ClickTarget(TargetKind.Turf, 0, X, Y - 1, z);
        List<ContextHint> rods = Look(w, alice, body, hints, wall, () => Dm.@new<obj_item_stack_rods>(body.loc));
        Assert.True(rods.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, "Build Wall Support")), Seen(rods));
        List<ContextHint> welder = Look(w, alice, body, hints, wall, () => Dm.@new<obj_item_weldingtool>(body.loc));
        Assert.DoesNotContain(welder, h => h.Label == "Build Wall Support");

        var top = new ClickTarget(TargetKind.Entity, In(w, () => table.dm_id), 0, 0, 0, 16, 16);
        List<ContextHint> hand = Look(w, alice, body, hints, top, null);
        Assert.True(hand.Contains(new ContextHint(ClickButton.Right, ClickModifiers.None, "Flip")), Seen(hand));
        List<ContextHint> wrench = Look(w, alice, body, hints, top, () => Dm.@new<obj_item_wrench>(body.loc));
        Assert.True(wrench.Contains(new ContextHint(ClickButton.Right, ClickModifiers.None, "Deconstruct")), Seen(wrench));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
