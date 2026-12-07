// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_pax.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_pax.dm:34
public partial class obj_projectile_magic_pax : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_pax.dm:39
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
        {
            await victim.apply_status_effect(typeof(datum_status_effect_pacify_visible), 300);
            await victim.adjust_brute_loss(-30);
        }
        return result;
    }
}
