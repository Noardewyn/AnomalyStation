// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/wizard_spellbook.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:1
public partial class obj_item_spellbook
{
    public override DmTask<object> item_interaction(mob_living user = null, obj_item tool = null,
        DmList modifiers = null, params object[] __extra)
    {
        Type entry_type;
        string message;
        switch (tool)
        {
            case obj_item_antag_spawner_contract contract:
                if (Dm.truthy(contract.used))
                {
                    to_chat(user, span_warning(I18n.T("The contract has been used, you can't get your points back now!")));
                    return DmTask<object>.FromResult(ITEM_INTERACT_BLOCKING);
                }
                entry_type = typeof(datum_spellbook_entry_item_contract);
                message = I18n.T("You feed the contract back into the spellbook, refunding your points.");
                break;
            case obj_item_antag_spawner_slaughter_demon_laughter:
                entry_type = typeof(datum_spellbook_entry_item_hugbottle);
                message = I18n.T("On second thought, maybe summoning a demon isn't a funny idea. You refund your points.");
                break;
            case obj_item_antag_spawner_slaughter_demon:
                entry_type = typeof(datum_spellbook_entry_item_bloodbottle);
                message = I18n.T("On second thought, maybe summoning a demon is a bad idea. You refund your points.");
                break;
            default:
                return DmTask<object>.FromResult(NONE);
        }
        if (Dm.locate_type(entry_type, entries) is not datum_spellbook_entry_item entry)
        {
            to_chat(user, span_warning(I18n.T("[] doesn't seem to want to refund [].", this, tool)));
            return DmTask<object>.FromResult(ITEM_INTERACT_BLOCKING);
        }
        if (!Dm.truthy(entry.can_refund(user as mob_living_carbon_human, this, tool)))
        {
            to_chat(user, span_warning(I18n.T("You can't refund [].", this)));
            return DmTask<object>.FromResult(ITEM_INTERACT_BLOCKING);
        }
        to_chat(user, span_notice(message));
        uses += entry.cost;
        entry.times--;
        qdel(tool);
        return DmTask<object>.FromResult(ITEM_INTERACT_SUCCESS);
    }
}
