// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/touch/smite.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/touch/smite.dm:1
public partial class datum_action_cooldown_spell_touch_smite : datum_action_cooldown_spell_touch
{
    // tg: code/modules/spells/spell_types/touch/smite.dm:18
    public virtual async DmTask blind_everyone_nearby(mob_living victim = null, atom center = null)
    {
        do_sparks(sparks_amt, FALSE, get_turf(victim));
        foreach (var nearby_spectator in Dm.each<mob_living>(view(7, center)))
        {
            if (nearby_spectator == center)
                continue;
            await nearby_spectator.flash_act(affect_silicon: FALSE);
        }
    }

    // tg: code/modules/spells/spell_types/touch/smite.dm:25
    public override async DmTask on_antimagic_triggered(obj_item_melee_touch_attack hand = null, atom victim = null, mob_living_carbon caster = null)
    {
        var to_dismember = caster.get_holding_bodypart_of_item(hand) as obj_item_bodypart;
        var did_dismember = to_dismember == null ? null : await to_dismember.dismember();
        caster.visible_message(
            span_warning(Dm.truthy(did_dismember)
                ? I18n.T("The feedback blows []'s arm off!", caster)
                : I18n.T("The feedback releases a bright flash of light!")),
            span_userdanger(I18n.T("The spell bounces from []'s skin back into your arm!", victim)));
        await caster.flash_act();
        await blind_everyone_nearby(caster, caster);
    }

    // tg: code/modules/spells/spell_types/touch/smite.dm:37
    public override async DmTask<object> cast_on_hand_hit(obj_item_melee_touch_attack hand = null, atom victim = null, mob_living_carbon caster = null)
    {
        var living_victim = (mob_living)victim;
        await blind_everyone_nearby(living_victim, caster);
        if (victim is mob_living_carbon_human human_victim &&
            human_victim.wear_suit is obj_item_clothing_suit_hooded_bloated_human worn_suit)
        {
            human_victim.visible_message(span_danger(I18n.T("[]'s [] explodes off of them into a puddle of gore!", victim, worn_suit)));
            await human_victim.dropItemToGround(worn_suit);
            qdel(worn_suit);
            Dm.@new<obj_effect_gibspawner>(get_turf(victim));
            return TRUE;
        }

        living_victim.investigate_log("has been gibbed by the smite spell.", INVESTIGATE_DEATHS);
        await living_victim.gib(DROP_ALL_REMAINS);
        return TRUE;
    }
}

// tg: code/modules/spells/spell_types/touch/smite.dm:55
public partial class obj_item_melee_touch_attack_smite : obj_item_melee_touch_attack
{
    // tg: code/modules/spells/spell_types/touch/smite.dm:61
    public override async DmTask<object> suicide_act(mob_living user = null)
    {
        user.visible_message(span_suicide(I18n.T("[] spreads [] arms apart, lightning arcing between them! It looks like [] going out with a bang!",
            user, user.p_their(), user.p_theyre())));
        await user.say(I18n.T("SHIA KAZING!!"), forced: "smite suicide");
        do_sparks(4, FALSE, get_turf(user));
        await explosion(user, heavy_impact_range: 2, explosion_cause: this);
        await user.gib(DROP_ALL_REMAINS);
        qdel(this);
        return MANUAL_SUICIDE;
    }
}
