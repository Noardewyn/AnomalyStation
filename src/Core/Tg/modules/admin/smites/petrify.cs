// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/petrify.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Turn pur target to stone, forever
// tg: code/modules/admin/smites/petrify.dm:2
public partial class datum_smite_petrify : datum_smite
{
    // tg: code/modules/admin/smites/petrify.dm:5
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);

        if (!ishuman(target))
        {
            to_chat(user, span_warning("This must be used on a human subtype."), confidential: TRUE);
            return;
        }
        mob_living_carbon_human human_target = target as mob_living_carbon_human;
        await human_target.petrify(INFINITY, FALSE);
    }
}
