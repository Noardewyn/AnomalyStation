// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/tools/engineering/crowbar.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the base crowbar's and the old crowbar's Initialize (M4a P4a) and suicide_act;
// the claw hammer's knee-jerk; the jaws of life are gaps J5's.

// tg: code/game/objects/items/tools/engineering/crowbar.dm:1
public partial class obj_item_crowbar : obj_item
{
    // tg: code/game/objects/items/tools/engineering/crowbar.dm:33
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_falling_hazard), Dm.named("damage", force), Dm.named("wound_bonus", wound_bonus), Dm.named("hardhat_safety", TRUE), Dm.named("crushes", FALSE), Dm.named("impact_sound", hitsound)));
        return dot;
    }

    // tg: code/game/objects/items/tools/engineering/crowbar.dm:37
    public override async DmTask<object> suicide_act(mob_living user = null)
    {
        user.visible_message(span_suicide(I18n.T("[] is beating []self to death with []! It looks like [] trying to commit suicide!", user, user.p_them(), this, user.p_theyre())));
        playsound(loc, Dm.resource("sound/items/weapons/genhit.ogg"), 50, TRUE, -1);
        return BRUTELOSS;
    }
}

// tg: code/game/objects/items/tools/engineering/crowbar.dm:74
public partial class obj_item_crowbar_hammer : obj_item_crowbar
{
    // tg: code/game/objects/items/tools/engineering/crowbar.dm:93
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_kneejerk)));
        return dot;
    }
}

// tg: code/game/objects/items/tools/engineering/crowbar.dm:104
public partial class obj_item_crowbar_large_old : obj_item_crowbar_large
{
    // tg: code/game/objects/items/tools/engineering/crowbar.dm:110
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (prob(50))
            icon_state = "crowbar_powergame";
        return dot;
    }
}

// M4a contracts: the roots of the later tools' procs (Dm.NotTranslated with their milestone).

// tg: code/game/objects/items/tools/engineering/crowbar.dm:116  (gaps J5, D298)
public partial class obj_item_crowbar_power : obj_item_crowbar
{
    // tg: code/game/objects/items/tools/engineering/crowbar.dm:161
    public override object get_all_tool_behaviours() => Dm.list(first_tool_behavior, second_tool_behavior);

    // tg: code/game/objects/items/tools/engineering/crowbar.dm:164
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_transforming),
            Dm.named("force_on", force),
            Dm.named("throwforce_on", throwforce),
            Dm.named("hitsound_on", hitsound),
            Dm.named("w_class_on", w_class),
            Dm.named("clumsy_check", FALSE),
            Dm.named("inhand_icon_change", FALSE)));
        RegisterSignal(this, COMSIG_TRANSFORMING_ON_TRANSFORM, nameof(on_transform));
        RegisterSignal(this, COMSIG_TOOL_FORCE_OPEN_AIRLOCK, nameof(on_force_open));
        return dot;
    }

    // tg: code/game/objects/items/tools/engineering/crowbar.dm:177
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        dot.Add(I18n.T("It's fitted with a [] head.", Dm.eq(tool_behaviour, first_tool_behavior) ? inactive_text : active_text));
        return dot;
    }

    /*
     * Signal proc for [COMSIG_TRANSFORMING_ON_TRANSFORM].
     *
     * Toggles between crowbar and wirecutters and gives feedback to the user.
     */
    // tg: code/game/objects/items/tools/engineering/crowbar.dm:186
    [SignalHandler]
    public virtual object on_transform(obj_item source = null, mob user = null, object active = null)
    {
        tool_behaviour = Dm.truthy(active) ? second_tool_behavior : first_tool_behavior;
        if (user != null)
            balloon_alert(user, I18n.T("attached []", Dm.eq(tool_behaviour, first_tool_behavior) ? inactive_text : active_text));
        playsound(this, Dm.resource("sound/items/tools/change_jaws.ogg"), 50, TRUE);
        if (!Dm.eq(tool_behaviour, TOOL_WIRECUTTER))
            RemoveElement(typeof(datum_element_cuffsnapping), snap_time_weak_handcuffs, snap_time_strong_handcuffs);
        else
            Waiting.NoSleep(AddElement(typeof(datum_element_cuffsnapping), snap_time_weak_handcuffs, snap_time_strong_handcuffs));
        return COMPONENT_NO_DEFAULT_MESSAGE;
    }

    /*
     * Signal proc for [COMSIG_TOOL_FORCE_OPEN_AIRLOCK].
     *
     * Determines if our jaws of life is restricted from opening some doors, and whether or not we need to alert over the radio whenever they are used to
     * pry open a door. Useful if you want to restrict jaws of life in some fashion.
     */
    // tg: code/game/objects/items/tools/engineering/crowbar.dm:207
    [SignalHandler]
    public virtual object on_force_open(obj_item source = null, mob user = null, obj_machinery_door_airlock target = null)
    {
        DmList collective_access = Dm.list();
        collective_access = Dm.add(collective_access, target.req_access) as DmList;
        collective_access = Dm.add(collective_access, target.req_one_access) as DmList;

        if (Dm.truthy(limit_jaws_access))
        {
            foreach (object possible_blacklisted_access in Dm.each(collective_access))
            {
                if (Dm.@in(possible_blacklisted_access, blacklisted_access))
                {
                    playsound(loc, Dm.resource("sound/machines/buzz/buzz-sigh.ogg"), 50, FALSE);
                    user.balloon_alert(user, I18n.T("cannot pry open!"));
                    return COMPONENT_TOOL_DO_NOT_ALLOW_FORCE_OPEN;
                }
            }
        }

        if (Dm.truthy(radio_alert) && (alert_cooldown <= world.time))
        {
            // tg: `if(!collective_access)` never holds, a list is true (kept)
            foreach (object possible_public_access in Dm.each(collective_access)) //Return if the door has otherwise unimportant access
            {
                if (Dm.@in(possible_public_access, ignored_access))
                    return COMPONENT_TOOL_ALLOW_FORCE_OPEN;
            }

            Waiting.Detach(sound_the_alarms(user, target));
            alert_cooldown = world.time + (alert_cooldown_time);
        }
        return COMPONENT_TOOL_ALLOW_FORCE_OPEN;
    }

    ///Our alert for our jaws of life.
    // tg: code/game/objects/items/tools/engineering/crowbar.dm:236
    public virtual async DmTask sound_the_alarms(mob user = null, obj_machinery_door_airlock target = null)
    {
        await aas_config_announce(typeof(datum_aas_config_entry_jaws_entry_alert), Dm.list(
            Dm.kv("PERSON", user.name),
            Dm.kv("LOCATION", get_area_name(target)),
            Dm.kv("TOOL", name)), this, Dm.list(RADIO_CHANNEL_SECURITY), RADIO_CHANNEL_SECURITY);
    }

    // tg: code/game/objects/items/tools/engineering/crowbar.dm:252
    public override async DmTask<object> suicide_act(mob_living user = null)
    {
        if (Dm.eq(tool_behaviour, TOOL_CROWBAR))
        {
            user.visible_message(span_suicide(I18n.T("[] is putting [] head in [], it looks like [] trying to commit suicide!", user, user.p_their(), this, user.p_theyre())));
            playsound(loc, Dm.resource("sound/items/tools/jaws_pry.ogg"), 50, TRUE, -1);
        }
        else
        {
            user.visible_message(span_suicide(I18n.T("[] is wrapping \\the [] around [] neck. It looks like [] trying to rip [] head off!", user, this, user.p_their(), user.p_theyre(), user.p_their())));
            playsound(loc, Dm.resource("sound/items/tools/jaws_cut.ogg"), 50, TRUE, -1);
            if (iscarbon(user))
            {
                mob_living_carbon suicide_victim = user as mob_living_carbon;
                obj_item_bodypart target_bodypart = suicide_victim.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart;
                if (target_bodypart != null)
                {
                    await target_bodypart.drop_limb();
                    playsound(loc, SFX_DESECRATION, 50, TRUE, -1);
                }
            }
        }
        return BRUTELOSS;
    }
}

// tg: code/game/objects/items/tools/engineering/crowbar.dm:353
public partial class obj_item_crowbar_mechremoval : obj_item_crowbar
{
    // tg: code/game/objects/items/tools/engineering/crowbar.dm:373
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        transform = ((matrix)transform).Translate(0, -8);
        Waiting.NoSleep(AddComponent(typeof(datum_component_two_handed), Dm.named("force_unwielded", 5f), Dm.named("force_wielded", 19f), Dm.named("icon_wielded", Dm.text("[]1", base_icon_state))));
        return dot;
    }

    // tg: code/game/objects/items/tools/engineering/crowbar.dm:378
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("[]0", base_icon_state);
        return await base.update_icon_state(__extra);
    }

    // tg: code/game/objects/items/tools/engineering/crowbar.dm:382
    public virtual async DmTask empty_mech(obj_vehicle_sealed_mecha mech = null, mob user = null)
    {
        if (!HAS_TRAIT(this, TRAIT_WIELDED))
        {
            mech.balloon_alert(user, I18n.T("not wielded!"));
            return;
        }
        obj_item_mecha_parts_mecha_equipment_sleeper mech_sleeper = Dm.locate<obj_item_mecha_parts_mecha_equipment_sleeper>(mech);
        if ((!Dm.truthy(LAZYLEN(mech.occupants)) || (Dm.num(LAZYLEN(mech.occupants)) == 1 && Dm.truthy(Dm.bitand(mech.mecha_flags, SILICON_PILOT)))) && (mech_sleeper == null || mech_sleeper.patient == null)) //if no occupants, or only an ai
        {
            mech.balloon_alert(user, I18n.T("it's empty!"));
            return;
        }
        DmList log_list_before = LAZYCOPY(mech.occupants);
        if (mech_sleeper?.patient != null)
            Dm.append(ref log_list_before, mech_sleeper.patient);
        user.log_message(Dm.text("tried to pry open [], located at [], which is occupied by [].", mech, loc_name(mech), log_list_before.Join(", ")), LOG_ATTACK);
        object mech_dir = mech.dir;
        mech.balloon_alert(user, I18n.T("prying open..."));
        playsound(mech, Dm.resource("sound/machines/airlock/airlock_alien_prying.ogg"), 100, TRUE);
        if (!Dm.truthy(await use_tool(mech, user as mob_living, Dm.truthy(Dm.bitand(mech.mecha_flags, IS_ENCLOSED)) ? 5 * SECONDS : 3 * SECONDS, volume: 0, extra_checks: Dm.@new<datum_callback>(this, nameof(extra_checks), mech, mech_dir, mech_sleeper))))
        {
            mech.balloon_alert(user, I18n.T("interrupted!"));
            return;
        }
        DmList log_list_after = LAZYCOPY(mech.occupants);
        if (mech_sleeper?.patient != null)
        {
            Dm.append(ref log_list_after, mech_sleeper.patient);
            await mech_sleeper.go_out();
        }
        user.log_message(Dm.text("pried open [], located at [], which was occupied by [].", mech, loc_name(mech), log_list_after.Join(", ")), LOG_ATTACK);
        foreach (mob_living occupant in Dm.each<mob_living>(SANITIZE_LIST(mech.occupants)))
        {
            if (isAI(occupant) || isbrain(occupant))
                continue;
            await mech.mob_exit(occupant);
        }
        playsound(mech, Dm.resource("sound/machines/airlock/airlockforced.ogg"), 75, TRUE);
    }

    // tg: code/game/objects/items/tools/engineering/crowbar.dm:411
    public virtual object extra_checks(obj_vehicle_sealed_mecha mech = null, object mech_dir = null, obj_item_mecha_parts_mecha_equipment_sleeper mech_sleeper = null)
    {
        return HAS_TRAIT(this, TRAIT_WIELDED) && (Dm.truthy(LAZYLEN(mech.occupants)) || mech_sleeper?.patient != null) && Dm.eq(mech.dir, mech_dir) ? TRUE : FALSE;
    }
}
