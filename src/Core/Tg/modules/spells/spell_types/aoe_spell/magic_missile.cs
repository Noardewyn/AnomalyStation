// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/aoe_spell/magic_missile.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/aoe_spell/magic_missile.dm:1
public partial class datum_action_cooldown_spell_aoe_magic_missile : datum_action_cooldown_spell_aoe
{
    // tg: code/modules/spells/spell_types/aoe_spell/magic_missile.dm:19
    public override DmList get_things_to_cast_on(atom center = null)
    {
        DmList things = Dm.list();
        foreach (var nearby_mob in Dm.each<mob_living>(view(aoe_radius, center)))
        {
            if (nearby_mob == owner || nearby_mob == center)
                continue;
            Dm.append(ref things, nearby_mob);
        }
        return things;
    }

    // tg: code/modules/spells/spell_types/aoe_spell/magic_missile.dm:29
    public override async DmTask cast_on_thing_in_aoe(atom victim = null, atom caster = null)
    {
        await fire_projectile(victim, caster as mob);
    }

    // tg: code/modules/spells/spell_types/aoe_spell/magic_missile.dm:32
    public virtual async DmTask fire_projectile(atom victim = null, mob caster = null)
    {
        var to_fire = (obj_projectile)await Dm.new_async(projectile_type);
        await to_fire.aim_projectile(victim, caster);
        if (Dm.truthy(caster._listen_lookup?[COMSIG_MOB_SPELL_PROJECTILE]))
            caster._SendSignal(COMSIG_MOB_SPELL_PROJECTILE, Dm.list(caster, this, victim, to_fire));
        await to_fire.fire();
    }
}
