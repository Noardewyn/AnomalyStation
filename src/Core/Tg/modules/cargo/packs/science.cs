// Translated from tgstation (snapshot 1d99bd7f): code/modules/cargo/packs/science.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The raw anomaly cores' packs, one generated for each kind of core. The var blocks are generated (D111).

// Dummy type used in generating anomaly core supply packs, not actually orderable
// tg: code/modules/cargo/packs/science.dm:23
public partial class datum_supply_pack_science_raw_anomaly : datum_supply_pack_science
{
    // tg: code/modules/cargo/packs/science.dm:29
    public override DmList generate_supply_packs()
    {
        if (Dm.truthy(Dm.length(contains)))
            return null; // having contents indicates this is a generated pack so it doesn't need to generate more

        DmList anomaly_packs = Dm.list();
        foreach (Type raw_core in Dm.each_cast<Type>(Dm.sub(subtypesof(typeof(obj_item_raw_anomaly_core)), typeof(obj_item_raw_anomaly_core_random))))
        {
            var pack = Dm.@new<datum_supply_pack_science_raw_anomaly>();
            pack.name = full_capitalize(Dm.initial(raw_core, (obj_item_raw_anomaly_core p) => p.name)) as string;
            pack.id = Dm.text("[]/[]", GetType(), raw_core);
            // raw_core::anomaly_type::anomaly_type::name: the refined core the raw one makes, the anomaly that core comes from, its name
            Type refined_core = Dm.initial(raw_core, (obj_item_raw_anomaly_core p) => p.anomaly_type);
            object anomaly_name = null;
            if (refined_core != null)
            {
                Type anomaly = Dm.initial(refined_core, (obj_item_assembly_signaler_anomaly p) => p.anomaly_type);
                if (anomaly != null)
                    anomaly_name = Dm.initial(anomaly, (atom p) => p.name);
            }
            pack.desc = Dm.text("Contains the raw core of \\a [], ready to be implosion-compressed into a powerful artifact.", Dm.truthy(anomaly_name) ? anomaly_name : "anomaly");
            pack.contains = Dm.list(raw_core);
            pack.crate_name = LOWER_TEXT(pack.name);
            Dm.append(ref anomaly_packs, pack);
        }
        return anomaly_packs;
    }
}
