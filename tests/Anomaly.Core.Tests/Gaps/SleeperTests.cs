using System.Text.Json;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// tg's sleeper (game/machinery/sleepers.dm) in a booted toy room with Bob, a player, working it and Carl inside: the parts set its
/// chems and limits (sleepers.dm:65), the door closes on whoever stands in it and greets him, the Sleeper window lists the chems
/// allowed by the occupant's health and the dose cap and injects them (:235, :278), the emag scrambles the buttons (:259), the
/// occupant climbs out or an EMP throws him out, and the party pod doses lead acetate and sprays its spray chems.
/// </summary>
public class SleeperTests
{
    private const string Epinephrine = "/datum/reagent/medicine/epinephrine";
    private const string Morphine = "/datum/reagent/medicine/morphine";

    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(12, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE);
        r.Step(Second);
        return (r, feed, bob);
    }

    // Carl steps onto the open sleeper's tile and Bob shuts the door on him (the base close_machine takes the mob on its tile)
    private static mob_living_carbon_human PutIn(AudioRoom r, obj_machinery_sleeper sleeper, mob bob)
    {
        mob_living_carbon_human carl = r.Join(5, 5, "Carl");
        r.In(() => Waiting.NoSleep(carl.forceMove(sleeper.loc as atom)));
        r.Step(2);
        r.In(() => Waiting.NoSleep(sleeper.click_alt(bob)));
        r.Step(2);
        r.In(() => Assert.Same(carl, sleeper.occupant));
        return carl;
    }

    private static float Amount(AudioRoom r, mob_living who, Type reagent)
        => r.In(() => Dm.num((who.reagents as datum_reagents).get_reagent_amount(reagent)));

    private static JsonElement OpenWindow(AudioRoom r, mob bob, obj_machinery_sleeper sleeper, out string windowId)
    {
        Take(bob);
        Click(r, bob, sleeper);
        r.AssertNoRuntimes();
        return Data(r, bob, out windowId);
    }

    private static JsonElement Chem(JsonElement data, string id)
        => data.GetProperty("chems").EnumerateArray().First(c => c.GetProperty("id").GetString() == id);

    private static bool Allowed(JsonElement chem) => chem.GetProperty("allowed").ValueKind == JsonValueKind.Number && chem.GetProperty("allowed").GetDouble() != 0;

    [Fact]
    public void A_built_sleeper_offers_the_first_tier_and_a_fully_upgraded_one_every_chem()
    {
        var (r, feed, bob) = Room(17501);
        var sleeper = Place<obj_machinery_sleeper>(r, 5, 5);
        r.In(() =>
        {
            // one tier-1 matter bin and servo (machine_circuitboards.dm:926): efficiency 1, min_health -25, the first list
            Assert.Equal(1f, sleeper.efficiency);
            Assert.Equal(-25f, sleeper.min_health);
            Assert.Equal(new object[] { typeof(datum_reagent_medicine_epinephrine), typeof(datum_reagent_medicine_morphine), typeof(datum_reagent_medicine_c2_convermol),
                typeof(datum_reagent_medicine_c2_libital), typeof(datum_reagent_medicine_c2_aiuri) }, Dm.each(sleeper.available_chems).ToArray());
            // reset_chem_buttons: each button is its own chem
            foreach (object chem in Dm.each(sleeper.available_chems))
                Assert.Equal(chem, sleeper.chem_buttons[chem]);
            Assert.Equal("sleeper-open", sleeper.icon_state);
        });
        var upgraded = Place<obj_machinery_sleeper_syndie_fullupgrade>(r, 7, 5);
        r.In(() =>
        {
            // tier-4 parts: efficiency 4, min_health -100, all four lists (13 chems, omnizine last)
            Assert.Equal(4f, upgraded.efficiency);
            Assert.Equal(-100f, upgraded.min_health);
            Assert.Equal(13f, upgraded.available_chems.len);
            Assert.Equal(typeof(datum_reagent_medicine_omnizine), upgraded.available_chems[13f]);
            Assert.Equal("sleeper_s-open", upgraded.icon_state);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_door_closes_on_the_man_in_it_greets_him_and_he_climbs_out()
    {
        var (r, feed, bob) = Room(17502);
        var sleeper = Place<obj_machinery_sleeper>(r, 5, 5);
        mob_living_carbon_human carl = PutIn(r, sleeper, bob);
        r.In(() =>
        {
            Assert.Same(sleeper, carl.loc);
            Assert.False(Dm.truthy(sleeper.state_open));
            Assert.Equal("sleeper", sleeper.icon_state);
            Assert.True(Dm.truthy(sleeper.density));
        });
        Assert.True(feed.Any("You feel cool air surround you."), "the enter message");

        // relaymove from inside the closed sleeper: container_resist_act opens it (sleepers.dm:94, :84)
        r.In(() => Waiting.NoSleep(sleeper.relaymove(carl, NORTH)));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(Dm.truthy(sleeper.state_open));
            Assert.Null(sleeper.occupant);
            Assert.IsNotType<obj_machinery_sleeper>(carl.loc);
            Assert.Equal("sleeper-open", sleeper.icon_state);
        });
        // tg sends the self message to the sleeper itself (visible_message on src, sleepers.dm:85), so only the witnesses' line shows
        Assert.True(feed.Any("emerges from"), "the climb-out message");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_window_injects_a_chem_up_to_twice_the_efficiency_cap()
    {
        var (r, feed, bob) = Room(17503);
        var sleeper = Place<obj_machinery_sleeper>(r, 5, 5);
        mob_living_carbon_human carl = PutIn(r, sleeper, bob);
        JsonElement data = OpenWindow(r, bob, sleeper, out string windowId);
        Assert.Equal(1, data.GetProperty("occupied").GetDouble());
        Assert.Equal(r.In(() => Dm.str(carl.name)), data.GetProperty("occupant").GetProperty("name").GetString());
        Assert.Equal("Stable", data.GetProperty("occupant").GetProperty("stat").GetString());
        Assert.Equal(5, data.GetProperty("chems").GetArrayLength());
        Assert.True(Allowed(Chem(data, Morphine)));

        Act(r, bob, windowId, "inject", ("chem", Morphine));
        Assert.InRange(Amount(r, carl, typeof(datum_reagent_medicine_morphine)), 9f, 10f);
        data = Data(r, bob, out _);
        Assert.Contains(data.GetProperty("occupant").GetProperty("reagents").EnumerateArray(), x => x.GetProperty("name").GetString() == "Morphine");
        // a second dose stays under the cap: amount + 10 <= 20 * efficiency (sleepers.dm:282)
        Act(r, bob, windowId, "inject", ("chem", Morphine));
        float twice = Amount(r, carl, typeof(datum_reagent_medicine_morphine));
        Assert.InRange(twice, 18f, 20f);
        // the third would pass the cap: refused, and the window marks it
        data = Data(r, bob, out _);
        Assert.False(Allowed(Chem(data, Morphine)));
        Act(r, bob, windowId, "inject", ("chem", Morphine));
        Assert.True(Amount(r, carl, typeof(datum_reagent_medicine_morphine)) <= twice);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Below_the_minimum_health_only_epinephrine_is_injected()
    {
        var (r, feed, bob) = Room(17504);
        var sleeper = Place<obj_machinery_sleeper>(r, 5, 5);
        mob_living_carbon_human carl = PutIn(r, sleeper, bob);
        r.In(() => Waiting.NoSleep(carl.adjust_oxy_loss(150)));
        r.Step(2);
        r.In(() => Assert.True(carl.health < sleeper.min_health, "health " + carl.health));
        JsonElement data = OpenWindow(r, bob, sleeper, out string windowId);
        Assert.Equal("Critical", data.GetProperty("occupant").GetProperty("stat").GetString());
        Assert.False(Allowed(Chem(data, Morphine)));
        Assert.True(Allowed(Chem(data, Epinephrine)));

        Act(r, bob, windowId, "inject", ("chem", Morphine));
        Assert.Equal(0f, Amount(r, carl, typeof(datum_reagent_medicine_morphine)));
        Act(r, bob, windowId, "inject", ("chem", Epinephrine));
        Assert.True(Amount(r, carl, typeof(datum_reagent_medicine_epinephrine)) > 5f);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_door_button_opens_and_shuts_it_and_the_occupant_cannot_work_a_plain_sleeper()
    {
        var (r, feed, bob) = Room(17505);
        var sleeper = Place<obj_machinery_sleeper>(r, 5, 5);
        mob_living_carbon_human carl = PutIn(r, sleeper, bob);
        // notcontained_state: Carl inside cannot work the plain sleeper's window (sleepers.dm:141)
        r.In(() => Assert.NotEqual(UI_INTERACTIVE, Dm.num(Waiting.NoSleep(GLOB.notcontained_state.can_use_topic(sleeper, carl)))));
        JsonElement data = OpenWindow(r, bob, sleeper, out string windowId);
        Assert.Equal(0, data.GetProperty("open").GetDouble());
        Act(r, bob, windowId, "door");
        r.In(() =>
        {
            Assert.True(Dm.truthy(sleeper.state_open));
            Assert.Null(sleeper.occupant);
        });
        Act(r, bob, windowId, "door");
        r.In(() => Assert.False(Dm.truthy(sleeper.state_open)));
        // the syndicate's is worked from inside (controls_inside): its state is the default one
        var syndie = Place<obj_machinery_sleeper_syndie>(r, 7, 5);
        r.In(() => Assert.Same(GLOB.default_state, syndie.ui_state(carl)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_emag_scrambles_the_buttons_and_the_dose_follows_the_scrambled_button()
    {
        var (r, feed, bob) = Room(17506);
        var sleeper = Place<obj_machinery_sleeper>(r, 5, 5);
        mob_living_carbon_human carl = PutIn(r, sleeper, bob);
        r.World.Rng.Reseed(17506, 1);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(sleeper.emag_act(bob)))));
        Assert.True(feed.Any("balloon: interface scrambled"));
        Type scrambled = null;
        r.In(() =>
        {
            Assert.True(Dm.truthy(Dm.bitand(sleeper.obj_flags, EMAGGED)));
            // a permutation of the available chems: no duplicates
            var buttons = Dm.each(sleeper.available_chems).Select(c => sleeper.chem_buttons[c]).ToList();
            Assert.Equal(5, buttons.Distinct().Count());
            Assert.All(buttons, b => Assert.True(Dm.@in(b, sleeper.available_chems)));
            scrambled = (Type)sleeper.chem_buttons[typeof(datum_reagent_medicine_morphine)];
            // a second swipe does nothing
            Assert.False(Dm.truthy(Waiting.NoSleep(sleeper.emag_act(bob))));
        });
        JsonElement data = OpenWindow(r, bob, sleeper, out string windowId);
        Act(r, bob, windowId, "inject", ("chem", Morphine));
        Assert.True(Amount(r, carl, scrambled) > 5f, "the scrambled button's chem " + scrambled.Name);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void An_emp_throws_the_occupant_out_and_the_maintenance_hatch_needs_it_shut_and_empty()
    {
        var (r, feed, bob) = Room(17507);
        var sleeper = Place<obj_machinery_sleeper>(r, 5, 5);
        var screwdriver = Place<obj_item_screwdriver>(r, 4, 4);
        // open: the hatch is refused (sleepers.dm:128)
        r.In(() => Assert.Equal(ITEM_INTERACT_BLOCKING, Waiting.NoSleep(sleeper.screwdriver_act(bob, screwdriver))));
        Assert.True(feed.Any("must be closed to open its maintenance hatch!"));
        mob_living_carbon_human carl = PutIn(r, sleeper, bob);
        // occupied: refused (:125)
        r.In(() => Assert.Equal(ITEM_INTERACT_BLOCKING, Waiting.NoSleep(sleeper.screwdriver_act(bob, screwdriver))));
        Assert.True(feed.Any("is currently occupied!"));
        r.In(() => Waiting.NoSleep(sleeper.emp_act(EMP_LIGHT)));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(Dm.truthy(sleeper.state_open));
            Assert.Null(sleeper.occupant);
        });
        // shut and empty: the hatch opens and the icon shows it (-o)
        r.In(() => Waiting.NoSleep(carl.forceMove(locate(6, 5, 1))));
        r.In(() => Waiting.NoSleep(sleeper.click_alt(bob)));
        r.Step(2);
        r.In(() =>
        {
            Assert.False(Dm.truthy(sleeper.state_open));
            Waiting.NoSleep(sleeper.screwdriver_act(bob, screwdriver));
        });
        r.Step(2);
        r.In(() =>
        {
            Assert.True(Dm.truthy(sleeper.panel_open));
            Assert.Equal("sleeper-o", sleeper.icon_state);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_emagged_party_pod_doses_lead_acetate_and_sprays_its_spray_chems()
    {
        var (r, feed, bob) = Room(17508);
        var pod = Place<obj_machinery_sleeper_party>(r, 5, 5);
        mob_living_carbon_human carl = PutIn(r, pod, bob);
        r.In(() =>
        {
            Assert.Equal(new object[] { typeof(datum_reagent_consumable_ethanol_beer), typeof(datum_reagent_consumable_laughter) }, Dm.each(pod.available_chems).ToArray());
            Assert.Equal("partypod", pod.icon_state);
        });
        Assert.True(feed.Any("funky music"), "the party pod's enter message");
        r.In(() => Waiting.NoSleep(pod.emag_act(bob)));
        r.In(() => Assert.Equal(TRUE, Dm.num(Waiting.NoSleep(pod.inject_chem(typeof(datum_reagent_consumable_laughter), bob)))));
        // emagged: 4 units of lead acetate with every dose (sleepers.dm:361)
        Assert.InRange(Amount(r, carl, typeof(datum_reagent_toxin_leadacetate)), 3.5f, 4f);

        // a spray chem goes on by VAPOR from a holder of its own, with the spray's sound (:365); a second pod with the second tier's chems
        var tier3 = Place<obj_machinery_sleeper_party>(r, 7, 5);
        r.In(() =>
        {
            Dm.combine(ref tier3.available_chems, tier3.possible_chems[2f]);
            tier3.reset_chem_buttons();
            Assert.True(Dm.@in(typeof(datum_reagent_spraytan), tier3.available_chems));
        });
        mob_living_carbon_human dan = r.Join(6, 6, "Dan");
        r.In(() => Waiting.NoSleep(dan.forceMove(tier3.loc as atom)));
        r.In(() => Waiting.NoSleep(tier3.click_alt(bob)));
        r.Step(2);
        r.In(() =>
        {
            Assert.Same(dan, tier3.occupant);
            Assert.Equal(TRUE, Dm.num(Waiting.NoSleep(tier3.inject_chem(typeof(datum_reagent_spraytan), bob))));
        });
        r.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(typeof(obj_machinery_sleeper))]
    [InlineData(typeof(obj_machinery_sleeper_syndie))]
    [InlineData(typeof(obj_machinery_sleeper_syndie_fullupgrade))]
    [InlineData(typeof(obj_machinery_sleeper_syndie_fullupgrade_nt))]
    [InlineData(typeof(obj_machinery_sleeper_self_control))]
    [InlineData(typeof(obj_machinery_sleeper_old))]
    [InlineData(typeof(obj_machinery_sleeper_party))]
    [InlineData(typeof(obj_machinery_sleeper_survival_pod))]
    public void Each_sleeper_shuts_on_a_man_lets_him_out_and_is_destroyed(Type type)
    {
        var (r, feed, bob) = Room(17509);
        var sleeper = r.In(() => (obj_machinery_sleeper)Dm.@new(type, locate(5, 5, 1)));
        r.Step(Second);
        r.In(() =>
        {
            Assert.Equal(Dm.text("[]-open", sleeper.base_icon_state), sleeper.icon_state);
            Assert.True(sleeper.available_chems.len > 0);
        });
        mob_living_carbon_human carl = PutIn(r, sleeper, bob);
        r.In(() => Assert.Equal(sleeper.base_icon_state, sleeper.icon_state));
        // opened first: deleting a machine deletes what is inside it
        r.In(() => Waiting.NoSleep(sleeper.click_alt(bob)));
        r.Step(2);
        r.In(() => qdel(sleeper));
        r.Step(Second);
        r.In(() =>
        {
            Assert.True(Dm.truthy(sleeper.gc_destroyed));
            Assert.IsNotType<obj_machinery_sleeper>(carl.loc);
        });
        r.AssertNoRuntimes();
    }
}
