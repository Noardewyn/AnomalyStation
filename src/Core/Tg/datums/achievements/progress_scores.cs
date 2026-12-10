// Translated from tgstation (snapshot 1d99bd7f): code/datums/achievements/progress_scores.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1300): an entry of the progress window carries its icon file and state ("icon", "icon_state") and
// whether it is found ("known"), and the client draws it (an unknown one as a dark outline), where tg sends each icon as a base64
// PNG (icon2base64): the server renders no icons. The var blocks are generated.

// tg: code/datums/achievements/progress_scores.dm:1
public partial class datum_award_score_progress_fish : datum_award_score_progress
{
    // tg: code/datums/achievements/progress_scores.dm:8
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        RegisterSignal(SSfishing, COMSIG_SUBSYSTEM_POST_INITIALIZE, nameof(validate_early_joiners));
    }

    // tg: code/datums/achievements/progress_scores.dm:12
    public override object get_table() => "fish_progress";

    // tg: code/datums/achievements/progress_scores.dm:15
    public virtual void validate_early_joiners(datum source = null)
    {
        foreach (client client in Dm.each<client>(GLOB.clients))
        {
            datum_achievement_data holder = client.persistent_client?.achievements;
            if (!Dm.truthy(holder?.initialized))
                continue;

            var entries = holder.data[typeof(datum_award_score_progress_fish)] as DmList;
            bool list_copied = false;
            foreach (object fish_id in Dm.each(entries))
            {
                if (Dm.truthy(SSfishing.catchable_fish[fish_id]))
                    continue;

                // make a new list, unbound from the cached awards data, so that the score can be updated at the end of the round.
                if (!list_copied)
                {
                    entries = entries.Copy();
                    holder.data[typeof(datum_award_score_progress_fish)] = entries;
                    list_copied = true;
                }
                Dm.remove(entries, fish_id);
            }
        }
    }

    // tg: code/datums/achievements/progress_scores.dm:34
    public override object validate_entries(DmList entries = null, DmList validated_entries = null)
    {
        object dot = base.validate_entries(entries, validated_entries);
        if (!Dm.truthy(SSfishing.initialized))
            return dot;
        foreach (object fish_id in Dm.each(validated_entries))
        {
            if (!Dm.truthy(SSfishing.catchable_fish[fish_id]))
            {
                Dm.remove(validated_entries, fish_id);
                dot = FALSE;
            }
        }
        return dot;
    }

    // tg: code/datums/achievements/progress_scores.dm:43
    public override object get_progress(datum_achievement_data holder = null)
    {
        DmList data = Dm.list(
            Dm.kv("name", I18n.T("Fishdex")),
            Dm.kv("percent", 0),
            Dm.kv("value_text", I18n.T("Subsystems still initializing...")),
            Dm.kv("entries", Dm.list()));
        if (!Dm.truthy(SSfishing.initialized))
            return data;
        var catched_fish = holder.data[type] as DmList;
        float catched_len = Dm.num(length(catched_fish));
        float catchable_len = Dm.num(length(SSfishing.catchable_fish));
        data["percent"] = catched_len / catchable_len;
        data["value_text"] = Dm.text("[] / []", catched_len, catchable_len);
        int index = 1;
        float max_zeros = round(log(10, catchable_len));
        foreach (object fish_id in Dm.each(SSfishing.catchable_fish))
        {
            var fish = SSfishing.catchable_fish[fish_id] as Type;
            bool catched = Dm.@in(fish_id, catched_fish);
            string entry_name = Dm.text("◦[]◦ []", prefix_zeros_to_number(index, max_zeros),
                catched ? full_capitalize(Dm.initial(fish, (obj_item_fish p) => p.name)) : "??????");
            object fish_icon = Dm.initial(fish, (obj_item_fish p) => p.icon);
            var icon_dimensions = get_icon_dimensions(fish_icon);
            Dm.append(data["entries"] as DmList, Dm.list(Dm.list(
                Dm.kv("name", entry_name),
                Dm.kv("icon", fish_icon),
                Dm.kv("icon_state", Dm.initial(fish, (obj_item_fish p) => p.icon_state)),
                Dm.kv("known", catched ? TRUE : FALSE),
                Dm.kv("height", Dm.num(icon_dimensions["height"]) * 2),
                Dm.kv("width", Dm.num(icon_dimensions["width"]) * 2))));
            index++;
        }
        return data;
    }

    // tg: code/datums/achievements/progress_scores.dm:73
    public override object get_progress_string(object progress_string = null)
        => span_greenannounce(I18n.T("This is the first time you've caught a <B>[]</B>!", progress_string));
}

// tg: code/datums/achievements/progress_scores.dm:76
public partial class datum_award_score_progress_pda_themes : datum_award_score_progress
{
    // tg: code/datums/achievements/progress_scores.dm:84
    public override async DmTask New(params object[] __extra)
    {
        // tg's New does not call ..(): no high scores (track_high_scores is FALSE anyway) and no save signal
        await DmTask.CompletedTask;
        unlockable_themes = valid_subtypesof(typeof(datum_computer_file_program_maintenance_theme)) as DmList;

        cheevo_icons = Dm.list();
        foreach (Type theme in Dm.each<Type>(unlockable_themes))
            cheevo_icons[theme] = Dm.list(Dm.initial(theme, (datum_computer_file_program_maintenance_theme p) => p.icon_file), Dm.initial(theme, (datum_computer_file_program_maintenance_theme p) => p.icon));
        cheevo_icons["unknown"] = Dm.list(Dm.resource("icons/ui/achievements/pda_themes.dmi"), "unknown");
    }

    // tg: code/datums/achievements/progress_scores.dm:92
    public override object get_table() => "pda_themes_progress";

    // tg: code/datums/achievements/progress_scores.dm:95
    public override object get_progress_string(object progress_string = null)
        => span_greenannounce(span_tooltip(I18n.T("You can now select it on future rounds without having to install it again"),
            I18n.T("New PDA theme unlocked : <B>[]!</B>", progress_string)));

    // tg: code/datums/achievements/progress_scores.dm:98
    public override object get_progress(datum_achievement_data holder = null)
    {
        DmList data = Dm.list(
            Dm.kv("name", I18n.T("PDA Themes")),
            Dm.kv("entries", Dm.list()));

        var unlocked_themes = holder.data[type] as DmList;
        float unlocked_len = Dm.num(length(unlocked_themes));
        float unlockable_len = Dm.num(length(unlockable_themes));
        data["percent"] = unlocked_len / unlockable_len;
        data["value_text"] = Dm.text("[] / []", unlocked_len, unlockable_len);
        foreach (Type theme in Dm.each<Type>(unlockable_themes))
        {
            bool unlocked = Dm.@in(Dm.initial(theme, (datum_computer_file_program_maintenance_theme p) => p.theme_id), unlocked_themes);
            var icon = cheevo_icons[unlocked ? theme : "unknown"] as DmList;
            var dimensions = get_icon_dimensions(icon[1]);
            string entry_name = unlocked ? Dm.str(full_capitalize(Dm.initial(theme, (datum_computer_file_program_maintenance_theme p) => p.theme_name))) : "??????";
            Dm.append(data["entries"] as DmList, Dm.list(Dm.list(
                Dm.kv("name", entry_name),
                Dm.kv("icon", icon[1]),
                Dm.kv("icon_state", icon[2]),
                Dm.kv("known", unlocked ? TRUE : FALSE),
                Dm.kv("height", dimensions["height"]),
                Dm.kv("width", dimensions["width"]))));
        }
        return data;
    }

    // tg: code/datums/achievements/progress_scores.dm:122
    public override object validate_entries(DmList entries = null, DmList validated_entries = null)
    {
        object dot = base.validate_entries(entries, validated_entries);
        DmList valid_themes = TgState.Current.datum_award_score_progress_pda_themes__valid_themes;
        if (!Dm.truthy(valid_themes))
        {
            valid_themes = TgState.Current.datum_award_score_progress_pda_themes__valid_themes = Dm.list();
            foreach (Type theme in Dm.each<Type>(unlockable_themes))
                valid_themes[Dm.initial(theme, (datum_computer_file_program_maintenance_theme p) => p.theme_id)] = TRUE;
        }
        foreach (object id in Dm.each(validated_entries))
        {
            if (!Dm.truthy(valid_themes[id]))
            {
                Dm.remove(validated_entries, id);
                dot = FALSE;
            }
        }
        return dot;
    }
}

public sealed partial class TgState
{
    // tg: code/datums/achievements/progress_scores.dm:124  var/static/list/valid_themes
    internal DmList datum_award_score_progress_pda_themes__valid_themes;
}

public static partial class GlobalProcs
{
    /// Returns a text string containing N prefixed with a series of zeros with length equal to max_zeros minus log(10, N), rounded down.
    // tg: code/__HELPERS/maths.dm:246
    public static string prefix_zeros_to_number(float number, float max_zeros)
    {
        string zeros = "";
        float how_many_zeros = max_zeros - round(log(10, number));
        for (int zero = 1; zero <= how_many_zeros; zero++)
            zeros += "0";
        return Dm.text("[][]", zeros, number);
    }
}
