// Translated from tgstation (snapshot 1d99bd7f): code/modules/modular_computers/file_system/programs/restock_tracker.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the NT Restock Tracker app, the station's vending machines that need a restock or hold credits, with its NtosRestock
// window. The var block is generated (D111).

// tg: code/modules/modular_computers/file_system/programs/restock_tracker.dm:1
public partial class datum_computer_file_program_restock_tracker : datum_computer_file_program
{
    // tg: code/modules/modular_computers/file_system/programs/restock_tracker.dm:13
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        DmList vending_list = Dm.list();
        float id_increment = 1;
        foreach (obj_machinery_vending vendor in Dm.each_cast<obj_machinery_vending>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_vending))))
        {
            if (Dm.truthy(vendor.all_products_free))
                continue;
            DmList total_legal_stock = vendor.total_stock(contrabrand: FALSE);
            if ((!Dm.truthy(total_legal_stock[2]) || Dm.num(total_legal_stock[1]) >= Dm.num(total_legal_stock[2])) && !Dm.truthy(vendor.credits_contained))
                continue;
            Dm.append(ref vending_list, Dm.list(Dm.list(
                Dm.kv("name", vendor.name),
                Dm.kv("location", get_area_name(vendor)),
                Dm.kv("credits", vendor.credits_contained),
                // a machine with credits and no stock to hold is 0 % (tg divides by zero there, a runtime that loses the window's data)
                Dm.kv("percentage", Dm.truthy(total_legal_stock[2]) ? Dm.num(total_legal_stock[1]) / Dm.num(total_legal_stock[2]) * 100 : 0),
                Dm.kv("id", id_increment))));
            id_increment++;
        }
        data["vending_list"] = vending_list;
        return data;
    }
}
