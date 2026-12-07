// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/spellbook_entries/assistance.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/assistance.dm:37
public partial class datum_spellbook_entry_item_soulstones : datum_spellbook_entry_item
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/assistance.dm:44
    public override async DmTask try_equip_item(mob_living_carbon_human user, obj_item to_equip)
    {
        var equipped = await user.equip_to_slot_if_possible(to_equip, ITEM_SLOT_BELT, disable_warning: TRUE);
        to_chat(user, span_notice(I18n.T("\\A [] has been summoned [].", to_equip.name, Dm.truthy(equipped) ? I18n.T("on your waist") : I18n.T("at your feet"))));
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/assistance.dm:48
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var result = await base.buy_spell(user, book, log_buy);
        if (Dm.truthy(result))
            await Dm.@new<datum_action_cooldown_spell_conjure_construct>((datum)user.mind ?? user).Grant(user);
        return result;
    }
}
