// Translated from tgstation (snapshot 1d99bd7f): code/datums/storage/subtypes/others/carpskin_bag.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the carpskin fishing bag's storage, which holds fish and fishing gear only, counts every line, hook and lure
// as one kind, and asks which one to take out with a radial. The var block is generated (D111).

// tg: code/datums/storage/subtypes/others/carpskin_bag.dm:1
public partial class datum_storage_carpskin_bag : datum_storage
{
    // tg: code/datums/storage/subtypes/others/carpskin_bag.dm:6
    [DmParams("parent", "max_slots", "max_specific_storage", "max_total_storage", "rustle_sound", "remove_rustle_sound")]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        set_holdable(Dm.list(
            typeof(obj_item_fish),
            typeof(obj_item_fishing_line),
            typeof(obj_item_fishing_hook),
            typeof(obj_item_fishing_lure),
            typeof(obj_item_fish_analyzer),
            typeof(obj_item_bait_can)
        ));
    }

    // All hooks, lines and lures are classified as one type
    // tg: code/datums/storage/subtypes/others/carpskin_bag.dm:17
    public override object process_numerical_display()
    {
        DmList toreturn = Dm.list();

        foreach (obj_item thing in Dm.each<obj_item>(real_location))
        {
            object total_amnt = 1;

            if (isstack(thing))
            {
                obj_item_stack things = thing as obj_item_stack;
                total_amnt = things.amount;
            }

            string thing_key = Dm.text("[]-[]", thing.type, thing.name);

            if (thing is obj_item_fishing_line)
                thing_key = "fishing_line";
            else if (thing is obj_item_fishing_hook)
                thing_key = "fishing_hook";
            else if (thing is obj_item_fishing_lure)
                thing_key = "fishing_lure";

            if (!Dm.truthy(toreturn[thing_key]))
                toreturn[thing_key] = Dm.@new<datum_numbered_display>(thing, total_amnt);
            else
            {
                datum_numbered_display numberdisplay = toreturn[thing_key] as datum_numbered_display;
                numberdisplay.number = Dm.add(numberdisplay.number, total_amnt);
            }
        }

        return toreturn;
    }

    /// Display a radial of all items of that "parent" type
    // tg: code/datums/storage/subtypes/others/carpskin_bag.dm:46
    public override async DmTask<object> remove_single(mob removing = null, obj_item thing = null, atom remove_to_loc = null, float? silent = null)
    {
        silent ??= FALSE;
        if (Dm.truthy(forced_pickup))
            return await base.remove_single(removing, thing, remove_to_loc, silent);

        System.Type thing_key = null;
        if (thing is obj_item_fishing_line)
            thing_key = typeof(obj_item_fishing_line);
        else if (thing is obj_item_fishing_hook)
            thing_key = typeof(obj_item_fishing_hook);
        else if (thing is obj_item_fishing_lure)
            thing_key = typeof(obj_item_fishing_lure);

        if (thing_key == null)
            return await base.remove_single(removing, thing, remove_to_loc, silent);

        DmList radial_popup = Dm.list();
        foreach (obj_item possible_item in Dm.each<obj_item>(real_location.contents))
        {
            if (istype(possible_item, thing_key))
                // Can't do .appearance because the first item has maptext of how many lures/hooks/lines we hold in total
                radial_popup[possible_item] = image(Dm.initial(possible_item, "icon"), Dm.initial(possible_item, "icon_state"));
        }

        obj_item result = await show_radial_menu(removing, parent as atom, radial_popup, tooltips: TRUE) as obj_item;

        if (result == null)
            return FALSE;

        forced_pickup = TRUE;
        await result.attempt_pickup(removing as mob_living);
        forced_pickup = FALSE;
        return FALSE;
    }
}
