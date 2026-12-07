// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/boneless.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Gives the target critically bad wounds
// tg: code/modules/admin/smites/boneless.dm:2
public partial class datum_smite_boneless : datum_smite
{
    // tg: code/modules/admin/smites/boneless.dm:6
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);

        if (!iscarbon(target))
        {
            to_chat(user, span_warning("This must be used on a carbon mob."), confidential: TRUE);
            return;
        }

        mob_living_carbon carbon_target = target as mob_living_carbon;
        foreach (obj_item_bodypart limb in Dm.each_cast<obj_item_bodypart>(carbon_target.get_bodyparts()))
        {
            object severity = pick_weight(Dm.alist(
                Dm.kv(WOUND_SEVERITY_MODERATE, 1),
                Dm.kv(WOUND_SEVERITY_SEVERE, 2),
                Dm.kv(WOUND_SEVERITY_CRITICAL, 2)));
            await carbon_target.cause_wound_of_type_and_severity(WOUND_BLUNT, limb, severity);
        }
    }
}
