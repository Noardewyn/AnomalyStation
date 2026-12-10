// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/custom_outfits.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the outfits the admins made in the outfit manager (GLOB.custom_outfits) are kept in data/custom_outfits.json,
// in the outfit's own JSON form (get_json_data, load_from: outfit.dm:408, :476).
public partial class datum_controller_subsystem_persistence
{
    ///Loads the custom outfits of every admin.
    // tg: code/controllers/subsystem/persistence/custom_outfits.dm:2
    public virtual void load_custom_outfits()
    {
        DmFileRef file = Dm.file("data/custom_outfits.json");
        if (!Dm.truthy(fexists(file)))
            return;
        string outfits_json = file2text(file);
        var outfits = Dm.json_decode(outfits_json) as DmList;
        if (!islist(outfits))
            return;

        foreach (object outfit_data in Dm.each(outfits))
        {
            if (!islist(outfit_data))
                continue;

            Type outfittype = text2path((outfit_data as DmList)["outfit_type"] as string);
            if (!ispath(outfittype, typeof(datum_outfit)))
                continue;
            var outfit = Dm.@new(outfittype) as datum_outfit;
            if (!Dm.truthy(outfit.load_from(outfit_data as DmList)))
                continue;
            Dm.append(ref GLOB.custom_outfits, outfit);
        }
    }

    ///Saves each admin's custom outfit list
    // tg: code/controllers/subsystem/persistence/custom_outfits.dm:24
    public virtual void save_custom_outfits()
    {
        DmFileRef file = Dm.file("data/custom_outfits.json");
        fdel(file);

        DmList data = Dm.list();
        foreach (datum_outfit outfit in Dm.each<datum_outfit>(GLOB.custom_outfits))
            Dm.append(ref data, Dm.list(outfit.get_json_data()));

        Dm.output_to(file, Dm.json_encode(data));
    }
}
