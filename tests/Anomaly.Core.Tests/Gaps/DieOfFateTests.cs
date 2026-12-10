using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The Die of Fate (dice.dm:267-444) in a booted toy room: an ordinary human's roll flares and a second later its face's outcome
/// happens to him; the die keeps a cooldown, a one-use die works once, a wizard or a mindless body gets nothing and a wizard
/// cannot hold it. The outcomes come from rigging the die to each face. The servant summon polls the ghosts for a butler who
/// serves the roller and comes when called; the free wizard face makes the roller the space wizard; the random spellbook turns
/// into a real spellbook.
/// </summary>
public class DieOfFateTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(6, 4, "Bob");
        r.In(() => Waiting.NoSleep(bob.fully_replace_character_name(bob.real_name, "Bob")));
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T item = r.In(() =>
        {
            if (who.get_active_held_item() is obj_item held)
                Waiting.NoSleep(who.dropItemToGround(held));
            var made = Dm.@new<T>(who.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(who.put_in_active_hand(made))));
            return made;
        });
        r.Step(2);
        return item;
    }

    /// <summary>Rigs the die to <paramref name="face"/>, rolls it in Bob's hand and waits out the second before the outcome.</summary>
    private static obj_item_dice_d20_fate RollFace(AudioRoom r, mob_living_carbon_human bob, int face)
    {
        var die = Hold<obj_item_dice_d20_fate>(r, bob);
        r.In(() =>
        {
            die.rigged = DICE_TOTALLY_RIGGED;
            die.rigged_value = face;
            Waiting.Detach(die.attack_self(bob));
        });
        r.Step(Second + Second / 2); // the second before the outcome
        return die;
    }

    private static turf Lair(AudioRoom r) => r.In(() =>
    {
        // the isolated world supplies a loaded lair, as WizardGapsMiscTests does
        var lair = locate(11, 7, 1);
        SSmapping.loaded_lazy_templates ??= Dm.list();
        SSmapping.loaded_lazy_templates[LAZY_TEMPLATE_KEY_WIZARDDEN] = Dm.TRUE;
        var reservations = Dm.list();
        reservations.Add(new object[] { null });
        ((datum_lazy_template)GLOB.lazy_templates[LAZY_TEMPLATE_KEY_WIZARDDEN]).reservations = reservations;
        Dm.@new<obj_effect_landmark_start_wizard>(lair);
        return (turf)lair;
    });

    [Fact]
    public void ARollFlaresThenItsFaceHappensTheDieKeepsACooldownAndAOneUseDieWorksOnce()
    {
        var (r, feed, bob) = Room(18100);
        var die = Hold<obj_item_dice_d20_fate_one_use>(r, bob);
        r.In(() =>
        {
            die.rigged = DICE_TOTALLY_RIGGED;
            die.rigged_value = 10;
            Waiting.Detach(die.attack_self(bob));
        });
        r.Step(2);
        Assert.True(feed.Any("Die of Fate flares briefly."), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        Assert.True(feed.Any("It lands on 10."));
        Assert.False(feed.Any("Nothing seems to happen."));

        // a second roll before the cooldown is refused
        r.In(() => Waiting.Detach(die.attack_self(bob)));
        Assert.True(feed.Any("isn't caught up with your last roll!"));
        r.Step(Second);
        Assert.True(feed.Any("Nothing seems to happen."));

        // after the cooldown the one-use die rolls as a plain die
        r.Step(2 * Second);
        feed.Chat.Clear();
        r.In(() => Waiting.Detach(die.attack_self(bob)));
        r.Step(2 * Second);
        Assert.True(feed.Any("It lands on 10."));
        Assert.False(feed.Any("flares briefly"));
        Assert.False(feed.Any("Nothing seems to happen."));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AWizardCannotHoldTheDieAndAMindlessBodyGetsNothingFromIt()
    {
        var (r, feed, bob) = Room(18101);
        r.In(() =>
        {
            var role = Dm.@new<datum_antagonist_wizard>();
            role.move_to_lair = FALSE;
            role.give_objectives = FALSE;
            role.allow_rename = FALSE;
            Waiting.NoSleep(bob.mind.add_antag_datum(role));
        });
        var die = r.In(() => Dm.@new<obj_item_dice_d20_fate>(bob.loc));
        r.In(() =>
        {
            Waiting.NoSleep(bob.drop_all_held_items()); // the wizard's outfit may fill a hand
            Waiting.NoSleep(bob.put_in_active_hand(die));
        });
        r.Step(2);
        Assert.True(feed.Any("You feel the magic of the dice is restricted to ordinary humans! You should leave it alone."), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        Assert.Same(bob.loc, r.In(() => die.loc));

        // a body with no mind rolls it as a plain die
        var dummy = r.Dummy(8, 4);
        feed.Chat.Clear();
        r.In(() =>
        {
            die.rigged = DICE_TOTALLY_RIGGED;
            die.rigged_value = 11;
            die.diceroll(dummy, TRUE);
        });
        r.Step(2 * Second);
        Assert.False(feed.Any("flares briefly"));
        Assert.Empty(r.In(() => Dm.each<obj_item_food_cookie>().ToList()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCursedDieAlwaysRollsOneAndTurnsTheRollerToDust()
    {
        var (r, feed, bob) = Room(18102);
        var die = Hold<obj_item_dice_d20_fate_stealth_cursed_one_use>(r, bob);
        Assert.Equal("d20", r.In(() => Dm.str(die.name)));
        r.In(() => Waiting.Detach(die.attack_self(bob)));
        r.Step(Second + Second / 2);
        Assert.True(feed.Any("It lands on 1."));
        Assert.True(feed.Any("Bob turns to dust!"), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        r.Step(5 * Second);
        Assert.True(r.In(() => QDELETED(bob) || bob.stat == DEAD), r.In(() => $"stat {bob.stat}, loc {bob.loc}"));
    }

    [Theory]
    [InlineData(2, 18103)]
    [InlineData(3, 18104)]
    [InlineData(4, 18105)]
    [InlineData(5, 18106)]
    [InlineData(6, 18107)]
    [InlineData(7, 18108)]
    [InlineData(8, 18109)]
    [InlineData(9, 18110)]
    [InlineData(10, 18111)]
    [InlineData(11, 18112)]
    [InlineData(12, 18113)]
    [InlineData(13, 18114)]
    [InlineData(14, 18115)]
    [InlineData(15, 18116)]
    [InlineData(17, 18117)]
    [InlineData(18, 18118)]
    [InlineData(19, 18119)]
    public void EachFaceHasItsOutcome(int face, ulong seed)
    {
        var (r, feed, bob) = Room(seed);
        turf here = r.In(() => (turf)bob.loc);
        if (face == 12)
            r.In(() => Waiting.NoSleep(bob.adjust_brute_loss(40)));
        RollFace(r, bob, face);
        if (face == 5)
            r.Step(2 * Second); // the monkey transformation takes 2.2 s (transform_procs.dm TRANSFORMATION_DURATION)
        string said = string.Join(" | ", feed.Chat.Select(c => c.Html));
        r.In(() =>
        {
            switch (face)
            {
                case 2:
                    Assert.True(feed.Any("Bob suddenly dies!"), said);
                    Assert.Equal(DEAD, bob.stat);
                    break;
                case 3:
                    Assert.True(feed.Any("A swarm of creatures surrounds Bob!"), said);
                    Assert.Equal(8, Around<mob_living_basic_creature>(here).Count);
                    break;
                case 4:
                    Assert.True(feed.Any("Everything Bob is holding and wearing disappears!"), said);
                    Assert.Empty(Dm.each(bob.get_all_gear(NONE)).ToList());
                    Assert.Null(bob.w_uniform);
                    break;
                case 5:
                    Assert.True(feed.Any("transforms into a monkey!"), said);
                    Assert.True(ismonkey(bob));
                    break;
                case 6:
                    Assert.True(feed.Any("Bob starts moving slower!"), said);
                    Assert.NotNull(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_die_of_fate)));
                    break;
                case 7:
                    Assert.True(feed.Any("Unseen forces throw Bob!"), said);
                    Assert.True(Dm.num(bob.get_brute_loss()) >= 50);
                    Assert.True(Dm.truthy(bob.IsStun()));
                    break;
                case 8:
                    Assert.True(feed.Any("An explosion bursts into existence around Bob!"), said);
                    Assert.True(Dm.num(bob.get_brute_loss()) + Dm.num(bob.get_fire_loss()) > 0);
                    break;
                case 9:
                    Assert.True(feed.Any("Bob looks a little under the weather!"), said);
                    Assert.Single(Dm.each<datum_disease_cold>(bob.diseases));
                    break;
                case 10:
                    Assert.True(feed.Any("Nothing seems to happen."), said);
                    break;
                case 11:
                    Assert.True(feed.Any("A cookie appears out of thin air!"), said);
                    Assert.Equal("Cookie of Fate", Dm.str(Assert.Single(Dm.each<obj_item_food_cookie>(here)).name));
                    break;
                case 12:
                    Assert.True(feed.Any("Bob looks very healthy!"), said);
                    Assert.Equal(0f, Dm.num(bob.get_brute_loss()));
                    break;
                case 13:
                    Assert.True(feed.Any("Mad dosh shoots out of"), said);
                    foreach (object direction in Dm.each(GLOB.alldirs))
                    {
                        var t = (turf)get_step(here, Dm.num(direction));
                        var cash = Dm.each<obj_item_stack_spacecash_c1000>(t).Count();
                        var bags = Dm.each<obj_item_storage_bag_money>(t).ToList();
                        Assert.Equal(1, cash + bags.Count);
                        foreach (var bag in bags)
                            Assert.InRange(Dm.each<obj_item_coin_gold>(bag.contents).Count(), 5, 50);
                    }
                    break;
                case 14:
                    Assert.True(feed.Any("An impressive gun appears!"), said);
                    Assert.Single(Dm.each<obj_item_gun_ballistic_revolver_mateba>(here));
                    break;
                case 15:
                {
                    Assert.True(feed.Any("A magical looking book drops to the floor!"), said);
                    var book = Assert.Single(Dm.each<obj_item_book_granter_action_spell>(here));
                    Assert.IsNotType<obj_item_book_granter_action_spell_random>(book);
                    Assert.IsNotType<obj_item_book_granter_action_spell_true_random>(book);
                    Assert.False(book is obj_item_book_granter_action_spell_mime);
                    break;
                }
                case 17:
                    Assert.True(feed.Any("A suspicious box appears!"), said);
                    Assert.Single(Dm.each<obj_item_storage_box_syndicate_bundle_a>(here));
                    break;
                case 18:
                    Assert.True(feed.Any("A golden identification card appears!"), said);
                    Assert.Single(Dm.each<obj_item_card_id_advanced_gold_captains_spare>(here));
                    break;
                case 19:
                    Assert.True(feed.Any("Bob looks very robust!"), said);
                    Assert.Equal(0.5f, Dm.num(GET_PHYSIOLOGY(bob, BRUTE)));
                    Assert.Equal(0.5f, Dm.num(GET_PHYSIOLOGY(bob, BURN)));
                    break;
            }
        });
    }

    [Fact]
    public void TheServantFaceSummonsAGhostAsAButlerWhoServesTheRollerAndComesWhenCalled()
    {
        var (r, feed, bob) = Room(18120);
        mob_living_carbon_human gina = r.Join(2, 2, "Gina");
        client ginaClient = r.In(() => gina.client);
        // the servant's poll asks only the ghosts who take the wizard's roles (tg's be_special)
        r.In(() => Dm.append(ref ginaClient.prefs.be_special, ROLE_WIZARD));
        r.In(() => gina.ghostize(TRUE));
        r.Step(2);
        var ghost = r.In(() => Assert.IsType<mob_dead_observer>(ginaClient.mob));

        RollFace(r, bob, 16);
        Assert.True(feed.Any("Bob ripples with newfound magical power!"), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        var spell = r.In(() => Assert.Single(Dm.each<datum_action_cooldown_spell_summon_mob_dice>(bob.actions)));
        Assert.True(feed.Any("balloon: conjuring a new Dice Servant..."));
        var alert = r.In(() => Dm.each(ghost.alerts).Select(k => ghost.alerts[k]).OfType<atom_movable_screen_alert_poll_alert>().Single());
        Click(r, ghost, alert);

        // the poll's 15 seconds: the servant appears by Bob in a butler's outfit with Gina in it
        r.Step(16 * Second);
        var servant = r.In(() => ginaClient.mob as mob_living_carbon_human);
        Assert.NotNull(servant);
        Assert.True(feed.Any("A Magical Dice Servant appears in a cloud of smoke!"));
        r.In(() =>
        {
            Assert.True(Dm.truthy(spell.selected_summon));
            Assert.IsType<obj_item_clothing_under_suit_black_really>(servant.w_uniform);
            Assert.IsType<obj_item_clothing_head_hats_bowler>(servant.head);
            var role = Assert.IsType<datum_antagonist_magic_servant>(servant.mind.has_antag_datum(typeof(datum_antagonist_magic_servant)));
            var objective = Assert.Single(Dm.each<datum_objective>(role.objectives));
            Assert.Equal("Serve Bob.", Dm.str(objective.explanation_text));
            Waiting.NoSleep(servant.forceMove(locate(11, 7, 1)));
        });
        Assert.True(feed.Any("Serve Bob."));

        // cast: the servant is teleported next to Bob
        r.In(() => Waiting.Detach(spell.Trigger(bob)));
        r.Step(Second);
        Assert.True(feed.Any("You have been summoned to serve!"));
        r.In(() => Assert.True(Dm.num(get_dist(servant, bob)) <= 1));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheServantSummonWithNoVolunteerCanBeCastToTryAgain()
    {
        var (r, feed, bob) = Room(18121);
        RollFace(r, bob, 16);
        var spell = r.In(() => Assert.Single(Dm.each<datum_action_cooldown_spell_summon_mob_dice>(bob.actions)));
        r.Step(16 * Second);
        r.In(() => Assert.False(Dm.truthy(spell.summoning_servant)));
        r.In(() => Assert.False(Dm.truthy(spell.selected_summon)));

        // casting it conjures again instead, and the cast is cancelled: no cooldown, no teleport
        feed.Chat.Clear();
        r.In(() => Waiting.Detach(spell.Trigger(bob)));
        r.Step(2);
        Assert.True(feed.Any("balloon: conjuring Dice Servant..."), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        r.In(() => Assert.True(spell.next_use_time <= world.time));
        r.Step(16 * Second);
        r.In(() => Assert.False(Dm.truthy(spell.summoning_servant)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheFreeWizardFaceMakesTheRollerTheSpaceWizard()
    {
        var (r, feed, bob) = Room(18122);
        turf lair = Lair(r);
        RollFace(r, bob, 20);
        Assert.True(feed.Any("Magic flows out of"), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        r.In(() =>
        {
            Assert.IsType<datum_antagonist_wizard>(bob.mind.has_antag_datum(typeof(datum_antagonist_wizard)));
            Assert.IsType<datum_job_space_wizard>(bob.mind.assigned_role);
            Assert.Same(lair, bob.loc);
            // a second call is a no-op
            Waiting.NoSleep(bob.mind.make_wizard());
            Assert.Single(Dm.each<datum_antagonist_wizard>(bob.mind.antag_datums));
        });
    }

    [Fact]
    public void TheRandomSpellbookBecomesARealSpellbook()
    {
        var (r, _, _) = Room(18123);
        r.In(() =>
        {
            for (int i = 0; i < 12; i++)
            {
                var spot = (turf)locate(2 + i % 4, 6 + i / 4, 1);
                var random = Dm.@new<obj_item_book_granter_action_spell_random>(spot);
                Assert.True(QDELETED(random));
                var book = Assert.Single(Dm.each<obj_item_book_granter_action_spell>(spot));
                Assert.IsNotType<obj_item_book_granter_action_spell_random>(book);
                Assert.IsNotType<obj_item_book_granter_action_spell_true_random>(book);
                Assert.False(book is obj_item_book_granter_action_spell_mime);
            }
        });
        r.AssertNoRuntimes();
    }
}
