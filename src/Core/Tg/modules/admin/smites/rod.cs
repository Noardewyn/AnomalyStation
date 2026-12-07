// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/rod.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Throw an immovable rod at the target
// tg: code/modules/admin/smites/rod.dm:2
public partial class datum_smite_rod : datum_smite
{
    // tg: code/modules/admin/smites/rod.dm:6
    public override async DmTask<object> configure(client user = null)
    {
        object loop_input = await tgui_alert(usr, "Would you like this rod to force-loop across space z-levels?", "Loopy McLoopface", Dm.list("Yes", "No"));

        force_looping = Dm.eq(loop_input, "Yes") ? TRUE : FALSE;
        return null;
    }

    // tg: code/modules/admin/smites/rod.dm:11
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        turf target_turf = get_turf(target);
        object startside = pick(GLOB.cardinals);
        turf start_turf = spaceDebrisStartLoc(startside, target_turf.z);
        turf end_turf = spaceDebrisFinishLoc(startside, target_turf.z);
        Dm.@new<obj_effect_immovablerod>(start_turf, end_turf, target, force_looping);
    }
}
