// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_repulse.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_repulse.dm:48
public partial class obj_projectile_magic_repulse : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_repulse.dm:52
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is atom_movable victim)
        {
            var throw_target = get_ranged_target_turf_direct(this, get_edge_target_turf(this, NORTH) as atom, 5, -Dm.num(angle)) as turf;
            await victim.safe_throw_at(throw_target, 5, 3, force: MOVE_FORCE_STRONG);
            if (victim is mob_living living)
                await living.Paralyze(20);
        }
        return result;
    }
}
