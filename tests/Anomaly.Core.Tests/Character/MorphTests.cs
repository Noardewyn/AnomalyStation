using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Character;

/// <summary>
/// The morph (space_fauna/morph.dm): its Assume Form disguise (actions/mobs/assume_form.dm) with the copied look, the weaker bite, the
/// examine's tell within three tiles and the type the clients draw it as; the reset on itself and on death; its eating of items and
/// corpses; and the Dynamic "Morph" ruleset's role (dynamic_ruleset_midround.dm:1065).
/// </summary>
public class MorphTests
{
    private static (AudioRoom R, mob_living_basic_morph Morph, Feed Feed) Room(ulong seed)
    {
        var r = new AudioRoom(15, 11, seed: seed);
        Feed feed = Listen(r);
        r.Join(2, 8, "Witness"); // the visible messages reach players only
        var morph = Place<mob_living_basic_morph>(r, 5, 5);
        Assert.NotNull(morph.ai_controller as datum_ai_controller_basic_controller_morph);
        r.In(() => qdel(morph.ai_controller as datum)); // a still subject: its AI would wander and bite
        return (r, morph, feed);
    }

    private static void Disguise(AudioRoom r, mob_living_basic_morph morph, atom target)
    {
        r.In(() => Waiting.Detach(morph.disguise_ability.Activate(target)));
        r.Step(2);
    }

    [Fact]
    public void A_morph_is_live_with_its_disguise_action_and_crawls_vents()
    {
        var (r, morph, _) = Room(18680);
        Assert.False(r.In(() => InertSeam.IsInert(morph)));
        Assert.NotNull(morph.disguise_ability);
        Assert.Same(morph, r.In(() => morph.disguise_ability.owner));
        Assert.True(r.In(() => HAS_TRAIT(morph, TRAIT_VENTCRAWLER_ALWAYS)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Assuming_a_form_copies_the_look_weakens_the_bite_and_is_drawn_as_that_thing()
    {
        var (r, morph, feed) = Room(18681);
        var toolbox = Place<obj_item_storage_toolbox_mechanical>(r, 6, 5);
        Disguise(r, morph, toolbox);

        Assert.True(r.In(() => HAS_TRAIT(morph, TRAIT_DISGUISED)));
        Assert.Equal(toolbox.name, morph.name);
        Assert.Equal(toolbox.icon_state, morph.icon_state);
        Assert.Equal(0f, morph.melee_damage_lower);
        Assert.Equal(0f, morph.melee_damage_upper);
        Assert.True(r.In(() => Dm.truthy(morph.has_movespeed_modifier(typeof(datum_movespeed_modifier_morph_disguised)))));
        Assert.Equal(typeof(obj_item_storage_toolbox_mechanical), ((IShownAsType)morph).ShownType); // DV1185
        Assert.Same(toolbox, r.In(() => morph.form_weakref.resolve()));
        Assert.True(feed.Any("becoming a copy of"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_disguised_morph_examines_as_its_form_and_looks_wrong_only_within_three_tiles()
    {
        var (r, morph, _) = Room(18682);
        var toolbox = Place<obj_item_storage_toolbox_mechanical>(r, 6, 5);
        mob_living_carbon_human near = r.Dummy(7, 5);
        mob_living_carbon_human far = r.Dummy(12, 5);
        Disguise(r, morph, toolbox);

        string Examine(mob who) => string.Join("\n", Dm.each<object>(r.In(() => Waiting.NoSleep(morph.examine(who)))).Select(Dm.str));
        string seenNear = Examine(near);
        string seenFar = Examine(far);
        Assert.True(seenNear.Contains(toolbox.desc, StringComparison.Ordinal), seenNear); // the toolbox's examine (its name is the examine title, examinate's)
        Assert.True(seenNear.Contains("It doesn't look quite right...", StringComparison.Ordinal), seenNear);
        Assert.Contains(toolbox.desc, seenFar, StringComparison.Ordinal);
        Assert.DoesNotContain("quite right", seenFar, StringComparison.Ordinal);
        Assert.DoesNotContain("pulsating", seenNear, StringComparison.Ordinal); // not the morph's own description
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Assuming_its_own_form_resets_the_look_and_the_bite()
    {
        var (r, morph, feed) = Room(18683);
        var toolbox = Place<obj_item_storage_toolbox_mechanical>(r, 6, 5);
        Disguise(r, morph, toolbox);
        r.Step(2 * Second); // the action's 1.5 s cooldown
        Disguise(r, morph, morph);

        Assert.False(r.In(() => HAS_TRAIT(morph, TRAIT_DISGUISED)));
        Assert.Equal("morph", morph.name);
        Assert.Equal("morph", morph.icon_state);
        Assert.Equal(20f, morph.melee_damage_lower);
        Assert.False(r.In(() => Dm.truthy(morph.has_movespeed_modifier(typeof(datum_movespeed_modifier_morph_disguised)))));
        Assert.Null(((IShownAsType)morph).ShownType);
        Assert.True(feed.Any("dissolving into a pile of green flesh"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Effects_and_turfs_cannot_be_copied()
    {
        var (r, morph, _) = Room(18684);
        var spark = Place<obj_effect_decal_cleanable_dirt>(r, 6, 5);
        Disguise(r, morph, spark);
        Assert.False(r.In(() => HAS_TRAIT(morph, TRAIT_DISGUISED)));
        Disguise(r, morph, r.In(() => (atom)locate(6, 6, 1)));
        Assert.False(r.In(() => HAS_TRAIT(morph, TRAIT_DISGUISED)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_morph_eats_an_item_but_not_while_disguised()
    {
        var (r, morph, feed) = Room(18685);
        var toolbox = Place<obj_item_storage_toolbox_mechanical>(r, 6, 5);
        var wrench = Place<obj_item_wrench>(r, 5, 6);
        Disguise(r, morph, toolbox);
        r.In(() => Waiting.Detach(morph.early_melee_attack(wrench)));
        r.Step(3 * Second);
        Assert.NotSame(morph, wrench.loc);

        r.Step(Second);
        Disguise(r, morph, morph);
        r.In(() => Waiting.Detach(morph.early_melee_attack(wrench)));
        r.Step(3 * Second); // the 2 s do_after
        Assert.Same(morph, wrench.loc);
        Assert.True(feed.Any("swallows"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Eating_a_corpse_heals_fifty_brute_and_a_live_target_is_bitten()
    {
        var (r, morph, _) = Room(18686);
        mob_living_carbon_human victim = r.Dummy(6, 5);
        r.In(() => Waiting.NoSleep(morph.adjust_brute_loss(60)));
        r.In(() => Waiting.NoSleep(morph.early_melee_attack(victim)));
        r.Step(Second);
        Assert.NotSame(morph, victim.loc); // alive: the bite goes on, nothing is eaten

        r.In(() => Waiting.NoSleep(victim.death()));
        r.Step(2);
        r.In(() => Waiting.Detach(morph.early_melee_attack(victim)));
        r.Step(4 * Second); // the 3 s do_after
        Assert.Same(morph, victim.loc);
        Assert.Equal(10f, r.In(() => Dm.num(morph.get_brute_loss())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_disguised_morph_dies_as_itself_and_barfs_what_it_ate()
    {
        var (r, morph, feed) = Room(18687);
        var toolbox = Place<obj_item_storage_toolbox_mechanical>(r, 6, 5);
        var wrench = Place<obj_item_wrench>(r, 5, 6);
        r.In(() => Waiting.Detach(morph.early_melee_attack(wrench)));
        r.Step(3 * Second);
        Assert.Same(morph, wrench.loc);
        Disguise(r, morph, toolbox);

        r.In(() => Waiting.Detach(morph.death()));
        r.Step(Second);
        Assert.True(feed.Any("twists and dissolves into a pile of green flesh!"));
        Assert.False(r.In(() => HAS_TRAIT(morph, TRAIT_DISGUISED)));
        Assert.Equal("morph", morph.name);
        Assert.NotSame(morph, wrench.loc); // the content barfer
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_morph_ruleset_makes_its_candidate_a_morph_antagonist()
    {
        var (r, morph, _) = Room(18688);
        var ruleset = r.In(() => Dm.@new<datum_dynamic_ruleset_midround_from_ghosts_morph>());
        Assert.False(InertSeam.IsInertType(typeof(datum_dynamic_ruleset_midround_from_ghosts_morph)));
        datum_mind mind = r.In(() => Dm.@new<datum_mind>("Ghost"));
        r.In(() => Waiting.NoSleep(mind.transfer_to(morph)));
        r.In(() => Waiting.Detach(ruleset.assign_role(mind)));
        r.Step(Second);
        Assert.NotNull(r.In(() => mind.has_antag_datum(typeof(datum_antagonist_morph))));
        Assert.IsType<datum_job_morph>(mind.assigned_role);
        r.AssertNoRuntimes();
    }
}
