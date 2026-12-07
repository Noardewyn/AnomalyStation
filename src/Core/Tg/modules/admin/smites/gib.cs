// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/gib.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Gibs the target
// tg: code/modules/admin/smites/gib.dm:2
public partial class datum_smite_gib : datum_smite
{
    // tg: code/modules/admin/smites/gib.dm:6
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        await target.gib(DROP_ORGANS | DROP_BODYPARTS);
    }
}
