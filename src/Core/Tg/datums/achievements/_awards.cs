// Translated from tgstation (snapshot 1d99bd7f): code/datums/achievements/_awards.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. tg's SQL queries are the host database's (AdminSqlSeam, rules 13); a query that fails answers null. The var blocks
// are generated.

// tg: code/datums/achievements/_awards.dm:1
public partial class datum_award : datum
{
    /// This proc loads the achievement data from the hub.
    // tg: code/datums/achievements/_awards.dm:18
    public virtual async DmTask<object> load(datum_achievement_data holder = null)
    {
        if (admin_sql() == null) // !SSdbcore.Connect()
            return default_value();
        if (!Dm.truthy(holder.owner_ckey) || !Dm.truthy(database_id) || !Dm.truthy(name))
            return default_value();
        object value = parse_value(await get_raw_value(holder.owner_ckey));
        holder.original_cached_data[type] = holder.data[type] = value;
        return value;
    }

    // Proc that returns a value upon db connection failure, in case we need different instances too.
    // tg: code/datums/achievements/_awards.dm:28
    public virtual object default_value() => FALSE;

    // tg: code/datums/achievements/_awards.dm:31
    public virtual void unlock(mob user = null, datum_achievement_data holder = null, object value = null, params object[] __extra)
    {
    }

    // tg: code/datums/achievements/_awards.dm:34
    public virtual async DmTask on_achievement_data_init(datum_achievement_data holder = null, object database_value = null)
    {
        await DmTask.CompletedTask;
        holder.original_cached_data[type] = holder.data[type] = parse_value(database_value);
    }

    /// This saves the changed data to the hub.
    // tg: code/datums/achievements/_awards.dm:38
    public virtual object get_changed_rows(datum_achievement_data holder = null)
    {
        if (!Dm.truthy(database_id) || !Dm.truthy(holder.owner_ckey) || !Dm.truthy(name))
            return null;
        return Dm.list(
            Dm.kv("ckey", holder.owner_ckey),
            Dm.kv("achievement_key", database_id),
            Dm.kv("value", holder.data[type]));
    }

    // tg: code/datums/achievements/_awards.dm:47
    public virtual object get_metadata_row()
    {
        return Dm.list(
            Dm.kv("achievement_key", database_id),
            Dm.kv("achievement_version", achievement_version),
            Dm.kv("achievement_type", "award"),
            Dm.kv("achievement_name", name),
            Dm.kv("achievement_description", desc));
    }

    /// Get raw numerical achievement value from the database
    // tg: code/datums/achievements/_awards.dm:57
    public virtual async DmTask<object> get_raw_value(object key = null)
    {
        await DmTask.CompletedTask;
        // SELECT value FROM achievements WHERE ckey = :ckey AND achievement_key = :achievement_key
        Dictionary<string, long?> values = admin_sql()?.AchievementValues(Dm.str(key));
        if (values == null)
            return 0;
        if (!values.TryGetValue(Dm.str(database_id), out long? result))
            return 0;
        return result is long found ? (float)found : null; // text2num of a NULL value
    }

    // Should return sanitized value for achievement cache
    // tg: code/datums/achievements/_awards.dm:73
    public virtual object parse_value(object raw_value = null) => default_value();

    /// returns additional ui data for the Check Achievements menu
    // tg: code/datums/achievements/_awards.dm:77
    public virtual async DmTask<object> get_ui_data(DmList award_data = null, datum_achievement_data holder = null)
    {
        await DmTask.CompletedTask;
        return Dm.list(
            Dm.kv("score", FALSE),
            Dm.kv("achieve_info", null),
            Dm.kv("achieve_tooltip", null));
    }
}

/// Achievements are one-off awards for usually doing cool things.
// tg: code/datums/achievements/_awards.dm:85
public partial class datum_award_achievement : datum_award
{
    // tg: code/datums/achievements/_awards.dm:91
    public override void unlock(mob user = null, datum_achievement_data holder = null, object value = null, params object[] __extra)
    {
        if (Dm.truthy(holder.data[type])) // You already unlocked it so don't bother running the unlock proc
            return;
        holder.data[type] = TRUE;

        to_chat(user, span_greenannounce(I18n.T("<B>Achievement unlocked: []!</B>", name)));
        var sound_to_send = LAZYACCESS(GLOB.achievement_sounds, user.client.prefs.read_preference(typeof(datum_preference_choiced_sound_achievement))) as sound;
        if (sound_to_send != null)
            Dm.output_to(user, sound_to_send); // SEND_SOUND(user, sound_to_send) (DIRECT_OUTPUT, rules 12)

        times_achieved++;
        if ((SSachievements.most_unlocked_achievement?.times_achieved ?? 0) < times_achieved)
            SSachievements.most_unlocked_achievement = this;

        var new_report = Dm.@new<datum_achievement_report>();

        new_report.winner = Dm.eq(user.real_name, user.name) ? user.real_name : Dm.text("[], as []", user.real_name, user.name);
        new_report.cheevo = name;
        if (Dm.truthy(user.ckey))
            new_report.winner_key = user.ckey;
        else
            stack_trace(Dm.text("[] achievement earned by [], who did not have a ckey.", name, user), "code/datums/achievements/_awards.dm", 115);

        new_report.award_location = Dm.text("[]", get_area_name(user));

        Dm.append(GLOB.achievements_unlocked, new_report);
    }

    // tg: code/datums/achievements/_awards.dm:121
    public override object get_metadata_row()
    {
        var dot = base.get_metadata_row() as DmList;
        dot["achievement_type"] = "achievement";
        return dot;
    }

    // tg: code/datums/achievements/_awards.dm:125
    public override async DmTask<object> get_ui_data(DmList award_data = null, datum_achievement_data holder = null)
    {
        var dot = await base.get_ui_data(award_data, holder) as DmList;
        dot["achieve_info"] = I18n.T("Unlocked by [] players so far", times_achieved);
        datum_award_achievement most = SSachievements.most_unlocked_achievement;
        if (most == null)
        {
            dot["achieve_tooltip"] = I18n.T("No achievement has been unlocked yet. Be the first today!");
            return dot;
        }
        if (most == this)
        {
            dot["achieve_tooltip"] = I18n.T("This is the most unlocked achievement");
            return dot;
        }
        float percent = FLOOR(times_achieved / most.times_achieved * 100, 0.01f);
        dot["achieve_tooltip"] = I18n.T("[]% compared to the achievement unlocked by the most players: \"[])\"",
            Dm.truthy(times_achieved) && !Dm.truthy(percent) ? "Less than 0.01" : percent, most.name);
        return dot;
    }

    // tg: code/datums/achievements/_awards.dm:136
    public override object parse_value(object raw_value = null) => Dm.num(raw_value) > 0 ? TRUE : FALSE;
}

/// Scores are for leaderboarded things, such as killcount of a specific boss
// tg: code/datums/achievements/_awards.dm:138
public partial class datum_award_score : datum_award
{
    // tg: code/datums/achievements/_awards.dm:144
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (Dm.truthy(track_high_scores))
            await LoadHighScores();
    }

    // tg: code/datums/achievements/_awards.dm:149
    public override object default_value() => 0;

    // tg: code/datums/achievements/_awards.dm:152
    public override object get_metadata_row()
    {
        var dot = base.get_metadata_row() as DmList;
        dot["achievement_type"] = "score";
        return dot;
    }

    // tg: code/datums/achievements/_awards.dm:156
    public override void unlock(mob user = null, datum_achievement_data holder = null, object value = null, params object[] __extra)
    {
        value ??= 1;
        holder.data[type] = Dm.add(holder.data[type], value);
    }

    // tg: code/datums/achievements/_awards.dm:159
    public override async DmTask<object> get_ui_data(DmList award_data = null, datum_achievement_data holder = null)
    {
        var dot = await base.get_ui_data(award_data, holder) as DmList;
        dot["score"] = TRUE;
        return dot;
    }

    // tg: code/datums/achievements/_awards.dm:163
    public virtual async DmTask LoadHighScores()
    {
        await DmTask.CompletedTask;
        List<AchievementCount> rows = admin_sql()?.AchievementHighScores(Dm.str(database_id));
        if (rows == null)
            return;
        foreach (AchievementCount row in rows)
            Dm.append(high_scores, Dm.list(Dm.list(Dm.kv("ckey", row.Key), Dm.kv("value", (float)row.Value))));
    }

    // tg: code/datums/achievements/_awards.dm:179
    public override object parse_value(object raw_value = null) => isnum(raw_value) ? raw_value : 0;
}

/// Defining this here 'cause it's the first score a player should see in the Scores category.
// tg: code/datums/achievements/_awards.dm:183
public partial class datum_award_score_achievements_score : datum_award_score
{
    // tg: code/datums/achievements/_awards.dm:189
    public override async DmTask<object> get_ui_data(DmList award_data = null, datum_achievement_data holder = null)
    {
        var dot = await base.get_ui_data(award_data, holder) as DmList;
        long? unlocked = admin_sql()?.AchievementUnlockCount(Dm.str(holder.owner_ckey));
        dot["value"] = unlocked is long count ? (float)count : 0;
        return dot;
    }

    // tg: code/datums/achievements/_awards.dm:204
    public override async DmTask LoadHighScores()
    {
        await DmTask.CompletedTask;
        List<AchievementCount> rows = admin_sql()?.AchievementUnlockLeaders();
        if (rows == null)
            return;
        foreach (AchievementCount row in rows)
            Dm.append(high_scores, Dm.list(Dm.list(Dm.kv("ckey", row.Key), Dm.kv("value", (float)row.Value))));
    }

    // tg: code/datums/achievements/_awards.dm:219
    public override async DmTask on_achievement_data_init(datum_achievement_data holder = null, object database_value = null)
    {
        await DmTask.CompletedTask;
        long? unlocked = admin_sql()?.AchievementUnlockCount(Dm.str(holder.owner_ckey));
        if (unlocked is not long count)
            return;
        holder.data[type] = (float)count;
        holder.original_cached_data[type] = 0;
    }
}

/**
 * A subtype of score linked to a schema table containing objects the player has caught, made, found or otherwise achieved.
 * The value of the score should equal to the length of objects that have been achieved.
 * It also has an unique tab in the UI that lets you review the progress.
 */
// tg: code/datums/achievements/_awards.dm:240
public partial class datum_award_score_progress : datum_award_score
{
    // tg: code/datums/achievements/_awards.dm:242
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (!Dm.truthy(get_table()))
            throw CRASH(Dm.text("get_table() wasn't set for []!", type));
        RegisterSignal(SSachievements, COMSIG_ACHIEVEMENTS_SAVED_TO_DB, nameof(insert_entries));
    }

    /**
     * Getter proc for the table used to save the entries - ckey association.
     * so we an be extra-safe that data won't be ever inserted in the wrong table.
     * Remember to set this
     */
    // tg: code/datums/achievements/_awards.dm:253
    public virtual object get_table() => null;

    // tg: code/datums/achievements/_awards.dm:256
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        // These variable is associated for sql queries. We can't allow it to be edited.
        if (Dm.eq(var_name, nameof(changed_entries)))
            return FALSE;
        return await base.vv_edit_var(var_name, var_value);
    }

    // tg: code/datums/achievements/_awards.dm:262
    public override void unlock(mob user = null, datum_achievement_data holder = null, object value = null, params object[] __extra)
    {
        object progress_string = Dm.arg(__extra, 0);
        var entries = holder.data[type] as DmList;
        if (!Dm.truthy(value))
            throw CRASH("empty value used as argument to progress this score award.");
        if (Dm.@in(value, entries))
            return;
        // This ensures that the original list and the new won't be the same any longer.
        // So that it'll pass the not-equal if statement and be saved in the db.
        if (entries == holder.original_cached_data[type])
        {
            entries = entries?.Copy() ?? Dm.list();
            holder.data[type] = entries;
        }
        Dm.combine(ref entries, value);

        if (!Dm.truthy(progress_string))
            return;

        to_chat(user, get_progress_string(progress_string));
        var sound_pref = LAZYACCESS(GLOB.achievement_sounds, user.client.prefs.read_preference(typeof(datum_preference_choiced_sound_achievement))) as sound;
        if (sound_pref == null)
            return;
        // send a copy cheevo sound but with its volume halved, since you're making a small progress and not unlocking an entire achievement.
        sound sound_to_send = Dm.sound(sound_pref.file, volume: sound_pref.volume / 2);
        if (sound_to_send != null)
            Dm.output_to(user, sound_to_send); // SEND_SOUND(user, sound_to_send) (DIRECT_OUTPUT, rules 12)
    }

    /// Compose the string to send to the user's chat when the progress is made. This one here is generic, but you should override it really.
    // tg: code/datums/achievements/_awards.dm:288
    public virtual object get_progress_string(object progress_string = null)
        => span_greenannounce(I18n.T("New progress made for []: <B>[]!</B>", name, progress_string));

    // tg: code/datums/achievements/_awards.dm:291
    public override async DmTask<object> load(datum_achievement_data holder = null)
    {
        var results = await base.load(holder) as DmList;
        return validate_loaded_data(holder, results);
    }

    // tg: code/datums/achievements/_awards.dm:295
    public override async DmTask on_achievement_data_init(datum_achievement_data holder = null, object database_value = null)
    {
        var results = parse_value(await get_raw_value(holder.owner_ckey)) as DmList;
        validate_loaded_data(holder, results);
    }

    // tg: code/datums/achievements/_awards.dm:299
    public virtual object validate_loaded_data(datum_achievement_data holder = null, DmList results = null)
    {
        holder.original_cached_data[type] = holder.data[type] = results;
        if (!Dm.truthy(length(results)))
            return results;
        /// This list will be checked on validate_entries() to see if the entries are valid.
        var validated_results = unique_list(results) as DmList;
        if (!Dm.truthy(validate_entries(results, validated_results)))
            holder.data[type] = validated_results;
        return validated_results;
    }

    /// Along with the changed rows for the main table, this also populates changed_entries with the entries list
    // tg: code/datums/achievements/_awards.dm:310
    public override object get_changed_rows(datum_achievement_data holder = null)
    {
        if (!Dm.truthy(database_id) || holder == null || !Dm.truthy(name) || !Dm.truthy(get_table()))
            return null;
        var entries = holder.data[type] as DmList;
        foreach (object entry in Dm.each(Dm.sub(entries, holder.original_cached_data[type])))
            Dm.append(changed_entries, Dm.list(Dm.list(Dm.kv("ckey", holder.owner_ckey), Dm.kv("progress_entry", entry))));
        return Dm.list(
            Dm.kv("ckey", holder.owner_ckey),
            Dm.kv("achievement_key", database_id),
            Dm.kv("value", length(entries)));
    }

    // tg: code/datums/achievements/_awards.dm:322
    public override async DmTask<object> get_ui_data(DmList award_data = null, datum_achievement_data holder = null)
    {
        object dot = await base.get_ui_data(award_data, holder);
        award_data["value"] = length(holder.data[type]);
        return dot;
    }

    /// We don't care much about the default value, which is only used for high scores. Instead, we get the entries string from the db.
    // tg: code/datums/achievements/_awards.dm:327
    public override async DmTask<object> get_raw_value(object key = null)
    {
        await DmTask.CompletedTask;
        DmList entries = Dm.list();
        List<string> rows = admin_sql()?.AchievementProgress(Dm.str(get_table()), Dm.str(key));
        if (rows == null)
            return entries;
        foreach (string row in rows)
            Dm.combine(ref entries, row);
        return entries;
    }

    // tg: code/datums/achievements/_awards.dm:341
    public override object parse_value(object raw_value = null) => islist(raw_value) ? raw_value : Dm.list();

    // Proc that returns a value upon db connection failure, in case we need to new instances too
    // tg: code/datums/achievements/_awards.dm:345
    public override object default_value() => Dm.list();

    /**
     * Validates the list of entries after it's parsed.
     * If TRUE is returned (entries list is valid), 'entries' will be stored in both
     * original_cached_data[type] and data[type] of the achievements holder.
     * Otherwise data[type] will be the new validated_entries list,
     * ensuring that the original data and the new data aren't the same, allowing the new data will be saved.
     */
    // tg: code/datums/achievements/_awards.dm:355
    public virtual object validate_entries(DmList entries = null, DmList validated_entries = null)
        => Dm.num(length(validated_entries)) == Dm.num(length(entries)) ? TRUE : FALSE;

    /// Returns a list of data that we can use to make an index of contents that progress this award/score.
    // tg: code/datums/achievements/_awards.dm:359
    public virtual object get_progress(datum_achievement_data holder = null)
        => throw CRASH(Dm.text("get_progress() undefined for []", type));

    /// Called once the achievements are saved in the DB, since we also have to insert the entries in the associated table.
    // tg: code/datums/achievements/_awards.dm:363
    public virtual void insert_entries(datum source = null)
    {
        // SIGNAL_HANDLER
        if (!Dm.truthy(length(changed_entries)))
            return;
        var rows = new List<(string Ckey, string Entry)>();
        foreach (DmList entry in Dm.each<DmList>(changed_entries))
            rows.Add((Dm.str(entry["ckey"]), Dm.str(entry["progress_entry"])));
        // INVOKE_ASYNC(SSdbcore, MassInsert, format_table_name(get_table()), changed_entries, duplicate_key = TRUE)
        admin_sql()?.SaveAchievementProgress(Dm.str(get_table()), rows);
    }
}
