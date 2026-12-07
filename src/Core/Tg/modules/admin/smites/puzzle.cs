// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/puzzle.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Turns the user into a sliding puzzle
// tg: code/modules/admin/smites/puzzle.dm:2
public partial class datum_smite_puzzle : datum_smite
{
    // tg: code/modules/admin/smites/puzzle.dm:5
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        if (!Dm.truthy(await puzzle_imprison(target)))
            to_chat(user, span_warning("Imprisonment failed!"), confidential: TRUE);
    }
}
