// Translated from tgstation (snapshot 1d99bd7f): code/modules/procedural_mapping/mapGeneratorModules/nature.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the modules of the nature test generator. Their lists are generated (D111); the bushes' list is built when the module is made.

//Random assortment of bushes
// tg: code/modules/procedural_mapping/mapGeneratorModules/nature.dm:14
public partial class datum_map_generator_module_rand_bushes : datum_map_generator_module
{
    // tg: code/modules/procedural_mapping/mapGeneratorModules/nature.dm:17
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        spawnableAtoms = Dm.sub(typesof(typeof(obj_structure_flora_bush)), typesof(typeof(obj_structure_flora_bush_snow))) as DmList;
        foreach (object i in Dm.each(spawnableAtoms).ToList())
            spawnableAtoms[i] = 20;
    }
}
