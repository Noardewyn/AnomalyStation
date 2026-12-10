// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/fluoride_stare.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/fluoride_stare.dm:1
public partial class datum_quirk_item_quirk_fluoride_stare : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/fluoride_stare.dm:12
    public override object is_species_appropriate(object mob_species = null)
    {
        if (ispath(mob_species, typeof(datum_species_dullahan)))
            return FALSE;
        return base.is_species_appropriate(mob_species);
    }

    // tg: code/datums/quirks/negative_quirks/fluoride_stare.dm:17
    public override async DmTask add_unique(client client_source = null)
    {
        var saline = Dm.@new<obj_item_reagent_containers_cup_bottle_salglu_solution>(get_turf(quirk_holder));
        await give_item_to_holder(saline, Dm.list(
            LOCATION_LPOCKET,
            LOCATION_RPOCKET,
            LOCATION_BACKPACK,
            LOCATION_HANDS));
        var dropper = Dm.@new<obj_item_reagent_containers_dropper>(get_turf(quirk_holder));
        await give_item_to_holder(dropper, Dm.list(
            LOCATION_LPOCKET,
            LOCATION_RPOCKET,
            LOCATION_BACKPACK,
            LOCATION_HANDS));
    }

    // tg: code/datums/quirks/negative_quirks/fluoride_stare.dm:32
    public override async DmTask add(client client_source = null)
    {
        ADD_TRAIT(quirk_holder, TRAIT_NO_EYELIDS, QUIRK_TRAIT);
        await quirk_holder.AddComponent(typeof(datum_component_manual_blinking), 0.5f, 3 * MINUTES, 30 * SECONDS, FALSE);
    }

    // tg: code/datums/quirks/negative_quirks/fluoride_stare.dm:36
    public override DmTask remove(params object[] __extra)
    {
        REMOVE_TRAIT(quirk_holder, TRAIT_NO_EYELIDS, QUIRK_TRAIT);
        if (!HAS_TRAIT(quirk_holder, TRAIT_NO_EYELIDS))
            qdel(quirk_holder.GetComponent(typeof(datum_component_manual_blinking)));
        return DmTask.CompletedTask;
    }
}
