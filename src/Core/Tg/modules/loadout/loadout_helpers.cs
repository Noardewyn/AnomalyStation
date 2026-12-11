// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/loadout_helpers.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

public partial class mob_living_carbon_human : mob_living_carbon
{
    /**
     * Equips this mob with a given outfit and loadout items as per the passed preferences.
     *
     * Loadout items override the pre-existing item in the corresponding slot of the job outfit.
     * Some job items are preserved after being overridden - belt items, ear items, and glasses.
     * The rest of the slots, the items are overridden completely and deleted.
     *
     * Species with special outfits are snowflaked to have loadout items placed in their bags instead of overriding the outfit.
     *
     * * outfit - the job outfit we're equipping
     * * preference_source - the preferences to draw loadout items from.
     * * visuals_only - whether we call special equipped procs, or if we just look like we equipped it
     */
    // tg: code/modules/loadout/loadout_helpers.dm:14
    public virtual async DmTask<object> equip_outfit_and_loadout(object outfit = null, datum_preferences preference_source = null, float? visuals_only = null)
    {
        outfit ??= typeof(datum_outfit);
        visuals_only ??= FALSE;
        if (preference_source == null)
            return await equipOutfit(outfit, visuals_only);

        datum_outfit equipped_outfit;
        if (ispath(outfit, typeof(datum_outfit)))
            equipped_outfit = Dm.@new((Type)outfit) as datum_outfit;
        else if (outfit is datum_outfit given)
            equipped_outfit = given;
        else
            throw Dm.CRASH(Dm.text("Invalid outfit passed to equip_outfit_and_loadout ([])", outfit), "code/modules/loadout/loadout_helpers.dm", 28);

        DmList item_details = preference_source.read_preference(typeof(datum_preference_loadout)) as DmList;
        DmList loadout_datums = loadout_list_to_datums(item_details);
        // Slap our things into the outfit given
        foreach (datum_loadout_item item in Dm.each<datum_loadout_item>(loadout_datums))
        {
            if (!Dm.truthy(item.is_equippable(this, (item_details?[item.item_path] as DmList) ?? Dm.list())))
            {
                loadout_datums.Remove(item);
                continue;
            }

            item.insert_path_into_outfit(equipped_outfit, this, visuals_only);
        }
        // Equip the outfit loadout items included
        if (!Dm.truthy(await equipped_outfit.equip(this, visuals_only)))
            return FALSE;
        // Handle any snowflake on_equips
        DmList new_contents = get_all_gear(INCLUDE_PROSTHETICS | INCLUDE_ABSTRACT | INCLUDE_ACCESSORIES) as DmList;
        object update = NONE;
        foreach (datum_loadout_item item in Dm.each<datum_loadout_item>(loadout_datums))
        {
            update = Dm.bitor(update, await item.on_equip_item(
                equipped_item: Dm.locate_type(item.item_path, new_contents) as obj_item,
                item_details: (item_details?[item.item_path] as DmList) ?? Dm.list(),
                equipper: this,
                outfit: equipped_outfit,
                visuals_only: visuals_only));
        }
        if (Dm.truthy(update))
            await update_clothing(update);

        return TRUE;
    }
}

public static partial class GlobalProcs
{
    /**
     * Takes a list of paths (such as a loadout list)
     * and returns a list of their singleton loadout item datums
     *
     * loadout_list - the list being checked
     *
     * Returns a list of singleton datums
     */
    // tg: code/modules/loadout/loadout_helpers.dm:66
    public static DmList loadout_list_to_datums(DmList loadout_list = null)
    {
        DmList datums = Dm.list();

        if (!Dm.truthy(Dm.length(GLOB.all_loadout_datums)))
            throw Dm.CRASH("No loadout datums in the global loadout list!", "code/modules/loadout/loadout_helpers.dm", 70);

        foreach (object path in Dm.each(loadout_list))
        {
            object actual_datum = GLOB.all_loadout_datums[path];
            if (actual_datum is not datum_loadout_item)
            {
                stack_trace(Dm.text("Could not find ([]) loadout item in the global list of loadout datums!", path), "code/modules/loadout/loadout_helpers.dm", 76);
                continue;
            }

            datums.Add(actual_datum);
        }

        return datums;
    }
}
