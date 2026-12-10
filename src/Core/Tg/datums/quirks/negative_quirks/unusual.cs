// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/unusual.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/unusual.dm:1
public partial class datum_quirk_touchy : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/unusual.dm:11
    public override DmTask add(client client_source = null)
    {
        RegisterSignal(quirk_holder, COMSIG_CLICK_SHIFT, nameof(examinate_check));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/unusual.dm:14
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, COMSIG_CLICK_SHIFT);
        return DmTask.CompletedTask;
    }

    ///Checks if the mob is besides the  thing being examined, if they aren't then we cancel their examinate.
    // tg: code/datums/quirks/negative_quirks/unusual.dm:18
    [SignalHandler]
    public virtual object examinate_check(mob examiner = null, atom examined = null)
    {
        if (!Dm.truthy(Waiting.NoSleep(examined.Adjacent(examiner))))
            return COMSIG_MOB_CANCEL_CLICKON;
        return null;
    }
}
