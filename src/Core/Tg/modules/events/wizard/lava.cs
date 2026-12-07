// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/lava.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/lava.dm:15
public partial class datum_round_event_wizard_lava : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/lava.dm:15
    public override async DmTask<object> start()
    {
        if (!Dm.truthy(started))
        {
            started = TRUE;
            SSweather.run_weather(typeof(datum_weather_floor_is_lava));
        }
        return null;
    }
}
