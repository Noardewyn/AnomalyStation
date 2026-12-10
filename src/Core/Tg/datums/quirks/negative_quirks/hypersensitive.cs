// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/hypersensitive.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/hypersensitive.dm:1
public partial class datum_quirk_hypersensitive : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/hypersensitive.dm:15
    public override DmTask add(client client_source = null)
    {
        if (quirk_holder.mob_mood != null)
            quirk_holder.mob_mood.mood_modifier += 0.5f;
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/hypersensitive.dm:19
    public override DmTask remove(params object[] __extra)
    {
        if (quirk_holder.mob_mood != null)
            quirk_holder.mob_mood.mood_modifier -= 0.5f;
        return DmTask.CompletedTask;
    }
}
