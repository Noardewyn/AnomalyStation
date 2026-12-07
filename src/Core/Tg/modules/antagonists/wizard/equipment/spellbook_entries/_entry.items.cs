// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:206
public partial class datum_spellbook_entry_item : datum_spellbook_entry
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:212
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var item = (obj_item)Dm.@new(item_path, user.loc);
        if (Dm.truthy(log_buy ?? TRUE))
        {
            log_spellbook(Dm.text("[] bought [] for [] points", key_name(user), this, cost));
            SSblackbox.record_feedback("tally", "wizard_spell_learned", 1, name);
            log_purchase(user.key);
        }
        ADD_TRAIT(item, TRAIT_CONTRABAND, INNATE_TRAIT);
        foreach (var contained in Dm.each<obj>(item.contents))
            ADD_TRAIT(contained, TRAIT_CONTRABAND, INNATE_TRAIT);
        await try_equip_item(user, item);
        return item;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:227
    public virtual async DmTask try_equip_item(mob_living_carbon_human user, obj_item to_equip)
    {
        var was_put_in_hands = await user.put_in_hands(to_equip);
        to_chat(user, span_notice(I18n.T("\\A [] has been summoned [].", to_equip.name,
            Dm.truthy(was_put_in_hands) ? I18n.T("in your hands") : I18n.T("at your feet"))));
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:231
    [DmParams("user", "book", "refunding_item")]
    public override object can_refund(mob_living_carbon_human user = null, obj_item_spellbook book = null, params object[] __extra)
    {
        obj_item refunding_item = Dm.arg<obj_item>(__extra, 0);
        if (HAS_TRAIT(user, TRAIT_SPELLS_LOTTERY))
        {
            to_chat(user, span_notice(I18n.T("No refund.")));
            return FALSE;
        }
        if (!Dm.truthy(book.refunds_allowed)) // We're not doing a check for refundable here because they're not refundable in-book.
            return FALSE;
        if (refunding_item.GetType() != item_path)
            return FALSE;
        return TRUE;
    }
}

public partial class datum_spellbook_entry : datum
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:124
    public virtual void log_purchase(object key)
    {
        if (GLOB.wizard_spellbook_purchases_by_key[key] is not DmList purchases)
        {
            purchases = Dm.list();
            GLOB.wizard_spellbook_purchases_by_key[key] = purchases;
        }
        foreach (var log in Dm.each<DmList>(purchases))
        {
            if (!Dm.eq(log[LOG_SPELL_TYPE], GetType()))
                continue;
            log[LOG_SPELL_AMOUNT] = Dm.num(log[LOG_SPELL_AMOUNT]) + 1;
            return;
        }
        purchases.Add(Dm.list(Dm.list(Dm.kv(LOG_SPELL_TYPE, GetType()), Dm.kv(LOG_SPELL_AMOUNT, 1))));
    }
}
