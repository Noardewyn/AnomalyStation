// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/middleware/personality.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. As the quirks' middleware (quirks.cs), the middleware datum itself is not made: its procs are the preferences'
// own, prefixed personality_, and preferences.cs calls them where tg loops over its middleware (ui_data, ui_static_data, the
// constant data, the action delegations).

public partial class datum_preferences : datum
{
    // tg: code/modules/client/preferences/middleware/personality.dm:7
    public virtual object personality_handle_personality(DmList @params = null, mob user = null)
    {
        Type personality_type = text2path(Dm.str(@params?["personality_type"]));
        if (!ispath(personality_type, typeof(datum_personality)))
            return FALSE;

        object personality_key = Dm.initial(personality_type, (datum_personality p) => p.savefile_key);
        var personalities = read_preference(typeof(datum_preference_personality)) as DmList;
        if (Dm.@in(personality_key, personalities))
            LAZYREMOVE(ref personalities, personality_key);
        else
        {
            if (LAZYLEN(personalities) >= Dm.num(config.Get(typeof(datum_config_entry_number_max_personalities))))
                return TRUE;
            if (SSpersonalities.is_incompatible(personalities, personality_type))
                return TRUE;
            LAZYADD(ref personalities, personality_key);
        }
        update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_personality)], personalities);
        return TRUE;
    }

    // tg: code/modules/client/preferences/middleware/personality.dm:26
    public virtual object personality_clear_personalities(DmList @params = null, mob user = null)
    {
        update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_personality)], null);
        return TRUE;
    }

    // tg: code/modules/client/preferences/middleware/personality.dm:30
    public virtual DmList personality_get_constant_data()
    {
        var data = Dm.list();

        var personalities = Dm.list();
        data["personalities"] = personalities;
        foreach (Type personality_type in Dm.each<Type>(SSpersonalities.personalities_by_type))
        {
            var personality = (datum_personality)SSpersonalities.personalities_by_type[personality_type];
            personalities.Add(Dm.list(Dm.list(
                Dm.kv("description", personality.desc),
                Dm.kv("pos_gameplay_description", personality.pos_gameplay_desc),
                Dm.kv("neg_gameplay_description", personality.neg_gameplay_desc),
                Dm.kv("neut_gameplay_description", personality.neut_gameplay_desc),
                Dm.kv("name", personality.name),
                Dm.kv("path", personality_type),
                Dm.kv("groups", personality.groups))));
        }

        data["personality_incompatibilities"] = SSpersonalities.incompatibilities_by_group;

        return data;
    }

    // tg: code/modules/client/preferences/middleware/personality.dm:50
    public virtual DmList personality_get_ui_static_data(mob user = null)
    {
        var data = Dm.list();

        float max = Dm.num(config.Get(typeof(datum_config_entry_number_max_personalities)));
        data["max_personalities"] = max >= Dm.length(SSpersonalities.personalities_by_type) ? -1 : max;

        return data;
    }

    // tg: code/modules/client/preferences/middleware/personality.dm:58
    public virtual DmList personality_get_ui_data(mob user = null)
    {
        var data = Dm.list();

        var selected = Dm.list();
        data["selected_personalities"] = selected;
        foreach (object personality_key in Dm.each(read_preference(typeof(datum_preference_personality)) as DmList))
        {
            var personality = (datum_personality)SSpersonalities.personalities_by_key[personality_key];
            selected.Add(personality.type);
        }

        return data;
    }
}
