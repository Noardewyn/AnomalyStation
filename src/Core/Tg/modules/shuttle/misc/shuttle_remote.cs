// Translated from tgstation (snapshot 1d99bd7f): code/modules/shuttle/misc/shuttle_remote.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the remote that links to a shuttle's console and sends the shuttle to its away dock or calls it home. The var block
// is generated.

// tg: code/modules/shuttle/misc/shuttle_remote.dm:1
public partial class obj_item_shuttle_remote : obj_item
{
    // tg: code/modules/shuttle/misc/shuttle_remote.dm:19
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        object dot = base.add_context(source, context, held_item, user);
        obj_machinery_computer_shuttle our_computer = computer_ref?.resolve() as obj_machinery_computer_shuttle;
        if (Dm.truthy(may_change_docks) && our_computer != null)
        {
            context[SCREENTIP_CONTEXT_LMB] = "Use";
            context[SCREENTIP_CONTEXT_ALT_RMB] = "Change Shuttle Docks";
        }
        return dot;
    }

    // tg: code/modules/shuttle/misc/shuttle_remote.dm:26
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        obj_machinery_computer_shuttle our_computer = computer_ref?.resolve() as obj_machinery_computer_shuttle;
        if (Dm.truthy(may_change_docks) && our_computer != null)
            Dm.append(ref dot, span_notice(I18n.T("You can change where the [] docks using [].", get_area_name(SSshuttle.getShuttle(our_computer.shuttleId) as atom), EXAMINE_HINT(I18n.T("alt-right-click")))));
        return dot;
    }

    // tg: code/modules/shuttle/misc/shuttle_remote.dm:32
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (!Dm.truthy(mapload))
            return dot;
        obj_machinery_computer_shuttle computer = Dm.locate<obj_machinery_computer_shuttle>(loc);
        if (computer == null)
            return dot;
        computer.remote_ref = WEAKREF(this) as datum_weakref;
        computer_ref = WEAKREF(computer) as datum_weakref;
        return dot;
    }

    // tg: code/modules/shuttle/misc/shuttle_remote.dm:42
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        obj_machinery_computer_shuttle our_computer = computer_ref?.resolve() as obj_machinery_computer_shuttle;
        if (interacting_with is not obj_machinery_computer_shuttle)
            return NONE;
        if (our_computer != null || our_port != null)
        {
            balloon_alert(user, I18n.T("already linked!"));
            return ITEM_INTERACT_BLOCKING;
        }
        var new_computer = (obj_machinery_computer_shuttle)interacting_with;
        if (new_computer.remote_ref != null || !Dm.truthy(new_computer.may_be_remote_controlled))
        {
            balloon_alert(user, I18n.T("occupied signal!"));
            return ITEM_INTERACT_BLOCKING;
        }
        new_computer.remote_ref = WEAKREF(this) as datum_weakref;
        computer_ref = WEAKREF(new_computer) as datum_weakref;
        our_port = SSshuttle.getShuttle(new_computer.shuttleId) as obj_docking_port_mobile;
        playsound(this, Dm.resource("sound/machines/beep/beep.ogg"), 30);
        balloon_alert(user, I18n.T("linked"));
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/shuttle/misc/shuttle_remote.dm:60
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        obj_machinery_computer_shuttle our_computer = computer_ref?.resolve() as obj_machinery_computer_shuttle;
        if (our_port == null)
            our_port = SSshuttle.getShuttle(our_computer.shuttleId) as obj_docking_port_mobile; //incase we were maploaded
        if (!Dm.truthy(await can_use(user)))
            return null;

        var home = SSshuttle.getDock(shuttle_home_id) as obj_docking_port_stationary;
        var away = SSshuttle.getDock(shuttle_away_id) as obj_docking_port_stationary;
        var dock = our_port.get_docked() as obj_docking_port_stationary;

        string send_off_text = Dm.text("Are you sure you want to send off [] to []?", get_area_name(SSshuttle.getShuttle(our_computer.shuttleId) as atom), away.name);
        DmList send_off_options = Dm.list("Yes", "No");
        object destination = null;

        if (home == dock || Dm.eq(Dm.text("[]_custom", our_computer.shuttleId), dock.shuttle_id))
        {
            object sw__1 = await tgui_alert(user, send_off_text, I18n.T("Send Off Shuttle?"), send_off_options);
            if (Dm.eq(sw__1, "Yes"))
                destination = away.shuttle_id;
        }
        else if (away == dock)
        {
            send_off_text = Dm.text("Are you sure you want to call [] to []?", get_area_name(SSshuttle.getShuttle(our_computer.shuttleId) as atom), home.name);
            foreach (DmList possible_destinations in Dm.each<DmList>(our_computer.get_valid_destinations()))
            {
                if (Dm.eq(LAZYACCESS(possible_destinations, "id"), Dm.text("[]_custom", our_computer.shuttleId)))
                {
                    send_off_text += "\n\nCustom location loaded, try to dock?";
                    Dm.append(ref send_off_options, "Send to custom");
                    break;
                }
            }
            object sw__2 = await tgui_alert(user, send_off_text, I18n.T("Call Shuttle?"), send_off_options);
            if (Dm.eq(sw__2, "Yes"))
                destination = home.shuttle_id;
            else if (Dm.eq(sw__2, "Send to custom"))
                destination = Dm.text("[]_custom", our_computer.shuttleId);
        }

        if (!Dm.truthy(destination) || !Dm.truthy(await can_use(user)))
            return null;
        if (!Dm.truthy(our_port.canDock(SSshuttle.getDock(destination) as obj_docking_port_stationary)))
        {
            balloon_alert(user, I18n.T("destination occupied!"));
            return null;
        }
        await transit_shuttle(user, destination);
        return null;
    }

    // tg: code/modules/shuttle/misc/shuttle_remote.dm:99
    public override async DmTask<object> click_alt_secondary(mob user = null)
    {
        obj_machinery_computer_shuttle our_computer = computer_ref?.resolve() as obj_machinery_computer_shuttle;
        if (!Dm.truthy(may_change_docks) || our_computer == null)
            return NONE;
        DmList destinations_list = our_computer.get_valid_destinations();
        DmList destination_names = Dm.list();
        DmList destination_ids = Dm.list();
        foreach (DmList destination_data in Dm.each<DmList>(destinations_list))
        {
            if (Dm.eq(destination_data["id"], shuttle_away_id) || Dm.eq(destination_data["id"], shuttle_home_id))
                continue; //don't display ports that are already designated
            if (Dm.eq(destination_data["id"], Dm.text("[]_custom", our_computer.shuttleId)))
                continue; //we already handle custom docking
            LAZYADD(ref destination_names, destination_data["name"]);
            LAZYADDASSOC(ref destination_ids, destination_data["name"], destination_data["id"]);
        }
        if (destination_names.len < 1)
        {
            balloon_alert(user, I18n.T("no valid destinations!"));
            return NONE;
        }
        object picked_home = await tgui_input_list(user, I18n.T("choose which dock to designate as the shuttle's home point..."), I18n.T("Choose Home Dock"), destination_names);
        object picked_away = await tgui_input_list(user, I18n.T("choose which dock to designate as the shuttle's away point..."), I18n.T("Choose Away Dock"), destination_names);
        if (Dm.truthy(picked_home) && Dm.truthy(await can_use(user)))
            shuttle_home_id = LAZYACCESS(destination_ids, picked_home) as string;
        if (Dm.truthy(picked_away) && Dm.truthy(await can_use(user)))
            shuttle_away_id = LAZYACCESS(destination_ids, picked_away) as string;
        return CLICK_ACTION_SUCCESS;
    }

    // tg: code/modules/shuttle/misc/shuttle_remote.dm:124
    public virtual async DmTask<object> can_use(mob user = null)
    {
        obj_machinery_computer_shuttle our_computer = computer_ref?.resolve() as obj_machinery_computer_shuttle;
        if (!Dm.truthy(await user.can_perform_action(this)))
            return FALSE;
        if (Dm.truthy(is_reserved_level(loc.z)))
        {
            balloon_alert(user, I18n.T("can't use here!"));
            return FALSE;
        }
        if (our_computer == null)
        {
            balloon_alert(user, I18n.T("no nav computer!"));
            return FALSE;
        }
        if (Dm.truthy(our_computer.locked))
        {
            balloon_alert(user, I18n.T("nav computer locked!"));
            return FALSE;
        }
        if (!Dm.eq(our_port.mode, SHUTTLE_IDLE))
        {
            balloon_alert(user, I18n.T("engines recharging!"));
            return FALSE;
        }
        if (!Dm.truthy(our_port.canDock(SSshuttle.getDock(shuttle_home_id) as obj_docking_port_stationary)))
        {
            balloon_alert(user, I18n.T("home dock occupied!"));
            return FALSE;
        }
        if (!Dm.truthy(our_port.canDock(SSshuttle.getDock(shuttle_away_id) as obj_docking_port_stationary)))
        {
            balloon_alert(user, I18n.T("away dock occupied!"));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/shuttle/misc/shuttle_remote.dm:148
    public virtual async DmTask transit_shuttle(mob user = null, object destination = null)
    {
        obj_machinery_computer_shuttle our_computer = computer_ref?.resolve() as obj_machinery_computer_shuttle;
        await our_computer.send_shuttle(destination, user);
        our_computer.destination = destination;
    }
}
