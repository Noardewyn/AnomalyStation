// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/tower_of_babel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/tower_of_babel.dm:11
public partial class datum_round_event_wizard_tower_of_babel : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/tower_of_babel.dm:11
    public override async DmTask<object> start()
    {
        GLOB.tower_of_babel = (datum_tower_of_babel)await Dm.new_async(typeof(datum_tower_of_babel));
        return null;
    }
}
