// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/hazard_area.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: keeps a mob away from some areas (the free golems away from the station) by slowing it four times there, and
// keeps it off the ladders and vehicles that lead into them. The var blocks are generated.

/**
 * This is a relatively simple component that attempts to deter the parent of the component away
 * from a specific area or areas. By default it simply applies a penalty where all movement is
 * four times slower than usual and any action that would affect your 'next move' has a penalty
 * multiplier of 4 attached.
 */
// tg: code/datums/components/hazard_area.dm:7
public partial class datum_component_hazard_area : datum_component
{
    // tg: code/datums/components/hazard_area.dm:18
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object area_blacklist = Dm.arg(__extra, 0);
        object area_whitelist = Dm.arg(__extra, 1);
        if (!ismob(parent))
            return COMPONENT_INCOMPATIBLE;
        if (!islist(area_blacklist) && !islist(area_whitelist))
        {
            stack_trace(Dm.text("[] - neither area_blacklist nor area_whitelist were provided.", type), "code/datums/components/hazard_area.dm", 23);
            return COMPONENT_INCOMPATIBLE;
        }
        this.area_blacklist = area_blacklist as DmList;
        this.area_whitelist = area_whitelist as DmList;
        area_created = Dm.list();
        return null;
    }

    // tg: code/datums/components/hazard_area.dm:29
    public override async DmTask RegisterWithParent()
    {
        var parent_mob = (mob)parent;
        parent_mob.become_area_sensitive(Dm.str(type));
        RegisterSignal(parent_mob, COMSIG_ENTER_AREA, nameof(handle_parent_area_change));
        RegisterSignal(parent_mob, COMSIG_LADDER_TRAVEL, nameof(reject_ladder_movement));
        RegisterSignal(parent_mob, COMSIG_VEHICLE_RIDDEN, nameof(reject_vehicle));
        RegisterSignal(SSdcs, COMSIG_AREA_CREATED, nameof(on_area_creation));
    }

    // tg: code/datums/components/hazard_area.dm:37
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        var parent_mob = (mob)parent;
        UnregisterSignal(parent_mob, Dm.list(COMSIG_ENTER_AREA, COMSIG_LADDER_TRAVEL, COMSIG_VEHICLE_RIDDEN));
        UnregisterSignal(SSdcs, COMSIG_AREA_CREATED);
        parent_mob.lose_area_sensitivity(Dm.str(type));
    }

    // tg: code/datums/components/hazard_area.dm:43
    public override object Destroy(float? force = null)
    {
        object dot = base.Destroy(force);
        area_created = null;
        return dot;
    }

    /**
     * This signal handler checks the area the target ladder is in and if hazardous prevents them from using it
     */
    // tg: code/datums/components/hazard_area.dm:50
    [SignalHandler]
    public virtual object reject_ladder_movement(mob source = null, obj entrance_ladder = null, object exit_ladder = null, object going_up = null)
    {
        if (Dm.truthy(check_area_hazardous(get_area(exit_ladder as atom))))
        {
            entrance_ladder.balloon_alert(parent as mob, I18n.T("the path is too dangerous for you!"));
            return LADDER_TRAVEL_BLOCK;
        }
        return null;
    }

    /**
     * A simple signal handler that informs the parent they cannot ride a vehicle and ejects them
     */
    // tg: code/datums/components/hazard_area.dm:60
    [SignalHandler]
    public virtual object reject_vehicle(mob source = null, obj_vehicle vehicle = null)
    {
        if (!Dm.truthy(check_area_hazardous(last_parent_area)))
            return null;
        vehicle.balloon_alert(parent as mob, I18n.T("you slip and fall off!"));
        if (isliving(parent)) // We don't know for certain if we are a mob/living subtype
        {
            var parent_living = (mob_living)parent;
            Waiting.NoSleep(parent_living.Stun(0.5f * SECONDS));
        }
        return EJECT_FROM_VEHICLE;
    }

    /**
     * Checks if the area being checked is considered hazardous
     * The whitelist is checked first if it exists, otherwise it checks if it is in the blacklist
     *
     * * checking - This should be the typepath of the area being checked, but there is a conversion handler if you pass in a reference instead
     */
    // tg: code/datums/components/hazard_area.dm:77
    public virtual object check_area_hazardous(object checking = null)
    {
        if (Dm.truthy(LAZYFIND(area_created, checking)))
            return FALSE;
        if (!ispath(checking))
            checking = ((datum)checking).type;
        if (area_whitelist != null)
            return !Dm.@in(checking, area_whitelist) ? TRUE : FALSE;
        return Dm.@in(checking, area_blacklist) ? TRUE : FALSE;
    }

    /**
     * This signal handler does a few house cleaning tasks when a new area is created.
     * If the created area already exists in the blacklist or whitelist it simply returns,
     * however if it isn't we check for an overwritten area and if non-hazardous setup the area to
     * allow the parent.
     * If there aren't any overwritten area's it assumes it to be non-hazardous, abuse it and you will weep -ZephyrTFA
     */
    // tg: code/datums/components/hazard_area.dm:94
    [SignalHandler]
    public virtual void on_area_creation(datum source = null, area created = null, DmList overwritten = null, mob creator = null)
    {
        if (Dm.@in(created.type, area_whitelist))
            return; // in whitelist, probably expanded an already whitelisted area
        if (Dm.@in(created.type, area_blacklist))
            return; // in blacklist, expanding a blacklisted area doesnt magically give you permission to enter
        if (Dm.num(length(overwritten)) > 0)
        {
            foreach (area overwritten_area in Dm.each<area>(overwritten))
            {
                if (Dm.truthy(check_area_hazardous(overwritten_area.type)))
                    return; // Overwrote a hazardous area, still hazardous fool
                area_created.Remove(overwritten_area); // While its not guaranteed to be in the area_created list it's a good idea to ensure we dont have handing refs
            }
            area_created.Add(created); // Congrats, you are now allowed in this area
            return;
        }
        // No overwritten area, which means its a brand new area, for now we are going to be nice and assume its non-hazardous
        // If people abuse this in the future to put rooms right next to the station add an is_station_level check
        area_created.Add(created);
    }

    /**
     * This proc handles the status effect applied to the parent, most noteably applying or removing it as required
     */
    // tg: code/datums/components/hazard_area.dm:119
    public virtual async DmTask update_parent_status_effect()
    {
        if (QDELETED(parent))
            return;
        var parent_living = (mob_living)parent;
        var effect = parent_living.has_status_effect(typeof(datum_status_effect_hazard_area));
        bool should_have_status_effect = Dm.truthy(check_area_hazardous(last_parent_area));
        if (should_have_status_effect && effect == null) // Should have the status - and doesnt
        {
            await parent_living.apply_status_effect(typeof(datum_status_effect_hazard_area));
            if (parent_living.buckled != null)
            {
                parent_living.buckled.balloon_alert(parent as mob, I18n.T("you fall off!"));
                await parent_living.buckled.unbuckle_mob(parent_living, force: TRUE);
            }
            return;
        }
        if (!should_have_status_effect && effect != null) // Shouldn't have the status - and does
            parent_living.remove_status_effect(typeof(datum_status_effect_hazard_area));
    }

    /**
     * This signal should be called whenever our parent moves.
     */
    // tg: code/datums/components/hazard_area.dm:139
    [SignalHandler]
    public virtual void handle_parent_area_change(mob source = null, area new_area = null)
    {
        if (Equals(new_area.type, last_parent_area))
            return;
        last_parent_area = new_area.type;
        Waiting.Detach(update_parent_status_effect()); // INVOKE_ASYNC(src, PROC_REF(update_parent_status_effect))
    }
}

/// The dedicated status effect for the hazard_area component - use with caution and know what it does!
// tg: code/datums/components/hazard_area.dm:149
public partial class datum_status_effect_hazard_area : datum_status_effect
{
    // tg: code/datums/components/hazard_area.dm:154
    public override object nextmove_modifier() => 4;

    // tg: code/datums/components/hazard_area.dm:157
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        object dot = await base.on_apply(__extra);
        await owner.add_movespeed_modifier(typeof(datum_movespeed_modifier_status_effect_hazard_area), update: TRUE);
        await owner.add_actionspeed_modifier(typeof(datum_actionspeed_modifier_status_effect_hazard_area), update: TRUE);
        return dot;
    }

    // tg: code/datums/components/hazard_area.dm:162
    public override async DmTask<object> on_remove()
    {
        object dot = await base.on_remove();
        owner.remove_movespeed_modifier(typeof(datum_movespeed_modifier_status_effect_hazard_area), update: TRUE);
        owner.remove_actionspeed_modifier(typeof(datum_actionspeed_modifier_status_effect_hazard_area), update: TRUE);
        return dot;
    }

    // tg: code/datums/components/hazard_area.dm:167
    public override object get_examine_text(mob examiner = null)
    {
        return span_notice(I18n.T("[] appear[] to be largely immobilized through unknown means.", owner.p_They(), owner.p_s()));
    }
}
