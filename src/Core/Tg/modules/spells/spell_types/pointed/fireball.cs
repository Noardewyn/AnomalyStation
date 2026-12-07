// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/pointed/fireball.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/pointed/fireball.dm:1
public partial class datum_action_cooldown_spell_pointed_projectile_fireball : datum_action_cooldown_spell_pointed_projectile
{
    // tg: code/modules/spells/spell_types/pointed/fireball.dm:20
    public override async DmTask ready_projectile(obj_projectile to_fire = null, atom target = null, mob user = null, object iteration = null)
    {
        await base.ready_projectile(to_fire, target, user, iteration);
        to_fire.range = 6 + 2 * spell_level;
    }
}
