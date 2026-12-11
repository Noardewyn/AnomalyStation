// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/preferred_map.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the map a player who does not vote gives his vote to (the map vote's get_vote_result, when maps.txt names a
// default map). It is a game preference, set on tg's game preferences page, which the port has not got yet (not-translated.md 79):
// until then it reads its default. The var block is generated.

/// During map rotation, this will help determine the chosen map.
// tg: code/modules/client/preferences/preferred_map.dm:2
public partial class datum_preference_choiced_preferred_map : datum_preference_choiced
{
    // tg: code/modules/client/preferences/preferred_map.dm:7
    public override DmList init_possible_values()
    {
        DmList maps = Dm.list();
        maps.Add("");

        foreach (object map in Dm.each(config.maplist))
        {
            var map_config = config.maplist[map] as datum_map_config;
            if (!Dm.truthy(map_config.votable))
                continue;

            maps.Add(map);
        }

        return maps;
    }

    // tg: code/modules/client/preferences/preferred_map.dm:20
    public override object create_default_value()
    {
        return "";
    }

    // tg: code/modules/client/preferences/preferred_map.dm:23
    public override object compile_constant_data()
    {
        DmList data = base.compile_constant_data() as DmList;

        DmList display_names = Dm.list();

        if (config.defaultmap != null)
            display_names[""] = I18n.T("Default ([])", config.defaultmap.map_name);
        else
            display_names[""] = I18n.T("Default");

        foreach (object choice in Dm.each(get_choices()))
        {
            if (Dm.eq(choice, ""))
                continue;

            var map_config = config.maplist[choice] as datum_map_config;

            string map_name = map_config.map_name;
            if (map_config.voteweight <= 0)
                map_name += I18n.T(" (disabled)");
            display_names[choice] = map_name;
        }

        data[CHOICED_PREFERENCE_DISPLAY_NAMES] = display_names;

        return data;
    }

    // tg: code/modules/client/preferences/preferred_map.dm:47
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return config.Get(typeof(datum_config_entry_flag_preference_map_voting));
    }
}
