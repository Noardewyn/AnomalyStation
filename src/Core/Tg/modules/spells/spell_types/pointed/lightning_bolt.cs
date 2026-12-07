// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/pointed/lightning_bolt.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/pointed/lightning_bolt.dm:1
public partial class datum_action_cooldown_spell_pointed_projectile_lightningbolt : datum_action_cooldown_spell_pointed_projectile
{
    // tg: code/modules/spells/spell_types/pointed/lightning_bolt.dm:27
    public override async DmTask<object> Grant(mob grant_to = null, params object[] __extra)
    {
        var result = await base.Grant(grant_to, __extra);
        if (owner != null)
            ADD_TRAIT(owner, TRAIT_TESLA_SHOCKIMMUNE, type);
        return result;
    }

    // tg: code/modules/spells/spell_types/pointed/lightning_bolt.dm:31
    public override async DmTask Remove(mob remove_from = null)
    {
        if (remove_from != null)
            REMOVE_TRAIT(remove_from, TRAIT_TESLA_SHOCKIMMUNE, type);
        await base.Remove(remove_from);
    }

    // tg: code/modules/spells/spell_types/pointed/lightning_bolt.dm:35
    public override async DmTask ready_projectile(obj_projectile to_fire = null, atom target = null, mob user = null, object iteration = null)
    {
        await base.ready_projectile(to_fire, target, user, iteration);
        if (to_fire is not obj_projectile_magic_aoe_lightning bolt)
            return;
        bolt.zap_range = bolt_range;
        bolt.zap_power = bolt_power;
        bolt.zap_flags = bolt_flags;
    }
}
