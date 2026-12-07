// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/force_event.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1006): the event is found by its exact type among SSevents.control (tg's locate(type) in list also takes a subtype
// of the path the client sent).

// tg: code/modules/admin/force_event.dm:1  ADMIN_VERB(force_event, R_FUN, "Trigger Event", ...)
public partial class datum_admin_verb_force_event : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.forceEvent();
    }
}

public partial class datum_admins
{
    ///Opens up the Force Event Panel
    // tg: code/modules/admin/force_event.dm:6
    public virtual async DmTask forceEvent()
    {
        if (!Dm.truthy(check_rights(R_FUN)))
            return;

        var ui = Dm.@new<datum_force_event>();
        await ui.ui_interact(usr);
    }
}

/// Force Event Panel
// tg: code/modules/admin/force_event.dm:14
public partial class datum_force_event : datum
{
    // tg: code/modules/admin/force_event.dm:16
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "ForceEvent");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/force_event.dm:22
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_FUN);
    }

    // the icon of each category tg's static list names
    private static string category_icon(object category) => Dm.str(category) switch
    {
        EVENT_CATEGORY_AI => FA_ICON_ROBOT,
        EVENT_CATEGORY_ANOMALIES => FA_ICON_CLOUD_BOLT,
        EVENT_CATEGORY_BUREAUCRATIC => FA_ICON_PRINT,
        EVENT_CATEGORY_ENGINEERING => FA_ICON_WRENCH,
        EVENT_CATEGORY_ENTITIES => FA_ICON_GHOST,
        EVENT_CATEGORY_FRIENDLY => FA_ICON_FACE_SMILE,
        EVENT_CATEGORY_HEALTH => FA_ICON_BRAIN,
        EVENT_CATEGORY_HOLIDAY => FA_ICON_CALENDAR,
        EVENT_CATEGORY_INVASION => FA_ICON_USER_GROUP,
        EVENT_CATEGORY_JANITORIAL => FA_ICON_BATH,
        EVENT_CATEGORY_SPACE => FA_ICON_METEOR,
        EVENT_CATEGORY_WIZARD => FA_ICON_HAT_WIZARD,
        _ => FA_ICON_QUESTION,
    };

    // tg: code/modules/admin/force_event.dm:25
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        DmList categories_seen = Dm.list();
        DmList categories = Dm.list();
        DmList events = Dm.list();

        foreach (datum_round_event_control event_control in Dm.each_cast<datum_round_event_control>(SSevents.control))
        {
            //add category
            if (!Dm.truthy(categories_seen[event_control.category]))
            {
                categories_seen[event_control.category] = TRUE;
                Dm.append(categories, Dm.list(Dm.list(Dm.kv("name", event_control.category), Dm.kv("icon", category_icon(event_control.category)))));
            }
            //add event, with one value matching up the category
            Dm.append(events, Dm.list(Dm.list(
                Dm.kv("name", event_control.name),
                Dm.kv("description", event_control.description),
                Dm.kv("type", Dm.text("[]", event_control.GetType())),
                Dm.kv("category", event_control.category),
                Dm.kv("disabled", event_control.admin_disabled),
                Dm.kv("has_customization", Dm.truthy(length(event_control.admin_setup)) ? TRUE : FALSE))));
        }
        data["categories"] = categories;
        data["events"] = events;
        return data;
    }

    // locate(event_to_run_type) in SSevents.control: the control of the path the window sent, nothing for a path that is not an event
    private static datum_round_event_control locate_event(object type_text)
    {
        Type event_type = type_text is string text ? text2path(text) : null;
        if (event_type == null)
            return null;
        foreach (datum_round_event_control control in Dm.each_cast<datum_round_event_control>(SSevents.control))
            if (control.GetType() == event_type)
                return control;
        return null;
    }

    // tg: code/modules/admin/force_event.dm:67
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        if (!Dm.truthy(check_rights(R_FUN)))
            return null;
        switch (Dm.str(action))
        {
            case "forceevent":
            {
                object announce_event = @params["announce"];
                datum_round_event_control event_control = locate_event(@params["type"]);
                if (event_control == null)
                    return null;
                if (!await event_control.prompt_admin_setups())
                    return null;
                float always_announce_chance = 100;
                float no_announce_chance = 0;
                await event_control.run_event(announce_chance_override: Dm.truthy(announce_event) ? always_announce_chance : no_announce_chance, admin_forced: TRUE);
                message_admins(Dm.text("[] has triggered an event. ([])", key_name_admin(usr), event_control.name));
                log_admin(Dm.text("[] has triggered an event. ([])", key_name(usr), event_control.name));
                break;
            }
            case "toggleevent":
            {
                datum_round_event_control event_control = locate_event(@params["type"]);
                if (event_control == null)
                    return null;

                event_control.admin_disabled = Dm.truthy(event_control.admin_disabled) ? FALSE : TRUE;
                message_admins(Dm.text("[] has [] an event from triggering randomly. ([])", key_name_admin(usr), Dm.truthy(event_control.admin_disabled) ? "blocked" : "unblocked", event_control.name));
                log_admin(Dm.text("[] has [] an event from triggering randomly. ([])", key_name(usr), Dm.truthy(event_control.admin_disabled) ? "blocked" : "unblocked", event_control.name));
                await update_static_data(usr);
                break;
            }
        }
        return null;
    }
}
