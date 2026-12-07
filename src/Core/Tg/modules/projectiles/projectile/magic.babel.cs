// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/projectile/magic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/projectile/magic.dm:338
public partial class obj_projectile_magic_babel : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:342
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living_carbon victim && Dm.truthy(await curse_of_babel(victim)))
            await victim.add_mood_event("curse_of_babel", typeof(datum_mood_event_tower_of_babel));
        return result;
    }
}
