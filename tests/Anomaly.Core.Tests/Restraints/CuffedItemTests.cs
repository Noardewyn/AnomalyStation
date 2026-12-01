using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Restraints;

/// <summary>
/// tg's cuffable items (datums/elements/cuffable_item.dm, datums/status_effects/cuffed_item.dm): a pair of handcuffs used with the
/// right click on a briefcase binds it to the other wrist. A stun that drops it (a fall drops what the hands hold, as
/// in tg), or a shove that knocks it out of a resting owner's hand, leaves it chained to them (a leash, a tug and a "chain" beam), and a thief who picks it up is chained
/// to the owner instead. The alert shows the item and the cuffs, and a click on it (or the strip menu's action, or the examine
/// link) takes the cuffs off after tg's delay.
/// </summary>
public class CuffedItemTests
{
    private static AudioRoom Room(ulong seed)
    {
        var r = new AudioRoom(9, 9, seed: seed);
        r.Step(Second);
        return r;
    }

    private static DmList RightClick(AudioRoom r) => r.In(() =>
    {
        var m = Dm.list();
        m[RIGHT_CLICK] = TRUE;
        return m;
    });

    private static void AsUsr(mob who, Action action)
    {
        mob caller = usr;
        usr = who;
        try { action(); }
        finally { usr = caller; }
    }

    /// Bob holds the cuffs in his active hand and the briefcase in the other, and cuffs the briefcase to that wrist.
    private static (obj_item_storage_briefcase Case, obj_item_restraints_handcuffs Cuffs) CuffABriefcase(AudioRoom r, mob_living_carbon_human bob)
    {
        var (briefcase, cuffs) = r.In(() =>
        {
            var c = Dm.@new<obj_item_restraints_handcuffs>(bob.loc);
            Waiting.NoSleep(bob.put_in_active_hand(c));
            var b = Dm.@new<obj_item_storage_briefcase>(bob.loc);
            Waiting.NoSleep(bob.put_in_inactive_hand(b));
            return (b, c);
        });
        Assert.Same(cuffs, r.In(() => bob.get_active_held_item()));
        Assert.Same(briefcase, r.In(() => bob.get_inactive_held_item()));
        Assert.Equal((float)ITEM_INTERACT_SUCCESS, r.In(() => Dm.num(Waiting.NoSleep(briefcase.base_item_interaction(bob, cuffs, RightClick(r))))));
        Assert.Null(r.In(() => bob.has_status_effect(typeof(datum_status_effect_cuffed_item)))); // the cuffing takes the cuffs' time
        r.Step((int)(r.In(() => cuffs.handcuff_time) / 10f * Second) + Second);
        return (briefcase, cuffs);
    }

    private static datum_status_effect_cuffed_item Effect(AudioRoom r, mob who) =>
        r.In(() => who.has_status_effect(typeof(datum_status_effect_cuffed_item)) as datum_status_effect_cuffed_item);

    [Fact]
    public void ABriefcaseCuffedToTheWristStaysChainedToItsOwnerThroughAStunAndAShove()
    {
        var r = Room(16001);
        var bob = r.Join(4, 4, "Bob");
        var alice = r.Join(3, 4, "Alice");
        var feed = Listen(r);
        var arm = r.In(() => bob.get_inactive_hand() as obj_item_bodypart_arm);
        float interaction = r.In(() => arm.interaction_modifier);

        var (briefcase, cuffs) = CuffABriefcase(r, bob);
        var effect = Effect(r, bob);
        Assert.NotNull(effect);
        Assert.Same(briefcase, r.In(() => effect.cuffed));
        Assert.Same(cuffs, r.In(() => effect.cuffs));
        Assert.Same(arm, r.In(() => effect.cuffed_to));
        Assert.Null(r.In(() => bob.get_active_held_item())); // the cuffs left the hand for the wrist
        Assert.Equal(interaction + 0.25f, r.In(() => arm.interaction_modifier), 3);

        // the alert draws the briefcase and the cuffs
        var alert = r.In(() => effect.linked_alert);
        Assert.IsType<atom_movable_screen_alert_status_effect_cuffed_item>(alert);
        Assert.True(r.In(() => Dm.length(alert.overlays)) >= 2, "the alert shows the item and the cuffs");

        // examining the briefcase tells whose wrist it is bound to, with the link that takes the cuffs off
        var lines = r.In(() => Dm.each((DmList)Waiting.NoSleep(briefcase.examine(alice))).Select(o => Dm.str(o)).ToList());
        string bobName = r.In(() => Dm.str(bob.name));
        Assert.Contains(lines, s => s.Contains("cuffed to " + bobName + "'s", StringComparison.Ordinal) && s.Contains("remove_cuffs_item=1", StringComparison.Ordinal));

        // a stun drops what the hands hold (the fall's handle_fall and living.dm's on_handsblocked_start), but the briefcase stays chained
        // to the wrist: a leash, a tug and a "chain" beam on it
        r.In(() => Waiting.NoSleep(bob.Paralyze(5 * SECONDS)));
        r.Step(Second);
        Assert.True(r.In(() => isturf(briefcase.loc)), "the stun drops what the hands hold, as in tg");
        Assert.Same(effect, Effect(r, bob));
        var chain = r.In(() => briefcase.GetComponent(typeof(datum_component_chained_together)) as datum_component_chained_together);
        Assert.NotNull(chain);
        Assert.Same(bob, r.In(() => chain.chained_to_weakref.resolve()));
        Assert.NotNull(r.In(() => briefcase.GetComponent(typeof(datum_component_leash))));
        Assert.NotNull(r.In(() => chain.beam_effect));

        // up again, Bob takes it back and the chain goes; resting with it in hand, a shove knocks it out of the lying hand
        // (living_defense.dm:877), and it is chained again
        r.Step(5 * Second);
        r.In(() => Waiting.NoSleep(bob.put_in_hands(briefcase)));
        Assert.Same(bob, r.In(() => briefcase.loc));
        Assert.Null(r.In(() => briefcase.GetComponent(typeof(datum_component_chained_together))));
        r.In(() => Waiting.NoSleep(bob.set_resting(TRUE, silent: TRUE, instant: TRUE)));
        r.Step(1);
        Assert.Same(bob, r.In(() => briefcase.loc)); // lying down to rest is no fall: the hands keep what they hold
        r.In(() => Waiting.NoSleep(alice.disarm(bob)));
        Assert.True(r.In(() => isturf(briefcase.loc)), "the shove knocks the briefcase out of a lying hand, as in tg");
        Assert.Same(effect, Effect(r, bob));
        Assert.NotNull(r.In(() => briefcase.GetComponent(typeof(datum_component_chained_together))));

        // a thief who picks it up is chained to its owner instead, and nothing can put it in a bag
        r.In(() => Waiting.NoSleep(alice.put_in_hands(briefcase)));
        Assert.Same(alice, r.In(() => briefcase.loc));
        Assert.Null(r.In(() => briefcase.GetComponent(typeof(datum_component_chained_together))));
        Assert.Same(bob, r.In(() => (alice.GetComponent(typeof(datum_component_chained_together)) as datum_component_chained_together)?.chained_to_weakref.resolve()));
        var bag = r.In(() => Dm.@new<obj_item_storage_backpack>(alice.loc));
        Assert.False(r.In(() => Dm.truthy(bag.atom_storage.attempt_insert(briefcase, alice))));

        // back in the owner's hand, the chain goes
        r.In(() => Waiting.NoSleep(alice.dropItemToGround(briefcase)));
        r.Step(6 * Second);
        r.In(() => Waiting.NoSleep(bob.put_in_hands(briefcase)));
        Assert.Same(bob, r.In(() => briefcase.loc));
        Assert.Null(r.In(() => alice.GetComponent(typeof(datum_component_chained_together))));
        Assert.Null(r.In(() => briefcase.GetComponent(typeof(datum_component_chained_together))));
        Assert.Same(effect, Effect(r, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AClickOnTheAlertTakesTheCuffsOff()
    {
        var r = Room(16002);
        var bob = r.Join(4, 4, "Bob");
        var feed = Listen(r);
        var arm = r.In(() => bob.get_inactive_hand() as obj_item_bodypart_arm);
        float interaction = r.In(() => arm.interaction_modifier);
        var (briefcase, cuffs) = CuffABriefcase(r, bob);
        var effect = Effect(r, bob);
        Assert.NotNull(effect);
        var alert = r.In(() => effect.linked_alert);

        r.In(() => AsUsr(bob, () => Waiting.Detach(alert.Click())));
        Assert.True(feed.Any("You try to remove"), "no start message");
        // the owner's own removal takes one and a half times the cuffs' time
        r.Step((int)(r.In(() => cuffs.handcuff_time) * 1.5f / 10f * Second) + Second);
        Assert.Null(Effect(r, bob));
        Assert.True(feed.Any("You remove"), "no end message");
        Assert.Same(bob, r.In(() => cuffs.loc)); // the cuffs go back to a free hand
        Assert.Same(bob, r.In(() => briefcase.loc));
        Assert.Equal(interaction, r.In(() => arm.interaction_modifier), 3);
        Assert.True(r.In(() => QDELETED(alert)), "the alert went with the effect");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnotherTakesTheCuffsOffThroughTheStripMenu()
    {
        var r = Room(16003);
        var bob = r.Join(4, 4, "Bob");
        var alice = r.Join(3, 4, "Alice");
        var feed = Listen(r);
        var (briefcase, cuffs) = CuffABriefcase(r, bob);
        Assert.NotNull(Effect(r, bob));
        var hand = r.In(() => GLOB.strippable_human_items[Dm.num(bob.get_held_index_of_item(briefcase)) == 1 ? STRIPPABLE_ITEM_LHAND : STRIPPABLE_ITEM_RHAND] as datum_strippable_item);
        Assert.Contains("remove_item_cuffs", r.In(() => Dm.each((DmList)hand.get_alternate_actions(bob, alice, briefcase)).Select(o => Dm.str(o)).ToList()));

        r.In(() => Waiting.Detach(hand.perform_alternate_action(bob, alice, "remove_item_cuffs", briefcase)));
        Assert.True(feed.Any("tries to remove"), "no start message");
        // another's removal takes twice as long as the owner's
        r.Step((int)(r.In(() => cuffs.handcuff_time) * 3f / 10f * Second) + Second);
        Assert.Null(Effect(r, bob));
        Assert.Same(alice, r.In(() => cuffs.loc));
        Assert.Same(bob, r.In(() => briefcase.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void CuffingRefusesASecondItemOnTheSameWristAndAnItemCuffedToAnother()
    {
        var r = Room(16004);
        var bob = r.Join(4, 4, "Bob");
        var alice = r.Join(3, 4, "Alice");
        var feed = Listen(r);
        var (briefcase, _) = CuffABriefcase(r, bob);
        Assert.NotNull(Effect(r, bob));

        // the same item again
        var more = r.In(() =>
        {
            var c = Dm.@new<obj_item_restraints_handcuffs>(bob.loc);
            Waiting.NoSleep(bob.put_in_active_hand(c));
            return c;
        });
        r.In(() => Waiting.NoSleep(briefcase.base_item_interaction(bob, more, RightClick(r))));
        r.Step(Second);
        Assert.True(feed.Any("is already cuffed to your wrist"), "no refusal");

        // another's cuffs on an item already bound to Bob
        var hers = r.In(() =>
        {
            var c = Dm.@new<obj_item_restraints_handcuffs>(alice.loc);
            Waiting.NoSleep(alice.put_in_active_hand(c));
            return c;
        });
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(briefcase)));
        r.In(() => Waiting.NoSleep(briefcase.base_item_interaction(alice, hers, RightClick(r))));
        r.Step((int)(r.In(() => hers.handcuff_time) / 10f * Second) + Second);
        Assert.Null(r.In(() => alice.has_status_effect(typeof(datum_status_effect_cuffed_item))));
        Assert.NotNull(Effect(r, bob));

        // the screentip offers the cuffing to a holder of unused cuffs
        var context = r.In(() =>
        {
            var c = Dm.list();
            briefcase._SendSignal(COMSIG_ATOM_REQUESTING_CONTEXT_FROM_ITEM, Dm.list(briefcase, c, hers, alice));
            return Dm.str(c[SCREENTIP_CONTEXT_RMB]);
        });
        Assert.Equal("Cuff to your wrist", context);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void DestroyingTheItemEndsTheEffectAndDropsTheCuffs()
    {
        var r = Room(16005);
        var bob = r.Join(4, 4, "Bob");
        var (briefcase, cuffs) = CuffABriefcase(r, bob);
        Assert.NotNull(Effect(r, bob));
        r.In(() => qdel(briefcase));
        r.Step(1);
        Assert.Null(Effect(r, bob));
        Assert.False(r.In(() => QDELETED(cuffs)));
        Assert.True(r.In(() => Dm.@in(cuffs, (DmList)bob.get_equipped_items(INCLUDE_HELD)) || isturf(cuffs.loc)), "the cuffs are dropped or held, not lost in the mob");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCuffableHostsTakeTheElement()
    {
        var r = Room(16006);
        var bob = r.Join(4, 4, "Bob");
        Type[] hosts =
        {
            typeof(obj_item_storage_briefcase), typeof(obj_item_storage_toolbox_mechanical), typeof(obj_item_storage_medkit_regular),
            typeof(obj_item_storage_lockbox), typeof(obj_item_storage_basket), typeof(obj_item_cane_white),
            typeof(obj_item_cane_crutch), typeof(obj_item_transfer_valve), typeof(obj_item_flashlight), typeof(obj_item_shield_riot),
            typeof(obj_item_chair), typeof(obj_item_toy_plush_carpplushie), typeof(obj_item_melee_sabre), typeof(obj_item_melee_parsnip_sabre),
            typeof(obj_item_pickaxe_drill), typeof(obj_item_nullrod_claymore_talking_chainsword), typeof(obj_item_reagent_containers_cup_bucket),
            typeof(obj_item_reagent_containers_cup_jerrycan), typeof(obj_item_reagent_containers_cup_glass_mug),
            typeof(obj_item_reagent_containers_cup_glass_trophy_gold_cup), typeof(obj_item_reagent_containers_cup_glass_trophy_silver_cup),
            typeof(obj_item_reagent_containers_cup_maunamug), typeof(obj_item_pet_carrier), typeof(obj_item_claymore_cutlass),
            typeof(obj_item_claymore_cutlass_old),
        };
        foreach (Type t in hosts)
        {
            Assert.False(InertSeam.IsInertType(t), t.Name + " is inert");
            r.In(() =>
            {
                var made = (obj_item)Dm.@new(t, bob.loc);
                Assert.False(QDELETED(made), t.Name);
                Assert.True(Dm.truthy(Dm.bitand(made.flags_1, HAS_CONTEXTUAL_SCREENTIPS_1)), t.Name + " has no screentips");
                var lines = Dm.each((DmList)Waiting.NoSleep(made.examine_more(bob))).Select(o => Dm.str(o)).ToList();
                Assert.Contains(lines, s => s.Contains("to your wrist with a pair of handcuffs", StringComparison.Ordinal));
                qdel(made);
            });
        }
        // a flashlight without a closed handle (the penlight) takes no element
        r.In(() =>
        {
            var pen = Dm.@new<obj_item_flashlight_pen>(bob.loc);
            var lines = Dm.each((DmList)Waiting.NoSleep(pen.examine_more(bob))).Select(o => Dm.str(o)).ToList();
            Assert.DoesNotContain(lines, s => s.Contains("to your wrist with a pair of handcuffs", StringComparison.Ordinal));
            qdel(pen);
        });
        foreach (Type t in new[] { typeof(datum_element_cuffable_item), typeof(datum_status_effect_cuffed_item), typeof(datum_component_chained_together), typeof(atom_movable_screen_alert_status_effect_cuffed_item) })
            Assert.False(InertSeam.IsInertType(t), t.Name + " is inert");
        r.Step(Second);
        r.AssertNoRuntimes();
    }
}
