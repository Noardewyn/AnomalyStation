// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/splattercasting_spell.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/splattercasting_spell.dm:1
public partial class datum_action_cooldown_spell_splattercasting : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/splattercasting_spell.dm:19
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var result = await base.cast(cast_on);
        var target = (mob_living)cast_on;
        to_chat(target, span_green(I18n.T("You focus your arcane knowledge into your lifeforce, your blood simmering with new potential...")));
        if (!Dm.truthy(await do_after(target, 5 * SECONDS)))
        {
            to_chat(target, span_warning(I18n.T("Your focus is broken, and the simmering slowly fades.")));
            return result;
        }

        playsound(target, Dm.resource("sound/effects/pope_entry.ogg"), 100);
        to_chat(target, span_danger(I18n.T("You feel your very essense binding to your magic! A stabbing pain within brings unimaginable momentary torment as your heart stops, and your skin grows cold. You are now merely a vessel for the arcane flow. Soon, all that is left is not pain, but hunger.")));
        target.set_species(typeof(datum_species_human_vampire));
        target.set_blood_volume(BLOOD_VOLUME_NORMAL);
        await target.AddComponent(typeof(datum_component_splattercasting));

        if (target is mob_living_carbon_human human_cast_on)
        {
            await human_cast_on.dropItemToGround(human_cast_on.w_uniform);
            await human_cast_on.dropItemToGround(human_cast_on.wear_suit);
            await human_cast_on.dropItemToGround(human_cast_on.head);
            await human_cast_on.equip_to_slot_or_del(Dm.@new<obj_item_clothing_suit_wizrobe_red>(human_cast_on), ITEM_SLOT_OCLOTHING);
            await human_cast_on.equip_to_slot_or_del(Dm.@new<obj_item_clothing_head_wizard_red>(human_cast_on), ITEM_SLOT_HEAD);
            await human_cast_on.equip_to_slot_or_del(Dm.@new<obj_item_clothing_under_color_red>(human_cast_on), ITEM_SLOT_ICLOTHING);
        }
        qdel(this);
        return result;
    }
}
