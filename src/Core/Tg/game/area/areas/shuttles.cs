// Translated from tgstation (snapshot 1d99bd7f): code/game/area/areas/shuttles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the [DmPath] of /area/shuttle (written by package B, wave 4) and its place_on_top_react: plating placed on a shuttle
// keeps the shuttle's skipover under it and asks ChangeTurf for the hull ceiling on the level above. The rest of the file is
// translated with its module.

// tg: code/game/area/areas/shuttles.dm:5
[DmPath("/area/shuttle")]
public partial class area_shuttle : area
{
    // tg: code/game/area/areas/shuttles.dm:21
    public override object place_on_top_react(DmList new_baseturfs = null, Type added_layer = null, object flags = null)
    {
        object dot = base.place_on_top_react(new_baseturfs, added_layer, flags);
        if (ispath(added_layer, typeof(turf_open_floor_plating)))
        {
            new_baseturfs.Add(typeof(turf_baseturf_skipover_shuttle));
            dot = Dm.bitor(dot, CHANGETURF_GENERATE_SHUTTLE_CEILING);
        }
        else if (ispath(new_baseturfs[1], typeof(turf_open_floor_plating)))
        {
            new_baseturfs.Insert(1, typeof(turf_baseturf_skipover_shuttle));
            dot = Dm.bitor(dot, CHANGETURF_GENERATE_SHUTTLE_CEILING);
        }
        return dot;
    }
}
