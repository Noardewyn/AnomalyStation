// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/supply_pod.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Throws a supply pod at the target, with no item inside
// tg: code/modules/admin/smites/supply_pod.dm:4
// tg's SUPPLY_POD_FIRE_RANGE is defined with no value, so its explosion list is (0, 0, 0) with an empty last entry; the fire range is 0.
public partial class datum_smite_supply_pod : datum_smite
{
    // tg: code/modules/admin/smites/supply_pod.dm:10
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        // punish_log() is handled by the centcom_podlauncher datum
        var plaunch = await Dm.new_async(typeof(datum_centcom_podlauncher), user) as datum_centcom_podlauncher;
        if (plaunch?.temp_pod == null)
            return; // the CentCom level is not loaded
        plaunch.specificTarget = target;
        plaunch.launchChoice = 0;
        plaunch.damageChoice = 1;
        plaunch.explosionChoice = 1;
        plaunch.temp_pod.damage = 40; // bring the mother fuckin ruckus
        plaunch.temp_pod.explosionSize = Dm.list(0, 0, 0, 0);
        plaunch.temp_pod.effectStun = TRUE;
    }
}
