// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/achievements.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. tg's SQL queries are the host database's (AdminSqlSeam, rules 13): SSdbcore.Connect() is a database being installed,
// a failed query is a null answer. The var block is generated.

// tg: code/controllers/subsystem/achievements.dm:1 SUBSYSTEM_DEF(achievements)
public partial class datum_controller_subsystem_achievements : datum_controller_subsystem
{
    // The New() that SUBSYSTEM_DEF(achievements) defines (__DEFINES/MC.dm), with NEW_SS_GLOBAL(SSachievements) (__DEFINES/MC.dm:29)
    // expanded inline (it reads src).
    // tg: code/controllers/subsystem/achievements.dm:1
    public override async DmTask New(params object[] __extra)
    {
        if (SSachievements != this)
        {
            if (SSachievements is datum_controller_subsystem_achievements)
            {
                Recover();
                qdel(SSachievements);
            }
            SSachievements = this;
        }
        PreInit();
    }

    // tg: code/controllers/subsystem/achievements.dm:15
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        IAdminSql sql = admin_sql();
        if (sql == null) // !SSdbcore.Connect()
            return SS_INIT_NO_NEED;
        achievements_enabled = TRUE;

        DmList achievements_by_db_id = Dm.list();
        foreach (Type achievement in Dm.each<Type>(subtypesof(typeof(datum_award_achievement))))
        {
            if (!Dm.truthy(Dm.initial(achievement, (datum_award_achievement p) => p.database_id))) // abstract type
                continue;
            var instance = (datum_award_achievement)await Dm.new_async(achievement);
            achievements[achievement] = instance;
            awards[achievement] = instance;
            achievements_by_db_id[instance.database_id] = instance;
        }

        foreach (Type score in Dm.each<Type>(subtypesof(typeof(datum_award_score))))
        {
            if (!Dm.truthy(Dm.initial(score, (datum_award_score p) => p.database_id))) // abstract type
                continue;
            object instance = await Dm.new_async(score);
            scores[score] = instance;
            awards[score] = instance;
        }

        await update_metadata();

        // Count how many (unlocked) achievements are in the achievements database, then store that amount in the times_achieved
        // variable for each achievement.
        List<AchievementCount> counts = sql.AchievementTimesAchieved();
        if (counts != null)
        {
            foreach (AchievementCount row in counts)
            {
                string id = row.Key;
                var instance = Dm.truthy(id) ? achievements_by_db_id[id] as datum_award_achievement : null;
                if (instance == null) // removed achievement
                    continue;
                instance.times_achieved = row.Value;
                // the results are ordered in descending orders, so the first in the list should be the most unlocked one.
                most_unlocked_achievement ??= instance;
            }
        }

        foreach (client C in Dm.each<client>(GLOB.clients))
        {
            if (!Dm.truthy(C.persistent_client.achievements.initialized))
                C.persistent_client.achievements.InitializeData();
        }

        return SS_INIT_SUCCESS;
    }

    // tg: code/controllers/subsystem/achievements.dm:67
    public override async DmTask Shutdown()
    {
        await save_achievements_to_db();
    }

    // tg: code/controllers/subsystem/achievements.dm:70
    public virtual async DmTask save_achievements_to_db()
    {
        await DmTask.CompletedTask;
        DmList cheevos_to_save = Dm.list();
        foreach (object ckey in Dm.each(GLOB.persistent_clients_by_ckey))
        {
            var PD = GLOB.persistent_clients_by_ckey[ckey] as datum_persistent_client;
            if (PD?.achievements == null)
                continue;
            Dm.append(cheevos_to_save, PD.achievements.get_changed_data());
        }

        if (!Dm.truthy(length(cheevos_to_save)))
            return;
        var rows = new List<AchievementRow>();
        foreach (DmList row in Dm.each<DmList>(cheevos_to_save))
            rows.Add(new AchievementRow(Dm.str(row["ckey"]), Dm.str(row["achievement_key"]), row["value"] == null ? null : (long)Dm.num(row["value"])));
        admin_sql()?.SaveAchievements(rows); // SSdbcore.MassInsert(format_table_name("achievements"), cheevos_to_save, duplicate_key = TRUE)
        // SEND_SIGNAL(src, COMSIG_ACHIEVEMENTS_SAVED_TO_DB) (rules 11.1 (e), a statement)
        if (Dm.truthy(this._listen_lookup?[COMSIG_ACHIEVEMENTS_SAVED_TO_DB]))
            this._SendSignal(COMSIG_ACHIEVEMENTS_SAVED_TO_DB, Dm.list(this));
    }

    /// Update the metadata if any are behind
    // tg: code/controllers/subsystem/achievements.dm:77
    public virtual async DmTask update_metadata()
    {
        await DmTask.CompletedTask;
        achievements_update_metadata();

        DmList orphaned_keys = await get_orphaned_keys(FALSE) as DmList;
        if (Dm.truthy(orphaned_keys?.len))
            message_admins("Achievement metadata found without matching achievement, use Achievements-Admin-Panel verb to cleanup if necessary");
    }

    /// returns list of metadata keys and versions in db with no matching achievement datum, either deleted achievements, or from server
    /// with code ahead of us.
    // tg: code/controllers/subsystem/achievements.dm:100
    public virtual async DmTask<object> get_orphaned_keys(float? include_archived = null)
    {
        await DmTask.CompletedTask;
        return achievements_get_orphaned_keys(include_archived ?? TRUE);
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/achievements.dm:1  SUBSYSTEM_DEF(achievements): GLOBAL_REAL(SSachievements, /datum/controller/subsystem/achievements)
    internal datum_controller_subsystem_achievements SSachievements;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_achievements SSachievements => ref TgState.Current.SSachievements;
}
