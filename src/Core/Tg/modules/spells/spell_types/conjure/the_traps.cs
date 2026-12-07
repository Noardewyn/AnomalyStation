// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/conjure/the_traps.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/conjure/the_traps.dm:1
public partial class datum_action_cooldown_spell_conjure_the_traps : datum_action_cooldown_spell_conjure
{
    // tg: code/modules/spells/spell_types/conjure/the_traps.dm:26
    public override async DmTask post_summon(atom summoned_object = null, atom cast_on = null)
    {
        if (summoned_object is not obj_structure_trap summoned_trap)
            return;
        summoned_trap.charges = trap_charges;
        if (cast_on is mob { mind: not null })
            Dm.append(ref summoned_trap.immune_minds, owner.mind);
    }
}
