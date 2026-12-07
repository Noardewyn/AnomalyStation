// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/pointed/blind.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/pointed/blind.dm:1
public partial class datum_action_cooldown_spell_pointed_blind : datum_action_cooldown_spell_pointed
{
    // tg: code/modules/spells/spell_types/pointed/blind.dm:23
    public override async DmTask<object> is_valid_target(atom cast_on = null)
    {
        if (!Dm.truthy(await base.is_valid_target(cast_on)) || cast_on is not mob_living_carbon_human human_target)
            return FALSE;
        return !Dm.truthy(human_target.is_blind()) ? TRUE : FALSE;
    }

    // tg: code/modules/spells/spell_types/pointed/blind.dm:33
    public override async DmTask<object> cast(atom cast_on = null)
    {
        await base.cast(cast_on);
        // Wizarditis calls Activate directly with any living target.
        if (cast_on is not mob_living living_target)
            return FALSE;
        if (Dm.truthy(living_target.can_block_magic(antimagic_flags)))
        {
            to_chat(living_target, span_notice(I18n.T("Your eye itches, but it passes momentarily.")));
            to_chat(owner, span_warning(I18n.T("The spell had no effect!")));
            return FALSE;
        }

        to_chat(living_target, span_warning(I18n.T("Your eyes cry out in pain!")));
        await living_target.adjust_temp_blindness(eye_blind_duration);
        await living_target.set_eye_blur_if_lower(eye_blur_duration);
        return TRUE;
    }
}
