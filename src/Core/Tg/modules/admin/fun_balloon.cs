// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/fun_balloon.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the fun balloons (the sentience balloon that gives the mobs around it to ghosts, with its admin window; the
// emergency shuttle's, which pops a minute before the shuttle docks; the scatter balloon) and the station crash marker, which
// moves the emergency shuttle's station dock into the station so that the shuttle crashes into it.

// tg: code/modules/admin/fun_balloon.dm:1
public partial class obj_effect_fun_balloon : obj_effect
{
    // tg: code/modules/admin/fun_balloon.dm:10
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Dm.combine(SSobj.processing, this);
        return dot;
    }

    // tg: code/modules/admin/fun_balloon.dm:14
    public override object Destroy(float? force = null)
    {
        SSobj.processing.Remove(this);
        return base.Destroy(force);
    }

    // tg: code/modules/admin/fun_balloon.dm:18
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (!Dm.truthy(popped) && Dm.truthy(check()) && !QDELETED(this))
        {
            popped = TRUE;
            // effect() polls the ghosts and sleeps; process does not wait: the pop follows the effect, as tg's order has it
            Waiting.Detach(EffectThenPop());
        }
        return null;
    }

    private async DmTask EffectThenPop()
    {
        await effect();
        pop();
    }

    // tg: code/modules/admin/fun_balloon.dm:24
    public virtual object check()
    {
        return FALSE;
    }

    // tg: code/modules/admin/fun_balloon.dm:27
    public virtual async DmTask effect()
    {
    }

    // tg: code/modules/admin/fun_balloon.dm:30
    public virtual void pop()
    {
        visible_message(span_notice(Dm.text("[] pops!", this)));
        playsound(get_turf(this), pop_sound_effect, 50, TRUE, -1);
        qdel(this);
    }
}

// ----------- Sentience Balloon
// tg: code/modules/admin/fun_balloon.dm:36
public partial class obj_effect_fun_balloon_sentience : obj_effect_fun_balloon
{
    // tg: code/modules/admin/fun_balloon.dm:44
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "SentienceFunBalloon", name);
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/fun_balloon.dm:50
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["group_name"] = group_name;
        data["range"] = effect_range;
        data["antag"] = make_antag;
        return data;
    }

    // tg: code/modules/admin/fun_balloon.dm:57
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_ADMIN);
    }

    // tg: code/modules/admin/fun_balloon.dm:60
    public override async DmTask<object> ui_status(mob user = null, datum_ui_state state = null)
    {
        if (Dm.truthy(popped))
            return UI_CLOSE;
        if (Dm.truthy(isAdminObserver(user))) // ignore proximity if we're an admin
            return UI_INTERACTIVE;
        return await base.ui_status(user, state);
    }

    // tg: code/modules/admin/fun_balloon.dm:67
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        switch (Dm.str(action))
        {
            case "group_name":
                group_name = Dm.str(@params["updated_name"]);
                break;

            case "effect_range":
                effect_range = Dm.num(@params["updated_range"]);
                break;

            case "select_antag":
            {
                DmList paths = subtypesof(typeof(datum_antagonist)) as DmList;
                // DEVIATION(DV340): BYOND's input() as null|anything in ... is tgui's list prompt
                antag_type = await tgui_input_list(usr, "Select antag", "Antagonist selection", sort_list(paths) as DmList) as Type;
                make_antag = TRUE;
                break;
            }

            case "pop":
                if (!Dm.truthy(popped))
                {
                    popped = TRUE;
                    await effect();
                    pop();
                }
                break;
        }

        return TRUE;
    }

    // tg: code/modules/admin/fun_balloon.dm:92
    public override async DmTask effect()
    {
        DmList bodies = Dm.list();
        foreach (mob_living possessable in Dm.each<mob_living>(range(effect_range, get_turf(this))))
        {
            if (!Dm.truthy(possessable.ckey) && !IS_UNCONSCIOUS_OR_CRIT(possessable)) // Only assign ghosts to living, non-occupied mobs!
                bodies.Add(possessable);
        }

        DmList candidates = await SSpolling.poll_ghosts_for_targets(
            question: Dm.text("Would you like to be []?", span_notice(group_name)),
            role: ROLE_SENTIENCE,
            check_jobban: ROLE_SENTIENCE,
            poll_time: 10 * SECONDS,
            checked_targets: bodies,
            ignore_category: POLL_IGNORE_SHUTTLE_DENIZENS,
            alert_pic: this,
            role_name_text: "sentience fun balloon"
        ) as DmList;

        while (Dm.truthy(LAZYLEN(candidates)) && Dm.truthy(LAZYLEN(bodies)))
        {
            var C = (mob_dead_observer)pick_n_take(candidates);
            var body = (mob_living)pick_n_take(bodies);

            message_admins(Dm.text("[] has taken control of ([])", key_name_admin(C), key_name_admin(body)));
            body.ghostize(FALSE);
            body.PossessByPlayer(C.key);
            if (Dm.truthy(make_antag))
            {
                await body.mind.add_antag_datum(antag_type);
                continue;
            }
            Dm.@new<obj_effect_temp_visual_gravpush>(get_turf(body));
        }
    }
}

// ----------- Emergency Shuttle Balloon
// tg: code/modules/admin/fun_balloon.dm:122
public partial class obj_effect_fun_balloon_sentience_emergency_shuttle : obj_effect_fun_balloon_sentience
{
    // tg: code/modules/admin/fun_balloon.dm:126
    public override object check()
    {
        object dot = FALSE;
        if (SSshuttle.emergency != null && Dm.num(SSshuttle.emergency.timeLeft()) <= trigger_time && Dm.eq(SSshuttle.emergency.mode, SHUTTLE_CALL))
            dot = TRUE;
        return dot;
    }
}

// ----------- Scatter Balloon
// tg: code/modules/admin/fun_balloon.dm:132
public partial class obj_effect_fun_balloon_scatter : obj_effect_fun_balloon
{
    // tg: code/modules/admin/fun_balloon.dm:137
    public override async DmTask effect()
    {
        foreach (mob_living dispersed_mob in Dm.each<mob_living>(range(effect_range, get_turf(this))))
        {
            var drop_off = find_safe_turf(z) as turf;
            Dm.@new<obj_effect_temp_visual_gravpush>(get_turf(dispersed_mob));
            await dispersed_mob.forceMove(drop_off);
            dispersed_mob.balloon_alert(dispersed_mob, I18n.T("pop!"));
        }
    }
}

// ----------- Station Crash
// Can't think of anywhere better to put it right now
// tg: code/modules/admin/fun_balloon.dm:146
public partial class obj_effect_station_crash : obj_effect
{
    // tg: code/modules/admin/fun_balloon.dm:155
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        base.Initialize(mapload, __extra);
        Waiting.NoSleep(shuttle_crash());
        return INITIALIZE_HINT_QDEL;
    }

    // tg: code/modules/admin/fun_balloon.dm:160
    public virtual async DmTask shuttle_crash()
    {
        float crash_strength = rand(min_crash_strength, max_crash_strength);
        foreach (obj_docking_port_stationary SM in Dm.each<obj_docking_port_stationary>(SSshuttle.stationary_docking_ports))
        {
            if (Dm.eq(SM.shuttle_id, "emergency_home"))
            {
                object new_dir = REVERSE_DIR(Dm.num(SM.dir));
                await SM.forceMove(get_ranged_target_turf(SM, new_dir, crash_strength) as atom);
                break;
            }
        }
    }
}
