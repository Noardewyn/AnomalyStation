// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/soultap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/soultap.dm:1
public partial class datum_action_cooldown_spell_tap : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/soultap.dm:25
    public override async DmTask<object> can_cast_spell(float? feedback = null)
    {
        feedback ??= TRUE;
        if (!Dm.truthy(await base.can_cast_spell(feedback)))
            return FALSE;
        if (!Dm.truthy(await is_valid_target(owner)))
        {
            if (Dm.truthy(feedback))
                to_chat(owner, span_warning(I18n.T("You have no soul to tap into!")));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/spells/spell_types/self/soultap.dm:38
    public override async DmTask<object> is_valid_target(atom cast_on = null)
    {
        return isliving(cast_on) && !HAS_TRAIT(cast_on, TRAIT_NO_SOUL) ? TRUE : FALSE;
    }

    // tg: code/modules/spells/spell_types/self/soultap.dm:41
    public override async DmTask<object> cast(atom cast_on = null)
    {
        object dot = await base.cast(cast_on);
        var living = (mob_living)cast_on;
        living.maxHealth -= tap_health_taken;
        living.health = Dm.min(living.health, living.maxHealth);

        foreach (var spell in Dm.each<datum_action_cooldown_spell>(living.actions))
            await spell.reset_spell_cooldown();

        if (living.maxHealth <= 0)
        {
            to_chat(living, span_userdanger(I18n.T("Your weakened soul is completely consumed by the tap!")));
            ADD_TRAIT(living, TRAIT_NO_SOUL, MAGIC_TRAIT);
            living.visible_message(span_danger(I18n.T("[] suddenly dies!", living)), ignored_mobs: living);
            living.investigate_log("has been killed by soul tap.", INVESTIGATE_DEATHS);
            await living.death();
        }
        else if (living.maxHealth - tap_health_taken <= 0)
            to_chat(living, span_bolddanger(I18n.T("Your body feels incredibly drained, and the burning is hard to ignore!")));
        else
            to_chat(living, span_danger(I18n.T("Your body feels drained and there is a burning pain in your chest.")));

        return dot;
    }
}
