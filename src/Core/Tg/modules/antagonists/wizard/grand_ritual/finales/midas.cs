// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/finales/midas.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_grand_finale_midas : datum_grand_finale
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/midas.dm:18
    public override async DmTask trigger(mob_living invoker)
    {
        var themes = Dm.list(typeof(datum_dimension_theme_gold), typeof(datum_dimension_theme_meat),
            typeof(datum_dimension_theme_pizza), typeof(datum_dimension_theme_natural));
        chosen_theme = (datum_dimension_theme)Dm.@new((Type)Dm.pick(themes));
        var origin = get_turf(invoker);
        var distances = new SortedDictionary<int, DmList>();
        foreach (var tile in Dm.each<turf>(GLOB.station_turfs))
        {
            if (!Dm.truthy(chosen_theme.can_convert(tile)))
                continue;
            int distance = (int)get_dist(origin, tile);
            if (!distances.TryGetValue(distance, out var tiles))
                distances[distance] = tiles = Dm.list();
            tiles.Add(tile);
        }
        if (Dm.truthy(chosen_theme.can_convert(origin)))
            await chosen_theme.apply_theme(origin);
        foreach (var (distance, tiles) in distances)
            if (distance > 0)
                _addtimer(Dm.@new<datum_callback>(this, nameof(transform_area), tiles), 5 * SECONDS * distance);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/midas.dm:43
    public async DmTask transform_area(DmList tiles) => await chosen_theme.apply_theme_to_list_of_turfs(tiles);
}
