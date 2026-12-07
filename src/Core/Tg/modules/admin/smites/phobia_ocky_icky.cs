// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/phobia_ocky_icky.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// "Immerses" the player, making them unable to use some OOC terms IC
// tg: code/modules/admin/smites/phobia_ocky_icky.dm:2
public partial class datum_smite_ocky_icky : datum_smite
{
    // tg: code/modules/admin/smites/phobia_ocky_icky.dm:5
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        mob_living_carbon ocker = target as mob_living_carbon;
        await ocker.gain_trauma(typeof(datum_brain_trauma_mild_phobia_ocky_icky), TRAUMA_RESILIENCE_LOBOTOMY);
    }
}
