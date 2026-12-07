// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/rod_form.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/rod_form.dm:4
public partial class datum_action_cooldown_spell_rod_form : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/rod_form.dm:27
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var result = await base.cast(cast_on);
        var start = get_turf(cast_on);
        var distant_turf = get_ranged_target_turf(start, cast_on.dir, rod_max_distance + 2);
        Dm.@new<obj_effect_immovablerod_wizard>(start, distant_turf, null, FALSE, cast_on, rod_max_distance, rod_damage_bonus);
        return result;
    }

    // tg: code/modules/spells/spell_types/self/rod_form.dm:42
    public override async DmTask<object> level_spell(float? bypass_cap = null)
    {
        if (!Dm.truthy(await base.level_spell(bypass_cap)))
            return FALSE;
        rod_max_distance += distance_per_spell_rank;
        rod_damage_bonus += damage_per_spell_rank;
        return TRUE;
    }

    // tg: code/modules/spells/spell_types/self/rod_form.dm:51
    public override async DmTask<object> delevel_spell()
    {
        if (!Dm.truthy(await base.delevel_spell()))
            return FALSE;
        rod_max_distance -= distance_per_spell_rank;
        rod_damage_bonus -= damage_per_spell_rank;
        return TRUE;
    }
}

// tg: code/modules/spells/spell_types/self/rod_form.dm:61
public partial class obj_effect_immovablerod_wizard : obj_effect_immovablerod
{
    // tg: code/modules/spells/spell_types/self/rod_form.dm:74
    [DmParams("mapload", "target_atom", "specific_target", "force_looping", "wizard", "max_distance", "damage_bonus")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        if (Dm.arg(__extra, 3) is mob_living wizard)
            Waiting.NoSleep(set_wizard(wizard));
        start_turf = get_turf(this);
        max_distance = Dm.num(Dm.arg(__extra, 4) ?? 13);
        damage_bonus = Dm.num(Dm.arg(__extra, 5));
        return result;
    }

    // tg: code/modules/spells/spell_types/self/rod_form.dm:82
    public override object Destroy(float? force = null)
    {
        // DEVIATION(DV1002): Eject the rider before direct rod deletion destroys its contents.
        if (our_wizard != null)
            Waiting.NoSleep(eject_wizard());
        start_turf = null;
        return base.Destroy(force);
    }

    // tg: code/modules/spells/spell_types/self/rod_form.dm:86
    public override async DmTask<object> Move(atom newloc = null, object direct = null, float? glide_size_override = null, float? update_dir = null)
    {
        if (get_dist(start_turf, get_turf(this)) >= max_distance)
        {
            await stop_travel();
            return null;
        }
        return await base.Move(newloc, direct, glide_size_override, update_dir);
    }

    // tg: code/modules/spells/spell_types/self/rod_form.dm:92
    public override async DmTask penetrate(mob_living smeared_mob = null)
    {
        if (Dm.truthy(smeared_mob.can_block_magic()))
        {
            smeared_mob.visible_message(
                span_danger(I18n.T("[] hits [], but it bounces back, then vanishes!", this, smeared_mob)),
                span_userdanger(I18n.T("[] hits you... but it bounces back, then vanishes!", this)),
                span_danger(I18n.T("You hear a weak, sad, CLANG.")));
            await stop_travel();
            return;
        }
        smeared_mob.visible_message(span_danger(I18n.T("[] is penetrated by an immovable rod!", smeared_mob)),
            span_userdanger(I18n.T("The [] penetrates you!", this)), span_danger(I18n.T("You hear a CLANG!")));
        await smeared_mob.adjust_brute_loss(70 + damage_bonus);
    }

    // tg: code/modules/spells/spell_types/self/rod_form.dm:109
    public override async DmTask<object> suplex_rod(mob_living strongman = null)
    {
        var wizard = our_wizard?.resolve() as mob_living;
        if (QDELETED(wizard))
            return await base.suplex_rod(strongman);

        strongman.visible_message(span_boldwarning(I18n.T("[] transforms into [] as [] suplexes them!", this, wizard, strongman)),
            span_warning(I18n.T("As you grab [], it suddenly turns into [] as you suplex them!", this, wizard)));
        to_chat(wizard, span_boldwarning(I18n.T("You're suddenly jolted out of rod-form as [] somehow manages to grab you, slamming you into the ground!", strongman)));
        await stop_travel();
        await wizard.Stun(6 * SECONDS);
        await wizard.apply_damage(25, BRUTE);
        return TRUE;
    }

    // tg: code/modules/spells/spell_types/self/rod_form.dm:129
    public virtual async DmTask stop_travel()
    {
        await eject_wizard();
        qdel(this);
    }

    // tg: code/modules/spells/spell_types/self/rod_form.dm:137
    public virtual async DmTask set_wizard(mob_living wizard = null)
    {
        our_wizard = WEAKREF(wizard) as datum_weakref;
        await wizard.forceMove(this);
        wizard.add_traits(Dm.list(TRAIT_GODMODE, TRAIT_MAGICALLY_PHASED, TRAIT_NO_TRANSFORM), REF(this));
    }

    // tg: code/modules/spells/spell_types/self/rod_form.dm:147
    public virtual async DmTask eject_wizard()
    {
        var wizard = our_wizard?.resolve() as mob_living;
        our_wizard = null;
        if (QDELETED(wizard))
            return;
        wizard.remove_traits(Dm.list(TRAIT_GODMODE, TRAIT_MAGICALLY_PHASED, TRAIT_NO_TRANSFORM), REF(this));
        if (wizard.loc == this)
            await wizard.forceMove(get_turf(this));
    }
}
