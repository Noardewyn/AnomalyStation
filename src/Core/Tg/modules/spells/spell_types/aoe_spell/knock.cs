// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/aoe_spell/knock.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/aoe_spell/knock.dm:1
public partial class datum_action_cooldown_spell_aoe_knock : datum_action_cooldown_spell_aoe
{
    // tg: code/modules/spells/spell_types/aoe_spell/knock.dm:16
    public override object get_caster_from_target(atom target = null)
    {
        if (target.loc is obj_structure_closet)
            return target;
        return base.get_caster_from_target(target);
    }

    // tg: code/modules/spells/spell_types/aoe_spell/knock.dm:22
    public override async DmTask<object> is_valid_target(atom cast_on = null)
    {
        return Dm.truthy(await base.is_valid_target(cast_on)) || cast_on.loc is obj_structure_closet ? TRUE : FALSE;
    }

    // tg: code/modules/spells/spell_types/aoe_spell/knock.dm:25
    public override async DmTask<object> cast(atom cast_on = null)
    {
        if (cast_on.loc is obj_structure_closet open_closet)
        {
            open_closet.locked = FALSE;
            await open_closet.open();
        }
        return await base.cast(cast_on);
    }

    // tg: code/modules/spells/spell_types/aoe_spell/knock.dm:33
    public override DmList get_things_to_cast_on(atom center = null) => RANGE_TURFS(aoe_radius, center);

    // tg: code/modules/spells/spell_types/aoe_spell/knock.dm:36
    public override async DmTask cast_on_thing_in_aoe(atom victim = null, atom caster = null)
    {
        if (Dm.truthy(victim._listen_lookup?[COMSIG_ATOM_MAGICALLY_UNLOCKED]))
            victim._SendSignal(COMSIG_ATOM_MAGICALLY_UNLOCKED, Dm.list(victim, this, caster));
    }
}
