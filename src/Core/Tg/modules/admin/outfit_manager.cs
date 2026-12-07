// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/outfit_manager.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the Outfit Manager window over GLOB.custom_outfits. The file buttons (load, save) follow outfits.cs.

// tg: code/modules/admin/outfit_manager.dm:1  ADMIN_VERB(outfit_manager, R_DEBUG|R_ADMIN, "Outfit Manager", "View and edit outfits.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_outfit_manager : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var tgui = Dm.@new<datum_outfit_manager>();
        await tgui.ui_interact(user.mob);
    }
}

// tg: code/modules/admin/outfit_manager.dm:7
public partial class datum_outfit_manager : datum
{
    // tg: code/modules/admin/outfit_manager.dm:9
    public override object ui_state(mob user = null) => ADMIN_STATE(Dm.num(Dm.bitor(R_DEBUG, R_ADMIN)));

    // tg: code/modules/admin/outfit_manager.dm:12
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "OutfitManager");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/outfit_manager.dm:18
    public virtual DmList entry(datum_outfit outfit = null)
    {
        bool vv = false;
        if (outfit is datum_outfit_varedit varoutfit)
            vv = length(varoutfit.vv_values) != 0;
        return Dm.list(
            Dm.kv("name", Dm.text("[] []", outfit.name, vv ? "(VV)" : "")),
            Dm.kv("ref", REF(outfit)));
    }

    // tg: code/modules/admin/outfit_manager.dm:27
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();

        DmList outfits = Dm.list();
        foreach (datum_outfit custom_outfit in Dm.each_cast<datum_outfit>(GLOB.custom_outfits))
            outfits.Add(Dm.list(entry(custom_outfit)));
        data["outfits"] = outfits;

        return data;
    }

    // tg: code/modules/admin/outfit_manager.dm:37
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;
        dot = TRUE;

        switch (Dm.str(action))
        {
            case "new":
                await ui.user.client.open_outfit_editor(Dm.@new<datum_outfit>());
                break;
            case "load":
                await ui.user.client.holder.load_outfit(ui.user);
                break;
            case "copy":
            {
                // tgui_input_list(..., subtypesof(/datum/outfit)): the root outfit is no subtype, as in tg
                object outfit = await tgui_input_list(ui.user, "Pick an outfit to copy from", "Outfit Manager", subtypesof(typeof(datum_outfit)));
                if (outfit == null)
                    return null;
                if (!ispath(outfit))
                    return null;
                await ui.user.client.open_outfit_editor(await Dm.new_async((Type)outfit) as datum_outfit);
                break;
            }
        }

        var target_outfit = @params["outfit"] is string outfit_ref ? Dm.locate_ref(outfit_ref) as datum_outfit : null;
        if (target_outfit == null)
            return dot;
        switch (Dm.str(action)) //wow we're switching through action again this is horrible optimization smh
        {
            case "edit":
                await ui.user.client.open_outfit_editor(target_outfit);
                break;
            case "save":
                ui.user.client.holder.save_outfit(ui.user, target_outfit);
                break;
            case "delete":
                ui.user.client.holder.delete_outfit(ui.user, target_outfit);
                break;
        }
        return dot;
    }
}

public partial class client
{
    // tg: code/modules/admin/outfit_manager.dm:61
    public virtual async DmTask open_outfit_editor(datum_outfit target = null)
    {
        var ui = await Dm.new_async<datum_outfit_editor>(usr, target);
        await ui.ui_interact(usr);
    }
}
