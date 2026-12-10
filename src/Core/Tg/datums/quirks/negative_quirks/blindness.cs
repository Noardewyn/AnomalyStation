// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/blindness.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/blindness.dm:1
public partial class datum_quirk_item_quirk_blindness : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/blindness.dm:16
    public override async DmTask add_unique(client client_source = null)
    {
        var blindfold = Dm.@new<obj_item_clothing_glasses_blindfold_white>();
        await blindfold.add_atom_colour(client_source?.prefs.read_preference(typeof(datum_preference_color_blindfold_color)), FIXED_COLOUR_PRIORITY);
        blindfold.colored_before = TRUE;
        await give_item_to_holder(blindfold, Dm.list(LOCATION_EYES, LOCATION_HANDS));
    }

    // tg: code/datums/quirks/negative_quirks/blindness.dm:22
    public override object is_species_appropriate(object mob_species = null)
    {
        if (ispath(mob_species, typeof(datum_species_dullahan)))
            return FALSE;
        return base.is_species_appropriate(mob_species);
    }

    // tg: code/datums/quirks/negative_quirks/blindness.dm:27
    public override async DmTask add(client client_source = null)
    {
        await quirk_holder.become_blind(QUIRK_TRAIT);
    }

    // tg: code/datums/quirks/negative_quirks/blindness.dm:30
    public override DmTask remove(params object[] __extra)
    {
        quirk_holder.cure_blind(QUIRK_TRAIT);
        return DmTask.CompletedTask;
    }
}
