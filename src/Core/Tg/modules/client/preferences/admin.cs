// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/admin.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/client/preferences/admin.dm:1
public partial class datum_preference_color_asay_color : datum_preference_color
{
    // tg: code/modules/client/preferences/admin.dm:6
    public override object create_default_value()
    {
        return DEFAULT_ASAY_COLOR;
    }

    // tg: code/modules/client/preferences/admin.dm:9
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return Dm.truthy(is_admin(preferences.parent)) && Dm.truthy(config.Get(typeof(datum_config_entry_flag_allow_admin_asaycolor))) ? TRUE : FALSE;
    }
}

/// What outfit to equip when spawning as a briefing officer for an ERT
// tg: code/modules/client/preferences/admin.dm:16
public partial class datum_preference_choiced_brief_outfit : datum_preference_choiced
{
    // tg: code/modules/client/preferences/admin.dm:21
    public override object deserialize(object input = null, datum_preferences preferences = null)
    {
        Type path = text2path(input as string);
        if (path == null || !(path == typeof(datum_outfit) || path.IsSubclassOf(typeof(datum_outfit))))
            return create_default_value();

        return path;
    }

    // tg: code/modules/client/preferences/admin.dm:28
    public override object serialize(object input = null)
    {
        return Dm.text("[]", input);
    }

    // tg: code/modules/client/preferences/admin.dm:31
    public override object create_default_value()
    {
        return typeof(datum_outfit_centcom_commander);
    }

    // tg: code/modules/client/preferences/admin.dm:34
    public override DmList init_possible_values()
    {
        return subtypesof(typeof(datum_outfit));
    }

    // tg: code/modules/client/preferences/admin.dm:37
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return is_admin(preferences.parent);
    }
}

// tg: code/modules/client/preferences/admin.dm:43
public partial class datum_preference_toggle_bypass_deadmin_in_centcom : datum_preference_toggle
{
    // tg: code/modules/client/preferences/admin.dm:48
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return is_admin(preferences.parent);
    }
}

/// When enabled, prevents any and all ghost role pop-ups WHILE ADMINNED.
// tg: code/modules/client/preferences/admin.dm:55
public partial class datum_preference_toggle_ghost_roles_as_admin : datum_preference_toggle
{
    // tg: code/modules/client/preferences/admin.dm:60
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return is_admin(preferences.parent);
    }
}

// tg: code/modules/client/preferences/admin.dm:66
public partial class datum_preference_toggle_comms_notification : datum_preference_toggle
{
    // tg: code/modules/client/preferences/admin.dm:71
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return is_admin(preferences.parent);
    }
}

// tg: code/modules/client/preferences/admin.dm:77
public partial class datum_preference_toggle_auto_deadmin_on_ready_or_latejoin : datum_preference_toggle
{
    // tg: code/modules/client/preferences/admin.dm:82
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;
        if (Dm.truthy(Dm.bitand(preferences.toggles, DEADMIN_ALWAYS))) //No reason to show if they're deadminning always, because deadmin always also deadmins on ready / latejoin
            return FALSE;

        return is_admin(preferences.parent);
    }
}
