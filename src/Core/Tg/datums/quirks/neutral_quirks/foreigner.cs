// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/foreigner.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/neutral_quirks/foreigner.dm:1
public partial class datum_quirk_foreigner : datum_quirk
{
    // tg: code/datums/quirks/neutral_quirks/foreigner.dm:11
    public override DmTask add(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        human_holder.add_blocked_language(typeof(datum_language_common));
        if (ishumanbasic(human_holder))
            human_holder.grant_language(typeof(datum_language_uncommon), source: LANGUAGE_QUIRK);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/foreigner.dm:17
    public override DmTask remove(params object[] __extra)
    {
        if (QDELETED(quirk_holder))
            return DmTask.CompletedTask;
        var human_holder = quirk_holder as mob_living_carbon_human;
        human_holder.remove_blocked_language(typeof(datum_language_common));
        if (ishumanbasic(human_holder))
            human_holder.remove_language(typeof(datum_language_uncommon));
        return DmTask.CompletedTask;
    }
}
