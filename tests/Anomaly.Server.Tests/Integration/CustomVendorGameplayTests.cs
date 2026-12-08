using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's custom vendor and spray can on a real server, through the players' clients. Bob swipes his ID on a custom vendor to own it and
/// puts a candy bar he priced into it; Alice's client opens tg's Vending window with the candy bar's card drawn from its sprite at Bob's price,
/// and her click on it buys it: her account pays Bob's and the candy bar comes into her hand. Then Bob sprays his can into Alice's face, and
/// both clients draw the paint on her face.
/// </summary>
public class CustomVendorGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    private static UiNode Shown(TguiWindows windows, ReplicaWorld replica, int index)
    {
        windows.Sync(replica.UiWindows, 1280, 720, 1);
        return windows.Get(index)?.Content;
    }

    private static List<string> States(ReplicaWorld replica, atom a)
    {
        ReplicaEntity seen = replica.Entities.Single(e => e.Id == a.dm_id);
        return CrewOutfitTests.Icons(replica, seen.State.Appearance).Select(i => i.State).ToList();
    }

    // a jumpsuit and an ID card with a bank account holding the credits, in the ID slot
    private static (obj_item_card_id Card, datum_bank_account Account) Funds(mob_living_carbon_human who, float credits)
    {
        if (who.w_uniform == null)
            Waiting.NoSleep(who.equip_to_slot_or_del(Dm.@new<obj_item_clothing_under_color_grey>(who.loc), ITEM_SLOT_ICLOTHING));
        if (who.wear_id != null) // a joined crewman's own card goes: this one carries the test's account
            qdel(who.wear_id);
        var card = Dm.@new<obj_item_card_id_advanced>(who.loc);
        Waiting.NoSleep(who.equip_to_slot_or_del(card, ITEM_SLOT_ID));
        var account = Dm.@new<datum_bank_account>(who.real_name, SSjob.get_job_type(typeof(datum_job_assistant)), 1, TRUE);
        account.paydays_to_skip = 1000; // the economy's first payday lands at a random moment after the round starts: keep it off the balances
        account.adjust_money(credits);
        card.set_account(account);
        return (card, account);
    }

    [Fact]
    public void A_crewman_stocks_his_custom_vendor_and_another_buys_from_its_window_then_a_spray_can_paints_her_face()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16310, TimeoutSteps = 8000 });
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e =>
        {
            output.WriteLine("RUNTIME: " + e);
            runtimes.Add(e.ToString());
        };
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        var bobTexts = new List<ServerText>();
        bob.Client.ServerTextReceived += bobTexts.Add;

        // the vendor stands north of Alice, Bob east of her: both reach it
        var (vendor, bobAccount, aliceAccount) = In(w, () =>
        {
            Waiting.NoSleep(bobMob.forceMove(get_step(aliceMob, EAST)));
            (get_area(aliceMob) as area).requires_power = FALSE;
            var v = Dm.@new<obj_machinery_vending_custom>(get_step(aliceMob, NORTH));
            foreach (obj_item held in Dm.each<obj_item>(bobMob.held_items))
                qdel(held);
            return (v, Funds(bobMob, 0).Account, Funds(aliceMob, 100).Account);
        });
        w.Run(Second);
        Assert.False(In(w, () => InertSeam.IsInert(vendor)));

        // Bob swipes his ID card on it, then puts in a candy bar he priced
        Do(w, () => Waiting.NoSleep(bobMob.put_in_active_hand(bobMob.wear_id)));
        w.Run(2);
        Assert.True(bob.Session.Click(On(vendor), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Same(bobAccount, In(w, () => vendor.linked_account));
        var candy = In(w, () =>
        {
            Waiting.NoSleep(bobMob.equip_to_slot_or_del(bobMob.get_active_held_item() as obj_item, ITEM_SLOT_ID));
            var c = Dm.@new<obj_item_food_candy>(bobMob.loc);
            c.custom_price = 30;
            Waiting.NoSleep(bobMob.put_in_active_hand(c));
            return c;
        });
        w.Run(Second);
        Assert.True(bob.Session.Click(On(vendor), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(In(w, () => candy.loc) == vendor, "the candy did not go in: " + string.Join(" | ", bobTexts.Select(t => t.Html)));

        // Alice's client opens tg's Vending window: the candy bar's card, drawn from its sprite, at Bob's price
        ReplicaWorld replica = alice.Session.Replica;
        var windows = new TguiWindows
        {
            SendAct = (window, action, parameters) => alice.Session.UiAct(window, action, parameters),
            SendClose = window => alice.Session.UiClose(window),
        };
        Assert.True(alice.Session.Click(On(vendor), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        UiWindowState window = Assert.Single(replica.UiWindows.Tgui());
        Assert.Equal("Vending", window.Interface);
        UiNode content = Shown(windows, replica, window.Window);
        List<UiNode> cards = content.Walk().Where(n => n.Kind == UiKind.ImageButton).ToList();
        output.WriteLine("the window shows: " + string.Join(" | ", cards.Select(c => c.AllText() + " " + c.DmIcon + ":" + c.DmIconState + (c.Disabled ? " (disabled)" : ""))));
        UiNode card = Assert.Single(cards);
        Assert.False(card.Disabled);
        Assert.Equal(("icons/obj/food/food.dmi", "candy"), (card.DmIcon, card.DmIconState));
        Assert.Contains("30", card.AllText());

        // her click on the card buys it
        card.OnClick();
        w.Run(Second);
        Assert.Same(candy, In(w, () => aliceMob.get_active_held_item()));
        Assert.Equal(70f, In(w, () => aliceAccount.account_balance));
        Assert.Equal(30f, In(w, () => bobAccount.account_balance));
        alice.Session.UiClose(window.Window);
        w.Run(Second);

        // Bob sprays a can into Alice's face: both clients draw the paint on it
        var can = In(w, () =>
        {
            var c = Dm.@new<obj_item_toy_crayon_spraycan>(bobMob.loc);
            c.is_capped = FALSE;
            Waiting.NoSleep(bobMob.put_in_active_hand(c));
            return c;
        });
        w.Run(Second);
        Assert.True(bob.Session.Click(On(aliceMob), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.NotNull(In(w, () => aliceMob.GetComponent(typeof(datum_component_face_decal))));
        List<string> seenByBob = States(bob.Session.Replica, aliceMob);
        output.WriteLine("Bob's client draws Alice with: " + string.Join(", ", seenByBob));
        Assert.Contains("spray_human_ADJ", seenByBob);
        Assert.Contains("spray_human_ADJ", States(alice.Session.Replica, aliceMob));
        Assert.Contains(bobTexts, t => t.Html.Contains("into the face of", StringComparison.Ordinal));
        // tg's face spray exposes the face at a volume of `. / maximum_volume` with `.` still null, so reagents.expose stack-traces
        // "Volume modifier 0 must be +ve" (crayons.dm:927): kept, and the only runtime
        Assert.Single(runtimes);
        Assert.Contains("must be +ve", runtimes[0]);
    }
}
