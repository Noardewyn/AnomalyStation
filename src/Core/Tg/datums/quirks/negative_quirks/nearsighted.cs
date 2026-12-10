// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/nearsighted.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/nearsighted.dm:1
public partial class datum_quirk_item_quirk_nearsighted : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/nearsighted.dm:17
    public override object is_species_appropriate(object mob_species = null)
    {
        if (ispath(mob_species, typeof(datum_species_dullahan)))
            return FALSE;
        return base.is_species_appropriate(mob_species);
    }

    // tg: code/datums/quirks/negative_quirks/nearsighted.dm:22
    public override async DmTask add_unique(client client_source = null)
    {
        object glasses_name = client_source?.prefs.read_preference(typeof(datum_preference_choiced_glasses));
        if (!Dm.truthy(glasses_name))
            glasses_name = "Regular";
        glasses_name = Equals(glasses_name, "Random") ? pick(GLOB.nearsighted_glasses) : glasses_name;
        var glasses_type = GLOB.nearsighted_glasses[glasses_name];
        await give_item_to_holder(glasses_type, Dm.list(
            LOCATION_EYES,
            LOCATION_BACKPACK,
            LOCATION_HANDS));
    }

    // tg: code/datums/quirks/negative_quirks/nearsighted.dm:33
    public override async DmTask add(client client_source = null)
    {
        await quirk_holder.become_nearsighted(QUIRK_TRAIT);
    }

    // tg: code/datums/quirks/negative_quirks/nearsighted.dm:36
    public override DmTask remove(params object[] __extra)
    {
        quirk_holder.cure_nearsighted(QUIRK_TRAIT);
        return DmTask.CompletedTask;
    }
}
