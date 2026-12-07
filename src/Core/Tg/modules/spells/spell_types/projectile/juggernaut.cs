// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/projectile/juggernaut.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/projectile/juggernaut.dm:2
public partial class datum_action_cooldown_spell_basic_projectile_juggernaut : datum_action_cooldown_spell_basic_projectile
{
    // tg: code/modules/spells/spell_types/projectile/juggernaut.dm:16
    public override async DmTask<obj_projectile> fire_projectile(atom target = null, atom caster = null)
    {
        var to_fire = await base.fire_projectile(target, caster);
        var source = (mob)caster;
        to_fire.set_faction(source.get_faction());
        to_fire.set_allies(LAZYLISTDUPLICATE(source.allies));
        return to_fire;
    }
}
