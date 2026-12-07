// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/brain_damage.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Inflicts crippling brain damage on the target
// tg: code/modules/admin/smites/brain_damage.dm:2
public partial class datum_smite_brain_damage : datum_smite
{
    // tg: code/modules/admin/smites/brain_damage.dm:6
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        await target.adjust_organ_loss(ORGAN_SLOT_BRAIN, BRAIN_DAMAGE_DEATH - 1, BRAIN_DAMAGE_DEATH - 1);
    }
}
