// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/loadout_preference.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated (D111).

// Loadout preference is an assoc list [item_path] = [loadout item information list]
//
// it may look something like
// - list(/obj/item/glasses = list())
// or
// - list(/obj/item/plush/lizard = list("name" = "Tests-The-Loadout", "color" = "#FF0000"))
// tg: code/modules/loadout/loadout_preference.dm:1
public partial class datum_preference_loadout : datum_preference
{
    // Loadouts are applied with job equip code.
    // tg: code/modules/loadout/loadout_preference.dm:14
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }

    // Sanitize on load to ensure no invalid paths from older saves get in
    // tg: code/modules/loadout/loadout_preference.dm:18
    public override object deserialize(object input = null, datum_preferences preferences = null)
    {
        return sanitize_loadout_list(input as DmList, preferences.parent?.mob);
    }

    // Default value is null - the loadout list is a lazylist
    // tg: code/modules/loadout/loadout_preference.dm:22
    public override object create_default_value()
    {
        return null;
    }

    // tg: code/modules/loadout/loadout_preference.dm:25
    public override object is_valid(object value = null, datum_preferences preferences = null)
    {
        return value == null || islist(value) ? TRUE : FALSE;
    }

    /**
     * Removes all invalid paths from loadout lists.
     * This is a general sanitization for preference loading.
     *
     * Returns a list, or null if empty
     */
    // tg: code/modules/loadout/loadout_preference.dm:34
    public virtual DmList sanitize_loadout_list(DmList passed_list = null, mob optional_loadout_owner = null)
    {
        DmList sanitized_list = null;
        foreach (object path in Dm.each(passed_list))
        {
            // Loading from json has each path in the list as a string that we need to convert back to typepath
            Type real_path = istext(path) ? text2path(Dm.str(path)) : path as Type;
            if (!ispath(real_path, typeof(obj_item)))
            {
                if (optional_loadout_owner != null)
                    to_chat(optional_loadout_owner, span_boldnotice(Dm.text("The following invalid item path was found in your character loadout: []. It has been removed, renamed, or is otherwise missing - You may want to check your loadout settings.", Dm.truthy(real_path) ? real_path : "null")));
                continue;
            }
            else if (GLOB.all_loadout_datums[real_path] is not datum_loadout_item)
            {
                if (optional_loadout_owner != null)
                    to_chat(optional_loadout_owner, span_boldnotice(Dm.text("The following invalid loadout item was found in your character loadout: []. It has been removed, renamed, or is otherwise missing - You may want to check your loadout settings.", Dm.truthy(real_path) ? real_path : "null")));
                continue;
            }

            var loadout_item = (datum_loadout_item)GLOB.all_loadout_datums[real_path];
            if (Dm.truthy(loadout_item.is_disabled()))
                continue; // this just falls off silently

            // Set into sanitize list using converted path key
            DmList data = passed_list[path] as DmList;
            data = LAZYLISTDUPLICATE(data);
            // GAGS can't render malformed colors, so fall back to the item's defaults
            object saved_colors = data?[INFO_GREYSCALE];
            if (Dm.truthy(saved_colors) && (!istext(saved_colors) || !Dm.truthy(findtext(saved_colors, GLOB.is_greyscale_colors))))
            {
                data.Remove(INFO_GREYSCALE);
                if (optional_loadout_owner != null)
                    to_chat(optional_loadout_owner, span_boldnotice(Dm.text("The saved colors for [] in your character loadout were invalid and have been reset.", loadout_item.name)));
            }
            LAZYSET(ref sanitized_list, real_path, data);
        }

        return sanitized_list;
    }
}
