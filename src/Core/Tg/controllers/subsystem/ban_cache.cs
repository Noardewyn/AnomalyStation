// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/ban_cache.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. tg's batched query of the ban table is the host database's (AdminSqlSeam, rules 13): SSdbcore connecting is a
// database being installed, a failed query is a null answer. The var block is generated.

/// Subsystem that batches a ban cache list for clients on initialize
/// This way we don't need to do ban checks in series later in the code
// tg: code/controllers/subsystem/ban_cache.dm:3 SUBSYSTEM_DEF(ban_cache)
public partial class datum_controller_subsystem_ban_cache : datum_controller_subsystem
{
    // The New() that SUBSYSTEM_DEF(ban_cache) defines (__DEFINES/MC.dm), with NEW_SS_GLOBAL(SSban_cache) (__DEFINES/MC.dm:29)
    // expanded inline (it reads src).
    // tg: code/controllers/subsystem/ban_cache.dm:3
    public override async DmTask New(params object[] __extra)
    {
        if (SSban_cache != this)
        {
            if (SSban_cache is datum_controller_subsystem_ban_cache)
            {
                Recover();
                qdel(SSban_cache);
            }
            SSban_cache = this;
        }
        PreInit();
    }

    // tg: code/controllers/subsystem/ban_cache.dm:11
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        generate_queries();
        return SS_INIT_SUCCESS;
    }

    /// Generates ban caches for any logged in clients. This ensures the amount of in-series ban checking we have to do that actually involves sleeps is VERY low
    // tg: code/controllers/subsystem/ban_cache.dm:16
    public virtual void generate_queries()
    {
        query_started = TRUE;
        IAdminSql sql = admin_sql();
        if (sql == null) // !SSdbcore.Connect()
            return;
        float current_time = REALTIMEOFDAY();
        DmList look_for = Dm.list();

        var query_args = new List<string>();

        foreach (object ckey in Dm.each<object>(GLOB.directory))
        {
            client lad = GLOB.directory[ckey] as client;
            // If they've already got a ban cached, or a request goin, don't do it
            if (lad.ban_cache != null || lad.ban_cache_start != 0)
                continue;

            Dm.append(look_for, ckey);
            lad.ban_cache_start = current_time;

            query_args.Add(Dm.str(ckey));
        }

        // We're gonna try and make a query for clients
        // SELECT ckey, role, applies_to_admins FROM ban WHERE ckey IN (...) AND unbanned_datetime IS NULL
        // AND (expiration_time IS NULL OR expiration_time > NOW())
        var rows = sql.ActiveRoleBans(query_args);
        foreach (object ckey in Dm.each<object>(look_for))
        {
            client lad = GLOB.directory[ckey] as client;
            if (lad == null || lad.ban_cache_start != current_time)
                continue;
            lad.ban_cache_start = 0;
        }

        if (rows == null)
            return;

        DmList ckey_to_bans = Dm.list();
        // Runs after the check for safety, don't want to override anything
        foreach (object ckey in Dm.each<object>(look_for))
            ckey_to_bans[ckey] = Dm.list();

        foreach ((string ckey, string role, bool hits_admins) in rows)
        {
            if (ckey_to_bans[ckey] is not DmList bans)
                continue;

            // Yes I know this is slightly unoptimal, no I do not care
            bool is_admin = GLOB.admin_datums[ckey] != null || Dm.truthy(GLOB.deadmins[ckey]);
            if (is_admin && !hits_admins)
                continue;

            bans[role] = TRUE;
        }

        foreach (object ckey in Dm.each<object>(ckey_to_bans))
        {
            client lad = GLOB.directory[ckey] as client;
            if (lad == null)
                continue;
            lad.ban_cache = ckey_to_bans[ckey];
        }
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/ban_cache.dm:3  SUBSYSTEM_DEF(ban_cache): GLOBAL_REAL(SSban_cache, /datum/controller/subsystem/ban_cache)
    internal datum_controller_subsystem_ban_cache SSban_cache;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_ban_cache SSban_cache => ref TgState.Current.SSban_cache;
}
