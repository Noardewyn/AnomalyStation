// Translated from tgstation (snapshot 1d99bd7f): code/datums/achievements/_achievement_data.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. tg's SQL queries are the host database's (AdminSqlSeam, rules 13).

///Datum that handles
// tg: code/datums/achievements/_achievement_data.dm:2
[DmPath("/datum/achievement_data")]
public partial class datum_achievement_data : datum
{
    ///Ckey of this achievement data's owner
    // tg: code/datums/achievements/_achievement_data.dm:4
    public object owner_ckey;
    ///Up to date list of all achievements and their info.
    // tg: code/datums/achievements/_achievement_data.dm:6 (list(): dm_init_vars below)
    public DmList data;
    ///Original status of achievement.
    // tg: code/datums/achievements/_achievement_data.dm:8 (list(): dm_init_vars below)
    public DmList original_cached_data;
    ///Have we done our set-up yet?
    // tg: code/datums/achievements/_achievement_data.dm:10
    public float initialized = FALSE;

    // The object-creating defaults of the var block (rules 10.2), in DM declaration order.
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        // tg: code/datums/achievements/_achievement_data.dm:6
        data = Dm.list();
        // tg: code/datums/achievements/_achievement_data.dm:8
        original_cached_data = Dm.list();
    }

    // tg: code/datums/achievements/_achievement_data.dm:12
    [DmParams("ckey")]
    public override async DmTask New(params object[] __extra)
    {
        object ckey = Dm.arg(__extra, 0);
        owner_ckey = ckey;
        if (Dm.truthy(SSachievements?.initialized) && !Dm.truthy(initialized))
            InitializeData();
    }

    // tg: code/datums/achievements/_achievement_data.dm:17
    public virtual void InitializeData()
    {
        initialized = TRUE;
        load_all_achievements(); // So we know which achievements we have unlocked so far.
    }

    /// Gets list of changed rows in MassInsert format
    // tg: code/datums/achievements/_achievement_data.dm:22
    public virtual object get_changed_data()
    {
        DmList dot = Dm.list();
        foreach (object T in Dm.each(data))
        {
            var A = SSachievements.awards[T] as datum_award;
            if (!Dm.eq(data[T], original_cached_data[T])) // If our data from before is not the same as now, save it to db.
            {
                object deets = A.get_changed_rows(this);
                if (Dm.truthy(deets))
                    Dm.append(dot, Dm.list(deets));
            }
        }
        return dot;
    }

    // tg: code/datums/achievements/_achievement_data.dm:31  (set waitfor = FALSE: the wrapper of waiting-model.md 5.4)
    public virtual void load_all_achievements()
    {
        Waiting.WaitforFalse(load_all_achievements__body());
    }

    private async DmTask load_all_achievements__body()
    {
        // SELECT achievement_key,value FROM achievements WHERE ckey = :ckey
        Dictionary<string, long?> rows = admin_sql()?.AchievementValues(Dm.str(owner_ckey));
        if (rows == null)
            return;
        DmList kv = Dm.list();
        foreach (KeyValuePair<string, long?> row in rows)
            kv[row.Key] = row.Value is long value ? (float)value : null;

        foreach (Type award_type in Dm.each<Type>(subtypesof(typeof(datum_award))))
        {
            var award = SSachievements.awards[award_type] as datum_award;
            if (award == null || !Dm.truthy(award.name)) // Skip abstract achievements types
                continue;
            await award.on_achievement_data_init(this, kv[award.database_id]);
        }
    }

    /// Updates local cache with db data for the given achievement type if it wasn't loaded yet.
    // tg: code/datums/achievements/_achievement_data.dm:52
    public virtual async DmTask<object> get_data(object achievement_type = null)
    {
        var award = SSachievements.awards[achievement_type] as datum_award;
        if (!Dm.truthy(award.name))
            return FALSE;
        if (!Dm.truthy(data[achievement_type]))
            await award.load(this);
        return null;
    }

    /// Unlocks an achievement of a specific type. achievement type is a typepath to the award, user is the mob getting the award, and
    /// value is an optional value to be used for defining a score to add to the leaderboard
    // tg: code/datums/achievements/_achievement_data.dm:62  (set waitfor = FALSE: the wrapper of waiting-model.md 5.4)
    public virtual void unlock(object achievement_type = null, mob user = null, object value = null, params object[] __extra)
    {
        Waiting.WaitforFalse(unlock__body(achievement_type, user, value ?? 1, __extra));
    }

    private async DmTask unlock__body(object achievement_type, mob user, object value, object[] __extra)
    {
        if (!Dm.truthy(SSachievements.achievements_enabled))
            return;
        var award = SSachievements.awards[achievement_type] as datum_award;
        await get_data(achievement_type); // Get the current status first if necessary
        award.unlock(user, this, value, __extra);
        await update_static_data(user);
    }

    /// Getter for the status/score of an achievement
    // tg: code/datums/achievements/_achievement_data.dm:76
    public virtual object get_achievement_status(object achievement_type = null) => data[achievement_type];

    // tg: code/datums/achievements/_achievement_data.dm:80
    public override async DmTask<object> ui_assets(mob user = null)
    {
        // list(get_asset_datum(/datum/asset/spritesheet_batched/achievements)): the client draws each award's icon itself (DV1300)
        await DmTask.CompletedTask;
        return Dm.list();
    }

    // tg: code/datums/achievements/_achievement_data.dm:85
    public override object ui_state(mob user = null) => GLOB.always_state;

    // tg: code/datums/achievements/_achievement_data.dm:88
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "Achievements");
            await ui.open();
        }
        return null;
    }

    // tg: code/datums/achievements/_achievement_data.dm:94
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        var dot = (DmList)await base.ui_static_data(user) ?? Dm.list();
        dot["categories"] = GLOB.achievement_categories;
        dot["achievements"] = Dm.list();
        dot["highscores"] = Dm.list();
        dot["progresses"] = Dm.list();
        dot["user_key"] = owner_ckey;

        foreach (object achievement_type in Dm.each(SSachievements.awards))
        {
            var award = SSachievements.awards[achievement_type] as datum_award;
            if (!Dm.truthy(award.name)) //No name? we a subtype.
                continue;
            if (data[achievement_type] == null) //We're still loading
                continue;
            // DEVIATION(DV1300): the award's icon file and state, which the client draws, for tg's spritesheet class (icon_class_name)
            DmList award_data = Dm.list(
                Dm.kv("name", award.name),
                Dm.kv("desc", award.desc),
                Dm.kv("category", award.category),
                Dm.kv("icon", award.icon),
                Dm.kv("icon_state", award.icon_state),
                Dm.kv("value", data[achievement_type]));
            Dm.append(award_data, await award.get_ui_data(award_data, this));
            Dm.append((DmList)dot["achievements"], Dm.list(award_data));
        }

        foreach (object score_type in Dm.each(SSachievements.scores))
        {
            var score = SSachievements.scores[score_type] as datum_award_score;
            if (!Dm.truthy(score.name))
                continue;
            if (score is datum_award_score_progress prog)
            {
                var prog_data = prog.get_progress(this) as DmList;
                if (Dm.length(prog_data) > 0)
                    Dm.append((DmList)dot["progresses"], Dm.list(prog_data));
            }
            if (!Dm.truthy(score.track_high_scores) || Dm.length(score.high_scores) == 0)
                continue;
            Dm.append((DmList)dot["highscores"], Dm.list(Dm.list(Dm.kv("name", score.name), Dm.kv("scores", score.high_scores))));
        }
        return dot;
    }
}

public partial class client
{
    // tg: code/datums/achievements/_achievement_data.dm:132  GAME_VERB_DESC(/client, checkachievements, "Check achievements", ...): the body
    public virtual async DmTask __gvb_checkachievements(DmList structured_args = null)
    {
        await persistent_client.achievements.ui_interact(usr);
    }

    // tg: code/datums/achievements/_achievement_data.dm:132  the verb proc
    public virtual void checkachievements(params object[] __extra)
    {
        Waiting.Detach(__gvb_checkachievements(Dm.list()));
    }
}
