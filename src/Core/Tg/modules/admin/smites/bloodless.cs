// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/bloodless.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Slashes up the target
// tg: code/modules/admin/smites/bloodless.dm:2
public partial class datum_smite_bloodless : datum_smite
{
    // tg: code/modules/admin/smites/bloodless.dm:6
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        if (!iscarbon(target))
        {
            to_chat(user, span_warning("This must be used on a carbon mob."), confidential: TRUE);
            return;
        }
        mob_living_carbon carbon_target = target as mob_living_carbon;
        foreach (obj_item_bodypart limb in Dm.each_cast<obj_item_bodypart>(carbon_target.get_bodyparts())) // fine to use this raw, its a meme smite
        {
            Type type_wound = (Type)pick(Dm.list(typeof(datum_wound_slash_flesh_severe), typeof(datum_wound_slash_flesh_moderate)));
            await limb.force_wound_upwards(type_wound, smited: TRUE);
            type_wound = (Type)pick(Dm.list(typeof(datum_wound_slash_flesh_critical), typeof(datum_wound_slash_flesh_severe), typeof(datum_wound_slash_flesh_moderate)));
            await limb.force_wound_upwards(type_wound, smited: TRUE);
            type_wound = (Type)pick(Dm.list(typeof(datum_wound_slash_flesh_critical), typeof(datum_wound_slash_flesh_severe)));
            await limb.force_wound_upwards(type_wound, smited: TRUE);
        }
    }
}
