// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/jolly.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/jolly.dm:1
public partial class datum_quirk_jolly : datum_quirk
{
    // tg: code/datums/quirks/positive_quirks/jolly.dm:11
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        // 0.416% is 15 successes / 3600 seconds. Calculated with 2 minute
        // mood runtime, so 50% average uptime across the hour.
        if (SPT_PROB(0.416f, Dm.num(seconds_per_tick)))
            Waiting.NoSleep(quirk_holder.add_mood_event("jolly", typeof(datum_mood_event_jolly)));
        return null;
    }

    // tg: code/datums/quirks/positive_quirks/jolly.dm:17
    public override DmTask remove(params object[] __extra)
    {
        quirk_holder.clear_mood_event("jolly");
        return DmTask.CompletedTask;
    }
}
