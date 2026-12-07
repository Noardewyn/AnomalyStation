// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/adminshuttle.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the shuttle verbs and the admins' fly-shuttle prompt of the docking ports. BLACKBOX_LOG_ADMIN_VERB: the blackbox (not
// translated). The type /obj/docking_port/mobile is declared here because adminshuttle.dm is the earliest .dme file that names it (rules 2.3).

// tg: code/modules/admin/verbs/adminshuttle.dm:1  ADMIN_VERB(change_shuttle_events, R_ADMIN|R_FUN, "Change Shuttle Events", ...)
public partial class datum_admin_verb_change_shuttle_events : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        //At least for now, just letting admins modify the emergency shuttle is fine
        obj_docking_port_mobile port = SSshuttle.emergency;

        if (port == null)
        {
            to_chat(user, span_admin("Uh oh, couldn't find the escape shuttle!"));
            return; // tg carries on and runs on a null port
        }

        DmList options = Dm.list(Dm.kv("Clear", "Clear"));

        //Grab the active events so we know which ones we can Add or Remove
        DmList active = Dm.list();
        foreach (datum_shuttle_event active_event in Dm.each_cast<datum_shuttle_event>(port.event_list))
            active[active_event.GetType()] = active_event;

        foreach (Type event_type in Dm.each_cast<Type>(subtypesof(typeof(datum_shuttle_event)) as DmList))
        {
            // DEVIATION(DV1009): inert events have no live behaviour to offer
            if (Attribute.IsDefined(event_type, typeof(DmInertAttribute), inherit: false))
                continue; // an event whose code is not translated would run its parent's
            options[(Dm.@in(event_type, active) ? "(Remove)" : "(Add)") + Dm.str(Dm.initial(event_type, (datum_shuttle_event e) => e.name))] = event_type;
        }

        //Throw up an ugly menu with the shuttle events and the options to add or remove them, or clear them all
        object result = await tgui_input_list(user, "Choose an event to add/remove", "Shuttle Events", sort_list(options) as DmList);

        if (Dm.eq(result, "Clear"))
        {
            port.event_list.Cut();
            message_admins(Dm.text("[] has cleared the shuttle events on: []", key_name_admin(user), port));
        }
        else if (result != null && Dm.truthy(options[result]))
        {
            object typepath = options[result];
            if (Dm.@in(typepath, active))
            {
                object removed = active[typepath];
                Dm.remove(ref port.event_list, removed);
                message_admins(Dm.text("[] has removed '[]' from [].", key_name_admin(user), removed, port));
            }
            else
            {
                message_admins(Dm.text("[] has added '[]' to [].", key_name_admin(user), typepath, port));
                port.add_shuttle_event(typepath as Type);
            }
        }
    }
}

// tg: code/modules/admin/verbs/adminshuttle.dm:33  ADMIN_VERB(call_shuttle, R_ADMIN, "Call Shuttle", ...)
public partial class datum_admin_verb_call_shuttle : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (datum_controller_subsystem_shuttle.EMERGENCY_AT_LEAST_DOCKED())
            return;
        if (SSshuttle.emergency == null)
            return; // tg runs on a null shuttle

        object confirm = await tgui_alert(user, "You sure?", "Confirm", Dm.list("Yes", "Yes (No Recall)", "No"));
        if (confirm == null || Dm.eq(confirm, "No"))
            return;
        if (Dm.eq(confirm, "Yes (No Recall)"))
        {
            SSshuttle.admin_emergency_no_recall = TRUE;
            SSshuttle.emergency.mode = SHUTTLE_IDLE;
        }

        SSshuttle.emergency.request();
        log_admin(Dm.text("[] admin-called the emergency shuttle.", key_name(user)));
        message_admins(span_adminnotice(Dm.text("[] admin-called the emergency shuttle[].", key_name_admin(user), Dm.eq(confirm, "Yes (No Recall)") ? " (non-recallable)" : "")));
    }
}

// tg: code/modules/admin/verbs/adminshuttle.dm:50  ADMIN_VERB(cancel_shuttle, R_ADMIN, "Cancel Shuttle", ...)
public partial class datum_admin_verb_cancel_shuttle : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (datum_controller_subsystem_shuttle.EMERGENCY_AT_LEAST_DOCKED())
            return;

        if (!Dm.eq(await tgui_alert(user, "You sure?", "Confirm Shuttle Cancellation", Dm.list("Yes", "No")), "Yes"))
            return;

        if (!Dm.truthy(await SSshuttle.cancel_evac(user.mob, hide_origin: TRUE))) // handles the case where the shuttle is set to unrecallable by another admin or the code
            return;

        log_admin(Dm.text("[] admin-recalled the emergency shuttle.", key_name(user)));
        message_admins(span_adminnotice(Dm.text("[] admin-recalled the emergency shuttle.", key_name_admin(user))));
    }
}

// tg: code/modules/admin/verbs/adminshuttle.dm:64  ADMIN_VERB(disable_shuttle, R_ADMIN, "Disable Shuttle", ...)
public partial class datum_admin_verb_disable_shuttle : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (SSshuttle.emergency == null)
            return; // tg runs on a null shuttle
        if (Dm.eq(SSshuttle.emergency.mode, SHUTTLE_DISABLED))
        {
            to_chat(user, span_warning("Error, shuttle is already disabled."));
            return;
        }

        if (!Dm.eq(await tgui_alert(user, "You sure?", "Confirm", Dm.list("Yes", "No")), "Yes"))
            return;

        message_admins(span_adminnotice(Dm.text("[] disabled the shuttle.", key_name_admin(user))));

        SSshuttle.last_mode = SSshuttle.emergency.mode;
        SSshuttle.last_call_time = Dm.num(SSshuttle.emergency.timeLeft(1));
        SSshuttle.admin_emergency_no_recall = TRUE;
        SSshuttle.emergency.setTimer(0);
        SSshuttle.emergency.mode = SHUTTLE_DISABLED;
        priority_announce(
            text: "Emergency Shuttle uplink failure, shuttle disabled until further notice.",
            title: "Uplink Failure",
            sound: Dm.resource("sound/announcer/announcement/announce_dig.ogg"),
            sender_override: "Emergency Shuttle Uplink Alert",
            color_override: "grey");
    }
}

// tg: code/modules/admin/verbs/adminshuttle.dm:87  ADMIN_VERB(enable_shuttle, R_ADMIN, "Enable Shuttle", ...)
public partial class datum_admin_verb_enable_shuttle : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (SSshuttle.emergency == null)
            return; // tg runs on a null shuttle
        if (!Dm.eq(SSshuttle.emergency.mode, SHUTTLE_DISABLED))
        {
            to_chat(user, span_warning("Error, shuttle not disabled."));
            return;
        }

        if (!Dm.eq(await tgui_alert(user, "You sure?", "Confirm", Dm.list("Yes", "No")), "Yes"))
            return;

        message_admins(span_adminnotice(Dm.text("[] enabled the emergency shuttle.", key_name_admin(user))));
        SSshuttle.admin_emergency_no_recall = FALSE;
        SSshuttle.emergency_no_recall = FALSE;
        if (Dm.eq(SSshuttle.last_mode, SHUTTLE_DISABLED)) //If everything goes to shit, fix it.
            SSshuttle.last_mode = SHUTTLE_IDLE;

        SSshuttle.emergency.mode = Dm.str(SSshuttle.last_mode);
        if (Dm.lt(SSshuttle.last_call_time, 10 * SECONDS) && !Dm.eq(SSshuttle.last_mode, SHUTTLE_IDLE))
            SSshuttle.last_call_time = 10 * SECONDS; //Make sure no insta departures.
        SSshuttle.emergency.setTimer(SSshuttle.last_call_time);
        priority_announce(
            text: "Emergency Shuttle uplink reestablished, shuttle enabled.",
            title: "Uplink Restored",
            sound: Dm.resource("sound/announcer/announcement/announce_dig.ogg"),
            sender_override: "Emergency Shuttle Uplink Alert",
            color_override: "green");
    }
}

// tg: code/modules/admin/verbs/adminshuttle.dm:113  ADMIN_VERB(hostile_environment, R_ADMIN, "Hostile Environment", ...)
public partial class datum_admin_verb_hostile_environment : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        switch (Dm.str(await tgui_alert(user, "Select an Option", "Hostile Environment Manager", Dm.list("Enable", "Disable", "Clear All"))))
        {
            case "Enable":
                if (Dm.eq(SSshuttle.hostile_environments["Admin"], TRUE))
                    to_chat(user, span_warning("Error, admin hostile environment already enabled."));
                else
                {
                    message_admins(span_adminnotice(Dm.text("[] Enabled an admin hostile environment", key_name_admin(user))));
                    SSshuttle.registerHostileEnvironment("Admin");
                }
                break;
            case "Disable":
                if (!Dm.truthy(SSshuttle.hostile_environments["Admin"]))
                    to_chat(user, span_warning("Error, no admin hostile environment found."));
                else
                {
                    message_admins(span_adminnotice(Dm.text("[] Disabled the admin hostile environment", key_name_admin(user))));
                    SSshuttle.clearHostileEnvironment("Admin");
                }
                break;
            case "Clear All":
                message_admins(span_adminnotice(Dm.text("[] Disabled all current hostile environment sources", key_name_admin(user))));
                SSshuttle.hostile_environments.Cut();
                SSshuttle.checkHostileEnvironment();
                break;
        }
    }
}

// tg: code/modules/admin/verbs/adminshuttle.dm:132  ADMIN_VERB(shuttle_panel, R_ADMIN, "Shuttle Manipulator", ...)
public partial class datum_admin_verb_shuttle_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await SSshuttle.ui_interact(user.mob);
    }
}

// tg: code/modules/admin/verbs/adminshuttle.dm:135
[DmPath("/obj/docking_port/mobile")]
public partial class obj_docking_port_mobile : obj_docking_port
{
    // tg: code/modules/admin/verbs/adminshuttle.dm:135
    public virtual async DmTask admin_fly_shuttle(mob user = null)
    {
        DmList options = Dm.list();

        foreach (obj_docking_port_stationary port in Dm.each_cast<obj_docking_port_stationary>(SSshuttle.stationary_docking_ports))
        {
            if (port is obj_docking_port_stationary_transit)
                continue; // please don't do this
            if (Dm.eq(canDock(port), SHUTTLE_CAN_DOCK))
                options[Dm.truthy(port.name) ? port.name : port.shuttle_id] = port;
        }

        Dm.append(ref options, "--------");
        Dm.append(ref options, "Infinite Transit");
        Dm.append(ref options, "Delete Shuttle");
        Dm.append(ref options, "Into The Sunset (delete & greentext 'escape')");

        object selection = await tgui_input_list(user, Dm.text("Select where to fly []:", Dm.truthy(name) ? name : shuttle_id), "Fly Shuttle", options);
        if (selection == null)
            return;

        switch (Dm.str(selection))
        {
            case "Infinite Transit":
                destination = null;
                mode = SHUTTLE_IGNITING;
                setTimer(ignitionTime);
                break;

            case "Delete Shuttle":
                if (!Dm.eq(await tgui_alert(user, Dm.text("Really delete []?", Dm.truthy(name) ? name : shuttle_id), "Delete Shuttle", Dm.list("Cancel", "Really!")), "Really!"))
                    return;
                await jumpToNullSpace();
                break;

            case "Into The Sunset (delete & greentext 'escape')":
                if (!Dm.eq(await tgui_alert(user, Dm.text("Really delete [] and greentext escape objectives?", Dm.truthy(name) ? name : shuttle_id), "Delete Shuttle", Dm.list("Cancel", "Really!")), "Really!"))
                    return;
                await intoTheSunset();
                break;

            default:
                // the separator is a list entry with no dock: only a dock of the list is flown to
                if (options[selection] is obj_docking_port_stationary dock)
                    request(dock);
                break;
        }
    }
}

// tg: code/modules/admin/verbs/adminshuttle.dm:174
public partial class obj_docking_port_mobile_emergency
{
    public override async DmTask admin_fly_shuttle(mob user = null)
    {
        await DmTask.CompletedTask;
        return; // use the existing verbs for this
    }
}

// tg: code/modules/admin/verbs/adminshuttle.dm:177
public partial class obj_docking_port_mobile_arrivals
{
    public override async DmTask admin_fly_shuttle(mob user = null)
    {
        switch (Dm.str(await tgui_alert(user, "Would you like to fly the arrivals shuttle once or change its destination?", "Fly Shuttle", Dm.list("Fly", "Retarget", "Cancel"))))
        {
            case "Cancel":
                return;
            case "Fly":
                await base.admin_fly_shuttle(user);
                return;
        }

        DmList options = Dm.list();

        foreach (obj_docking_port_stationary port in Dm.each_cast<obj_docking_port_stationary>(SSshuttle.stationary_docking_ports))
        {
            if (port is obj_docking_port_stationary_transit)
                continue; // please don't do this
            if (Dm.eq(canDock(port), SHUTTLE_CAN_DOCK))
                options[Dm.truthy(port.name) ? port.name : port.shuttle_id] = port;
        }

        object selection = await tgui_input_list(user, "New arrivals destination", "Fly Shuttle", options);
        if (selection == null)
            return;
        target_dock = options[selection] as obj_docking_port_stationary;
        if (!QDELETED(target_dock))
            destination = target_dock;
    }
}
