// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/spacetime_distortion.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:2
public partial class datum_action_cooldown_spell_spacetime_dist : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:23
    public override object Destroy(float? force = null)
    {
        QDEL_LAZYLIST(ref effects);
        return base.Destroy(force);
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:27
    public override async DmTask<object> can_cast_spell(float? feedback = null) =>
        Dm.truthy(await base.can_cast_spell(feedback)) && Dm.truthy(ready) ? TRUE : FALSE;

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:30
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var result = await base.cast(cast_on);
        var to_switcharoo = get_targets_to_scramble(cast_on) as DmList;
        if (!Dm.truthy(length(to_switcharoo)))
        {
            to_chat(cast_on, span_warning(I18n.T("For whatever reason, the strings nearby aren't keen on being tangled.")));
            await reset_spell_cooldown();
            return result;
        }
        ready = FALSE;
        foreach (var swap_a in Dm.each<turf>(to_switcharoo))
        {
            var swap_b = to_switcharoo[swap_a] as turf;
            var effect_a = Dm.@new<obj_effect_cross_action_spacetime_dist>(swap_a, antimagic_flags);
            var effect_b = Dm.@new<obj_effect_cross_action_spacetime_dist>(swap_b, antimagic_flags);
            effect_a.linked_dist = effect_b;
            effect_a.add_overlay(swap_b.photograph());
            effect_b.linked_dist = effect_a;
            effect_b.add_overlay(swap_a.photograph());
            await effect_b.set_light(4, 30, "#c9fff5");
            LAZYADD(ref effects, effect_a);
            LAZYADD(ref effects, effect_b);
        }
        return result;
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:51
    public override async DmTask after_cast(atom cast_on = null)
    {
        await base.after_cast(cast_on);
        _addtimer(Dm.@new<datum_callback>(this, nameof(clean_turfs)), duration);
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:56
    public virtual void clean_turfs()
    {
        QDEL_LAZYLIST(ref effects);
        ready = TRUE;
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:66
    public virtual object get_targets_to_scramble(atom center = null)
    {
        var turfs = spiral_range_turfs(scramble_radius, center) as DmList;
        if (!Dm.truthy(length(turfs)))
            return null;
        var turf_steps = Dm.list();
        var num_to_scramble = Dm.round(turfs.len * 0.5f);
        for (int i = 1; i <= num_to_scramble; i++)
            turf_steps[pick_n_take(turfs)] = pick_n_take(turfs);
        if (turfs.len > 0)
        {
            var loner = pick(turfs);
            var caster_area = get_area(center) as area;
            var partner = get_turf(pick(caster_area?.contents) as atom);
            if (partner != null)
                turf_steps[loner] = partner;
        }
        return turf_steps;
    }
}

// tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:92
public partial class obj_effect_cross_action : obj_effect
{
    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:106
    public override DmTask<object> singularity_act() => DmTask<object>.FromResult(null);

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:109
    public override DmTask<object> singularity_pull(atom singularity = null, object current_size = null) =>
        DmTask<object>.FromResult(null);
}

// tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:97
public partial class obj_effect_cross_action_spacetime_dist : obj_effect_cross_action
{
    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:112
    [DmParams("mapload", "flags")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(setDir(pick(GLOB.cardinals)));
        Waiting.NoSleep(AddElement(typeof(datum_element_connect_loc), Dm.list(Dm.kv(COMSIG_ATOM_ENTERED, nameof(on_entered)))));
        antimagic_flags = Dm.num(Dm.arg(__extra, 0) ?? MAGIC_RESISTANCE);
        return result;
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:121
    public virtual async DmTask walk_link(atom_movable walker = null)
    {
        if (walker is mob target && Dm.truthy(target.can_block_magic(antimagic_flags, charge_cost: 0)))
            return;
        if (QDELETED(linked_dist) || walks_left <= 0)
            return;
        flick("purplesparkles", this);
        await linked_dist.get_walker(walker);
        walks_left--;
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:131
    public virtual async DmTask get_walker(atom_movable walker = null)
    {
        busy = TRUE;
        flick("purplesparkles", this);
        try
        {
            await walker.forceMove(get_turf(this));
            playsound(this, SFX_PORTAL_ENTER, 50, TRUE, SHORT_RANGE_SOUND_EXTRARANGE);
        }
        finally
        {
            busy = FALSE;
        }
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:138
    [SignalHandler]
    public virtual void on_entered(datum source = null, atom_movable walker = null)
    {
        if (!Dm.truthy(busy))
            Waiting.NoSleep(walk_link(walker));
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:144
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        await walk_link(Dm.truthy(await user.temporarilyRemoveItemFromInventory(tool)) ? tool : user);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:152
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        await walk_link(user);
        return null;
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:155
    public override async DmTask<object> attack_paw(mob user = null, DmList modifiers = null)
    {
        await walk_link(user);
        return null;
    }

    // tg: code/modules/spells/spell_types/self/spacetime_distortion.dm:158
    public override object Destroy(float? force = null)
    {
        busy = TRUE;
        linked_dist = null;
        return base.Destroy(force);
    }
}
