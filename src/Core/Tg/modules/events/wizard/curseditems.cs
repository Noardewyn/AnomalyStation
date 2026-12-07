// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/curseditems.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/curseditems.dm:27
public partial class datum_round_event_wizard_cursed_items : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/curseditems.dm:26
    public override async DmTask<object> start()
    {
        string item_set = Dm.str(pick(Dm.list("bigfatdoobie", "boxing", "catgirls2015", "swords", "voicemodulators", "wizardmimic")));
        DmList loadout = Dm.list();
        float ruins_spaceworthiness = FALSE, ruins_wizard_loadout = FALSE;
        switch (item_set)
        {
            case "bigfatdoobie":
                loadout.Add(typeof(obj_item_cigarette_rollie_trippy));
                ruins_spaceworthiness = TRUE;
                break;
            case "boxing":
                loadout.Add(typeof(obj_item_clothing_mask_luchador), typeof(obj_item_clothing_gloves_boxing));
                ruins_spaceworthiness = TRUE;
                break;
            case "catgirls2015":
                loadout.Add(typeof(obj_item_clothing_head_costume_kitty));
                ruins_spaceworthiness += TRUE;
                ruins_wizard_loadout += TRUE;
                break;
            case "swords":
                loadout.Add(typeof(obj_item_katana_cursed));
                break;
            case "voicemodulators":
                loadout.Add(typeof(obj_item_clothing_mask_chameleon));
                break;
            case "wizardmimic":
                loadout.Add(typeof(obj_item_clothing_suit_wizrobe), typeof(obj_item_clothing_shoes_sandal_magic), typeof(obj_item_clothing_head_wizard));
                ruins_spaceworthiness = TRUE;
                break;
        }
        var victims = Dm.list();
        foreach (var target in Dm.each<mob_living_carbon_human>(GLOB.alive_mob_list))
        {
            if (isspaceturf(target.loc) || ((datum_species)target.dna.species).outfit_important_for_life != null || (Dm.truthy(ruins_spaceworthiness) && !Dm.truthy(is_station_level(target.z))))
                continue;
            if (Dm.truthy(ruins_wizard_loadout) && Dm.truthy(target.mind?.has_antag_datum(typeof(datum_antagonist_wizard))))
                continue;
            if (item_set == "catgirls2015")
                target.gender = FEMALE;
            foreach (Type item_to_equip in Dm.each<Type>(loadout))
            {
                var new_item = (obj_item)Dm.@new(item_to_equip);
                object slot = new_item is obj_item_clothing clothing ? clothing.slot_flags : ITEM_SLOT_HANDS;
                await target.dropItemToGround(target.get_item_by_slot(slot) as obj_item, TRUE);
                await target.equip_to_slot_or_del(new_item, slot, indirect_action: TRUE);
                ADD_TRAIT(new_item, TRAIT_NODROP, CURSED_ITEM_TRAIT(new_item));
                new_item.item_flags = Dm.num(Dm.bitor(new_item.item_flags, DROPDEL));
                new_item.name = I18n.T("cursed ") + new_item.name;
            }
            victims.Add(target);
        }
        foreach (var victim in Dm.each<mob_living_carbon_human>(victims))
            await do_smoke(0, victim, victim.loc);
        return null;
    }
}
