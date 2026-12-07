// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/anomalyresearch.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the anomaly research facility's anomaly spawners, one of which stabilizes what it makes, and its papers, area and
// wittel bottle (data; their var blocks are generated).

///Spawns a stable anomally that doesnt drop cores and doesn't destroy or alter the environment
// tg: code/modules/mapfluff/ruins/spaceruin_code/anomalyresearch.dm:13
public partial class obj_effect_spawner_random_environmentally_safe_anomaly : obj_effect_spawner_random
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/anomalyresearch.dm:26
    public override async DmTask<object> make_item(object spawn_loc = null, object type_path_to_make = null)
    {
        object dot = await base.make_item(spawn_loc, type_path_to_make);

        obj_effect_anomaly anomaly = dot as obj_effect_anomaly;
        anomaly.stabilize(anchor: anchor_anomaly, has_core: FALSE);
        return dot;
    }
}
