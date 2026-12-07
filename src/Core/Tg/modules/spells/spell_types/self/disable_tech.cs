// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/disable_tech.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/disable_tech.dm:1
public partial class datum_action_cooldown_spell_emp : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/disable_tech.dm:14
    public override async DmTask<object> cast(atom cast_on = null)
    {
        object dot = await base.cast(cast_on);
        await empulse(get_turf(cast_on), emp_heavy, emp_light, emp_source: this);
        return dot;
    }
}
