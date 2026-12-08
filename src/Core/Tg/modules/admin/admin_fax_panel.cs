// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/admin_fax_panel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1038): what the window sends is checked (the names are text within a length limit, the paper's text has a length
// limit, the stamp's place and angle are numbers within the sheet), the stamp objects made to read their pictures are deleted, and a fax
// panel act needs the right still. The stamp's class is its icon state (the stamp sprite sheet's class name, DV44).

// tg: code/modules/admin/admin_fax_panel.dm:1  ADMIN_VERB(fax_panel, R_ADMIN, "Fax Panel", ...)
public partial class datum_admin_verb_fax_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var tgui = Dm.@new<datum_fax_panel_interface>(user.mob);
        await tgui.ui_interact(user.mob);
    }
}

/// Admin Fax Panel. Tool for sending fax messages faster.
// tg: code/modules/admin/admin_fax_panel.dm:6
public partial class datum_fax_panel_interface : datum
{
    // the longest fax name, paper name and paper text the window can send
    private const int MAX_NAME = 128, MAX_TEXT = 20000;

    // tg: code/modules/admin/admin_fax_panel.dm:20
    public override async DmTask New(params object[] __extra)
    {
        //Get all faxes, and save them to our list.
        foreach (obj_machinery_fax fax in Dm.each<obj_machinery_fax>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_fax))))
        {
            if (fax is obj_machinery_fax_admin)
                continue;
            Dm.append(ref available_faxes, WEAKREF(fax));
        }

        //Get all stamps
        foreach (Type stamp in Dm.each<Type>(valid_subtypesof(typeof(obj_item_stamp))))
        {
            var real_stamp = Dm.@new(stamp) as obj_item_stamp;
            if (real_stamp is not obj_item_stamp_chameleon && real_stamp is not obj_item_stamp_mod)
            {
                DmList stamp_detail = Waiting.NoSleep(real_stamp.get_writing_implement_details()) as DmList;
                UNTYPED_LIST_ADD(ref stamp_list, Dm.list(real_stamp.name, real_stamp.icon_state, stamp_detail["stamp_class"]));
            }
            qdel(real_stamp);
        }

        //Give our paper special status, to read everywhere.
        fax_paper.request_state = TRUE;
        await DmTask.CompletedTask;
    }

    /**
     * Return fax if name exists
     * Arguments:
     * * name - Name of fax what we try to find.
     */
    // tg: code/modules/admin/admin_fax_panel.dm:42
    public virtual obj_machinery_fax get_fax_by_name(object name = null)
    {
        if (!Dm.truthy(length(available_faxes)))
            return null;

        foreach (datum_weakref weakrefed_fax in Dm.each_cast<datum_weakref>(available_faxes))
        {
            if (weakrefed_fax.resolve() is obj_machinery_fax potential_fax && Dm.eq(potential_fax.fax_name, name))
                return potential_fax;
        }
        return null;
    }

    // tg: code/modules/admin/admin_fax_panel.dm:53
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "AdminFax");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/admin_fax_panel.dm:59
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_ADMIN);
    }

    // tg: code/modules/admin/admin_fax_panel.dm:62
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();

        DmList faxes = Dm.list();
        DmList stamps = Dm.list();
        data["faxes"] = faxes;
        data["stamps"] = stamps;

        foreach (DmList stamp in Dm.each_cast<DmList>(stamp_list))
            Dm.append(stamps, stamp[1]); // send only names.

        foreach (datum_weakref weakrefed_fax in Dm.each_cast<datum_weakref>(available_faxes))
        {
            if (weakrefed_fax.resolve() is obj_machinery_fax another_fax)
                Dm.append(faxes, another_fax.fax_name);
        }

        return data;
    }

    private static string bounded(object text, int max) => text is string s && s.Length <= max ? s : null;

    // a number from the window within a range (the stamp's place and angle)
    private static float clamped(object value, float min, float max) => isnum(value) ? Math.Clamp(Dm.num(value), min, max) : min;

    // tg: code/modules/admin/admin_fax_panel.dm:78
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;

        if (!Dm.truthy(check_rights_for(ui.user.client, R_ADMIN)))
            return null;

        obj_machinery_fax action_fax = null;

        if (Dm.truthy(@params["faxName"]))
            action_fax = get_fax_by_name(@params["faxName"]);

        switch (Dm.str(action))
        {
            case "follow":
                if (action_fax == null)
                    break;
                if (!isobserver(ui.user))
                    await SSadmin_verbs.dynamic_invoke_verb(ui.user, typeof(datum_admin_verb_admin_ghost));

                await (ui.user.client?.admin_follow(action_fax) ?? DmTask.CompletedTask);
                break;

            case "preview": // see saved variant
                if (fax_paper == null)
                    return null;
                await fax_paper.ui_interact(ui.user);
                break;

            case "save": // save paper
            {
                string paper_name = bounded(@params["paperName"], MAX_NAME);
                string from_who = bounded(@params["fromWho"], MAX_NAME);
                string raw_text = bounded(@params["rawText"], MAX_TEXT);
                if (Dm.truthy(@params["paperName"]) && paper_name != null)
                    default_paper_name = paper_name;
                if (Dm.truthy(@params["fromWho"]) && from_who != null)
                    sending_fax_name = from_who;

                fax_paper.clear_paper();
                object stamp = null;
                object stamp_class = null;

                foreach (DmList needed_stamp in Dm.each_cast<DmList>(stamp_list))
                {
                    if (Dm.eq(needed_stamp[1], @params["stamp"]))
                    {
                        stamp = needed_stamp[2];
                        stamp_class = needed_stamp[3];
                        break;
                    }
                }

                fax_paper.name = Dm.text("paper — []", default_paper_name);
                if (raw_text != null)
                    fax_paper.add_raw_text(raw_text, advanced_html: TRUE);

                if (Dm.truthy(stamp))
                    fax_paper.add_stamp(stamp_class, clamped(@params["stampX"], 0, 300), clamped(@params["stampY"], 0, 400), clamped(@params["stampAngle"], 0, 360), stamp);

                await fax_paper.update_static_data(ui.user); // OK, it's work, and update UI.
                break;
            }

            case "send":
            {
                if (action_fax == null)
                    break;
                //copy
                var our_fax = fax_paper.copy(typeof(obj_item_paper)) as obj_item_paper;
                our_fax.name = fax_paper.name;
                //send
                await action_fax.receive(our_fax, sending_fax_name);
                message_admins(Dm.text("[] has sent a custom fax message to [][][].", key_name_admin(ui.user), action_fax.name, ADMIN_FLW(action_fax), ADMIN_SHOW_PAPER(fax_paper)));
                log_admin(Dm.text("[] has sent a custom fax message to []", key_name(ui.user), action_fax.name));
                break;
            }

            case "createPaper":
            {
                var our_paper = fax_paper.copy(typeof(obj_item_paper), ui.user.loc as atom) as obj_item_paper;
                our_paper.name = fax_paper.name;
                break;
            }
        }
        return null;
    }
}
