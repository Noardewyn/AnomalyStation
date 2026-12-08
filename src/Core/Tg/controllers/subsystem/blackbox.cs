// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/blackbox.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the subsystem fires as tg's does (every ten minutes) for what the host's database answers (AdminSqlSeam, rules 13): the
// playtime tally (update_exp, update_exp_db) and the ticket log (LogAhelp). The round statistics (the feedback variables and their
// recording, the legacy population count, the deaths and the manifest) are not translated: record_feedback is a deferral.

// tg: code/controllers/subsystem/blackbox.dm:1 SUBSYSTEM_DEF(blackbox)
[DmPath("/datum/controller/subsystem/blackbox")]
public partial class datum_controller_subsystem_blackbox : datum_controller_subsystem
{
    // tg: code/controllers/subsystem/blackbox.dm:2
    public datum_controller_subsystem_blackbox()
    {
        name = "Blackbox";
        wait = 6000;
        runlevels = Dm.num(Dm.bitor(RUNLEVEL_GAME, RUNLEVEL_POSTGAME));
    }

    // tg: code/controllers/subsystem/blackbox.dm:20
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        triggertime = world.time;
        // record_feedback("amount", "random_seed" ... "byond_build"): the round statistics (not translated)
        return SS_INIT_SUCCESS;
    }

    //poll population
    // tg: code/controllers/subsystem/blackbox.dm:29
    public override async DmTask fire(float? resumed = null, params object[] __extra)
    {
        resumed ??= FALSE;
        CheckPlayerCount();

        if (Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_tracking))))
        {
            if ((triggertime < 0) || (world.time > (triggertime + 3000))) //subsystem fires once at roundstart then once every 10 minutes. a 5 min check skips the first fire. The <0 is midnight rollover check
                update_exp(10);
        }
    }

    // tg: code/controllers/subsystem/blackbox.dm:38
    public virtual void CheckPlayerCount()
    {
        if (admin_sql() == null) // SSdbcore.Connect()
            return;
        // INSERT INTO legacy_population (playercount, admincount, ...): the round statistics' table (not translated)
        Dm.Deferred("code/controllers/subsystem/blackbox.dm:44", "CheckPlayerCount: the legacy_population record (the round statistics)");
    }

    // tg: code/controllers/subsystem/blackbox.dm:295
    public virtual void LogAhelp(object ticket = null, object action = null, object message = null, object recipient = null, object sender = null, object urgent = null)
    {
        urgent ??= FALSE;
        IAdminSql sql = admin_sql(); // SSdbcore.Connect()
        if (sql == null)
            return;
        sql.LogTicket((long)Dm.num(ticket), Dm.str(action), Dm.str(message) ?? "", recipient == null ? null : Dm.str(recipient), sender == null ? null : Dm.str(sender),
            GLOB.round_id == null ? null : Dm.str(GLOB.round_id), Dm.truthy(urgent));
    }

    // tg: code/modules/jobs/job_exp.dm:70
    public virtual object update_exp(object mins = null)
    {
        if (admin_sql() == null) // SSdbcore.Connect()
            return -1;
        foreach (client L in Dm.each<client>(GLOB.clients))
        {
            if (Dm.truthy(L.is_afk()))
                continue;
            L.update_exp_list(mins);
        }
        return null;
    }

    // tg: code/modules/jobs/job_exp.dm:75
    public virtual void update_exp_db()
    {
        DmList old_minutes = GLOB.exp_to_update;
        GLOB.exp_to_update = null;
        IAdminSql sql = admin_sql();
        if (sql == null || old_minutes == null)
            return;
        // SSdbcore.MassInsert(role_time, old_minutes, duplicate_key = "ON DUPLICATE KEY UPDATE minutes = minutes + VALUES(minutes)")
        var rows = new List<(string Ckey, string Job, long Minutes)>();
        foreach (DmList row in Dm.each<DmList>(old_minutes))
            rows.Add((Dm.str(row["ckey"]), Dm.str(row["job"]), (long)Dm.num(row["minutes"])));
        sql.AddRoleTimes(rows);
    }

    // The New() that SUBSYSTEM_DEF(blackbox) defines (__DEFINES/MC.dm), with NEW_SS_GLOBAL(SSblackbox) (__DEFINES/MC.dm:29)
    // expanded inline (it reads src).
    // tg: code/controllers/subsystem/blackbox.dm:1
    public override async DmTask New(params object[] __extra)
    {
        if (SSblackbox != this)
        {
            if (SSblackbox is datum_controller_subsystem_blackbox)
            {
                Recover();
                qdel(SSblackbox);
            }
            SSblackbox = this;
        }
        PreInit();
    }

    /**
     * Records feedback (statistics) for the round; the Master Controller records every subsystem's init time
     * (controllers/master.dm:508).
     */
    // tg: code/controllers/subsystem/blackbox.dm:231
    public virtual void record_feedback(object key_type = null, object key = null, object increment = null, object data = null, object overwrite = null)
    {
        Dm.Deferred("code/controllers/subsystem/blackbox.dm:231", "record_feedback: round statistics (M10+); nothing in M0 reads them");
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/blackbox.dm:1  SUBSYSTEM_DEF(blackbox): GLOBAL_REAL(SSblackbox, /datum/controller/subsystem/blackbox)
    internal datum_controller_subsystem_blackbox SSblackbox;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_blackbox SSblackbox => ref TgState.Current.SSblackbox;
}

public partial class datum_controller_subsystem_blackbox
{
    // tg: code/controllers/subsystem/blackbox.dm:70
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        switch (var_name as string)
        {
            case "feedback_list":
                return FALSE;
            case "sealed":
                if (Dm.truthy(var_value))
                {
                    Dm.Deferred("code/controllers/subsystem/blackbox.dm:119", "Seal: sealing the blackbox and saving its feedback (the blackbox's round statistics are not ported)");
                    return FALSE;
                }
                return FALSE;
        }
        return await base.vv_edit_var(var_name, var_value);
    }
}
