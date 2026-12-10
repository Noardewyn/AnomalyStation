// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/evil.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/neutral_quirks/evil.dm:1
public partial class datum_quirk_evil : datum_quirk
{
    // tg: code/datums/quirks/neutral_quirks/evil.dm:14
    public override DmTask post_add()
    {
        object evil_policy = get_policy(Dm.text("[]", type)) is var policy && Dm.truthy(policy)
            ? policy
            : I18n.T("Please note that while you may be [], this does NOT give you any additional right to attack people or cause chaos.", LOWER_TEXT(name));
        // We shouldn't need this, but it prevents people using it as a dumb excuse in ahelps.
        to_chat(quirk_holder, span_big(span_info(Dm.str(evil_policy))));
        return DmTask.CompletedTask;
    }
}
