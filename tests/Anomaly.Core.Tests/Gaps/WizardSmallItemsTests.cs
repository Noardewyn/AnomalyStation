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
/// The wizard's small items in a booted toy room: the true random spellbook (a ported spell outside the holy, mime and unset
/// schools), the Summon Cheese book (its recoil turns it into a wedge of cheese, its spell conjures nine wheels and half the time
/// spells out the wheel's type ref), Lesser Heal, the staves' and wands' suicides and self-zaps (honk, flying, necropotence,
/// possession; safety, the party wand and its bolt; the holy staff's animated mimic), the paper robe's stickmen, and wizarditis
/// casting its spells with no guard.
/// </summary>
public class WizardSmallItemsTests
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

    private static string Chat(Feed feed) => string.Join(" | ", feed.Chat.Select(c => c.Html));

    [Fact]
    public void TheTrueRandomBookHoldsAPortedSpellOutsideTheBlacklistedSchools()
    {
        var (r, _, bob) = Room(18131);
        var picked = new HashSet<Type>();
        r.In(() =>
        {
            for (int i = 0; i < 40; i++)
            {
                var book = Dm.@new<obj_item_book_granter_action_spell_true_random>(bob.loc);
                Type spell = Assert.IsAssignableFrom<Type>(book.granted_action);
                Assert.True(spell.IsSubclassOf(typeof(datum_action_cooldown_spell)));
                Assert.False(spell.IsDefined(typeof(DmInertAttribute), inherit: false), spell.Name);
                string school = Dm.initial(spell, (datum_action_cooldown_spell p) => p.school) as string;
                Assert.DoesNotContain(school, new[] { SCHOOL_UNSET, SCHOOL_HOLY, SCHOOL_MIME });
                string name = Dm.str(Dm.initial(spell, (datum_action_cooldown_spell p) => p.name));
                Assert.NotEqual("Spell", name);
                Assert.Equal(name.ToLowerInvariant(), Dm.str(book.action_name));
                picked.Add(spell);
                qdel(book);
            }
        });
        Assert.True(picked.Count > 10, "the books vary: " + picked.Count);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCheeseBookRecoilsIntoAWedgeAndItsSpellConjuresNineWheels()
    {
        var (r, feed, bob) = Room(18132);
        var book = Hold<obj_item_book_granter_action_spell_summon_cheese>(r, bob);
        r.In(() => Waiting.NoSleep(book.recoil(bob)));
        r.Step(2);
        Assert.True(feed.Any("turns into a wedge of cheese!"), Chat(feed));
        Assert.True(r.In(() => QDELETED(book)));
        Assert.IsType<obj_item_food_cheese_wedge>(r.In(() => bob.get_active_held_item()));

        // reading a fresh book teaches the spell; casting it conjures nine wheels around the caster
        var lesson = r.In(() => Dm.@new<obj_item_book_granter_action_spell_summon_cheese>(bob.loc));
        r.In(() => Waiting.NoSleep(lesson.on_reading_finished(bob)));
        var spell = r.In(() => Assert.IsType<datum_action_cooldown_spell_conjure_cheese>(Dm.locate_type(typeof(datum_action_cooldown_spell_conjure_cheese), bob.actions)));
        r.Command(() => Waiting.Detach(spell.Trigger(bob)));
        r.Step(2 * Second);
        int wheels = r.In(() => Dm.each<obj_item_food_cheese_wheel>(world).Count());
        Assert.Equal(9, wheels);
        Assert.True(r.In(() => Dm.each<obj_item_food_cheese_wheel>(world).All(w => get_dist(w, bob) <= 1)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void HalfTheCheeseSpellsSpellOutTheWheelsTypeRefInLetters()
    {
        var (r, _, bob) = Room(18133);
        var invocations = r.In(() => Enumerable.Range(0, 30)
            .Select(_ => Dm.str(Dm.@new<datum_action_cooldown_spell_conjure_cheese>(bob.mind).invocation)).ToList());
        Assert.Contains("PL'YR DOT PL'CTM' OOO'B'ABEE G!", invocations);
        var spelled = invocations.Where(i => i != "PL'YR DOT PL'CTM' OOO'B'ABEE G!").ToList();
        Assert.NotEmpty(spelled);
        string expected = r.In(() =>
        {
            string hex = Dm.str(REF(typeof(obj_item_food_cheese_wheel)));
            hex = hex.Substring(3, hex.Length - 4).ToUpperInvariant();
            string[] letters = { "O", "L", "Z", "'E", "'A", "S", "'B", "T", "-B", "G" };
            for (int digit = 0; digit <= 9; digit++)
                hex = hex.Replace(digit.ToString(), letters[digit]);
            return "PL'YR DOT PL'CTM' " + hex + " G!";
        });
        Assert.All(spelled, i => Assert.Equal(expected, i));
        Assert.DoesNotMatch("[0-9]", expected);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void LesserHealMendsTenBruteAndTenBurn()
    {
        var (r, feed, bob) = Room(18134);
        r.In(() =>
        {
            ADD_TRAIT(bob, TRAIT_NEVER_WOUNDED, "test");
            Waiting.NoSleep(bob.adjust_brute_loss(25));
            Waiting.NoSleep(bob.adjust_fire_loss(25));
        });
        var spell = r.In(() =>
        {
            var heal = Dm.@new<datum_action_cooldown_spell_basic_heal>(bob.mind);
            Waiting.NoSleep(heal.Grant(bob));
            return heal;
        });
        r.Command(() => Waiting.Detach(spell.Trigger(bob)));
        r.Step(Second);
        Assert.True(feed.Any("You wreath yourself in healing light!"), Chat(feed));
        r.In(() =>
        {
            Assert.Equal(15, Dm.num(bob.get_brute_loss()));
            Assert.Equal(15, Dm.num(bob.get_fire_loss()));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheHonkStaffsSuicidePiesTheFaceAndTheFlyingStaffThrowsTheUser()
    {
        var (r, _, bob) = Room(18135);
        var honk = Hold<obj_item_gun_magic_staff_honk>(r, bob);
        object shame = r.In(() => Waiting.NoSleep(honk.do_suicide(bob)));
        Assert.Equal(SHAME, Dm.num(shame));
        r.In(() =>
        {
            Assert.NotNull(Dm.locate_type(typeof(obj_effect_decal_cleanable_food_pie_smudge), bob.loc));
            Assert.NotNull(bob.GetComponent(typeof(datum_component_face_decal_splat)));
        });

        var start = r.In(() => get_turf(bob));
        var flying = Hold<obj_item_gun_magic_staff_flying>(r, bob);
        object brute = r.In(() => Waiting.NoSleep(flying.do_suicide(bob)));
        Assert.Equal(BRUTELOSS, Dm.num(brute));
        r.Step(2 * Second);
        Assert.NotSame(start, r.In(() => get_turf(bob)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheNecropotenceStaffsSuicideTrapsTheSoulAndThePossessionStaffZapsItsUser()
    {
        var (r, _, bob) = Room(18136);
        var staff = Hold<obj_item_gun_magic_staff_necropotence>(r, bob);
        object result = r.In(() => Waiting.NoSleep(staff.do_suicide(bob)));
        r.Step(2);
        Assert.Equal(MANUAL_SUICIDE, Dm.num(result));
        r.In(() =>
        {
            var stone = Dm.each<obj_item_soulstone_anybody>(world).Single();
            Assert.Single(Dm.each<mob_living_basic_shade>(stone));
            Assert.Equal(DEAD, bob.stat);
        });

        var (r2, _, carl) = Room(18137);
        var wipe = Hold<obj_item_gun_magic_staff_wipe>(r2, carl);
        object nonlethal = r2.In(() => Waiting.NoSleep(wipe.do_suicide(carl)));
        Assert.Equal(MANUAL_SUICIDE_NONLETHAL, Dm.num(nonlethal));
        r2.Step(Second);
        r2.AssertNoRuntimes();
    }

    [Fact]
    public void TheSafetyWandSendsItsUserToASafeTurfInASmokePuff()
    {
        // an aired iron floor on a station level, where find_safe_turf looks
        var r = new AudioRoom(13, 9, seed: 18138, mapExtras: _ =>
        {
            for (int y = 2; y < 9; y++)
                for (int x = 2; x < 13; x++)
                    Dm.@new<turf_open_floor_iron>(locate(x, y, 1));
        });
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(6, 4, "Bob");
        r.Step(Second);
        r.In(() => (SSmapping.z_trait_levels ??= Dm.list())[ZTRAIT_STATION] = Dm.list(1));
        var wand = Hold<obj_item_gun_magic_wand_safety>(r, bob);
        var start = r.In(() => get_turf(bob));
        r.In(() => Waiting.NoSleep(wand.zap_self(bob)));
        Assert.True(feed.Any("zaps"), Chat(feed));
        r.In(() =>
        {
            Assert.NotSame(start, get_turf(bob));
            Assert.IsType<turf_open_floor_iron>(get_turf(bob)); // the aired floor, the only safe ground here
            Assert.NotNull(Dm.locate_type(typeof(obj_effect_particle_effect_fluid_smoke), start));
            Assert.NotNull(Dm.locate_type(typeof(obj_effect_particle_effect_fluid_smoke), get_turf(bob)));
        });
        Assert.Equal(SHAME, Dm.num(r.In(() => Waiting.NoSleep(wand.do_suicide(bob)))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ThePartyWandFillsItsDrinkerWithBacchussBlessing()
    {
        var (r, feed, bob) = Room(18139);
        var wand = Hold<obj_item_gun_magic_wand_booze>(r, bob);
        float charges = r.In(() => wand.charges);
        r.In(() => Waiting.NoSleep(wand.zap_self(bob)));
        r.Step(2);
        Assert.True(feed.Any("party wand up to") && feed.Any("mouth and starts chugging!"), Chat(feed));
        Assert.Equal(charges - 1, r.In(() => wand.charges));
        r.In(() =>
        {
            var held = (datum_reagents)bob.reagents;
            bool drank = Dm.truthy(held.has_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing)))
                || Dm.each<obj_item_organ_stomach>(bob.organs).Any(s => Dm.truthy(((datum_reagents)s.reagents).has_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing))));
            Assert.True(drank, "the bolt's ten units went down");
        });

        // a bolt carries ten units of the blessing
        r.In(() =>
        {
            var bolt = Dm.@new<obj_projectile_magic_booze>(bob.loc);
            Assert.Equal(10, Dm.num(((datum_reagents)bolt.reagents).get_reagent_amount(typeof(datum_reagent_consumable_ethanol_bacchus_blessing))));
            qdel(bolt);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ThePartyWandsSuicideBurstsTheDrinkerIntoBeerFoam()
    {
        var (r, feed, bob) = Room(18140);
        var wand = Hold<obj_item_gun_magic_wand_booze>(r, bob);
        r.In(() => Waiting.Detach(wand.do_suicide(bob)));
        r.Step(4 * Second); // the three-second chug
        Assert.True(feed.Any("about to pop!"), Chat(feed));
        r.Step(4 * Second); // the burst and the foam
        r.In(() =>
        {
            Assert.True(QDELETED(bob) || bob.stat == DEAD);
            Assert.NotEmpty(Dm.each<obj_effect_particle_effect_fluid_foam>(world));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheHolyStaffAnimatesIntoARangedMimic()
    {
        var (r, _, bob) = Room(18141);
        var staff = r.In(() => Dm.@new<obj_item_gun_magic_wand_nothing_fake_resurrection>(locate(8, 4, 1)));
        var mimic = r.In(() => Waiting.NoSleep(staff.animate_atom_living(bob)));
        r.Step(2);
        Assert.IsType<mob_living_basic_mimic_copy_ranged>(mimic);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ThePaperRobeConjuresALesserStickmanEveryThreeSeconds()
    {
        var (r, feed, bob) = Room(18142);
        var robe = r.In(() =>
        {
            var made = Dm.@new<obj_item_clothing_suit_wizrobe_paper>(bob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_if_possible(made, ITEM_SLOT_OCLOTHING))));
            return made;
        });
        r.In(() => Waiting.Detach(robe.ui_action_click(bob, null)));
        r.Step(2);
        Assert.True(feed.Any("Rise, my creation! Off your page into this realm!"), Chat(feed));
        var first = r.In(() => Dm.each<mob_living_basic_stickman_lesser>(world).Single());
        Assert.False(r.In(() => Dm.truthy(first.has_faction(FACTION_NEUTRAL))));

        // the robe recharges for three seconds
        r.In(() => Waiting.Detach(robe.ui_action_click(bob, null)));
        r.Step(2);
        Assert.Single(r.In(() => Dm.each<mob_living_basic_stickman_lesser>(world).ToList()));
        r.Step(3 * Second);
        r.In(() => Waiting.Detach(robe.ui_action_click(bob, null)));
        r.Step(2);
        Assert.Equal(2, r.In(() => Dm.each<mob_living_basic_stickman_lesser>(world).Count()));

        // a non-human gets nothing
        var mouse = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(9, 4, 1)));
        r.In(() => Waiting.Detach(robe.ui_action_click(mouse, null)));
        r.Step(3 * Second);
        Assert.Equal(2, r.In(() => Dm.each<mob_living_basic_stickman_lesser>(world).Count()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void WizarditisCastsItsSpellsWithNoGuard()
    {
        var (r, _, bob) = Room(18143);
        var disease = r.In(() =>
        {
            var made = Dm.@new<datum_disease_wizarditis>();
            Waiting.NoSleep(bob.ForceContractDisease(made, FALSE, TRUE));
            return Dm.each<datum_disease_wizarditis>(bob.diseases).Single();
        });
        r.In(() =>
        {
            disease.stage = 4;
            // stage four's every branch rolls: a long tick makes them all come up
            for (int i = 0; i < 20 && !QDELETED(disease); i++)
                Waiting.Detach(disease.stage_act(600));
        });
        r.Step(5 * Second);
        r.AssertNoRuntimes();
    }
}
