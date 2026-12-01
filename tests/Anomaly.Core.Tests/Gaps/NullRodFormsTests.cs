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
/// The chaplain's null rod forms: every form of the holy weapon menu spawns live and hits a dummy; the right click's pointy stab;
/// the forms' butchering, walking aid and knee tap; the crutch's waddle; the chainsaw hand that takes the arm's place; the pride
/// hammer's reagent swap; the possessed blade's spirit and its exorcism; the carp-sie plushie's blessing; the sinister shard's
/// vorpal scythe with its death knell; the psyker's psychic wall.
/// </summary>
public class NullRodFormsTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Make<T>(AudioRoom r, atom where) where T : atom
    {
        T thing = r.In(() => Dm.@new<T>(where));
        r.Step(2);
        return thing;
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T thing = Make<T>(r, r.In(() => who.loc as atom));
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(who.put_in_active_hand(thing)))));
        r.Step(2);
        return thing;
    }

    private static mob_living_carbon_human Dummy(AudioRoom r, int x = 5, int y = 4)
        => r.In(() => Dm.@new<mob_living_carbon_human>(locate(x, y, 1)));

    private static float Damage(AudioRoom r, mob_living who)
        => r.In(() => Dm.num(who.get_brute_loss()) + Dm.num(who.get_fire_loss()) + Dm.num(who.get_organ_loss(ORGAN_SLOT_BRAIN)));

    private static void Hit(AudioRoom r, obj_item weapon, mob user, atom target, bool right = false)
    {
        r.In(() =>
        {
            DmList modifiers = Dm.list();
            if (right)
                modifiers[RIGHT_CLICK] = TRUE;
            Waiting.Detach(weapon.melee_attack_chain(user, target, modifiers));
        });
        r.Step(2);
    }

    private static bool Heard(AudioRoom r, string file) => r.Sounds.Heard.Any(s => (s.File ?? "").Contains(file, StringComparison.Ordinal));

    private static string Examine(AudioRoom r, atom thing, mob user)
        => r.In(() => string.Join("\n", Dm.each(Waiting.NoSleep(thing.examine(user)) as DmList).Select(Dm.str)));

    [Fact]
    public void Every_form_of_the_menu_spawns_live_hits_a_dummy_and_goes()
    {
        var (r, _, _) = Room(16101);
        List<Type> forms = r.In(() => Dm.each_cast<Type>(GLOB.nullrod_variants).ToList());
        Assert.Contains(typeof(obj_item_nullrod_claymore_talking), forms);
        var failures = new List<string>();
        foreach (Type form in forms)
        {
            // the holy skateboard waits for the skateboards it rolls out as (not-translated.md 269)
            if (form == typeof(obj_item_melee_skateboard_holyboard))
            {
                Assert.True(InertSeam.IsInertType(form));
                continue;
            }
            if (InertSeam.IsInertType(form))
                failures.Add(form.Name + " is inert");
            mob_living_carbon_human user = Dummy(r, 4, 6);
            mob_living_carbon_human target = Dummy(r, 5, 6);
            r.Step(2);
            var weapon = r.In(() => Dm.@new(form, user.loc) as obj_item);
            r.Step(2);
            if (weapon is obj_item_organ organ)
            {
                // the sinister shard: implanted, it conjures the scythe into the hand
                r.In(() => Waiting.NoSleep(organ.Insert(user)));
                r.In(() => Waiting.NoSleep(((obj_item_organ_cyberimp_arm_toolkit)organ).Extend(Dm.each<obj_item_vorpalscythe>(organ.contents).First())));
                r.Step(2);
                weapon = r.In(() => user.get_active_held_item() as obj_item) ?? r.In(() => user.get_inactive_held_item() as obj_item);
                if (weapon is not obj_item_vorpalscythe)
                {
                    failures.Add(form.Name + " did not conjure the scythe");
                    continue;
                }
                r.In(() => user.swap_hand(user.get_held_index_of_item(weapon)));
            }
            else
                r.In(() => Waiting.NoSleep(user.put_in_active_hand(weapon)));
            r.Step(2);
            float before = Damage(r, target);
            Hit(r, weapon, user, target);
            r.Step(Second);
            float force = r.In(() => weapon.force);
            if (force > 0 && weapon is not obj_item_gun && weapon is not obj_item_storage && Damage(r, target) <= before)
                failures.Add(form.Name + " (force " + force + ") did no damage");
            r.In(() => Waiting.NoSleep(weapon.examine(user)));
            r.In(() =>
            {
                qdel(user);
                qdel(target);
                if (!QDELETED(weapon))
                    qdel(weapon);
            });
            r.Step(Second);
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_right_click_stabs_with_the_point_for_less()
    {
        var (r, feed, bob) = Room(16102);
        var claymore = Hold<obj_item_nullrod_claymore>(r, bob);
        var left = Dummy(r);
        var right = Dummy(r, 5, 5);
        r.Step(2);
        Hit(r, claymore, bob, left);
        Hit(r, claymore, bob, right, right: true);
        r.Step(Second);
        // the pointy stab hits for the force less three (15 against 18), and says it stabs,
        // pierces or impales
        Assert.True(Damage(r, right) > 0);
        Assert.True(Damage(r, right) < Damage(r, left), "left " + Damage(r, left) + ", right " + Damage(r, right));
        Assert.True(feed.Any("stab") || feed.Any("pierce") || feed.Any("impale"), "the stab's verb: " + string.Join("\n", feed.Chat.Select(c => c.Html)));
        // the sharpness and the verbs come back after the hit
        Assert.Equal(SHARP_EDGED, r.In(() => Dm.num(claymore.sharpness)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_forms_carry_their_butchering_walking_aid_and_knee_tap()
    {
        var (r, _, bob) = Room(16103);
        void Has(Type form, Type component, Action<datum_component> check = null)
        {
            var thing = r.In(() => Dm.@new(form, bob.loc) as obj_item);
            var found = r.In(() => thing.GetComponent(component) as datum_component);
            Assert.True(found != null, form.Name + " has no " + component.Name);
            if (check != null)
                r.In(() => check(found));
        }
        Has(typeof(obj_item_nullrod_vibro), typeof(datum_component_butchering), c => Assert.Equal(7 * SECONDS, Dm.num(((datum_component_butchering)c).speed)));
        Has(typeof(obj_item_nullrod_armblade), typeof(datum_component_butchering), c => Assert.Equal(70, Dm.num(((datum_component_butchering)c).effectiveness)));
        Has(typeof(obj_item_nullrod_tribal_knife), typeof(datum_component_butchering));
        Has(typeof(obj_item_nullrod_chainsaw), typeof(datum_component_butchering), c => Assert.Equal(3 * SECONDS, Dm.num(((datum_component_butchering)c).speed)));
        foreach (Type aid in new[] { typeof(obj_item_nullrod_staff), typeof(obj_item_nullrod_bostaff), typeof(obj_item_nullrod_pitchfork), typeof(obj_item_nullrod_egyptian), typeof(obj_item_nullrod_spear) })
            Has(aid, typeof(datum_component_walking_aid));
        foreach (Type pointy in new[] { typeof(obj_item_nullrod_claymore), typeof(obj_item_nullrod_vibro), typeof(obj_item_nullrod_tribal_knife), typeof(obj_item_nullrod_nullblade) })
            Has(pointy, typeof(datum_component_alternative_sharpness), c => Assert.Equal(SHARP_POINTY, Dm.num(((datum_component_alternative_sharpness)c).alt_sharpness)));
        Has(typeof(obj_item_nullrod_claymore_talking), typeof(datum_component_spirit_holding));

        // the war hammers tap a knee: a hit on a leg with the hammer listens for the knee's jerk
        foreach (Type hammer in new[] { typeof(obj_item_nullrod_hammer), typeof(obj_item_nullrod_pride_hammer) })
        {
            var thing = r.In(() => Dm.@new(hammer, bob.loc) as obj_item);
            Assert.True(r.In(() => Dm.truthy(thing._listen_lookup?[COMSIG_ITEM_ATTACK])), hammer.Name + " has no knee tap");
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_crutch_held_in_one_hand_makes_its_user_waddle()
    {
        var (r, _, bob) = Room(16104);
        var crutch = Hold<obj_item_cane_crutch>(r, bob);
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_WADDLING)), "the crutch's walking aid waddles");
        Assert.True(r.In(() => Dm.truthy(bob._listen_lookup?[COMSIG_MOVABLE_MOVED])));
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(crutch)));
        r.Step(2);
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_WADDLING)), "dropped, the waddle goes");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_chainsaw_hand_takes_the_place_of_the_arm()
    {
        var (r, feed, bob) = Room(16105);
        var chainsaw = Hold<obj_item_nullrod_chainsaw>(r, bob);
        r.Step(Second);
        Assert.True(feed.Any("it latches onto your arm!"));
        Assert.True(r.In(() => HAS_TRAIT_FROM(chainsaw, TRAIT_NODROP, HAND_REPLACEMENT_TRAIT)), "the chainsaw is the arm now");
        Assert.Same(chainsaw, r.In(() => bob.get_active_held_item()));
        // the prosthetic icon: the mounted in-hand state
        Assert.StartsWith("mounted", r.In(() => Dm.str(chainsaw.inhand_icon_state)));
        var dummy = Dummy(r);
        r.Step(2);
        Hit(r, chainsaw, bob, dummy);
        Assert.True(Damage(r, dummy) > 0);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_pride_hammer_sometimes_passes_its_wielders_reagents_to_the_victim()
    {
        var (r, feed, bob) = Room(16106);
        var hammer = Hold<obj_item_nullrod_pride_hammer>(r, bob);
        Assert.Contains("sometimes transfer reagents inside of you to your victim", Examine(r, hammer, bob));
        var dummy = Dummy(r);
        r.In(() => Waiting.NoSleep(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_water), 10)));
        r.World.Rng.Reseed(16106, 1);
        for (int i = 0; i < 30 && !r.In(() => Dm.truthy(((datum_reagents)dummy.reagents).has_reagent(typeof(datum_reagent_water)))); i++)
            Hit(r, hammer, bob, dummy);
        Assert.True(r.In(() => Dm.truthy(((datum_reagents)dummy.reagents).has_reagent(typeof(datum_reagent_water)))), "the water went to the victim");
        Assert.True(feed.Any("Your pride reflects on"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_possessed_blade_binds_a_ghost_as_its_spirit_and_the_bible_exorcises_it()
    {
        var (r, feed, bob) = Room(16107);
        var blade = Hold<obj_item_nullrod_claymore_talking>(r, bob);
        var holder = r.In(() => blade.GetComponent(typeof(datum_component_spirit_holding)) as datum_component_spirit_holding);
        Assert.Contains("Use", Examine(r, blade, bob));
        mob_living_carbon_human gina = r.Join(6, 6, "Gina");
        r.Step(2);
        mob_dead_observer ghost = r.In(() => gina.ghostize(TRUE) as mob_dead_observer);
        Assert.NotNull(ghost);
        r.In(() => Waiting.Detach(holder.affix_spirit(bob, ghost)));
        r.Step(Second);
        mob_living_basic_shade spirit = r.In(() => holder.bound_spirit);
        Assert.NotNull(spirit);
        Assert.Same(blade, r.In(() => spirit.loc));
        Assert.True(r.In(() => Dm.str(spirit.ckey)).Equals("gina", StringComparison.OrdinalIgnoreCase),
            "spirit ckey '" + r.In(() => Dm.str(spirit.ckey)) + "', ghost mind " + r.In(() => ghost.mind == null ? "null" : "active " + Dm.str(ghost.mind.active) + " key " + Dm.str(ghost.mind.key)) + ", ghost key " + r.In(() => Dm.str(ghost.key)));
        Assert.StartsWith("The spirit of", r.In(() => Dm.str(spirit.real_name)));
        Assert.Contains("is alive", Examine(r, blade, bob));

        // the chaplain smacks it with a bible: four seconds and the spirit is gone
        r.In(() => Waiting.Detach(holder.attempt_exorcism(bob)));
        r.Step(5 * Second);
        Assert.True(r.In(() => QDELETED(spirit)), "the spirit was exorcised");
        Assert.True(r.In(() => Dm.each<mob_dead_observer>(GLOB.dead_mob_list).Any(g => Dm.str(g.ckey).Equals("gina", StringComparison.OrdinalIgnoreCase))), "Gina is a ghost again");
        Assert.True(feed.Any("You successfully exorcise"));
        Assert.True(r.In(() => Dm.truthy(blade._listen_lookup?[COMSIG_ITEM_ATTACK_SELF])), "it can be awakened again");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_carp_sie_plushie_blesses_only_the_holy()
    {
        var (r, feed, bob) = Room(16108);
        var plushie = Hold<obj_item_toy_plush_carpplushie_nullrod>(r, bob);
        Assert.Contains("grant you favor with carp", Examine(r, plushie, bob));
        r.In(() => Waiting.NoSleep(plushie.attack_self(bob)));
        r.Step(2);
        Assert.True(feed.Any("You are not holy enough"));
        Assert.False(r.In(() => Dm.@in(FACTION_CARP, bob.faction)));
        r.In(() => bob.mind.holy_role = HOLY_ROLE_PRIEST);
        r.In(() => Waiting.NoSleep(plushie.attack_self(bob)));
        r.Step(2);
        Assert.True(feed.Any("You are blessed by Carp-Sie"));
        Assert.True(r.In(() => Dm.@in(FACTION_CARP, bob.faction)));
        Assert.Contains("has been used up", Examine(r, plushie, bob));
        r.AssertNoRuntimes();
    }

    private static (obj_item_organ_cyberimp_arm_toolkit_shard_scythe Shard, obj_item_vorpalscythe Scythe) Conjure(AudioRoom r, mob_living_carbon_human who)
    {
        var shard = Make<obj_item_organ_cyberimp_arm_toolkit_shard_scythe>(r, r.In(() => who.loc as atom));
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(shard.Insert(who)))));
        var scythe = r.In(() => Dm.each<obj_item_vorpalscythe>(shard.contents).First());
        r.In(() => Waiting.NoSleep(shard.Extend(scythe)));
        r.Step(2);
        Assert.Same(who, r.In(() => scythe.loc));
        r.In(() => who.swap_hand(who.get_held_index_of_item(scythe)));
        return (shard, scythe);
    }

    [Fact]
    public void The_sinister_shards_scythe_bites_an_unworthy_reaper_and_is_sated_by_a_hit()
    {
        var (r, feed, bob) = Room(16109);
        var (shard, scythe) = Conjure(r, bob);
        Assert.True(r.In(() => HAS_TRAIT(scythe, TRAIT_NULLROD_ITEM)));
        Assert.True(r.In(() => HAS_MIND_TRAIT(bob, TRAIT_MORBID)), "the shard makes its host morbid");
        Assert.Contains("is still", Examine(r, scythe, bob));

        // sheathed hungry, it tears into the arm (the bite's wound roll is chance: no wound keeps the damage exact)
        r.In(() => ADD_TRAIT(bob, TRAIT_NEVER_WOUNDED, "test"));
        float before = Damage(r, bob);
        r.In(() => Waiting.NoSleep(shard.Retract()));
        r.Step(2);
        Assert.True(feed.Any("tears into you for your unworthy display of arrogance!"));
        Assert.True(Damage(r, bob) >= before + 25 - 0.01f);
        Assert.True(Heard(r, "sound/effects/magic/demon_attack1.ogg"));

        // drawn again, a hit on a living dummy sates it and the sheath does no harm
        r.In(() => Waiting.NoSleep(shard.Extend(scythe)));
        r.Step(2);
        var dummy = Dummy(r);
        r.Step(2);
        Hit(r, scythe, bob, dummy);
        Assert.Equal(obj_item_vorpalscythe.SCYTHE_SATED, r.In(() => scythe.empowerment));
        Assert.Contains("is sated", Examine(r, scythe, bob));
        before = Damage(r, bob);
        r.In(() => Waiting.NoSleep(shard.Retract()));
        r.Step(2);
        Assert.Equal(before, Damage(r, bob), 2);
        // four minutes later it is weak again
        r.Step(4 * 60 * Second + Second);
        Assert.Equal(obj_item_vorpalscythe.SCYTHE_WEAK, r.In(() => scythe.empowerment));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_death_knell_beheads_a_mindless_dummy_and_haunts_its_head()
    {
        var (r, feed, bob) = Room(16110);
        var (_, scythe) = Conjure(r, bob);
        var dummy = Dummy(r);
        r.Step(2);
        r.In(() => { bob.zone_selected = BODY_ZONE_HEAD; bob.combat_mode = FALSE; });
        r.In(() => ADD_TRAIT(dummy, TRAIT_INCAPACITATED, "test"));
        Hit(r, scythe, bob, dummy, right: true);
        Assert.True(feed.Any("begins to raise"));
        Assert.True(feed.Any("This soul is almost nonexistent"));
        // fifteen seconds, halved for the incapacitated
        r.Step(8 * Second + Second);
        Assert.Null(r.In(() => dummy.get_bodypart(BODY_ZONE_HEAD)));
        Assert.True(feed.Any("As you perform the death knell on"), string.Join("\n", feed.Chat.Select(c => c.Html)));
        Assert.True(Heard(r, "sound/items/weapons/bladeslice.ogg"));
        Assert.Equal(obj_item_vorpalscythe.SCYTHE_SATED, r.In(() => scythe.empowerment));
        var head = r.In(() => Dm.each<obj_item_bodypart_head>(dummy.loc).FirstOrDefault() ?? Dm.each<obj_item_bodypart_head>(range(2, dummy)).FirstOrDefault());
        Assert.NotNull(head);
        Assert.NotNull(r.In(() => head.GetComponent(typeof(datum_component_haunted_item))));
        Assert.True(r.In(() => bob.mob_mood?.mood_events["morbid_dismemberment"] != null), "the morbid reaper enjoys it");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_psychic_wall_raises_three_psychic_fields_that_fade_in_ten_seconds()
    {
        var (r, _, bob) = Room(16111);
        var wall = r.In(() => Dm.@new<datum_action_cooldown_spell_forcewall_psychic_wall>(bob));
        r.In(() => Waiting.NoSleep(wall.Grant(bob)));
        r.Step(2);
        r.In(() => Waiting.Detach(wall.Trigger(bob)));
        r.Step(2);
        List<obj_effect_forcefield_psychic> fields = r.In(() => Dm.each<obj_effect_forcefield_psychic>(range(1, bob)).ToList());
        Assert.Equal(3, fields.Count);
        Assert.Equal("psychic", r.In(() => Dm.str(fields[0].icon_state)));
        Assert.True(r.In(() => Dm.truthy(fields[0].density)));
        r.Step(10 * Second + Second);
        Assert.All(fields, f => Assert.True(r.In(() => QDELETED(f))));
        r.AssertNoRuntimes();
    }
}
