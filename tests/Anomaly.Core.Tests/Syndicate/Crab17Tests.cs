using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Syndicate;

/// <summary>
/// Protocol CRAB-17 (crab17.dm) in a booted toy room: the traitor's suspicious phone marks a landing zone, the space-coin market falls
/// on it ten seconds later, unfolds and drains 5 to 15% of every other account every 15 seconds, printing the stolen credits at the
/// phone; a crew member who swipes their ID saves their funds; the market destroyed scatters what it holds and stops the drain.
/// </summary>
public class Crab17Tests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.In(() =>
        {
            // the toy room has no z-level traits and no station areas: its level and its area are the station
            GLOB.station_levels_cache.len = 1;
            GLOB.station_levels_cache[1] = TRUE;
            GLOB.the_station_areas = Dm.list(((area)get_area(bob)).type);
            ((area)get_area(bob)).requires_power = FALSE;
            Waiting.NoSleep(bob.equipOutfit(typeof(datum_outfit_job_assistant)));
        });
        r.Step(Second);
        return (r, feed, bob);
    }

    private static mob_living_carbon_human Crew(AudioRoom r, int x, int y)
    {
        mob_living_carbon_human who = r.Dummy(x, y);
        r.In(() => Waiting.NoSleep(who.equipOutfit(typeof(datum_outfit_job_assistant))));
        r.Step(2);
        return who;
    }

    // a player account with that much money, on the ID card the mob wears (none: an account with no card)
    private static datum_bank_account Account(AudioRoom r, mob_living_carbon_human who, string name, float money) => r.In(() =>
    {
        var account = Dm.@new<datum_bank_account>(name, SSjob.get_job_type(typeof(datum_job_assistant)));
        account.adjust_money(money);
        if (who != null)
            ((obj_item_card_id)who.get_idcard()).set_account(account);
        return account;
    });

    private static T Held<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item => r.In(() =>
    {
        T item = Dm.@new<T>(who.loc);
        Waiting.NoSleep(who.put_in_active_hand(item));
        return item;
    });

    // an act in the newest window of that interface the player has open
    private static void Act(AudioRoom r, mob who, string iface, string action, string key, object value)
    {
        r.Step(2);
        var open = r.In(() => Dm.each_cast<datum_tgui>(who.tgui_open_uis).Select(u => Dm.str(u.@interface)).ToList());
        Assert.True(open.Contains(iface), "no " + iface + " open; open: " + string.Join(", ", open));
        string window = r.In(() => Dm.str(Dm.each_cast<datum_tgui>(who.tgui_open_uis).Last(u => Dm.str(u.@interface) == iface).window.id));
        r.Command(() => ClientSeam.TguiMessage(who.client, window, "act/" + action, Dm.list(Dm.kv(key, value))));
        r.Step(4);
    }

    private static List<string> Overlays(AudioRoom r, atom thing) =>
        r.In(() => Dm.each(thing.overlays).Select(o => o is string s ? s : Dm.str((o as IDmAppearance)?.icon_state)).ToList());

    private static float Cash(AudioRoom r, turf where) =>
        r.In(() => Dm.each<obj_item_stack_spacecash>(where).Sum(c => Dm.num(c.get_item_credit_value())));

    [Fact]
    public void TheTypesAreLive()
    {
        foreach (Type type in new[]
        {
            typeof(obj_item_suspiciousphone), typeof(obj_structure_checkoutmachine), typeof(obj_effect_dumpeet_target), typeof(obj_effect_dumpeet_fall),
            typeof(datum_uplink_item_device_tools_suspiciousphone),
        })
            Assert.False(Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false), type.Name + " is inert");
    }

    [Fact]
    public void The_phone_drops_the_market_which_drains_every_other_account_until_it_is_destroyed()
    {
        var (r, feed, bob) = Room(17107);
        mob_living_carbon_human alice = Crew(r, 7, 4);
        datum_bank_account bobs = Account(r, bob, "Bob Bobson", 100);
        datum_bank_account alices = Account(r, alice, "Alice Alison", 1000);
        datum_bank_account carls = Account(r, null, "Carl Carlson", 400);
        var phone = Held<obj_item_suspiciousphone>(r, bob);

        r.Command(() => Waiting.Detach(phone.attack_self(bob)));
        Act(r, bob, "AlertModal", "choose", "choice", "Yes");
        Assert.True(feed.Any("You have activated Protocol CRAB-17."), "the activation message");
        Assert.True(r.In(() => Dm.truthy(phone.dumped)), "the phone is spent");
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/items/dump_it.ogg");

        // the landing zone and the market waiting in nullspace; every account but the traitor's is marked
        obj_effect_dumpeet_target target = r.In(() => Dm.each<obj_effect_dumpeet_target>(world).Single());
        obj_structure_checkoutmachine market = r.In(() => target.dump);
        turf zone = r.In(() => get_turf(target));
        Assert.NotNull(zone);
        Assert.Null(r.In(() => market.loc));
        Assert.True(r.In(() => Dm.truthy(LAZYFIND(alices.being_dumped, market))), "Alice's account is marked");
        Assert.True(r.In(() => Dm.truthy(LAZYFIND(carls.being_dumped, market))), "Carl's account is marked");
        Assert.False(r.In(() => Dm.truthy(LAZYFIND(bobs.being_dumped, market))), "the traitor's own account is spared");

        // ten seconds later it falls on the zone, still folded
        r.Step(10 * Second + Second);
        Assert.Same(zone, r.In(() => market.loc));
        Assert.True(r.In(() => QDELETED(target)), "the landing zone is gone");
        Assert.Empty(r.In(() => Dm.each<obj_effect_dumpeet_fall>(world).ToList()));
        Assert.True(feed.Any("The spacecoin bubble has popped!"), "the announcement");
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/items/weapons/mortar_whistle.ogg");
        Assert.True(r.In(() => HAS_TRAIT(SSeconomy, TRAIT_MARKET_CRASHING)), "the market is crashing");
        Assert.Contains("flaps", Overlays(r, market));
        Assert.False(r.In(() => Dm.truthy(market.canwalk)));

        // five seconds after landing it starts the drain: 5 to 15% of each account, printed as cash at the phone
        float alice0 = r.In(() => alices.account_balance);
        float carl0 = r.In(() => carls.account_balance);
        float bob0 = r.In(() => bobs.account_balance);
        r.Step(5 * Second);
        float alice1 = r.In(() => alices.account_balance);
        float carl1 = r.In(() => carls.account_balance);
        Assert.InRange(alice0 - alice1, MathF.Round(alice0 * 0.05f), MathF.Round(alice0 * 0.15f));
        Assert.InRange(carl0 - carl1, MathF.Round(carl0 * 0.05f), MathF.Round(carl0 * 0.15f));
        Assert.Equal(bob0, r.In(() => bobs.account_balance));
        Assert.Equal(alice0 - alice1, r.In(() => Dm.num(alices.money_crabbed)));
        Assert.Equal(alice0 - alice1 + carl0 - carl1, Cash(r, r.In(() => get_turf(bob))));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/machines/printer.ogg");

        // its legs and screen unfold and it walks
        r.Step(11 * Second);
        Assert.True(r.In(() => Dm.truthy(market.canwalk)), "the market walks");
        List<string> looks = Overlays(r, market);
        foreach (string state in new[] { "legs", "screen", "screen_lines", "text", "hologram", "holosign" })
            Assert.Contains(state, looks);
        Assert.DoesNotContain("flaps", looks);
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/machines/beep/triple_beep.ogg");

        // Alice swipes her ID: her funds are safe, Carl's keep draining
        obj_item_card_id card = r.In(() => (obj_item_card_id)alice.get_idcard());
        r.Command(() => Waiting.Detach(market.item_interaction(alice, card, null)));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(LAZYFIND(alices.being_dumped, market))), "Alice cashed out");
        Assert.False(r.In(() => QDELETED(market)), "Carl is still drained");
        r.Step(15 * Second);
        Assert.Equal(alice1, r.In(() => alices.account_balance));
        Assert.True(r.In(() => carls.account_balance) < carl1, "Carl lost more");

        // destroyed, it scatters what it holds as holochips, stops the drain and the crash
        r.In(() => market.internal_account.adjust_money(80));
        // (the chips are counted before the market's small explosion can reach them)
        Assert.Equal(80, r.In(() =>
        {
            qdel(market);
            return Dm.each<obj_item_holochip>(world).Sum(h => h.credits ?? 0);
        }));
        r.Step(Second);
        Assert.True(feed.Any("has been destroyed. Station funds have stopped draining!"), "the destruction announcement");
        Assert.False(r.In(() => Dm.truthy(carls.being_dumped)), "Carl's drain stopped");
        Assert.False(r.In(() => HAS_TRAIT(SSeconomy, TRAIT_MARKET_CRASHING)), "the crash is over");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_market_repels_a_hand_without_an_id_and_a_spent_phone_does_nothing()
    {
        var (r, feed, bob) = Room(17108);
        mob_living_carbon_human alice = Crew(r, 7, 4);
        Account(r, alice, "Alice Alison", 500);
        var phone = Held<obj_item_suspiciousphone>(r, bob);
        r.Command(() => Waiting.Detach(phone.attack_self(bob)));
        Act(r, bob, "AlertModal", "choose", "choice", "Yes");
        r.Command(() => Waiting.Detach(phone.attack_self(bob)));
        r.Step(2);
        Assert.True(feed.Any("You already activated Protocol CRAB-17."), "a spent phone");
        Assert.Single(r.In(() => Dm.each<obj_effect_dumpeet_target>(world).ToList()));

        obj_structure_checkoutmachine market = r.In(() => Dm.each<obj_effect_dumpeet_target>(world).Single().dump);
        r.Step(10 * Second + Second);
        // before it unfolds it takes no cards
        r.Command(() => Waiting.Detach(market.item_interaction(bob, phone, null)));
        r.Step(2);
        Assert.True(feed.Any("balloon: not ready to accept transactions!"), "not ready");
        r.Step(16 * Second);
        // the phone is no ID: the reader throws Bob back
        r.In(() => Waiting.NoSleep(bob.forceMove(get_step(market, EAST) as atom)));
        r.Command(() => Waiting.Detach(market.item_interaction(bob, phone, null)));
        r.Step(Second);
        Assert.True(feed.Any("balloon: the reader repels your suspicious phone"), "repelled");
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/effects/magic/repulse.ogg");
        r.In(() => qdel(market));
        r.Step(2);
        r.AssertNoRuntimes();
    }
}
