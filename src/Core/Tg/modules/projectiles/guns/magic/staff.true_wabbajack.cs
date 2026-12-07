// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/staff.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/staff.dm:261
public partial class obj_item_gun_magic_staff_chaos_true_wabbajack : obj_item_gun_magic_staff_chaos
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:271
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        foreach (var family in new[] { typeof(obj_projectile_bullet_cannonball), typeof(obj_projectile_bullet_rocket),
            typeof(obj_projectile_energy_tesla), typeof(obj_projectile_magic), typeof(obj_projectile_temp) })
            Dm.combine(ref allowed_projectile_types, subtypesof(family));
        Dm.combine(ref allowed_projectile_types, Dm.list(
            typeof(obj_projectile_beam_mindflayer),
            typeof(obj_projectile_bullet_gyro),
            typeof(obj_projectile_bullet_honker),
            typeof(obj_projectile_bullet_mime),
            typeof(obj_projectile_curse_hand),
            typeof(obj_projectile_energy_electrode),
            typeof(obj_projectile_energy_nuclear_particle),
            typeof(obj_projectile_gravityattract),
            typeof(obj_projectile_gravitychaos),
            typeof(obj_projectile_gravityrepulse),
            typeof(obj_projectile_ion),
            typeof(obj_projectile_meteor),
            typeof(obj_projectile_neurotoxin),
            typeof(obj_projectile_plasma)));
        return result;
    }
}
