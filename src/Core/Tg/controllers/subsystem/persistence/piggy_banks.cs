// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/piggy_banks.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.
// DEVIATION(DV1170): a piggy bank's record keeps one entry per money type. tg appends one "[type]" = value pair per item and reads
// each pair back by its position (BYOND keeps an association per list entry, so two holochips are two entries); the port's lists keep
// one association per key, so two holochips would save as two copies of the last one's value. The port sums the items of a type
// into its entry instead (the credits of the holochips, the bills of a cash stack, the number of coins), and the load spawns that
// type once with the sum (a coin type: that many coins). The file stays tg's format; a tg file, with one coin per entry, loads the same.
public partial class datum_controller_subsystem_persistence
{
    ///This proc is used to initialize holochips, cash and coins inside our persistent piggy bank.
    // tg: code/controllers/subsystem/persistence/piggy_banks.dm:2
    public virtual void load_piggy_bank(obj_item_piggy_bank piggy)
    {
        if (piggy_banks_database == null)
            piggy_banks_database = Dm.@new<datum_json_database>("data/piggy_banks.json");

        var data = piggy_banks_database.get_key(piggy.persistence_id) as DmList;
        if (data == null)
            return;
        float total_value = 0;
        for (float iteration = 1, iteration__end = length(data); iteration <= iteration__end; iteration++)
        {
            Type money_path = text2path(Dm.str(data[iteration]));
            if (money_path == null) //For a reason or another, it was removed.
                continue;
            float amount = Dm.num(data[Dm.str(data[iteration])]);
            int spawns = 1;
            if (ispath(money_path, typeof(obj_item_holochip)) || ispath(money_path, typeof(obj_item_stack_spacecash)))
            {
                //the operations are identical to those of chips, but they're different items, so I'll keep them separated.
            }
            else if (ispath(money_path, typeof(obj_item_coin)))
                spawns = Math.Max(1, (int)amount); // DV1170: the entry counts the coins of its type
            else
            {
                stack_trace(Dm.text("Unsupported path found in the data of a persistent piggy bank. item: [], id:[]", money_path, piggy.persistence_id), "code/controllers/subsystem/persistence/piggy_banks.dm", 28);
                continue;
            }
            for (int n = 0; n < spawns; n++)
            {
                obj_item spawned = ispath(money_path, typeof(obj_item_coin))
                    ? Dm.@new(money_path, piggy) as obj_item
                    : Dm.@new(money_path, piggy, amount) as obj_item;
                total_value += Dm.num(spawned.get_item_credit_value());
                if (total_value >= piggy.maximum_value)
                    return;
            }
        }
    }

    ///This proc is used to save money stored inside our persistent the piggy bank for the next time it's loaded.
    // tg: code/controllers/subsystem/persistence/piggy_banks.dm:35
    public virtual void save_piggy_bank(obj_item_piggy_bank piggy)
    {
        if (piggy_banks_database == null)
            return;

        if (Dm.truthy(queued_broken_piggy_ids))
        {
            foreach (object broken_id in Dm.each(queued_broken_piggy_ids))
                piggy_banks_database.remove(broken_id);
            queued_broken_piggy_ids = null;
        }

        DmList data = Dm.list();
        foreach (obj_item item in Dm.each_cast<obj_item>(piggy.contents))
        {
            float piggy_value = 1;
            if (item is obj_item_holochip chip)
                piggy_value = Dm.num(chip.credits);
            else if (item is obj_item_stack_spacecash cash)
                piggy_value = Dm.num(cash.amount);
            else if (!(item is obj_item_coin))
                continue;
            string key = Dm.text("[]", item.type);
            data[key] = Dm.num(data[key]) + piggy_value; // DV1170: one entry per type, the sum of its items
        }
        piggy_banks_database.set_key(piggy.persistence_id, data);
    }
}
