// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_swap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_swap.dm:30
public partial class obj_projectile_magic_swap : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_swap.dm:35
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is not atom_movable hit)
            return result;
        if (Dm.truthy(hit.anchored))
        {
            do_sparks(3, FALSE, hit);
            return result;
        }
        if (firer == null)
            return result;
        var origin = get_turf(firer);
        var destination = get_turf(hit);
        if (!Dm.truthy(check_teleport_valid(firer, destination, TELEPORT_CHANNEL_MAGIC, origin))
            || !Dm.truthy(check_teleport_valid(hit, origin, TELEPORT_CHANNEL_MAGIC, destination)))
        {
            do_sparks(3, FALSE, hit);
            return result;
        }
        var sound = Dm.resource("sound/effects/magic/swap.ogg");
        await do_teleport(firer, destination, asoundin: sound, channel: TELEPORT_CHANNEL_MAGIC);
        await do_teleport(hit, origin, asoundin: sound, channel: TELEPORT_CHANNEL_MAGIC);
        Dm.@new<obj_effect_particle_effect_fluid_smoke>(origin).lifetime = 5;
        Dm.@new<obj_effect_particle_effect_fluid_smoke>(destination).lifetime = 5;
        return result;
    }
}
