// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class datum_spellbook_entry_perks_gamble
{
    // DEVIATION(DV1009): Capture the teaching catalog and draw fresh rewards for each recipient.
    private DmList teaching_perks;

    internal bool CaptureTeachingPerks(obj_item_spellbook book)
    {
        teaching_perks = Dm.list();
        foreach (var entry in Dm.each<datum_spellbook_entry_perks>(book.entries))
            if (entry is not datum_spellbook_entry_perks_gamble && Dm.truthy(entry.can_be_purchased()))
                teaching_perks.Add(Dm.@new(entry.type));
        return teaching_perks.len > 0;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:85
    private async DmTask<object> DrawPerks(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var dot = await base.buy_spell(user, book, log_buy);
        var check_perks = user.mind.has_antag_datum(typeof(datum_antagonist_wizard)) as datum_antagonist_wizard;
        // DEVIATION(DV1009): every compatible, unowned perk type is a candidate, not only the book's first two.
        var candidates = Dm.list();
        foreach (var entry in Dm.each<datum_spellbook_entry_perks>(book?.entries ?? teaching_perks))
        {
            if (istype(entry, GetType()) || !Dm.truthy(entry.can_be_purchased()) || Dm.@in(entry.type, candidates)
                || (check_perks != null && Dm.truthy(is_type_in_list(entry, check_perks.perks))))
                continue;
            if (Dm.each<datum_action>(user.actions).Any(action => Dm.truthy(is_type_in_typecache(action, entry.no_coexistence_typecache))))
                continue;
            candidates.Add(entry.type);
        }
        if (candidates.len < 1)
        {
            if (book != null)
                to_chat(user, span_warning(I18n.T("Gamble cannot give 2 perks, so points are returned")));
            return FALSE;
        }
        // DEVIATION(DV1009): sample the eligible pool without replacement; a taught Gamble has no book and grants fresh entries.
        for (var i = 0; i < 2 && candidates.len > 0; i++)
        {
            var reward_type = (Type)pick(candidates);
            candidates.Remove(reward_type);
            var perks_ready = book != null ? (datum_spellbook_entry_perks)Dm.locate_type(reward_type, book.entries)
                : (datum_spellbook_entry_perks)Dm.@new(reward_type);
            await perks_ready.buy_spell(user, book, log_buy);
        }
        return dot;
    }
}
