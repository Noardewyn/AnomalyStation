// Translated from tgstation (snapshot 1d99bd7f): code/modules/jobs/job_report.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the Tracked Playtime window, over the playtime of the host's database (job_exp.cs). A player opens their own through
// View tracked playtime; an admin opens a player's through the Player Panel's playtime link and Player Playtime.

// tg: code/modules/jobs/job_report.dm:1  #define JOB_REPORT_MENU_FAIL_REASON_TRACKING_DISABLED 1
// tg: code/modules/jobs/job_report.dm:2  #define JOB_REPORT_MENU_FAIL_REASON_NO_RECORDS 2

// tg: code/modules/jobs/job_report.dm:4
[DmPath("/datum/job_report_menu")]
public partial class datum_job_report_menu : datum
{
    private const int JOB_REPORT_MENU_FAIL_REASON_TRACKING_DISABLED = 1;
    private const int JOB_REPORT_MENU_FAIL_REASON_NO_RECORDS = 2;

    public client owner;

    // tg: code/modules/jobs/job_report.dm:8
    public override async DmTask New(params object[] __extra)
    {
        client owner = __extra.Length > 0 ? __extra[0] as client : null;
        mob viewer = __extra.Length > 1 ? __extra[1] as mob : null;
        this.owner = owner;
        await ui_interact(viewer);
    }

    // tg: code/modules/jobs/job_report.dm:13
    public override object ui_state(mob user = null) => GLOB.always_state;

    // tg: code/modules/jobs/job_report.dm:16
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "TrackedPlaytime");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/jobs/job_report.dm:22
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();

        data["exemptStatus"] = Dm.bitand(owner.prefs?.db_flags, DB_FLAG_EXEMPT);

        return data;
    }

    // tg: code/modules/jobs/job_report.dm:29
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_tracking))))
            return Dm.list(Dm.kv("failReason", JOB_REPORT_MENU_FAIL_REASON_TRACKING_DISABLED));

        DmList play_records = owner.prefs.exp;
        if (!Dm.truthy(length(play_records)))
        {
            owner.set_exp_from_db();
            play_records = owner.prefs.exp;
            if (!Dm.truthy(length(play_records)))
                return Dm.list(Dm.kv("failReason", JOB_REPORT_MENU_FAIL_REASON_NO_RECORDS));
        }

        DmList data = Dm.list();
        DmList jobPlaytimes = Dm.list();
        DmList specialPlaytimes = Dm.list();
        data["jobPlaytimes"] = jobPlaytimes;
        data["specialPlaytimes"] = specialPlaytimes;

        foreach (object job_name in Dm.each(SSjob.name_occupations))
        {
            object playtime = Dm.truthy(play_records[job_name]) ? text2num(play_records[job_name]) : 0;
            jobPlaytimes[job_name] = playtime;
        }

        foreach (object special_name in Dm.each(GLOB.exp_specialmap[EXP_TYPE_SPECIAL] as DmList))
        {
            object playtime = Dm.truthy(play_records[special_name]) ? text2num(play_records[special_name]) : 0;
            specialPlaytimes[special_name] = playtime;
        }

        data["livingTime"] = play_records[EXP_TYPE_LIVING];
        data["ghostTime"] = play_records[EXP_TYPE_GHOST];
        data["adminTime"] = Dm.truthy(play_records[EXP_TYPE_ADMIN]) ? play_records[EXP_TYPE_ADMIN] : 0;

        data["isAdmin"] = check_rights(R_ADMIN, show_msg: FALSE);

        return data;
    }

    // tg: code/modules/jobs/job_report.dm:60
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        switch (Dm.str(action))
        {
            case "toggle_exempt":
            {
                if (!Dm.truthy(check_rights(R_ADMIN)))
                {
                    message_admins(Dm.text("[] attempted to toggle job playtime exempt status without admin rights.", ADMIN_LOOKUPFLW(usr)));
                    log_admin(Dm.text("[] attempted to toggle job playtime exempt status without admin rights.", ADMIN_LOOKUPFLW(usr)));
                    to_chat(usr, span_danger("ERROR: Insufficient admin rights."), confidential: TRUE);
                    return TRUE;
                }

                datum_admins viewer_admin_datum = GLOB.admin_datums[usr.ckey] as datum_admins;

                if (viewer_admin_datum == null)
                {
                    message_admins(Dm.text("[] attempted to toggle job playtime exempt status without admin datum for their ckey.", ADMIN_LOOKUPFLW(usr)));
                    log_admin(Dm.text("[] attempted to toggle job playtime exempt status without admin datum for their ckey.", ADMIN_LOOKUPFLW(usr)));
                    to_chat(usr, span_danger("ERROR: Insufficient admin rights."), confidential: TRUE);
                    return TRUE;
                }

                if (QDELETED(owner))
                {
                    to_chat(usr, span_danger("ERROR: Client not found."), confidential: TRUE);
                    return TRUE;
                }

                viewer_admin_datum.toggle_exempt_status(owner);
                return TRUE;
            }
        }
        return null;
    }
}
