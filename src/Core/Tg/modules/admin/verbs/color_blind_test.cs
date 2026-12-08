// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/color_blind_test.dm, code/modules/admin/verbs/debug.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1048): tg puts the matrix on its colourblind plane master controller (and resets the parallax plane's blend
// mode, which the matrix would otherwise break); the port has only the game plane controller, whose filters the client draws as a
// colour step over the 3D view (protocol version 29), so the filter goes there and there is no parallax to reset.

/// Used to test the game for issues with different types of color blindness
/// WARNING: Because we can only apply matrixes, and can't preform gamma correction, the results of this tool aren't perfect.
// tg: code/modules/admin/verbs/color_blind_test.dm:6
public partial class datum_colorblind_tester : datum
{
    // tg: code/modules/admin/verbs/color_blind_test.dm:24
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_DEBUG);
    }

    // tg: code/modules/admin/verbs/color_blind_test.dm:27
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "ColorBlindTester");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/color_blind_test.dm:33
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["details"] = descriptions;
        data["selected"] = selected_type;
        await DmTask.CompletedTask;
        return data;
    }

    // tg: code/modules/admin/verbs/color_blind_test.dm:39
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        // the state checks the rights when the window updates, not at an act that comes after a deadmin
        if (!Dm.truthy(check_rights_for(ui.user.client, R_DEBUG)))
            return null;

        datum_hud our_hud = ui.user?.hud_used;
        if (our_hud == null) // Nothing to act on
            return null;

        switch (Dm.str(action))
        {
            case "set_matrix":
                // a name of the list: a forged one would find no matrix
                if (@params["name"] is not string name || color_matrixes[name] is not DmList)
                    return null;
                set_selected_type(name, our_hud);
                return TRUE;
            case "clear_matrix":
                set_selected_type("", our_hud);
                return TRUE;
        }
        return null;
    }

    // tg: code/modules/admin/verbs/color_blind_test.dm:50
    public virtual void set_selected_type(string selected = null, datum_hud remove_from = null)
    {
        var colorblind_planes = remove_from.plane_master_controllers[PLANE_MASTERS_GAME] as atom_movable_plane_master_controller;
        if (colorblind_planes == null)
            return;
        if (Dm.truthy(selected_type))
            colorblind_planes.remove_filter(selected_type);
        selected_type = selected;
        if (Dm.truthy(selected_type))
        {
            var matrix = color_matrixes[selected_type] as DmList;
            colorblind_planes.add_filter(selected_type, 0, color_matrix_filter(matrix) as DmList);
        }
    }
}

// tg: code/modules/admin/verbs/debug.dm:569  ADMIN_VERB(debug_color_test, R_DEBUG, "Colorblind Testing", ...)
public partial class datum_admin_verb_debug_color_test : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.color_test ??= Dm.@new<datum_colorblind_tester>();
        await user.holder.color_test.ui_interact(user.mob);
    }
}
