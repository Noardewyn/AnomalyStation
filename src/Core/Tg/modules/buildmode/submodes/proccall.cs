// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/proccall.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. It calls what Advanced ProcCall calls (AdminProcs, WrapAdminProcCall); DEVIATION(DV1052): R_DEBUG is asked at each click and
// after each prompt (tg asked it only when the settings were chosen), a proc that throws is reported and the click ends.

// tg: code/modules/buildmode/submodes/proccall.dm:1
public partial class datum_buildmode_mode_proccall : datum_buildmode_mode
{
    // tg: code/modules/buildmode/submodes/proccall.dm:8
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Right Mouse Button on buildmode button\n[] -> Left Mouse Button on machinery",
                span_bold(I18n.T("Choose procedure and arguments")), span_bold(I18n.T("Apply procedure on object"))))));
    }

    // tg: code/modules/buildmode/submodes/proccall.dm:14
    public override async DmTask change_settings(client target_client = null)
    {
        if (!Dm.truthy(check_rights_for(target_client, R_DEBUG)))
            return;

        proc_name = await tgui_input_text(target_client, I18n.T("Proc name, eg: fake_blood"), I18n.T("Proc:"), encode: FALSE, max_length: AdminProcs.MaxProcNameLength);
        if (bm_stale() || !Dm.truthy(proc_name) || !Dm.truthy(check_rights_for(target_client, R_DEBUG)))
            return;
        if (!AdminProcs.IsValidName(Dm.str(proc_name)))
        {
            to_chat(target_client, span_warning(Dm.text("Error: callproc_datum(): [] is not a proc name.", html_encode(Dm.str(proc_name)))), confidential: TRUE);
            proc_name = null;
            return;
        }

        DmList args = await target_client.get_callproc_args();
        if (bm_stale() || !Dm.truthy(check_rights_for(target_client, R_DEBUG)))
            return;
        proc_args = args;
    }

    // tg: code/modules/buildmode/submodes/proccall.dm:26
    public override async DmTask<object> handle_click(client target_client = null, object @params = null, object @object = null)
    {
        if (!Dm.truthy(check_rights_for(target_client, R_DEBUG)))
            return null;
        if (!Dm.truthy(proc_name) || proc_args == null)
        {
            await tgui_alert(target_client, I18n.T("Undefined ProcCall or arguments."));
            return null;
        }
        if (bm_stale() || !Dm.truthy(check_rights_for(target_client, R_DEBUG)))
            return null;

        var target = @object as datum;
        string procname = Dm.str(proc_name);
        if (!AdminProcs.IsValidName(procname) || !AdminProcs.HasCall(target, procname))
        {
            to_chat(target_client, span_warning(Dm.text("Error: callproc_datum(): type [] has no proc named [].", target?.type, html_encode(procname))), confidential: TRUE);
            return null;
        }

        if (!Dm.truthy(is_valid_src(target)))
        {
            to_chat(target_client, span_warning("Error: callproc_datum(): owner of proc no longer exists."), confidential: TRUE);
            return null;
        }

        string msg = Dm.text("[] called []'s []() with []", key_name(target_client), target, procname, Dm.truthy(proc_args.Count) ? Dm.text("the arguments []", list2params(proc_args)) : "no arguments") + ".";
        log_admin(msg);
        message_admins(msg);
        admin_ticket_log(target, msg);
        // BLACKBOX_LOG_ADMIN_VERB("Atom ProcCall"): the blackbox (not translated)

        AdminProcResult result = await target_client.run_admin_proc(target, procname, proc_args.Copy()); // Pass the lst as an argument list to the proc
        if (!result.Ok)
            return null;
        object dot = target_client.get_callproc_returnval(result.Value, procname);
        if (Dm.truthy(dot))
            to_chat(target_client, dot, confidential: TRUE);
        return dot;
    }
}
