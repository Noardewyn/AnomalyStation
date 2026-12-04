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
/// ui-overhaul.md 18, "Things here": the grid of a pile through a real server and a raw headless client. The grid's state and decisions
/// (Shared/Play/ThingsHereState) run on the client's real replica as GameScene.ThingsHere runs them, the pointer given as screen points on a
/// 1280 x 720 window, and every click is sent as the scene sends it. Godot's part (the freed pointer and its warp, the drawing, the Esc key's
/// routing to the item wheel first) is not driven here.
/// </summary>
public class ThingsHereGameplayTests
{
    private const int Second = 20;
    private const float W = 1280f, H = 720f, Size = 1f;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    // the server's answer to the hover of a target, as the scene hands it to the wheel (OnHints)
    private static ContextHintsMessage Hints(RealHeadlessWorld w, RealHeadlessWorld.Player p, ClickTarget target)
    {
        w.Run(Second); // past the hover interval since the last hover
        var answers = new List<ContextHintsMessage>();
        p.Client.ContextHintsReceived += answers.Add;
        p.Session.Rehover();
        Assert.True(p.Session.Hover(target, w.Now));
        w.Run(Second);
        p.Client.ContextHintsReceived -= answers.Add;
        ContextHintsMessage hints = answers.LastOrDefault(h => KeyChips.AnswerFor(h, target) != null);
        Assert.True(hints != null, $"no hints for #{target.Id}");
        p.Session.Hover(ClickTarget.None, w.Now + 1);
        w.Run(Second);
        return hints;
    }

    // the scene's TileOfTarget for a thing: the tile its replica says it lies on
    private static (int X, int Y, int Z) TileOf(RealHeadlessWorld.Player p, long id)
    {
        Assert.True(p.Session.Replica.TryGet(id, out ReplicaEntity e));
        return (e.State.X, e.State.Y, e.State.Z);
    }

    // a press of the pointer on the cell of the thing `id` (visible on the grid's first rows), as OnThingsHereMouse hands it to the state
    private static int PressOn(ThingsHereState grid, long id)
    {
        int index = grid.Items.FindIndex(e => e.Id == id);
        Assert.True(index >= 0, $"#{id} is not listed");
        (float x, float y) = grid.CellCentre(index);
        int item = grid.Press(x, y, W, H, Size);
        Assert.Equal(index, item);
        Assert.Equal(id, grid.Aimed);
        return item;
    }

    private static string Follow(ThingsHereState grid, RealHeadlessWorld.Player p, (float X, float Y)? pointer = null)
    {
        string why = grid.Follow(p.Session.Replica, p.Session.Replica.OwnEntity, W, H, Size, pointer);
        if (why != null)
            grid.Close(); // UpdateThingsHere closes on any reason
        return why;
    }

    [Fact]
    public void The_grid_lists_the_pile_clicks_and_wheels_its_things_and_closes_when_the_pile_empties_or_the_player_leaves()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7631, TimeoutSteps = 12000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var her = (mob_living_carbon_human)w.MobOf(alice);
        obj_item wrench = null, screwdriver = null, crowbar = null;
        In(w, () =>
        {
            foreach (obj_item held in new[] { her.get_item_for_held_index(1) as obj_item, her.get_item_for_held_index(2) as obj_item })
                if (held != null)
                    qdel(held);
            turf east = get_step(her, Dm.EAST);
            wrench = Dm.@new<obj_item_wrench>(east);
            screwdriver = Dm.@new<obj_item_screwdriver>(east);
            crowbar = Dm.@new<obj_item_crowbar>(east);
            return 0;
        });
        w.Run(2 * Second);
        int runtimes = w.World.RuntimeErrorCount;
        var chat = new List<ServerText>();
        alice.Client.ServerTextReceived += chat.Add;
        ReplicaWorld replica = alice.Session.Replica;
        long own = replica.OwnEntity;
        (int X, int Y, int Z) tile = TileOf(alice, wrench.dm_id);
        var pile = new List<ReplicaEntity>();
        ThingsHereState.PileOn(replica, own, tile, pile);
        Assert.Equal(new[] { wrench.dm_id, screwdriver.dm_id, crowbar.dm_id }.OrderBy(i => i), pile.Select(e => e.Id).OrderBy(i => i));

        // the world wheel on the wrench offers "Things here" (the pile has more than one thing); picking it opens the grid on the wrench's tile,
        // the first thing aimed
        List<RadialEntry> wheel = RadialModel.Build(Hints(w, alice, On(wrench)), pile.Count, targetIsEntity: true);
        Assert.Contains(wheel, e => e.Kind == RadialKind.ThingsHere);
        var grid = new ThingsHereState();
        Assert.True(grid.Open(tile, replica, own, W, H, Size));
        Assert.True(grid.IsOpen);
        Assert.Equal(pile.Select(e => e.Id), grid.Items.Select(e => e.Id));
        Assert.Equal(grid.Items[0].Id, grid.Aimed);
        Assert.Equal(3, grid.Layout.Count);
        Assert.Null(Follow(grid, alice));

        // the pointer over the crowbar's cell aims it
        (float cx, float cy) = grid.CellCentre(grid.Items.FindIndex(e => e.Id == crowbar.dm_id));
        Assert.Null(Follow(grid, alice, (cx, cy)));
        Assert.Equal(crowbar.dm_id, grid.Aimed);

        // a Shift+left click on the wrench's cell is tg's examine of the wrench and leaves the grid open
        int item = PressOn(grid, wrench.dm_id);
        Assert.Equal(wrench.dm_id, grid.TargetOf(item).Id);
        Assert.False(ThingsHereState.ClickCloses(ClickModifiers.Shift));
        chat.Clear();
        Assert.True(alice.Session.Click(grid.TargetOf(item), ClickButton.Left, ClickModifiers.Shift));
        w.Run(Second);
        Assert.Contains(chat, t => t.Html.Contains("boxed_message", StringComparison.Ordinal) && t.Html.Contains("wrench", StringComparison.OrdinalIgnoreCase));
        Assert.Null(Follow(grid, alice));
        Assert.True(grid.IsOpen);
        Assert.Same(In(w, () => get_step(her, Dm.EAST)), In(w, () => wrench.loc));

        // a plain left click on it is tg's click with the empty hand: she picks it up, and the grid closes
        item = PressOn(grid, wrench.dm_id);
        Assert.True(ThingsHereState.ClickCloses(ClickModifiers.None));
        Assert.True(alice.Session.Click(grid.TargetOf(item), ClickButton.Left, ClickModifiers.None));
        Assert.True(grid.Close());
        w.Run(Second);
        Assert.Same(wrench, In(w, () => her.get_active_held_item()));
        Assert.False(grid.IsOpen);

        // opened again: the wrench has left the tile, so it has left the list
        Assert.True(grid.Open(tile, replica, own, W, H, Size));
        Assert.Equal(new[] { screwdriver.dm_id, crowbar.dm_id }.OrderBy(i => i), grid.Items.Select(e => e.Id).OrderBy(i => i));

        // a right click on the screwdriver's cell opens its world wheel (OpenItemWheel: RadialModel.Build on it, no "Things here") at the cell
        item = PressOn(grid, screwdriver.dm_id);
        ClickTarget screw = grid.TargetOf(item);
        var itemWheel = new RadialModel();
        itemWheel.OpenSticky(RadialModel.Build(Hints(w, alice, screw), 0, targetIsEntity: true));
        Assert.Equal(RadialPhase.Open, itemWheel.Phase);
        Assert.DoesNotContain(itemWheel.Entries, e => e.Kind == RadialKind.ThingsHere);
        Assert.Contains(itemWheel.Entries, e => e.Kind == RadialKind.Examine);
        // while it is open the pointer does not aim the grid (no pointer given), and the grid stays
        Assert.Null(Follow(grid, alice));
        Assert.Equal(screwdriver.dm_id, grid.Aimed);

        // Esc closes the item's wheel only (GameScene.CloseTopWindow asks Escape, then CloseInventoryMenu resets the wheel): back to the grid,
        // still open and following the pile, its aim free again; the next Esc would close the grid
        Assert.Equal(ThingsEsc.ItemWheel, grid.Escape(itemWheel.Phase == RadialPhase.Open));
        itemWheel.Reset();
        Assert.Equal(RadialPhase.Closed, itemWheel.Phase);
        Assert.Equal(ThingsEsc.Grid, grid.Escape(itemWheel.Phase == RadialPhase.Open));
        Assert.Null(Follow(grid, alice));
        Assert.True(grid.IsOpen);
        Assert.Equal(2, grid.Items.Count);
        Assert.Null(Follow(grid, alice, grid.CellCentre(grid.Items.FindIndex(e => e.Id == crowbar.dm_id))));
        Assert.Equal(crowbar.dm_id, grid.Aimed);
        // so do Cancel and a click in the centre (the sticky wheel's end in OnMouseButton)
        foreach (string aim in new[] { "Cancel", "centre" })
        {
            item = PressOn(grid, screwdriver.dm_id);
            itemWheel.OpenSticky(RadialModel.Build(Hints(w, alice, grid.TargetOf(item)), 0, targetIsEntity: true));
            if (aim == "Cancel")
                Assert.True(itemWheel.AimAtLabel("Cancel"));
            else
                itemWheel.AimAt(0, 0);
            RadialOutcome end = itemWheel.Confirm(out RadialEntry cancelled);
            Assert.False(ThingsHereState.WheelEndCloses(end, cancelled), aim);
            Assert.Null(Follow(grid, alice));
            Assert.True(grid.IsOpen, aim);
        }

        // the wheel again, and a pick: Examine runs on the screwdriver (tg's Shift+left click on it) and closes everything
        item = PressOn(grid, screwdriver.dm_id);
        itemWheel.OpenSticky(RadialModel.Build(Hints(w, alice, grid.TargetOf(item)), 0, targetIsEntity: true));
        Assert.True(itemWheel.AimAtLabel("Examine"));
        Assert.Equal(RadialOutcome.Choice, itemWheel.Confirm(out RadialEntry picked));
        Assert.Equal(RadialKind.Examine, picked.Kind);
        chat.Clear();
        Assert.True(alice.Session.Click(grid.TargetOf(item), picked.Button, picked.Modifiers));
        w.Run(Second);
        Assert.Contains(chat, t => t.Html.Contains("boxed_message", StringComparison.Ordinal) && t.Html.Contains("screwdriver", StringComparison.OrdinalIgnoreCase));
        Assert.True(ThingsHereState.WheelEndCloses(RadialOutcome.Choice, picked));
        Assert.True(grid.Close());

        // it closes by itself when the pile empties: the screwdriver (aimed) and the crowbar go away on the server
        Assert.True(grid.Open(tile, replica, own, W, H, Size));
        PressOn(grid, screwdriver.dm_id);
        In(w, () =>
        {
            qdel(screwdriver);
            return 0;
        });
        w.Run(Second);
        Assert.Null(Follow(grid, alice)); // the crowbar is still there
        Assert.Equal(crowbar.dm_id, Assert.Single(grid.Items).Id);
        Assert.Equal(0, grid.Aimed); // the aimed thing left the tile
        In(w, () =>
        {
            qdel(crowbar);
            return 0;
        });
        w.Run(Second);
        Assert.Equal("the pile is empty", Follow(grid, alice));
        Assert.False(grid.IsOpen);
        Assert.Equal(ThingsEsc.None, grid.Escape(false)); // Esc goes on to the windows behind

        // and when she leaves its reach: a new pile, then she is moved two tiles west of it
        In(w, () =>
        {
            turf east = get_step(her, Dm.EAST);
            Dm.@new<obj_item_wrench>(east);
            Dm.@new<obj_item_screwdriver>(east);
            return 0;
        });
        w.Run(Second);
        Assert.True(grid.Open(tile, replica, own, W, H, Size));
        Assert.Null(Follow(grid, alice));
        In(w, () => Waiting.NoSleep(her.forceMove(get_step(get_step(her, Dm.WEST), Dm.WEST))));
        w.Run(2 * Second);
        Assert.Equal("out of reach", Follow(grid, alice));
        Assert.False(grid.IsOpen);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
