// Translated from tgstation (snapshot 1d99bd7f): code/datums/achievements/admin_panel.dm, code/controllers/subsystem/achievements.dm (update_metadata, get_orphaned_keys)
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The Achievements Admin Panel over the achievement_metadata and achievements tables of the host's database (AdminSqlSeam, rules 13). The
// achievements themselves are not ported (nothing awards them), so SSachievements stays out of the world and the panel does what its
// Initialize does for the metadata: DEVIATION(DV1067): reload_data is gated by the database in place of SSachievements.achievements_enabled,
// and brings the metadata rows of the award types up to date first (update_metadata: a row is written when it is missing or older than its
// award's version); get_orphaned_keys is here, with the metadata update, as procs of the panel's file.

public static partial class GlobalProcs
{
    // the awards the code defines, by their database id (the types that have one; the others are abstract)
    private static List<Type> award_types()
    {
        var types = new List<Type>();
        foreach (Type award in Dm.each(subtypesof(typeof(datum_award))))
            if (Dm.truthy(Dm.initial(award, (datum_award p) => p.database_id)))
                types.Add(award);
        return types;
    }

    /// Update the metadata if any are behind
    // tg: code/controllers/subsystem/achievements.dm:77  update_metadata
    public static void achievements_update_metadata()
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
            return;
        Dictionary<string, long> current_metadata = sql.AchievementVersions();
        if (current_metadata == null)
            return;

        var to_update = new List<AchievementMetadataRow>();
        foreach (Type award in award_types())
        {
            string database_id = Dm.str(Dm.initial(award, (datum_award p) => p.database_id));
            float achievement_version = Dm.num(Dm.initial(award, (datum_award p) => p.achievement_version));
            if (!current_metadata.TryGetValue(database_id, out long version) || version < achievement_version)
            {
                string type = typeof(datum_award_achievement).IsAssignableFrom(award) ? "achievement" : typeof(datum_award_score).IsAssignableFrom(award) ? "score" : "award";
                to_update.Add(new AchievementMetadataRow(database_id, (long)achievement_version, type, Dm.str(Dm.initial(award, (datum_award p) => p.name)), Dm.str(Dm.initial(award, (datum_award p) => p.desc))));
            }
        }

        if (to_update.Count > 0)
            sql.SaveAchievementMetadata(to_update);
    }

    /// returns list of metadata keys and versions in db with no matching achievement datum, either deleted achievements, or from server with code ahead of us.
    // tg: code/controllers/subsystem/achievements.dm:100  get_orphaned_keys
    public static DmList achievements_get_orphaned_keys(object include_archived = null)
    {
        include_archived ??= TRUE;
        DmList dot = Dm.list();
        IAdminSql sql = admin_sql();
        // Fetch all keys from the db
        Dictionary<string, long> current_metadata = sql?.AchievementVersions();
        if (current_metadata == null)
            return dot;

        var achievements_by_db_id = new HashSet<string>(StringComparer.Ordinal);
        foreach (Type award in award_types())
            achievements_by_db_id.Add(Dm.str(Dm.initial(award, (datum_award p) => p.database_id)));

        foreach (KeyValuePair<string, long> entry in current_metadata)
        {
            if (achievements_by_db_id.Contains(entry.Key))
                continue;
            if (!Dm.truthy(include_archived) && entry.Value == ACHIEVEMENT_ARCHIVED_VERSION)
                continue;
            dot[entry.Key] = (float)entry.Value;
        }
        return dot;
    }
}

// Panel for achievement management
// tg: code/datums/achievements/admin_panel.dm:2
[DmPath("/datum/achievement_admin_panel")]
public partial class datum_achievement_admin_panel : datum
{
    public DmList orphaned_keys;

    // tg: code/datums/achievements/admin_panel.dm:5
    public virtual void reload_data()
    {
        if (admin_sql() == null) // !SSachievements.achievements_enabled
            return;
        achievements_update_metadata();
        orphaned_keys = achievements_get_orphaned_keys();
    }

    // tg: code/datums/achievements/admin_panel.dm:10
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList dot = Dm.list();
        DmList orphaned_only = Dm.list();
        DmList archived_only = Dm.list();
        foreach (object key in Dm.each(orphaned_keys))
        {
            if (Dm.eq(orphaned_keys[key], ACHIEVEMENT_ARCHIVED_VERSION))
                archived_only.Add(key);
            else
                orphaned_only.Add(key);
        }
        dot["orphaned_keys"] = orphaned_only;
        dot["archived_keys"] = archived_only;
        return dot;
    }

    // tg: code/datums/achievements/admin_panel.dm:22
    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // tg: code/datums/achievements/admin_panel.dm:25
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "AchievementsAdminPanel");
            await ui.open();
        }
        return null;
    }

    // tg: code/datums/achievements/admin_panel.dm:31
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        // the window's state already asked for the right; it is asked again for an admin who was deadmined since
        if (!Dm.truthy(check_rights_for(ui.user.client, R_ADMIN)))
            return FALSE;
        object achievement_key = @params["key"];
        if (achievement_key is not string)
            return null;
        switch (Dm.str(action))
        {
            case "archive":
                archive_achievement(achievement_key, ui.user);
                reload_data();
                return TRUE;
            case "cleanup_orphan":
                cleanup_outdated_achievement(achievement_key, ui.user);
                reload_data();
                return TRUE;
        }
        return null;
    }

    // tg: code/datums/achievements/admin_panel.dm:49
    public virtual void cleanup_outdated_achievement(object achievement_key, mob user)
    {
        // ensure key is actually orphaned just in case
        if (!Dm.@in(achievement_key, orphaned_keys))
            return;
        log_admin(Dm.text("[] has deleted orphaned achievement metadata for key [].", key_name_admin(user), achievement_key));
        message_admins(Dm.text("[] has deleted orphaned achievement metadata for key [].", key_name_admin(user), achievement_key));
        admin_sql()?.DeleteAchievement(Dm.str(achievement_key));
    }

    // tg: code/datums/achievements/admin_panel.dm:60
    public virtual void archive_achievement(object achievement_key, mob user)
    {
        // ensure key is actually orphaned just in case
        if (!Dm.@in(achievement_key, orphaned_keys))
            return;
        log_admin(Dm.text("[] has archived orphaned achievement metadata for key [].", key_name_admin(user), achievement_key));
        message_admins(Dm.text("[] has archived orphaned achievement metadata for key [].", key_name_admin(user), achievement_key));
        admin_sql()?.SetAchievementVersion(Dm.str(achievement_key), ACHIEVEMENT_ARCHIVED_VERSION);
    }
}

// tg: code/datums/achievements/admin_panel.dm:70  ADMIN_VERB(achievements_cleanup, R_ADMIN, "Achievements Admin Panel", "View achievements management panel.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_achievements_cleanup : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var panel = Dm.@new<datum_achievement_admin_panel>();
        panel.reload_data();
        await panel.ui_interact(user.mob);
    }
}
