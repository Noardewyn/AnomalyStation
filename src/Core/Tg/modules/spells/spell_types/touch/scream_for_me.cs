// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/touch/scream_for_me.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/touch/scream_for_me.dm:1
public partial class datum_action_cooldown_spell_touch_scream_for_me : datum_action_cooldown_spell_touch
{
    // tg: code/modules/spells/spell_types/touch/scream_for_me.dm:18
    public override async DmTask on_antimagic_triggered(obj_item_melee_touch_attack hand = null, atom victim = null, mob_living_carbon caster = null)
    {
        caster.visible_message(
            span_warning(I18n.T("The feedback mutilates []'s arm!", caster)),
            span_userdanger(I18n.T("The spell bounces from []'s skin back into your arm!", victim)));
        var to_wound = caster.get_holding_bodypart_of_item(hand) as obj_item_bodypart;
        await caster.cause_wound_of_type_and_severity(WOUND_SLASH, to_wound, WOUND_SEVERITY_MODERATE, WOUND_SEVERITY_CRITICAL);
    }

    // tg: code/modules/spells/spell_types/touch/scream_for_me.dm:26
    public override async DmTask<object> cast_on_hand_hit(obj_item_melee_touch_attack hand = null, atom victim = null, mob_living_carbon caster = null)
    {
        if (victim is not mob_living_carbon_human human_victim)
            return null;
        await human_victim.emote("scream");
        foreach (var to_wound in Dm.each<obj_item_bodypart>(human_victim.get_bodyparts()))
            await human_victim.cause_wound_of_type_and_severity(WOUND_SLASH, to_wound, WOUND_SEVERITY_MODERATE, WOUND_SEVERITY_CRITICAL);
        return TRUE;
    }
}
