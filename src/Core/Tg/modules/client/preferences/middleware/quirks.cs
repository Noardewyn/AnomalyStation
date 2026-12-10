// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/middleware/quirks.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. As the jobs' middleware (jobs.cs), the middleware datum itself is not made: its vars and procs are the preferences'
// own, prefixed quirks_, and preferences.cs calls them where tg loops over its middleware (ui_data, ui_static_data, the constant
// data, set_preference's pre and post hooks, the action delegations) and preferences_savefile.cs where it calls on_new_character.

public partial class datum_preferences : datum
{
    /// Used to track whether or not we need to update changes in ui_data
    // tg: code/modules/client/preferences/middleware/quirks.dm:4
    public bool quirks_tainted = true;
    /// Remember what the last species we chose was, to avoid having to validate quirks again
    // tg: code/modules/client/preferences/middleware/quirks.dm:6
    public object quirks_previous_species_value;
    /// The current selected quirks, saved so we can cheaply resend them in ui_data only when necessary
    // tg: code/modules/client/preferences/middleware/quirks.dm:8
    public DmList quirks_cached_selected_quirks;
    /// The current species compatibility, saved so we can cheaply resend them in ui_data only when necessary
    // tg: code/modules/client/preferences/middleware/quirks.dm:10
    public DmList quirks_cached_species_compatibility;

    // tg: code/modules/client/preferences/middleware/quirks.dm:16
    public virtual async DmTask<object> quirks_pre_set_preference(mob user = null, object preference = null, object value = null)
    {
        if (!Dm.eq(preference, "species"))
            return null;
        DmList incompatible_quirks = null;
        object selected_species_type = GLOB.species_list[value];
        foreach (object quirk_name in Dm.each(all_quirks))
        {
            object quirk_path = SSquirks.quirks[quirk_name];
            var quirk_prototype = SSquirks.quirk_prototypes[quirk_path] as datum_quirk;
            if (!Dm.truthy(quirk_prototype.is_species_appropriate(selected_species_type)))
                LAZYADD(ref incompatible_quirks, quirk_name);
        }
        if (!Dm.truthy(LAZYLEN(incompatible_quirks)))
            return null;
        DmList message = Dm.list(I18n.T("The following quirks are incompatible with your selected species and will be removed: [].", incompatible_quirks.Join(", ")));
        if (!Dm.truthy(SSquirks.points_enabled))
            Dm.append(ref message, I18n.T("Would you like to continue?"));
        else
            Dm.append(ref message, I18n.T("If you do not have enough points to cover the removed quirks, your quirks will be reset. Would you like to continue?"));
        object response = await tgui_alert(user, message.Join(" "), I18n.T("Quirks Incompatible"), Dm.list("Yes", "No"));
        if (!Dm.eq(response, "Yes"))
            return TRUE;
        return null;
    }

    // tg: code/modules/client/preferences/middleware/quirks.dm:36
    public virtual void quirks_post_set_preference(mob user = null, object preference = null, object value = null)
    {
        if (!Dm.eq(preference, "species") || Dm.eq(value, quirks_previous_species_value))
            return;

        quirks_tainted = true;
        quirks_previous_species_value = value;
        validate_quirks();
    }

    // tg: code/modules/client/preferences/middleware/quirks.dm:44
    public virtual DmList quirks_get_species_compatibility()
    {
        DmList species_blacklist = Dm.list();
        object mob_species = read_preference(typeof(datum_preference_choiced_species));
        foreach (object quirk_type in Dm.each(SSquirks.quirk_prototypes))
        {
            if (!Dm.truthy((SSquirks.quirk_prototypes[quirk_type] as datum_quirk).is_species_appropriate(mob_species)))
                Dm.append(ref species_blacklist, Dm.initial(quirk_type as Type, (datum_quirk p) => p.name));
        }
        return species_blacklist;
    }

    // tg: code/modules/client/preferences/middleware/quirks.dm:52
    public virtual DmList quirks_get_ui_static_data(mob user = null)
    {
        if (!Dm.eq(current_window, PREFERENCE_TAB_CHARACTER_PREFERENCES))
            return Dm.list();

        DmList data = Dm.list();

        data["default_quirk_balance"] = SSquirks.default_quirk_points;

        return data;
    }

    // tg: code/modules/client/preferences/middleware/quirks.dm:62
    public virtual DmList quirks_get_ui_data(mob user = null)
    {
        DmList data = Dm.list();

        if (quirks_tainted || quirks_cached_selected_quirks == null) // if one of these is null, both are null
        {
            quirks_tainted = false;
            quirks_cached_selected_quirks = quirks_get_selected_quirks();
            quirks_cached_species_compatibility = quirks_get_species_compatibility();
        }

        data["selected_quirks"] = quirks_cached_selected_quirks;
        data["species_disallowed_quirks"] = quirks_cached_species_compatibility;

        return data;
    }

    // tg: code/modules/client/preferences/middleware/quirks.dm:75
    public virtual DmList quirks_get_constant_data()
    {
        DmList quirk_info = Dm.list();

        DmList quirks = SSquirks.get_quirks();

        object max_positive_quirks = SSquirks.max_positive_quirks;
        bool positive_quirks_disabled = Dm.eq(max_positive_quirks, 0);
        foreach (object quirk_name in Dm.each(quirks))
        {
            var quirk = quirks[quirk_name] as Type;
            if (positive_quirks_disabled && (Dm.initial(quirk, (datum_quirk p) => p.value) ?? 0) > 0)
                continue;

            var constant_data = GLOB.all_quirk_constant_data[quirk] as datum_quirk_constant_data;
            DmList customization_options = constant_data?.get_customization_data();

            quirk_info[sanitize_css_class_name(quirk_name)] = Dm.list(
                Dm.kv("description", Dm.initial(quirk, (datum_quirk p) => p.desc)),
                Dm.kv("icon", Dm.initial(quirk, (datum_quirk p) => p.icon)),
                Dm.kv("name", quirk_name),
                Dm.kv("value", Dm.initial(quirk, (datum_quirk p) => p.value)),
                Dm.kv("customizable", constant_data?.is_customizable()),
                Dm.kv("customization_options", customization_options));
        }

        return Dm.list(
            Dm.kv("max_positive_quirks", max_positive_quirks),
            Dm.kv("quirk_info", quirk_info),
            Dm.kv("quirk_blacklist", GLOB.quirk_string_blacklist),
            Dm.kv("points_enabled", SSquirks.points_enabled));
    }

    // tg: code/modules/client/preferences/middleware/quirks.dm:107
    public virtual void quirks_on_new_character(mob user = null)
    {
        quirks_tainted = true;
        quirks_previous_species_value = null;
    }

    // tg: code/modules/client/preferences/middleware/quirks.dm:111
    public virtual async DmTask<object> quirks_give_quirk(DmList @params = null, mob user = null)
    {
        object quirk_name = @params["quirk"];

        validate_quirks();
        DmList new_quirks = Dm.bitor(all_quirks, quirk_name) as DmList;
        if (!SameQuirks(SSquirks.filter_invalid_quirks(new_quirks), new_quirks))
        {
            // If the client is sending an invalid give_quirk, that means that
            // something went wrong with the client prediction, so we should
            // catch it back up to speed.
            quirks_tainted = true;
            await update_static_data(user, always_instant: TRUE);
            return TRUE;
        }

        all_quirks = new_quirks;
        quirks_tainted = true;
        if (character_preview_view != null)
            await character_preview_view.update_body();

        return TRUE;
    }

    // tg: code/modules/client/preferences/middleware/quirks.dm:130
    public virtual async DmTask<object> quirks_remove_quirk(DmList @params = null, mob user = null)
    {
        object quirk_name = @params["quirk"];

        DmList new_quirks = Dm.sub(all_quirks, quirk_name) as DmList;
        if (!Dm.@in(quirk_name, all_quirks) || !SameQuirks(SSquirks.filter_invalid_quirks(new_quirks), new_quirks))
        {
            // If the client is sending an invalid remove_quirk, that means that
            // something went wrong with the client prediction, so we should
            // catch it back up to speed.
            quirks_tainted = true;
            await update_static_data(user, always_instant: TRUE);
            return TRUE;
        }

        all_quirks = new_quirks;
        quirks_tainted = true;
        if (character_preview_view != null)
            await character_preview_view.update_body();

        return TRUE;
    }

    // tg: code/modules/client/preferences/middleware/quirks.dm:150
    public virtual DmList quirks_get_selected_quirks()
    {
        DmList selected_quirks = Dm.list();

        foreach (object quirk in Dm.each(all_quirks))
            Dm.append(ref selected_quirks, sanitize_css_class_name(quirk));

        return selected_quirks;
    }

    // DM's `!=` between two lists compares their references: filter_invalid_quirks hands back the list it was given when it keeps every
    // quirk (processing/quirks.dm:232 returns `quirks` itself), and a new list otherwise
    private static bool SameQuirks(DmList filtered, DmList quirks) => ReferenceEquals(filtered, quirks);
}
