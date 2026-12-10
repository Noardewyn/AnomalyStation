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
/// The soul shard core and the midround wizard in a booted toy room. The wizard's enchanted suit is made with its purple soul
/// core, whose charge is its wearer's sanity: drawing on it costs sanity and leaves a warning mood, or a backlash where the
/// core's theme rejects the wearer (a cult core torments the ordinary crew, a holy core a wizard); a soulless wearer powers
/// nothing. A core crafted from a soulstone takes its theme and colour and ejects the shade. The midround wizard weighs nothing
/// at every tier, so only a host runs it; it turns a ghost into a wizard in the den.
/// </summary>
public class SoulShardCoreAndMidroundWizardTests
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

    private static obj_item_mod_control_pre_equipped_enchanted Wear(AudioRoom r, mob_living_carbon_human who)
    {
        var mod = r.In(() =>
        {
            if (who.back is obj_item back)
                qdel(back);
            var made = Dm.@new<obj_item_mod_control_pre_equipped_enchanted>(who.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(who.equip_to_slot_if_possible(made, ITEM_SLOT_BACK))));
            return made;
        });
        r.Step(2);
        return mod;
    }

    [Fact]
    public void TheEnchantedSuitIsMadeWithItsPurpleWizardSoulCore()
    {
        var (r, _, bob) = Room(18180);
        var mod = Wear(r, bob);
        r.In(() =>
        {
            var core = Assert.IsType<obj_item_mod_core_soul_wizard>(mod.core);
            Assert.Same(mod, core.mod);
            Assert.Equal(THEME_WIZARD, core.theme);
            Assert.Equal("#ff00ff", core.greyscale_colors);
            Assert.EndsWith("Yet another foray by the Wizard Federation into the dangerous field of soul magic.", core.desc);
            Assert.Equal("purple", mod.get_chargebar_color());
            Assert.Equal(SANITY_MAXIMUM, Dm.num(core.max_charge_amount()));
            // the charge is the wearer's sanity
            Assert.Equal(bob.mob_mood.sanity, Dm.num(core.charge_amount()));
            Assert.Equal(Dm.text("[]%", round(bob.mob_mood.sanity / SANITY_MAXIMUM * 100, 0.1f)), core.get_chargebar_string());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void DrawingOnTheCoreCostsSanityAndWarnsOrTormentsByItsTheme()
    {
        var (r, _, bob) = Room(18181);
        var mod = Wear(r, bob);
        r.In(() =>
        {
            var core = (obj_item_mod_core_soul)mod.core;
            float before = bob.mob_mood.sanity;
            // tg's rate: a standard cell's charge is ten sanity
            Assert.True(Dm.truthy(core.check_charge(STANDARD_CELL_CHARGE)));
            Assert.False(Dm.truthy(core.check_charge(STANDARD_CELL_CHARGE * 100)));
            Assert.True(Dm.truthy(Waiting.NoSleep(core.subtract_charge(STANDARD_CELL_CHARGE))));
            Assert.Equal(before - 10, bob.mob_mood.sanity, 3);
            // the wizard's core rejects nobody: a warning, no mood change
            Assert.IsType<datum_mood_event_soul_core_warning>(bob.mob_mood.mood_events["soul_core"]);

            // a cult core torments the ordinary crew, a heretic core too
            Waiting.NoSleep(core.set_theme(THEME_CULT));
            Assert.Equal("#ff0000", core.greyscale_colors);
            Assert.Equal("red", core.get_chargebar_color());
            Assert.EndsWith("You can feel unholy energies trying to tear something away from you.", core.desc);
            Waiting.NoSleep(core.subtract_charge(STANDARD_CELL_CHARGE));
            Assert.IsType<datum_mood_event_soul_core_torment>(bob.mob_mood.mood_events["soul_core"]);
            Waiting.NoSleep(core.set_theme(THEME_HERETIC));
            Assert.Equal(typeof(datum_mood_event_soul_core_torment_heretic), core.get_backlash_type(bob));
            // the magically gifted bear it
            ADD_TRAIT(bob.mind, TRAIT_MAGICALLY_GIFTED, "test");
            Assert.Null(core.get_backlash_type(bob));
            Waiting.NoSleep(core.set_theme(THEME_CULT));
            Assert.Null(core.get_backlash_type(bob));
            // a holy core spares the crew
            Waiting.NoSleep(core.set_theme(THEME_HOLY));
            Assert.Equal("blue", core.get_chargebar_color());
            Assert.Null(core.get_backlash_type(bob));

            // a soulless wearer powers nothing
            ADD_TRAIT(bob, TRAIT_NO_SOUL, "test");
            Assert.Equal(0f, Dm.num(core.charge_amount()));
            Assert.False(Dm.truthy(core.check_charge(1)));
            Assert.Equal("No power source detected.", core.get_chargebar_string());
            Assert.Equal(SPACESUIT_CELL_EMPTY, core.get_charge_icon_state());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AHolyCoreGivesAWizardDiscomfort()
    {
        var (r, _, bob) = Room(18182);
        r.In(() =>
        {
            var wizard = Dm.@new<datum_antagonist_wizard>();
            wizard.move_to_lair = FALSE;
            Waiting.Detach(bob.mind.add_antag_datum(wizard));
        });
        r.Step(Second);
        var mod = Wear(r, bob);
        r.In(() =>
        {
            var core = (obj_item_mod_core_soul)mod.core;
            Assert.Null(core.get_backlash_type(bob));
            Waiting.NoSleep(core.set_theme(THEME_HOLY));
            Assert.Equal(typeof(datum_mood_event_soul_core_discomfort), core.get_backlash_type(bob));
            Waiting.NoSleep(core.subtract_charge(STANDARD_CELL_CHARGE));
            Assert.IsType<datum_mood_event_soul_core_discomfort>(bob.mob_mood.mood_events["soul_core"]);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACraftedCoreTakesItsSoulstonesThemeAndEjectsTheShade()
    {
        var (r, feed, bob) = Room(18183);
        r.In(() =>
        {
            var stone = Dm.@new<obj_item_soulstone_anybody_purified>(bob.loc);
            var shade = Dm.@new<mob_living_basic_shade>(stone);
            var core = Dm.@new<obj_item_mod_core_soul>(bob.loc);
            Assert.Equal(THEME_CULT, core.theme);
            Waiting.NoSleep(core.on_craft_completion(Dm.list(stone), null, bob));
            Assert.Equal(THEME_HOLY, core.theme);
            Assert.Equal("#0000ff", core.greyscale_colors);
            Assert.EndsWith("It emanates a divine aura that defies souls tainted by darker forces.", core.desc);
            Assert.Same(get_turf(core), shade.loc);
        });
        Assert.True(feed.Any("is ejected from"), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheMidroundWizardWeighsNothingAndMakesAGhostAWizardInTheDen()
    {
        var (r, _, bob) = Room(18184);
        Assert.False(typeof(datum_dynamic_ruleset_midround_from_ghosts_wizard).IsDefined(typeof(DmInertAttribute), inherit: false));
        turf lair = r.In(() =>
        {
            // the isolated world supplies a loaded lair, as DieOfFateTests does
            var spot = locate(11, 7, 1);
            SSmapping.loaded_lazy_templates ??= Dm.list();
            SSmapping.loaded_lazy_templates[LAZY_TEMPLATE_KEY_WIZARDDEN] = Dm.TRUE;
            var reservations = Dm.list();
            reservations.Add(new object[] { null });
            ((datum_lazy_template)GLOB.lazy_templates[LAZY_TEMPLATE_KEY_WIZARDDEN]).reservations = reservations;
            Dm.@new<obj_effect_landmark_start_wizard>(spot);
            return (turf)spot;
        });
        var ruleset = r.In(() => Dm.@new<datum_dynamic_ruleset_midround_from_ghosts_wizard>());
        r.In(() =>
        {
            foreach (float tier in new float[] { DYNAMIC_TIER_LOW, DYNAMIC_TIER_LOWMEDIUM, DYNAMIC_TIER_MEDIUMHIGH, DYNAMIC_TIER_HIGH })
                Assert.Equal(0f, Dm.num(ruleset.get_weight(100, tier)));
            Assert.Equal((object)ROLE_WIZARD_MIDROUND, ruleset.pref_flag);
        });

        r.Command(() => bob.ghostize(FALSE));
        r.Step(2);
        mob ghost = r.In(() => Dm.each<mob_dead_observer>(Dm.world).FirstOrDefault(g => g.client != null));
        Assert.NotNull(ghost);
        r.Command(() =>
        {
            var mind = ruleset.get_candidate_mind(ghost) as datum_mind;
            Waiting.Detach(ruleset.prepare_for_role(mind));
            Waiting.Detach(ruleset.assign_role(mind));
        });
        r.Step(Second);
        r.In(() =>
        {
            var wizard = Assert.Single(Dm.each<mob_living_carbon_human>(Dm.world), h => h.client != null);
            Assert.NotSame(bob, wizard);
            Assert.NotNull(wizard.mind.has_antag_datum(typeof(datum_antagonist_wizard)));
            Assert.Same(lair, wizard.loc);
            Assert.IsType<obj_item_clothing_suit_wizrobe>(wizard.wear_suit);
            Assert.NotNull(Dm.locate<obj_item_spellbook>(wizard.back));
        });
    }
}
