// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/variable_edit.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1013): an edit asks what View Variables' edit asks (the R_VAREDIT right, can_vv_get, the locked variables'
// rights) at each click: tg's mode checked only the variable's name when it was chosen, so a build admin could edit anything.

// tg: code/modules/buildmode/submodes/variable_edit.dm:1
public partial class datum_buildmode_mode_varedit : datum_buildmode_mode
{
    // tg: code/modules/buildmode/submodes/variable_edit.dm:7
    public override object Destroy(float? force = null)
    {
        varholder = null;
        valueholder = null;
        return base.Destroy(force);
    }

    // tg: code/modules/buildmode/submodes/variable_edit.dm:12
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Right Mouse Button on buildmode button\n[] -> Left Mouse Button on turf/obj/mob\n[] -> Right Mouse Button on turf/obj/mob",
                span_bold(I18n.T("Select var(type) & value")), span_bold(I18n.T("Set var(type) & value")), span_bold(I18n.T("Reset var's value"))))));
    }

    // tg: code/modules/buildmode/submodes/variable_edit.dm:19
    public override void Reset()
    {
        base.Reset();
        varholder = null;
        valueholder = null;
    }

    // tg: code/modules/buildmode/submodes/variable_edit.dm:25
    public override async DmTask change_settings(client c = null)
    {
        varholder = await tgui_input_text(c, I18n.T("Enter variable name:"), I18n.T("Name"), "name");
        if (varholder == null || bm_gone())
            return;

        if (!vv_varname_lockcheck(varholder))
            return;

        DmList temp_value = await c.vv_get_value();
        if (bm_gone())
            return;
        if (temp_value["class"] == null)
        {
            Reset();
            to_chat(c, span_notice(I18n.T("Variable unset.")));
            return;
        }
        valueholder = temp_value["value"];
    }

    // tg: code/modules/buildmode/submodes/variable_edit.dm:38
    public override async DmTask<object> handle_click(client c = null, object @params = null, object @object = null)
    {
        DmList modifiers = params2list(@params);

        if (varholder == null)
        {
            to_chat(c, span_warning(I18n.T("Choose a variable to modify first.")));
            return null;
        }
        var target = @object as datum;
        if (target == null)
            return null;
        string varname = Dm.str(varholder);
        if (Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK)))
        {
            if (Dm.has_var(target, varname))
            {
                if (!can_edit(target))
                    return null;
                if (Dm.eq(await target.vv_edit_var(varholder, valueholder), FALSE))
                {
                    to_chat(c, span_warning(I18n.T("Your edit was rejected by the object.")));
                    return null;
                }
                log_admin(Dm.text("Build Mode: [] modified []'s [] to []", key_name(c), (target as atom)?.name, varholder, valueholder));
            }
            else
                to_chat(c, span_warning(I18n.T("[] does not have a var called '[]'", Dm.initial(target as atom, (atom p) => p.name), varholder)));
        }
        if (Dm.truthy(LAZYACCESS(modifiers, RIGHT_CLICK)))
        {
            if (Dm.has_var(target, varname))
            {
                if (!can_edit(target))
                    return null;
                object reset_value = Dm.initial(target, varname);
                if (Dm.eq(await target.vv_edit_var(varholder, reset_value), FALSE))
                {
                    to_chat(c, span_warning(I18n.T("Your edit was rejected by the object.")));
                    return null;
                }
                log_admin(Dm.text("Build Mode: [] modified []'s [] to []", key_name(c), (target as atom)?.name, varholder, reset_value));
            }
            else
                to_chat(c, span_warning(I18n.T("[] does not have a var called '[]'", Dm.initial(target as atom, (atom p) => p.name), varholder)));
        }
        return null;
    }

    // what View Variables' modify_variables asks before it edits a variable
    private bool can_edit(datum target)
    {
        if (!Dm.truthy(check_rights(R_VAREDIT)))
            return false;
        if (!Dm.truthy(target.can_vv_get(varholder)))
            return false;
        return vv_varname_lockcheck(varholder);
    }
}
