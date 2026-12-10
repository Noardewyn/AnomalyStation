// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/recipes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the round's randomized reactions are written to data/RandomizedChemRecipes.json at its end;
// build_chemical_reactions_lists (reagents.dm:99) reads them back, so a recipe stays the same until it expires
// (persistence_period days) and the old recipe papers keep telling the truth.
public partial class datum_controller_subsystem_persistence
{
    ///Saves all randomized recipes.
    // tg: code/controllers/subsystem/persistence/recipes.dm:2
    public virtual void save_randomized_recipes()
    {
        DmFileRef json_file = Dm.file("data/RandomizedChemRecipes.json");
        DmList file_data = Dm.list();

        //asert globchems done
        foreach (object randomized_type in Dm.each(subtypesof(typeof(datum_chemical_reaction_randomized))))
        {
            var R = GLOB.chemical_reactions_list?[randomized_type] as datum_chemical_reaction_randomized;
            if (R == null)
                continue;
            file_data[Dm.text("[]", R.type)] = Dm.list(
                Dm.kv("timestamp", R.created),
                Dm.kv("required_reagents", R.required_reagents),
                Dm.kv("required_catalysts", R.required_catalysts),
                Dm.kv("is_cold_recipe", R.is_cold_recipe),
                Dm.kv("required_temp", R.required_temp),
                Dm.kv("optimal_temp", R.optimal_temp),
                Dm.kv("overheat_temp", R.overheat_temp),
                Dm.kv("thermic_constant", R.thermic_constant),
                Dm.kv("optimal_ph_min", R.optimal_ph_min),
                Dm.kv("optimal_ph_max", R.optimal_ph_max),
                Dm.kv("determin_ph_range", R.determin_ph_range),
                Dm.kv("H_ion_release", R.H_ion_release),
                Dm.kv("purity_min", R.purity_min),
                Dm.kv("required_container", R.required_container)
            );
        }

        fdel(json_file);
        Dm.output_to(json_file, Dm.json_encode(file_data));
    }
}
