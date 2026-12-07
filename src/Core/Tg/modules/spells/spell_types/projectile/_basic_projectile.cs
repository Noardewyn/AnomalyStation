// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/projectile/_basic_projectile.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/projectile/_basic_projectile.dm:11
public partial class datum_action_cooldown_spell_basic_projectile : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/projectile/_basic_projectile.dm:15
    public override async DmTask<object> cast(atom cast_on = null)
    {
        object dot = await base.cast(cast_on);
        turf target_turf = get_turf(cast_on);
        for (int i = 1; i <= projectile_range - 1; i++)
        {
            turf next_turf = get_step(target_turf, cast_on.dir);
            if (Dm.truthy(next_turf?.density))
                break;
            target_turf = next_turf;
        }
        await fire_projectile(target_turf, cast_on);
        return dot;
    }

    // tg: code/modules/spells/spell_types/projectile/_basic_projectile.dm:26
    public virtual async DmTask<obj_projectile> fire_projectile(atom target = null, atom caster = null)
    {
        var to_fire = (obj_projectile)Dm.@new(projectile_type);
        await to_fire.aim_projectile(target, caster);
        if (Dm.truthy(caster._listen_lookup?[COMSIG_MOB_SPELL_PROJECTILE]))
            caster._SendSignal(COMSIG_MOB_SPELL_PROJECTILE, Dm.list(caster, this, target, to_fire));
        await to_fire.fire();
        return to_fire;
    }
}
