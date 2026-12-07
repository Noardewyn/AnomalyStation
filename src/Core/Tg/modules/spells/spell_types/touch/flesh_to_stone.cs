// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/touch/flesh_to_stone.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/touch/flesh_to_stone.dm:1
public partial class datum_action_cooldown_spell_touch_flesh_to_stone : datum_action_cooldown_spell_touch
{
    // tg: code/modules/spells/spell_types/touch/flesh_to_stone.dm:15
    public override async DmTask on_antimagic_triggered(obj_item_melee_touch_attack hand = null, atom victim = null, mob_living_carbon caster = null)
    {
        to_chat(caster, span_warning(I18n.T("The spell can't seem to affect []!", victim)));
        to_chat(victim, span_warning(I18n.T("You feel your flesh turn to stone for a moment, then revert back!")));
    }

    // tg: code/modules/spells/spell_types/touch/flesh_to_stone.dm:19
    public override async DmTask<object> cast_on_hand_hit(obj_item_melee_touch_attack hand = null, atom victim = null, mob_living_carbon caster = null)
    {
        var living_victim = (mob_living)victim;
        if (Dm.truthy(living_victim.can_block_magic(antimagic_flags)))
            return TRUE;

        await living_victim.Stun(4 * SECONDS);
        await living_victim.petrify();
        return TRUE;
    }
}
