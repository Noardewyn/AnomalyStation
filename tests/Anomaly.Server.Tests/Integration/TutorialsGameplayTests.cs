using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's switch hands tutorial through the real server, its database and a headless client: a new player who hits an item with an item
/// while the other hand is empty sees the hand's picture and the instruction on their screen; swapping hands and picking something up
/// finishes it, the server's database keeps that, and the player never sees it again.
/// </summary>
public class TutorialsGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void ClickEntity(RealHeadlessWorld w, RealHeadlessWorld.Player p, atom target)
        => Assert.True(p.Session.Click(new ClickTarget(TargetKind.Entity, In(w, () => target.dm_id), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));

    private static atom_movable_screen_tutorial_instruction Instruction(RealHeadlessWorld w, mob who)
        => In(w, () => Dm.each<object>(who.client.screen).OfType<atom_movable_screen_tutorial_instruction>().FirstOrDefault());

    private static obj_item_wrench WrenchBeside(RealHeadlessWorld w, mob who) => In(w, () =>
    {
        turf here = get_turf(who);
        return Dm.@new<obj_item_wrench>(locate(Dm.num(here.x) + 1, Dm.num(here.y), Dm.num(here.z)));
    });

    [Fact]
    public void A_new_player_gets_the_switch_hands_tutorial_once()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19213, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(Second);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        Assert.NotNull(In(w, () => bobMob.client.player_join_date)); // the player row's firstseen
        using (w.World.Enter())
        {
            Waiting.NoSleep(bobMob.drop_all_held_items());
            Waiting.NoSleep(bobMob.put_in_active_hand(Dm.@new<obj_item_crowbar>(bobMob.loc)));
        }

        ClickEntity(w, bob, WrenchBeside(w, bobMob));
        w.Run(Second);
        atom_movable_screen_tutorial_instruction shown = Instruction(w, bobMob);
        Assert.NotNull(shown);
        Assert.Contains("hand", In(w, () => shown.instruction_text.maptext as string));
        long id = In(w, () => shown.dm_id);
        Assert.Contains(bob.Session.Replica.Screen.Values, e => e.Id == id); // drawn on the client's screen

        bob.Session.Keybinding(KeybindingCode.SwapHands);
        w.Run(4);
        Assert.Contains("Pick something up!", In(w, () => shown.instruction_text.maptext as string));
        obj_item_wrench wrench = WrenchBeside(w, bobMob);
        w.Run(2);
        ClickEntity(w, bob, wrench);
        w.Run(2 * Second);
        Assert.Same(wrench, In(w, () => bobMob.get_active_held_item()));
        Assert.Null(Instruction(w, bobMob));
        Assert.DoesNotContain(bob.Session.Replica.Screen.Values, e => e.Id == id);
        Assert.Contains(("bob", "switch_hands"), w.Host.Database.TutorialCompletions(new[] { "bob" }));

        // with the other hand empty again, another hit shows nothing
        bob.Session.Keybinding(KeybindingCode.SwapHands);
        w.Run(4);
        using (w.World.Enter())
            Waiting.NoSleep(bobMob.dropItemToGround(bobMob.get_inactive_held_item() as obj_item));
        ClickEntity(w, bob, WrenchBeside(w, bobMob));
        w.Run(Second);
        Assert.Null(Instruction(w, bobMob));
    }
}
