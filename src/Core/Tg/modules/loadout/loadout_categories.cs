// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/loadout_categories.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated (D111).

/**
 * # Loadout categories
 *
 * Loadout categories are singletons used to group loadout items together in the loadout screen.
 */
// tg: code/modules/loadout/loadout_categories.dm:6
public partial class datum_loadout_category : datum
{
    // tg: code/modules/loadout/loadout_categories.dm:20
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        associated_items = get_items();
        foreach (datum_loadout_item item in Dm.each<datum_loadout_item>(associated_items))
        {
            if (Dm.truthy(GLOB.all_loadout_datums[item.item_path]))
                stack_trace(Dm.text("Loadout datum collision - [] is shared between multiple loadout datums.", item.item_path), "code/modules/loadout/loadout_categories.dm", 25);
            GLOB.all_loadout_datums[item.item_path] = item;
        }
    }

    // tg: code/modules/loadout/loadout_categories.dm:28
    public override object Destroy(float? force = null)
    {
        if (!Dm.truthy(force))
        {
            stack_trace(Dm.text("QDEL called on loadout category []. This shouldn't ever happen. (Use FORCE if necessary.)", type), "code/modules/loadout/loadout_categories.dm", 30);
            return QDEL_HINT_LETMELIVE;
        }

        associated_items.Cut();
        return base.Destroy(force);
    }

    /// Return a list of all /datum/loadout_items in this category.
    // tg: code/modules/loadout/loadout_categories.dm:37
    public virtual DmList get_items()
    {
        DmList all_items = Dm.list();
        foreach (Type found_type in Dm.each<Type>(typesof(type_to_generate)))
        {
            if (found_type == Dm.initial(found_type, (datum p) => p.abstract_type))
                continue;

            if (!ispath(Dm.initial(found_type, (datum_loadout_item p) => p.item_path), typeof(obj_item)))
            {
                stack_trace(Dm.text("Loadout get_items(): Attempted to instantiate a loadout item ([]) with an invalid or null typepath! (got path: [])", found_type, Dm.initial(found_type, (datum_loadout_item p) => p.item_path)), "code/modules/loadout/loadout_categories.dm", 44);
                continue;
            }

            var spawned_type = Dm.@new(found_type, this) as datum_loadout_item;
            all_items.Add(spawned_type);
        }

        return all_items;
    }

    /// Returns a list of all /datum/loadout_items in this category, formatted for UI use. Only ran once.
    // tg: code/modules/loadout/loadout_categories.dm:53
    public virtual DmList items_to_ui_data()
    {
        if (!Dm.truthy(Dm.length(associated_items)))
            return Dm.list();

        DmList formatted_list = Dm.list();

        foreach (datum_loadout_item item in Dm.each<datum_loadout_item>(associated_items))
        {
            if (Dm.truthy(item.is_disabled()))
                continue;

            DmList item_data = item.to_ui_data();
            UNTYPED_LIST_ADD(ref formatted_list, item_data);
        }

        sortTim(formatted_list, "/proc/" + nameof(cmp_assoc_list_name)); // Alphabetizing
        return formatted_list;
    }

    /**
     * Handles what happens when two items of this category are selected at once
     *
     * Return TRUE if it's okay to continue with adding the incoming item,
     * or return FALSE to stop the new item from being added
     */
    // tg: code/modules/loadout/loadout_categories.dm:75
    public virtual object handle_duplicate_entires(
        datum_preference_middleware_loadout manager = null,
        datum_loadout_item conflicting_item = null,
        datum_loadout_item added_item = null,
        DmList all_loadout_items = null)
    {
        manager.deselect_item(conflicting_item);
        return TRUE;
    }
}
