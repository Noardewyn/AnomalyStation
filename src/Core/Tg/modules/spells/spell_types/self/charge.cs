// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/charge.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/charge.dm:1
public partial class datum_action_cooldown_spell_charge : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/charge.dm:17
    public override async DmTask<object> is_valid_target(atom cast_on = null)
    {
        return isliving(cast_on) ? TRUE : FALSE;
    }

    // tg: code/modules/spells/spell_types/self/charge.dm:20
    public override async DmTask<object> cast(atom cast_on = null)
    {
        object dot = await base.cast(cast_on);
        var living = (mob_living)cast_on;
        if (living.pulling is mob_living pulled_living)
        {
            float pulled_has_spells = FALSE;

            foreach (var spell in Dm.each<datum_action_cooldown_spell>(pulled_living.actions))
            {
                await spell.reset_spell_cooldown();
                pulled_has_spells = TRUE;
            }
            if (Dm.truthy(pulled_has_spells))
            {
                to_chat(pulled_living, span_notice(I18n.T("You feel raw magic flowing through you. It feels good!")));
                to_chat(living, span_notice(I18n.T("[] suddenly feels very warm!", pulled_living)));
                return dot;
            }
            to_chat(pulled_living, span_notice(I18n.T("You feel very strange for a moment, but then it passes.")));
        }

        var to_charge = (living.get_active_held_item() ?? living.get_inactive_held_item()) as obj_item;
        if (to_charge == null)
        {
            to_chat(living, span_notice(I18n.T("You feel magical power surging through your hands, but the feeling rapidly fades.")));
            return dot;
        }

        object charge_return = Dm.truthy(to_charge._listen_lookup?[COMSIG_ITEM_MAGICALLY_CHARGED])
            ? to_charge._SendSignal(COMSIG_ITEM_MAGICALLY_CHARGED, Dm.list(to_charge, this, living))
            : NONE;

        if (QDELETED(to_charge))
        {
            to_chat(living, span_warning(I18n.T("[] seems to react adversely with []!", this, to_charge)));
            return dot;
        }
        if (Dm.truthy(Dm.bitand(charge_return, COMPONENT_ITEM_BURNT_OUT)))
            to_chat(living, span_warning(I18n.T("[] seems to react negatively to [], becoming uncomfortably warm!", to_charge, this)));
        else if (Dm.truthy(Dm.bitand(charge_return, COMPONENT_ITEM_CHARGED)))
            to_chat(living, span_notice(I18n.T("[] suddenly feels very warm!", to_charge)));
        else
            to_chat(living, span_notice(I18n.T("[] doesn't seem to be react to [].", to_charge, this)));

        return dot;
    }
}
