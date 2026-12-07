// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/wizard_spellbook.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class obj_item_spellbook
{
    /// Purchases a semi-random wizard loadout for [wizard]
    /// If passed a number [bonus_to_give], the wizard is given additional uses on their spellbook, used in randomization.
    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:288
    public virtual async DmTask semirandomize(mob_living_carbon_human wizard = null, float? bonus_to_give = null)
    {
        bonus_to_give ??= 0;
        var needed_cats = Dm.list("Offensive", "Mobility");
        var shuffled_entries = (DmList)shuffle(entries);
        for (var i = 1; i <= 2; i++)
        {
            foreach (var entry in Dm.each<datum_spellbook_entry>(shuffled_entries))
            {
                if (!Dm.@in(entry.category, needed_cats))
                    continue;
                if (!Dm.truthy(await purchase_entry(entry, wizard)))
                    continue;
                needed_cats.Remove(entry.category); //so the next loop doesn't find another offense spell
                break;
            }
        }

        refunds_allowed = FALSE;
        //we have given two specific category spells to the wizard. the rest are completely random!
        await randomize(wizard, bonus_to_give: bonus_to_give);
    }

    /// Purchases a fully random wizard loadout for [wizard], with a point bonus [bonus_to_give].
    /// If passed a number [bonus_to_give], the wizard is given additional uses on their spellbook, used in randomization.
    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:306
    public virtual async DmTask randomize(mob_living_carbon_human wizard = null, float? bonus_to_give = null)
    {
        bonus_to_give ??= 0;
        var entries_copy = entries.Copy();
        uses += Dm.num(bonus_to_give);
        while (uses > 0 && length(entries_copy) > 0)
        {
            // DEVIATION(DV1011): tg picks again after every failed purchase and can retry forever when no remaining
            // entry can be bought. Each pass tries every remaining entry once in random order; a pass that buys
            // nothing ends the loadout with the unspent points left in the book.
            var candidates = entries_copy.Copy();
            datum_spellbook_entry bought = null;
            while (candidates.len > 0 && bought == null)
            {
                var entry = (datum_spellbook_entry)pick_n_take(candidates);
                if (Dm.truthy(await purchase_entry(entry, wizard)))
                    bought = entry;
            }
            if (bought == null)
                break;
            entries_copy.Remove(bought);
        }

        refunds_allowed = FALSE;
    }
}
