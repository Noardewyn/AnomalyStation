// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/pointed/barnyard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/pointed/barnyard.dm:1
public partial class datum_action_cooldown_spell_pointed_barnyardcurse : datum_action_cooldown_spell_pointed
{
    // tg: code/modules/spells/spell_types/pointed/barnyard.dm:18
    public override async DmTask<object> is_valid_target(atom cast_on = null)
    {
        if (!Dm.truthy(await base.is_valid_target(cast_on)) || cast_on is not mob_living_carbon_human human_target)
            return FALSE;
        if (human_target.wear_mask == null)
            return TRUE;
        return Dm.@in(human_target.wear_mask.GetType(), GLOB.cursed_animal_masks) ? FALSE : TRUE;
    }

    // tg: code/modules/spells/spell_types/pointed/barnyard.dm:31
    public override async DmTask<object> cast(atom cast_on = null)
    {
        await base.cast(cast_on);
        var human_target = (mob_living_carbon_human)cast_on;
        if (Dm.truthy(human_target.can_block_magic(antimagic_flags)))
        {
            human_target.visible_message(
                span_danger(I18n.T("[]'s face bursts into flames, which instantly burst outward, leaving [] unharmed!", human_target, human_target.p_them())),
                span_danger(I18n.T("Your face starts burning up, but the flames are repulsed by your anti-magic protection!")));
            to_chat(owner, span_warning(I18n.T("The spell had no effect!")));
            return FALSE;
        }

        var chosen_type = (Type)pick(GLOB.cursed_animal_masks);
        var cursed_mask = (obj_item_clothing_mask_animal)await Dm.new_async(chosen_type, get_turf(target));

        human_target.visible_message(
            span_danger(I18n.T("[]'s face bursts into flames, and a barnyard animal's head takes its place!", target)),
            span_userdanger(I18n.T("Your face burns up, and shortly after the fire you realise you have the face of a []!", cursed_mask.animal_type)));

        if (!Dm.truthy(await human_target.dropItemToGround(human_target.wear_mask)))
            qdel(human_target.wear_mask);

        await human_target.equip_to_slot_if_possible(cursed_mask, ITEM_SLOT_MASK, TRUE, TRUE);
        await human_target.flash_act();
        return TRUE;
    }
}
