// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_rebel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_rebel.dm:5
public partial class obj_item_gun_magic_wand_rebel : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_rebel.dm:15
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        charges--;
        var bolt = Dm.@new<obj_projectile_magic_rebellion>();
        if (Dm.truthy(suicide))
            bolt.valid_zones = Dm.list(BODY_ZONE_HEAD);
        await user.projectile_hit(bolt, Dm.truthy(suicide) ? BODY_ZONE_HEAD : BODY_ZONE_CHEST);
        qdel(bolt);
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_rebel.dm:24
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        if (user.stat != DEAD)
            return SHAME; // God damn dullahans
        return BRUTELOSS;
    }
}
