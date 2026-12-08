// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/trophy_manager.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the trophies it lists are the ones in SSpersistence's saved_trophies (see trophies.cs). DEVIATION(DV1040): the edited
// path must be an item type (a trophy case shows items; tg takes any type that exists), the message and path prompts are bounded.

// tg: code/modules/admin/trophy_manager.dm:1  ADMIN_VERB(trophy_manager, R_ADMIN, "Trophy Manager", "View all trophies.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_trophy_manager : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var tgui = Dm.@new<datum_trophy_manager>();
        await tgui.ui_interact(user.mob);
    }
}

/// Trophy Admin Management Panel
// tg: code/modules/admin/trophy_manager.dm:6
public partial class datum_trophy_manager : datum
{
    // tg: code/modules/admin/trophy_manager.dm:8
    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // DEVIATION(DV1040): closing the window deletes the manager (tg has no ui_close and leaves it)
    public override void ui_close(mob user = null)
    {
        qdel(this);
    }

    // tg: code/modules/admin/trophy_manager.dm:11
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "TrophyAdminPanel");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/trophy_manager.dm:17
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        data["trophies"] = SSpersistence.trophy_ui_data();
        return data;
    }

    // tg: code/modules/admin/trophy_manager.dm:22
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;
        if (!Dm.truthy(check_rights_for(ui.user.client, R_ADMIN)))
            return null;
        mob user = ui.user;
        // the ref is the window's text: only a trophy of the saved ones is taken
        datum_trophy_data trophy = Dm.locate_ref(@params["ref"]) as datum_trophy_data;
        if (trophy == null || !Dm.@in(trophy, SSpersistence.saved_trophies))
            return null;

        switch (Dm.str(action))
        {
            case "delete":
                Dm.remove(ref SSpersistence.saved_trophies, trophy);
                log_admin(Dm.text("[] has deleted a trophy made by [].", key_name(user), trophy.placer_key));
                message_admins(span_notice(Dm.text("[] has deleted trophy made by [].", key_name_admin(user), trophy.placer_key)));
                return TRUE;

            case "edit_message":
            {
                object old_message = trophy.message;
                object new_message = await tgui_input_text(user, "New trophy message?", "Message Editing", trophy.message, max_length: MAX_PLAQUE_LEN);
                if (!Dm.truthy(new_message))
                    return null;
                trophy.message = new_message;
                log_admin(Dm.text("[] has edited the message of trophy made by [] from \"[]\" to \"[]\".", key_name(user), trophy.placer_key, old_message, new_message));
                return TRUE;
            }

            case "edit_path":
            {
                object old_path = trophy.path;
                object new_path = await tgui_input_text(user, "New trophy path?", "Path Editing", trophy.path, max_length: 256);
                if (!Dm.truthy(new_path))
                    return null;
                if (text2path(Dm.str(new_path)) is not Type new_type || !ispath(new_type, typeof(obj_item)))
                {
                    to_chat(user, span_warning("Invalid path selected"));
                    return null;
                }
                trophy.path = new_path;
                log_admin(Dm.text("[] has edited the item path of trophy made by [] from \"[]\" to \"[]\".", key_name(user), trophy.placer_key, old_path, new_path));
                return TRUE;
            }
        }
        return null;
    }
}
