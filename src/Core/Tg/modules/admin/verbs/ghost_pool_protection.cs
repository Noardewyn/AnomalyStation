// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/ghost_pool_protection.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

// tg: code/modules/admin/verbs/ghost_pool_protection.dm:3  ADMIN_VERB(ghost_pool_protection, R_ADMIN, "Ghost Pool Protection", "Choose which ways people can get into the round, or just clear it out completely for admin events.", ADMIN_CATEGORY_EVENTS)
public partial class datum_admin_verb_ghost_pool_protection : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var tgui = Dm.@new<datum_ghost_pool_menu>(user);
        await tgui.ui_interact(user.mob);
    }
}

// tg: code/modules/admin/verbs/ghost_pool_protection.dm:7
public partial class datum_ghost_pool_menu : datum
{
    // tg: code/modules/admin/verbs/ghost_pool_protection.dm:23  user can either be a client or a mob due to byondcode(tm)
    public override async DmTask New(params object[] __extra)
    {
        object user = Dm.arg(__extra, 0);
        if (user is client user_client)
            holder = user_client; //if its a client, assign it to holder
        else
            holder = (user as mob)?.client; //if its a mob, assign the mob's client to holder
        new_role_flags = GLOB.ghost_role_flags;
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/verbs/ghost_pool_protection.dm:31
    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // tg: code/modules/admin/verbs/ghost_pool_protection.dm:34
    public override void ui_close(mob user = null)
    {
        qdel(this);
    }

    // tg: code/modules/admin/verbs/ghost_pool_protection.dm:37
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "GhostPoolProtection");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/ghost_pool_protection.dm:42
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["events_or_midrounds"] = Dm.bitand(new_role_flags, GHOSTROLE_MIDROUND_EVENT);
        data["spawners"] = Dm.bitand(new_role_flags, GHOSTROLE_SPAWNER);
        data["station_sentience"] = Dm.bitand(new_role_flags, GHOSTROLE_STATION_SENTIENCE);
        data["silicons"] = Dm.bitand(new_role_flags, GHOSTROLE_SILICONS);
        data["minigames"] = Dm.bitand(new_role_flags, GHOSTROLE_MINIGAME);
        await DmTask.CompletedTask;
        return data;
    }

    // tg: code/modules/admin/verbs/ghost_pool_protection.dm:51
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        switch (Dm.str(action))
        {
            case "toggle_events_or_midrounds":
                new_role_flags = (int)new_role_flags ^ GHOSTROLE_MIDROUND_EVENT;
                break;
            case "toggle_spawners":
                new_role_flags = (int)new_role_flags ^ GHOSTROLE_SPAWNER;
                break;
            case "toggle_station_sentience":
                new_role_flags = (int)new_role_flags ^ GHOSTROLE_STATION_SENTIENCE;
                break;
            case "toggle_silicons":
                new_role_flags = (int)new_role_flags ^ GHOSTROLE_SILICONS;
                break;
            case "toggle_minigames":
                new_role_flags = (int)new_role_flags ^ GHOSTROLE_MINIGAME;
                break;
            case "all_roles":
                new_role_flags = ALL;
                break;
            case "no_roles":
                new_role_flags = NONE;
                break;
            case "apply_settings":
            {
                to_chat(ui.user, "Settings Applied!");
                string msg;
                if (new_role_flags == ALL)
                    msg = "enabled all of";
                else if (new_role_flags == NONE)
                    msg = "disabled all of";
                else
                    msg = "modified";
                message_admins(Dm.text("[] has [] this round's allowed ghost roles.", key_name_admin(holder), msg));
                GLOB.ghost_role_flags = new_role_flags;
                break;
            }
            default:
                return null;
        }
        return TRUE;
    }
}
