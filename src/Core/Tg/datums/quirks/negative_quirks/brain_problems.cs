// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/brain_problems.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

/* A couple of brain tumor stats for anyone curious / looking at this quirk for balancing:
 * - It takes less 16 minute 40 seconds to die from brain death due to a brain tumor.
 * - It takes 1 minutes 40 seconds to take 10% (20 organ damage) brain damage.
 * - 5u mannitol will heal 12.5% (25 organ damage) brain damage
 */
// tg: code/datums/quirks/negative_quirks/brain_problems.dm:6
public partial class datum_quirk_item_quirk_brainproblems : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/brain_problems.dm:23
    public override async DmTask add_unique(client client_source = null)
    {
        await give_item_to_holder(
            medicine_to_get,
            Dm.list(
                LOCATION_LPOCKET,
                LOCATION_RPOCKET,
                LOCATION_BACKPACK,
                LOCATION_HANDS),
            flavour_text: I18n.T("These will keep you alive until you can secure a supply of medication. Don't rely on them too much!"),
            notify_player: TRUE);
    }

    // tg: code/datums/quirks/negative_quirks/brain_problems.dm:36
    public override object is_species_appropriate(object mob_species = null)
    {
        if (ispath(mob_species, typeof(datum_species_dullahan)))
            return FALSE;
        return base.is_species_appropriate(mob_species);
    }

    // tg: code/datums/quirks/negative_quirks/brain_problems.dm:41
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        Waiting.NoSleep(quirk_holder.adjust_organ_loss(ORGAN_SLOT_BRAIN, degradation_speed * Dm.num(seconds_per_tick)));
        return null;
    }
}
