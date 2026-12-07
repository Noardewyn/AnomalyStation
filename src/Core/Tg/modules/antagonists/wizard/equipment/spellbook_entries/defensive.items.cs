// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/spellbook_entries/defensive.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/defensive.dm:117
public partial class datum_spellbook_entry_item_wands : datum_spellbook_entry_item
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/defensive.dm:125
    public override async DmTask try_equip_item(mob_living_carbon_human user, obj_item to_equip)
    {
        if (user.belt is not obj_item_storage_belt_wands)
        {
            var equipped = await user.equip_to_slot_if_possible(to_equip, ITEM_SLOT_BELT, disable_warning: TRUE);
            to_chat(user, span_notice(I18n.T("\\A [] has been summoned [].", to_equip.name, Dm.truthy(equipped) ? I18n.T("on your waist") : I18n.T("at your feet"))));
            return;
        }
        var bandolier = Dm.@new<obj_item_storage_belt_wand_bandolier>(user.drop_location());
        foreach (var wand in Dm.each<obj_item>(to_equip.atom_storage.real_location.contents.Copy()))
            bandolier.atom_storage.attempt_insert(wand, user, messages: FALSE);
        qdel(to_equip);
        var worn = await user.equip_to_slot_if_possible(bandolier, ITEM_SLOT_SUITSTORE, disable_warning: TRUE);
        to_chat(user, span_notice(I18n.T("\\A [] has been summoned [].", bandolier.name, Dm.truthy(worn) ? I18n.T("across your chest") : I18n.T("at your feet"))));
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/defensive.dm:151
public partial class datum_spellbook_entry_item_armor : datum_spellbook_entry_item
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/defensive.dm:159
    public override async DmTask try_equip_item(mob_living_carbon_human user, obj_item to_equip)
    {
        var mod = (obj_item_mod_control)to_equip;
        var storage = Dm.locate_type(typeof(obj_item_mod_module_storage), mod.modules) as obj_item_mod_module_storage;
        if (user.back is obj_item back)
        {
            if (!Dm.truthy(await user.dropItemToGround(back)))
                return;
            foreach (var item in Dm.each<obj_item>(back.contents.Copy()))
                await item.forceMove(storage);
        }
        if (!Dm.truthy(await user.equip_to_slot_if_possible(mod, mod.slot_flags, qdel_on_fail: FALSE, disable_warning: TRUE)))
            return;
        if (!Dm.truthy(await user.dropItemToGround(user.wear_suit)) || !Dm.truthy(await user.dropItemToGround(user.head)))
            return;
        await mod.quick_activation();
        var lock_module = (obj_item_mod_module_eradication_lock)Dm.locate_type(typeof(obj_item_mod_module_eradication_lock), mod.modules);
        await lock_module.used();
    }
}
