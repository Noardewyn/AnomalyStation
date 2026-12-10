// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/friendly.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/friendly.dm:1
public partial class datum_quirk_friendly : datum_quirk
{
    // tg: code/datums/quirks/positive_quirks/friendly.dm:12
    public override async DmTask add_unique(client client_source = null)
    {
        var human_quirkholder = quirk_holder as mob_living_carbon_human;
        var holder_heart = human_quirkholder.get_organ_slot(ORGAN_SLOT_HEART) as obj_item_organ_heart;
        var heart_reagents = holder_heart?.reagents as datum_reagents;
        if (holder_heart == null || heart_reagents == null)
            return;
        heart_reagents.maximum_volume = 20;
        // We have a bigger heart full of love!
        await heart_reagents.add_reagent(typeof(datum_reagent_love), 2.5f);
        // Like, physically bigger.
        await heart_reagents.add_reagent(typeof(datum_reagent_consumable_nutriment_organ_tissue), 5);
        holder_heart.transform = (holder_heart.transform as matrix).Scale(1.5f);
        holder_heart.beat_noise += I18n.T(". It radiates loving warmth"); // wuv is a detectable diagnostic quality
    }
}
