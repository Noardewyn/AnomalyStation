// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/nugget.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Rips off all the limbs of the target
// tg: code/modules/admin/smites/nugget.dm:2
public partial class datum_smite_nugget : datum_smite
{
    // tg: code/modules/admin/smites/nugget.dm:5
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);

        if (!iscarbon(target))
        {
            to_chat(user, span_warning("This must be used on a carbon mob."), confidential: TRUE);
            return;
        }

        mob_living_carbon carbon_target = target as mob_living_carbon;
        float timer = 2 * SECONDS;
        foreach (obj_item_bodypart limb in Dm.each_cast<obj_item_bodypart>(carbon_target.get_bodyparts()))
        {
            if (Dm.eq(limb.body_part, HEAD) || Dm.eq(limb.body_part, CHEST))
                continue;
            _addtimer(Dm.@new<datum_callback>(limb, nameof(obj_item_bodypart.dismember)), timer, file: "code/modules/admin/smites/nugget.dm", line: 17);
            _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.playsound), carbon_target, Dm.resource("sound/effects/cartoon_sfx/cartoon_pop.ogg"), 70), timer, file: "code/modules/admin/smites/nugget.dm", line: 18);
            _addtimer(Dm.@new<datum_callback>(carbon_target, nameof(mob.spin), 4, 1), timer - 0.4f * SECONDS, file: "code/modules/admin/smites/nugget.dm", line: 19);
            timer += 2 * SECONDS;
        }
    }
}
