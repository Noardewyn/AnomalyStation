// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/message_bottles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the messages in bottles. A bottle tossed in the sea, and now and then a paper or a photo made this round, is
// written to data/message_bottles.json; a message in a bottle spawner (a fishing catch, a beach ruin) takes one out of it.
public partial class datum_controller_subsystem_persistence
{
    ///This proc is used to save photos, papers and cash stored inside a bottle when tossed into the ocean.
    // tg: code/controllers/subsystem/persistence/message_bottles.dm:2
    public virtual void save_message_bottle(obj_item message = null, Type bottle_type = null)
    {
        bottle_type ??= typeof(obj_item_reagent_containers_cup_glass_bottle);
        if (message_bottles_database == null)
            message_bottles_database = Dm.@new<datum_json_database>("data/message_bottles.json");

        DmList data = Dm.list();
        data["bottle_type"] = text2path(Dm.str(bottle_type));
        if (message is obj_item_paper paper)
        {
            if (!Dm.truthy(length(paper.raw_text_inputs)) && !Dm.truthy(length(paper.raw_stamp_data)) && !Dm.truthy(length(paper.raw_field_input_data)))
                return;
            data["paper"] = paper.convert_to_data();
        }
        else if (message is obj_item_photo photo)
        {
            if (!Dm.truthy(photo.picture?.id))
                return;
            data["photo_id"] = photo.picture.id;
        }
        else if (message is obj_item_stack_spacecash cash)
        {
            data["cash"] = text2path(Dm.str(cash.type));
            data["amount"] = cash.amount;
        }
        message_bottles_index++;
        message_bottles_database.set_key(Dm.text("message-[]-[]", GLOB.round_id, message_bottles_index), data);
    }

    // tg: code/controllers/subsystem/persistence/message_bottles.dm:25
    public virtual async DmTask<object> load_message_bottle(atom loc = null)
    {
        if (message_bottles_database == null)
            message_bottles_database = Dm.@new<datum_json_database>("data/message_bottles.json");

        var data = message_bottles_database.pick_and_take_key() as DmList;
        if (!Dm.truthy(data))
        {
            var empty = await Dm.new_async<obj_item_reagent_containers_cup_glass_bottle>(loc);
            return empty;
        }

        Type bottle_type = text2path(Dm.str(data["bottle_type"])) ?? typeof(obj_item_reagent_containers_cup_glass_bottle);
        var bottle = await Dm.new_async(bottle_type, loc) as obj_item_reagent_containers_cup_glass_bottle;
        var holder = (datum_reagents)bottle.reagents;
        await holder.remove_all(holder.maximum_volume);
        if (Dm.truthy(data["photo_id"]))
        {
            obj_item_photo_old photo = load_photo_from_disk(data["photo_id"], bottle);
            bottle.message_in_a_bottle = photo;
        }
        else if (Dm.truthy(data["cash"]))
        {
            Type cash_type = text2path(Dm.str(data["cash"])) ?? typeof(obj_item_stack_spacecash_c10);
            var cash = await Dm.new_async(cash_type, bottle, data["amount"]) as obj_item_stack_spacecash;
            bottle.message_in_a_bottle = cash;
        }
        else if (Dm.truthy(data["paper"]))
        {
            var paper = await Dm.new_async<obj_item_paper>(bottle);
            await paper.write_from_data(data["paper"] as DmList);
            bottle.message_in_a_bottle = paper;
        }

        await bottle.update_icon(UPDATE_OVERLAYS);
        return null;
    }

    // tg: code/controllers/subsystem/persistence/message_bottles.dm:51
    public virtual void save_queued_message_bottles()
    {
        foreach (obj_item item in Dm.each<obj_item>(queued_message_bottles))
            save_message_bottle(item);
        queued_message_bottles = null;
    }
}
