// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/scarify.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Gives the target fake scars
// tg: code/modules/admin/smites/scarify.dm:2
public partial class datum_smite_scarify : datum_smite
{
    // tg: code/modules/admin/smites/scarify.dm:5
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        if (!iscarbon(target))
        {
            to_chat(user, span_warning("This must be used on a carbon mob."), confidential: TRUE);
            return;
        }
        mob_living_carbon dude = target as mob_living_carbon;
        await dude.generate_fake_scars(rand(1, 4));
        to_chat(dude, span_warning("You feel your body grow jaded and torn..."));
    }
}
