using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Gaps;
using Anomaly.Core.Tests.Tg;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.M10;

public class WizardPerkTests
{
    [Fact]
    public void PurchaseLogsOnePerkAndBooklessTeachingGrantsAndLogsWithoutCharging()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var tile = locate(3, 3, 1);
        var buyer = Dm.@new<mob_living_carbon_human>(tile);
        buyer.key = "Wizard Buyer";
        if (SSjob == null)
            Dm.@new<datum_controller_subsystem_job>();
        buyer.mind = Dm.@new<datum_mind>();
        buyer.mind.set_current(buyer);
        SSdynamic ??= new datum_controller_subsystem_dynamic();
        var book = Dm.@new<obj_item_spellbook>(tile);
        var perk = Dm.@new<datum_spellbook_entry_perks_dejavu>();
        var before = book.uses;
        Assert.True(Dm.truthy(Waiting.NoSleep(book.purchase_entry(perk, buyer))));
        Assert.Equal(before - perk.cost, book.uses);
        Assert.Equal(1f, perk.times);
        var row = Assert.Single(Dm.each<DmList>(GLOB.wizard_spellbook_purchases_by_key[buyer.key]));
        Assert.Equal(perk.GetType(), row[LOG_SPELL_TYPE]);
        Assert.Equal(1f, Dm.num(row[LOG_SPELL_AMOUNT]));
        var recipient = Dm.@new<mob_living_carbon_human>(tile);
        recipient.key = "Wizard Student";
        recipient.mind = Dm.@new<datum_mind>();
        recipient.mind.set_current(recipient);
        var lottery = Dm.@new<datum_spellbook_entry_perks_spell_lottery>();
        Assert.True(Dm.truthy(Waiting.NoSleep(lottery.buy_spell(recipient, null, Dm.FALSE))));
        Assert.True(HAS_TRAIT(recipient, TRAIT_SPELLS_LOTTERY));
        Assert.Equal(before - perk.cost, book.uses);
        // tg's perk buy_spell logs every time (perks.dm:19).
        Assert.NotNull(GLOB.wizard_spellbook_purchases_by_key[recipient.key]);
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void NinePurchasablePerksHaveIconsAndCostTwoWithoutRefunds()
    {
        using var scope = new World().Enter();
        var types = typeof(datum_spellbook_entry_perks).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(datum_spellbook_entry_perks))).ToArray();
        Assert.Equal(9, types.Length);
        var icons = new HashSet<object>();
        foreach (var type in types)
        {
            var entry = (datum_spellbook_entry_perks)Dm.@new(type);
            Assert.True(Dm.truthy(entry.can_be_purchased()));
            Assert.Equal("Perks", entry.category);
            Assert.Equal(2f, entry.cost);
            Assert.Null(entry.limit);
            Assert.False(Dm.truthy(entry.refundable));
            Assert.False(Dm.truthy(entry.requires_wizard_garb));
            Assert.True(icons.Add(Assert.IsType<string>(entry.hud_icon)));
        }
    }

    [Fact]
    public void DejaVuWaitsForAnAreaOutsideCentComAndSlimesStartAfterLeavingTheDen()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var tile = locate(3, 3, 1);
        var wizard = Dm.@new<mob_living_carbon_human>(tile);
        var den = new area_centcom_wizard_station();
        GLOB.areas_by_type[typeof(area_centcom_wizard_station)] = den;
        wizard.mind = new datum_mind();
        Waiting.NoSleep(Dm.@new<datum_spellbook_entry_perks_dejavu>().buy_spell(wizard, null));
        Waiting.NoSleep(Dm.@new<datum_spellbook_entry_perks_slime_friends>().buy_spell(wizard, null));
        var slimes = (datum_component_slime_friends)wizard.GetComponent(typeof(datum_component_slime_friends));
        wizard.SEND_SIGNAL(COMSIG_ENTER_AREA, Dm.list(wizard, den));
        Assert.Null(slimes.timer);
        wizard.SEND_SIGNAL(COMSIG_ENTER_AREA, Dm.list(wizard, new area_centcom()));
        Assert.NotNull(slimes.timer);
        Assert.Empty(Dm.each<datum_component_dejavu_wizard>(wizard.GetComponents(typeof(datum_component_dejavu_wizard))));
        wizard.SEND_SIGNAL(COMSIG_ENTER_AREA, Dm.list(wizard, new area_misc_testroom()));
        var rewind = Assert.Single(Dm.each<datum_component_dejavu_wizard>(wizard.GetComponents(typeof(datum_component_dejavu_wizard))));
        Assert.Equal(60f * SECONDS, Dm.num(rewind.rewind_interval));
        Assert.True(Dm.truthy(rewind.repeating_component));
        var before = wizard.nutrition;
        slimes.make_slime_friend(wizard);
        Assert.Equal(before - 50, wizard.nutrition);
        var slime = Assert.Single(Dm.each<mob_living_basic_slime>(tile.contents));
        Assert.Equal(SLIME_LIFE_STAGE_ADULT, slime.life_stage);
        Assert.Empty(room.Runtimes);
    }

    private sealed class TraumaProbe : mob_living_carbon_human
    {
        public List<(object, object)> Grants { get; } = new();
        public override DmTask<object> gain_trauma(object trauma = null, object resilience = null, params object[] __extra)
        {
            Grants.Add((trauma, resilience));
            return DmTask<object>.FromResult(null);
        }
    }

    [Fact]
    public void MagnetismPullsLooseObjectsOutsideTheAdjacentRingAndEndsOnDeath()
    {
        var room = TgToyRoom.Create(width: 12, height: 8);
        using var scope = room.World.Enter();
        var wizard = Dm.@new<mob_living_carbon_human>(locate(3, 3, 1));
        wizard.mind = new datum_mind();
        Waiting.NoSleep(Dm.@new<datum_spellbook_entry_perks_magnetism>().buy_spell(wizard, null));
        var magnet = Assert.Single(Dm.each<obj_effect_wizard_magnetism>(wizard.orbiters.orbiter_list));
        var near = Dm.@new<obj_item>(locate(4, 3, 1));
        var loose = Dm.@new<obj_item>(locate(7, 3, 1));
        var fixedItem = Dm.@new<obj_item>(locate(7, 4, 1));
        fixedItem.anchored = Dm.TRUE;
        wizard.SEND_SIGNAL(COMSIG_ENTER_AREA, Dm.list(wizard, new area_misc_testroom()));
        magnet.process(1);
        Assert.Equal(4, near.x);
        Assert.Equal(6, loose.x);
        Assert.Equal(7, fixedItem.x);
        wizard.SEND_SIGNAL(COMSIG_LIVING_DEATH, Dm.list(wizard));
        Assert.True(QDELETED(magnet));
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void TransparenceGrantsStalkerOnlyOnFirstAreaChangeOutsideDen()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var wizard = new TraumaProbe { maxHealth = 120 };
        wizard.mind = new datum_mind();
        var perk = Dm.@new<datum_spellbook_entry_perks_transparence>();
        Assert.True(Dm.truthy(Waiting.NoSleep(perk.buy_spell(wizard, null))));
        Assert.Equal(90f, wizard.maxHealth);
        Assert.Equal(125f, wizard.alpha);
        Assert.True(HAS_TRAIT(wizard, TRAIT_UNHITTABLE_BY_PROJECTILES));
        wizard.SEND_SIGNAL(COMSIG_ENTER_AREA, Dm.list(wizard, new area_centcom_wizard_station()));
        Assert.Empty(wizard.Grants);
        var outside = new area_centcom();
        wizard.SEND_SIGNAL(COMSIG_ENTER_AREA, Dm.list(wizard, outside));
        wizard.SEND_SIGNAL(COMSIG_ENTER_AREA, Dm.list(wizard, outside));
        Assert.Equal((typeof(datum_brain_trauma_magic_stalker), (object)TRAUMA_RESILIENCE_ABSOLUTE), Assert.Single(wizard.Grants));
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void GambleSkipsOwnedPerksAndGrantsTheOnlyRemainingEntry()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var lottery = Dm.@new<datum_spellbook_entry_perks_spell_lottery>();
        var owned = Dm.@new<datum_spellbook_entry_perks_fourhands>();
        var gamble = Dm.@new<datum_spellbook_entry_perks_gamble>();
        var role = new datum_antagonist_wizard { perks = Dm.list(owned) };
        var wizard = new mob_living_carbon_human { mind = new datum_mind { antag_datums = Dm.list(role) } };
        var book = new obj_item_spellbook { entries = Dm.list(gamble, owned, lottery) };
        Assert.True(Dm.truthy(Waiting.NoSleep(gamble.buy_spell(wizard, book))));
        Assert.True(HAS_TRAIT(wizard, TRAIT_SPELLS_LOTTERY));
        Assert.Equal(3, role.perks.len);
        Assert.False(Dm.truthy(lottery.can_buy(wizard, book)));
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void PersonalGambleVariesPairsAndSkipsDuplicateRowsAndIncompatibleRewards()
    {
        var room = TgToyRoom.Create(seed: 131);
        using var scope = room.World.Enter();
        var tile = locate(3, 3, 1);
        var gamble = Dm.@new<datum_spellbook_entry_perks_gamble>();
        var lottery = Dm.@new<datum_spellbook_entry_perks_spell_lottery>();
        var book = new obj_item_spellbook { entries = Dm.list(gamble, lottery, lottery,
            Dm.@new<datum_spellbook_entry_perks_dejavu>(), Dm.@new<datum_spellbook_entry_perks_transparence>(),
            Dm.@new<datum_spellbook_entry_perks_wormborn>()) };
        var pairs = new HashSet<string>();
        for (var i = 0; i < 16; i++)
        {
            var role = new datum_antagonist_wizard { perks = Dm.list() };
            var wizard = Dm.@new<mob_living_carbon_human>(tile);
            wizard.mind = new datum_mind { antag_datums = Dm.list(role) };
            wizard.actions = Dm.list(new datum_action_cooldown_spell_lichdom());
            Assert.True(Dm.truthy(Waiting.NoSleep(gamble.buy_spell(wizard, book))));
            var rewards = Dm.each<datum_spellbook_entry_perks>(role.perks).Where(perk => perk != gamble).ToArray();
            Assert.Equal(2, rewards.Length);
            Assert.NotEqual(rewards[0].type, rewards[1].type);
            Assert.DoesNotContain(rewards, reward => reward is datum_spellbook_entry_perks_wormborn);
            pairs.Add(string.Join("/", rewards.Select(reward => reward.type.Name).Order()));
        }
        Assert.Equal(3, pairs.Count);
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void GambleWithNoEligibleRewardsReturnsThePointsAfterTgsParentCall()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var gamble = Dm.@new<datum_spellbook_entry_perks_gamble>();
        var role = new datum_antagonist_wizard { perks = Dm.list() };
        var wizard = new mob_living_carbon_human { mind = new datum_mind { antag_datums = Dm.list(role) }, key = "Gambler" };
        var book = new obj_item_spellbook { entries = Dm.list(gamble), uses = 5 };
        // tg (perks.dm:86-102): ..() records, announces and logs Gamble first, then the empty draw refuses the purchase.
        Assert.False(Dm.truthy(Waiting.NoSleep(book.purchase_entry(gamble, wizard))));
        Assert.Equal(5f, book.uses);
        Assert.Equal(0f, gamble.times);
        Assert.Same(gamble, Assert.Single(Dm.each<datum_spellbook_entry_perks>(role.perks)));
        Assert.NotNull(wizard._listen_lookup?[COMSIG_MOB_HUD_CREATED]);
        Assert.NotNull(GLOB.wizard_spellbook_purchases_by_key[wizard.key]);
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void TaughtPerksShowOnANonWizardsHudInTeachingOrder()
    {
        // DEVIATION(DV1028): tg's on_hud_created (perks.dm:30) reads the wizard datum's perk list and errors for a taught
        // player who is not a wizard; the port places the icon at the next free position on that player's HUD.
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var feed = new GapsHarness.Feed();
        PresentationSinks.Of(room.World).Messages = feed;
        var tile = locate(3, 3, 1);
        var student = Dm.@new<mob_living_carbon_human>(tile);
        student.key = "Taught Student";
        student.mind = new datum_mind();
        student.client = Dm.@new<client_test_m1_client>();
        student.client.view = "15x15";
        Waiting.NoSleep(student.create_mob_hud());
        var lottery = Dm.@new<datum_spellbook_entry_perks_spell_lottery>();
        var heart = Dm.@new<datum_spellbook_entry_perks_heart_eater>();
        Assert.True(Dm.truthy(Waiting.NoSleep(lottery.buy_spell(student, null, Dm.FALSE))));
        Assert.True(Dm.truthy(Waiting.NoSleep(heart.buy_spell(student, null, Dm.FALSE))));
        Assert.True(HAS_TRAIT(student, TRAIT_SPELLS_LOTTERY));
        Assert.True(feed.Any(Dm.str(lottery.name)) && feed.Any(Dm.str(heart.name)));
        Assert.Equal(2, Dm.each<DmList>(GLOB.wizard_spellbook_purchases_by_key[student.key]).Count());

        void Shown()
        {
            var indicators = student.hud_used.screen_objects;
            Assert.IsType<atom_movable_screen_perk_more>(indicators[HUD_WIZARD_COMPACT_PERKS]);
            foreach (var (entry, index) in new datum_spellbook_entry_perks[] { lottery, heart }.Select((e, i) => (e, i + 1)))
            {
                var icon = Assert.IsType<atom_movable_screen_perk>(indicators[Dm.text("wizard_perk:[]", index)]);
                Assert.Equal((Dm.str(entry.name), Dm.str(entry.hud_icon)), (Dm.str(icon.name), icon.icon_state));
            }
            Assert.Null(indicators["wizard_perk:3"]);
        }
        Shown();
        lottery.on_hud_created(student);
        Shown();
        var old_hud = student.hud_used;
        qdel(old_hud);
        if (student.hud_used != null)
            Waiting.NoSleep(student.set_hud_used(null));
        Waiting.NoSleep(student.create_mob_hud());
        Assert.NotSame(old_hud, student.hud_used);
        Shown();
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void FourHandsAddsUsableArmsAndWormBornExcludesBindSoulInBothDirections()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var tile = locate(3, 3, 1);
        var wizard = Dm.@new<mob_living_carbon_human>(tile);
        var role = new datum_antagonist_wizard { perks = Dm.list() };
        wizard.mind = new datum_mind { antag_datums = Dm.list(role) };
        SSdynamic ??= new datum_controller_subsystem_dynamic();
        var book = Dm.@new<obj_item_spellbook>(tile);
        wizard.client = Dm.@new<client_test_m1_client>();
        wizard.client.view = "15x15";
        Waiting.NoSleep(wizard.create_mob_hud());
        var hands = Dm.@new<datum_spellbook_entry_perks_fourhands>();
        Assert.True(Dm.truthy(Waiting.NoSleep(book.purchase_entry(hands, wizard))));
        Assert.Equal(4, wizard.held_items.len);
        Assert.Equal("l_arm_2", ((obj_item_bodypart)wizard.hand_bodyparts[3]).body_zone);
        Assert.Equal("r_arm_2", ((obj_item_bodypart)wizard.hand_bodyparts[4]).body_zone);
        Assert.True(Dm.truthy(Waiting.NoSleep(wizard.put_in_hand(Dm.@new<obj_item>(tile), 4))));
        Assert.False(Dm.truthy(Waiting.NoSleep(book.purchase_entry(hands, wizard))));
        var worm = Dm.@new<datum_spellbook_entry_perks_wormborn>();
        var lich = Dm.@new<datum_spellbook_entry_lichdom>();
        var action = new datum_action_cooldown_spell_lichdom();
        wizard.actions ??= Dm.list();
        wizard.actions.Add(action);
        Assert.False(Dm.truthy(worm.can_buy(wizard, book)));
        wizard.actions.Remove(action);
        Assert.True(Dm.truthy(Waiting.NoSleep(book.purchase_entry(worm, wizard))));
        Assert.False(Dm.truthy(lich.can_buy(wizard, book)));
        Assert.NotNull(wizard.GetComponent(typeof(datum_component_wormborn)));
        void Shown()
        {
            var indicators = wizard.hud_used.screen_objects;
            Assert.IsType<atom_movable_screen_perk_more>(indicators[HUD_WIZARD_COMPACT_PERKS]);
            Assert.Equal("fourhands", Assert.IsType<atom_movable_screen_perk>(indicators["wizard_perk:1"]).icon_state);
            Assert.Equal("wormborn", Assert.IsType<atom_movable_screen_perk>(indicators["wizard_perk:2"]).icon_state);
        }
        Shown();
        // DEVIATION(DV1028): a recreated HUD gets each perk back at its own position.
        qdel(wizard.hud_used);
        if (wizard.hud_used != null)
            Waiting.NoSleep(wizard.set_hud_used(null));
        Waiting.NoSleep(wizard.create_mob_hud());
        Shown();
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void HeartEaterRequiresIncapacitationAndAnEmptyHandAndCapsPerfectHeartResistance()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var tile = locate(3, 3, 1);
        var wizard = Dm.@new<mob_living_carbon_human>(tile);
        var target = Dm.@new<mob_living_carbon_human>(tile);
        wizard.mind = new datum_mind();
        Waiting.NoSleep(Dm.@new<datum_spellbook_entry_perks_heart_eater>().buy_spell(wizard, null));
        var eater = (datum_component_heart_eater)wizard.GetComponent(typeof(datum_component_heart_eater));
        Assert.False(Dm.truthy(eater.can_rip_heart(wizard, target, 1)));
        target.incapacitated = Dm.TRUE;
        Assert.True(Dm.truthy(eater.can_rip_heart(wizard, target, 1)));
        Waiting.NoSleep(wizard.put_in_hand(Dm.@new<obj_item>(tile), 1));
        Assert.False(Dm.truthy(eater.can_rip_heart(wizard, target, 1)));
        var species = (datum_species)wizard.dna.species;
        species.damage_modifier = 70;
        Waiting.NoSleep(eater.perfect_heart(wizard));
        Waiting.NoSleep(eater.perfect_heart(wizard));
        Assert.Equal(80f, species.damage_modifier);
        Assert.Equal(10f, eater.remember_modifier);
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void WormSegmentsFollowTheirPredecessorAndShareDamageBackwards()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var worm = Dm.@new<mob_living_basic_wizard_worm>(locate(3, 3, 1));
        var segment = worm;
        for (var index = 0; index < 5; index++)
        {
            var link = (datum_component_mob_chain)segment.GetComponent(typeof(datum_component_mob_chain));
            var next = Assert.IsType<mob_living_basic_wizard_worm>(link.back);
            Assert.Same(segment, ((datum_component_mob_chain)next.GetComponent(typeof(datum_component_mob_chain))).front);
            segment = next;
        }
        Assert.Null(((datum_component_mob_chain)segment.GetComponent(typeof(datum_component_mob_chain))).back);
        Assert.Equal("wizard_end", segment.icon_state);
        Waiting.NoSleep(worm.adjust_brute_loss(10));
        Assert.Equal(0f, worm.bruteloss);
        Assert.Equal(10f, segment.bruteloss);
        Assert.Empty(room.Runtimes);
    }
}
