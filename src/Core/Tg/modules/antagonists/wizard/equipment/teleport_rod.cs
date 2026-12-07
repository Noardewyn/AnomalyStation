// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/teleport_rod.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/teleport_rod.dm:3
public partial class obj_item_teleport_rod : obj_item
{
    // tg: code/modules/antagonists/wizard/equipment/teleport_rod.dm:25
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        particles = Dm.@new<particles_teleport_flux_small>();
        return result;
    }
    // tg: code/modules/antagonists/wizard/equipment/teleport_rod.dm:36
    public override async DmTask equipped__proc(mob user = null, object slot = null, float? initial = null)
    {
        await base.equipped__proc(user, slot, initial);
        if (user is mob_living living && !HAS_MIND_TRAIT(user, TRAIT_MAGICALLY_GIFTED)
            && Dm.truthy(Dm.bitand(slot, ITEM_SLOT_HANDS)) && Dm.truthy(apply_debuffs))
            await living.apply_status_effect(typeof(datum_status_effect_teleport_flux_perma));
    }

    // tg: code/modules/antagonists/wizard/equipment/teleport_rod.dm:48
    public override async DmTask<object> dropped(mob user = null, float? silent = null, params object[] __extra)
    {
        var result = await base.dropped(user, silent, __extra);
        if (user is mob_living living && !HAS_MIND_TRAIT(user, TRAIT_MAGICALLY_GIFTED)
            && living.has_status_effect(typeof(datum_status_effect_teleport_flux_perma)) is datum_status_effect_teleport_flux_perma flux)
            flux.delayed_remove();
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/teleport_rod.dm:58
    public override async DmTask<object> ranged_interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        var start = get_turf(user);
        var dest = get_turf(interacting_with);
        if (get_dist(start, dest) > max_tp_range)
        {
            user.balloon_alert(user, I18n.T("too far!"));
            return ITEM_INTERACT_BLOCKING;
        }
        if (!Dm.@in(dest, view(user, user.client?.view ?? Dm.world.view)))
        {
            user.balloon_alert(user, I18n.T("out of view!"));
            return ITEM_INTERACT_BLOCKING;
        }
        if (Dm.truthy(await dest.is_blocked_turf(exclude_mobs: TRUE, source_atom: user)))
        {
            user.balloon_alert(user, I18n.T("obstructed!"));
            return ITEM_INTERACT_BLOCKING;
        }
        if (!Dm.truthy(await do_teleport(user, dest, precision: HAS_MIND_TRAIT(user, TRAIT_MAGICALLY_GIFTED) || !Dm.truthy(apply_debuffs) ? 0 : 2,
            no_effects: TRUE, channel: TELEPORT_CHANNEL_MAGIC)))
        {
            user.balloon_alert(user, I18n.T("teleport failed!"));
            return ITEM_INTERACT_BLOCKING;
        }
        var sound_effect = Dm.sound(Dm.resource("sound/effects/magic/summonitems_generic.ogg"));
        sound_effect.pitch = 0.5f;
        Dm.@new<obj_effect_temp_visual_teleport_flux>(start, user.dir);
        Dm.@new<obj_effect_temp_visual_teleport_flux>(get_turf(user), user.dir);
        playsound(start, sound_effect, 90, extrarange: MEDIUM_RANGE_SOUND_EXTRARANGE);
        playsound(user, sound_effect, 90, extrarange: MEDIUM_RANGE_SOUND_EXTRARANGE);
        user.changeNext_move(CLICK_CD_SLOW * 1.2f);
        if (!Dm.truthy(apply_debuffs))
            return ITEM_INTERACT_SUCCESS;
        var stomach = user.get_organ_slot(ORGAN_SLOT_STOMACH) as obj_item_organ;
        if (user.reagents is datum_reagents held)
            await held.remove_all(0.33f, relative: TRUE);
        if (stomach?.reagents is datum_reagents ingested)
            await ingested.remove_all(0.33f, relative: TRUE);
        if (!Dm.truthy(user.has_status_effect(typeof(datum_status_effect_teleport_flux_perma))))
        {
            if (Dm.truthy(user.has_status_effect(typeof(datum_status_effect_teleport_flux))))
                user.balloon_alert(user, I18n.T("too soon!"));
            await user.apply_status_effect(typeof(datum_status_effect_teleport_flux));
        }
        return ITEM_INTERACT_SUCCESS;
    }
}

// tg: code/modules/antagonists/wizard/equipment/teleport_rod.dm:137
public partial class datum_status_effect_teleport_flux : datum_status_effect
{
    public override DmTask<object> on_apply(params object[] __extra)
    {
        RegisterSignal(owner, COMSIG_MOVABLE_POST_TELEPORT, nameof(teleported));
        return DmTask<object>.FromResult(TRUE);
    }

    public override DmTask<object> on_remove()
    {
        UnregisterSignal(owner, COMSIG_MOVABLE_POST_TELEPORT);
        return DmTask<object>.FromResult(null);
    }

    [SignalHandler]
    public virtual void teleported(mob_living source, turf destination, object channel)
    {
        if (!Dm.eq(channel, TELEPORT_CHANNEL_MAGIC))
            return;
        Waiting.NoSleep(owner.apply_damage(tp_damage, tp_damage_type, spread_damage: TRUE, forced: TRUE));
        log_combat(owner, owner, "teleported too soon");
    }
}

// tg: code/modules/antagonists/wizard/equipment/teleport_rod.dm:185
public partial class datum_status_effect_teleport_flux_perma : datum_status_effect_teleport_flux
{
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        var result = await base.on_apply(__extra);
        RegisterSignal(owner, SIGNAL_ADDTRAIT(TRAIT_MAGICALLY_GIFTED), nameof(gained_gift));
        return result;
    }

    public override async DmTask<object> on_remove()
    {
        var result = await base.on_remove();
        UnregisterSignal(owner, SIGNAL_ADDTRAIT(TRAIT_MAGICALLY_GIFTED));
        return result;
    }

    [SignalHandler]
    public virtual void gained_gift(mob_living source, object trait) => delayed_remove();

    public virtual void delayed_remove()
    {
        var delay = Dm.num(Dm.initial(typeof(datum_status_effect_teleport_flux), (datum_status_effect effect) => effect.duration));
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), delay > GC_FILTER_QUEUE ? (object)WEAKREF(this) : this), delay);
    }
}
