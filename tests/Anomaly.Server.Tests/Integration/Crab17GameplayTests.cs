using Anomaly.Client.Shared;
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
/// Protocol CRAB-17 on a real server: Bob uses the suspicious phone in his hand and confirms tg's alert. Everyone hears the dump
/// sound; ten seconds later the space-coin market falls into the room, unfolds and drains Alice's account, whose card tells her what
/// she lost, while the stolen credits are printed at Bob's feet and his own account is spared. Alice's client sees the walking market
/// with its legs and screen; she swipes her ID on it and her funds are safe from the next drain.
/// </summary>
public class Crab17GameplayTests(ITestOutputHelper output)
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

    // a player account with that much money on the ID card the mob wears
    private static datum_bank_account Account(RealHeadlessWorld w, mob_living_carbon_human who, string name, float money) => In(w, () =>
    {
        var account = Dm.@new<datum_bank_account>(name, SSjob.get_job_type(typeof(datum_job_assistant)));
        account.adjust_money(money);
        ((obj_item_card_id)who.get_idcard()).set_account(account);
        return account;
    });

    [Fact]
    public void The_phone_drops_a_market_that_drains_the_crews_accounts_until_they_cash_out()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17114, TimeoutSteps = 20000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var traitor = (mob_living_carbon_human)w.MobOf(bob);
        var crew = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(2 * Second);
        var bobTexts = new List<string>();
        var aliceTexts = new List<string>();
        bob.Client.ServerTextReceived += t => bobTexts.Add(t.Html);
        alice.Client.ServerTextReceived += t => aliceTexts.Add(t.Html);
        var aliceHeard = new List<SoundEvent>();
        alice.Session.Replica.SoundsReceived += events => aliceHeard.AddRange(events);

        // both in an assistant's clothes with an ID; the room is the station
        Do(w, () =>
        {
            GLOB.station_levels_cache.len = Math.Max(GLOB.station_levels_cache.len, Dm.num(traitor.z));
            GLOB.station_levels_cache[(int)Dm.num(traitor.z)] = TRUE;
            GLOB.the_station_areas = Dm.list(((area)get_area(traitor)).type);
            foreach (mob_living_carbon_human who in new[] { traitor, crew })
            {
                foreach (obj_item worn in Dm.each<obj_item>(who.get_equipped_items(INCLUDE_POCKETS)))
                    qdel(worn);
                Waiting.NoSleep(who.equipOutfit(typeof(datum_outfit_job_assistant)));
            }
        });
        w.Run(Second);
        datum_bank_account bobs = Account(w, traitor, "Bob Bobson", 100);
        datum_bank_account alices = Account(w, crew, "Alice Alison", 1000);
        // a crew member away from the room, whose account keeps the market running after Alice cashes out
        datum_bank_account carls = In(w, () =>
        {
            var account = Dm.@new<datum_bank_account>("Carl Carlson", SSjob.get_job_type(typeof(datum_job_assistant)));
            account.adjust_money(400);
            return account;
        });
        var phone = In(w, () =>
        {
            var p = Dm.@new<obj_item_suspiciousphone>(traitor.loc);
            Waiting.NoSleep(traitor.put_in_active_hand(p));
            return p;
        });
        w.Run(Second / 2);

        // the phone used in hand, tg's alert answered
        bob.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(Second);
        UiWindowState alert = bob.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "AlertModal");
        Assert.True(alert != null, "no alert: " + string.Join(", ", bob.Session.Replica.UiWindows.Values.Select(v => v.Interface)) + "\n" + w.Err);
        Assert.True(bob.Session.UiAct(alert.Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of("Yes")))));
        w.Run(Second);
        Assert.Contains(bobTexts, t => t.Contains("You have activated Protocol CRAB-17.", StringComparison.Ordinal));
        Assert.Contains(aliceHeard, h => h.File == "sound/items/dump_it.ogg");

        // ten seconds later the market lands, five more and it drains Alice but not Bob
        w.Run(16 * Second);
        obj_structure_checkoutmachine market = In(w, () => Dm.each<obj_structure_checkoutmachine>(world).Single());
        Assert.True(In(w, () => market.loc is turf), "the market has not landed");
        Assert.Contains(aliceTexts, t => t.Contains("The spacecoin bubble has popped!", StringComparison.Ordinal));
        float left = In(w, () => alices.account_balance);
        Assert.InRange(left, 850, 950);
        Assert.Equal(100, In(w, () => bobs.account_balance));
        Assert.Contains(aliceTexts, t => t.Contains("of your funds! A spacecoin credit deposit machine is located at", StringComparison.Ordinal));
        float printed = In(w, () => Dm.each<obj_item_stack_spacecash>(get_turf(traitor)).Sum(c => Dm.num(c.get_item_credit_value())));
        // what Alice and Carl lost (and any other crew account) is printed there
        Assert.True(printed >= 1000 - left + 400 - In(w, () => carls.account_balance), "printed " + printed);
        Assert.Contains(bob.Session.Replica.Entities, e => e.TypePath != null && e.TypePath.StartsWith("/obj/item/stack/spacecash", StringComparison.Ordinal));

        // it unfolds and walks; Alice stands by it and her client sees its legs and screen
        w.Run(11 * Second);
        Assert.True(In(w, () => Dm.truthy(market.canwalk)), "the market does not walk");
        In(w, () =>
        {
            var c = (obj_item_card_id)crew.get_idcard();
            Waiting.NoSleep(crew.temporarilyRemoveItemFromInventory(c, force: TRUE));
            Waiting.NoSleep(crew.put_in_active_hand(c));
            return c;
        });
        w.Run(Second / 2);
        Do(w, () => Waiting.NoSleep(crew.forceMove(market.loc)));
        w.Run(2);
        Assert.True(alice.Session.Replica.TryGet(In(w, () => market.dm_id), out ReplicaEntity seen), "Alice does not see the market");
        List<string> looks = CrewOutfitTests.Icons(alice.Session.Replica, seen.State.Appearance).Select(i => i.State ?? "").ToList();
        output.WriteLine("market: " + string.Join(", ", looks));
        Assert.Contains("bogdanoff", looks);
        Assert.Contains("legs", looks);
        Assert.Contains("screen", looks);

        // she swipes her ID on it (it moves every fifth of a second: she steps beside it before each try)
        for (int i = 0; i < 20 && In(w, () => Dm.truthy(LAZYFIND(alices.being_dumped, market))); i++)
        {
            Do(w, () =>
            {
                turf next = Dm.each<object>(GLOB.cardinals).Select(d => get_step(market, Dm.num(d))).OfType<turf_open>()
                    .FirstOrDefault(t => !Dm.truthy(Waiting.NoSleep(t.is_blocked_turf(exclude_mobs: Dm.TRUE))));
                if (next != null)
                    Waiting.NoSleep(crew.forceMove(next));
            });
            Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, In(w, () => market.dm_id), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
            w.Run(1);
        }
        Assert.False(In(w, () => Dm.truthy(LAZYFIND(alices.being_dumped, market))), "Alice did not cash out\n" + w.Err);
        w.Run(Second / 2);
        Assert.Contains(aliceTexts, t => t.Contains("Funds are safu.", StringComparison.Ordinal));
        float safe = In(w, () => alices.account_balance);
        float carl = In(w, () => carls.account_balance);
        w.Run(16 * Second);
        Assert.Equal(safe, In(w, () => alices.account_balance));
        Assert.True(In(w, () => carls.account_balance) < carl, "Carl's account keeps draining");
    }
}
