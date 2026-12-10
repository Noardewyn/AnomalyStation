// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/poster_boy.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/poster_boy.dm:1
public partial class datum_quirk_item_quirk_poster_boy : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/positive_quirks/poster_boy.dm:10
    public override async DmTask add_unique(client client_source = null)
    {
        var posterboy = quirk_holder as mob_living_carbon_human;
        var newbox = Dm.@new<obj_item_storage_box_posterbox>();
        newbox.add_quirk_posters(posterboy.mind);
        await give_item_to_holder(newbox, Dm.list(LOCATION_BACKPACK, LOCATION_HANDS));
    }
}

// tg: code/datums/quirks/positive_quirks/poster_boy.dm:16
public partial class obj_item_storage_box_posterbox : obj_item_storage_box
{
    /// fills box of posters based on job, one neutral poster and 2 department posters
    // tg: code/datums/quirks/positive_quirks/poster_boy.dm:21
    public virtual void add_quirk_posters(datum_mind posterboy = null)
    {
        Dm.@new<obj_item_poster_quirk_crew_random>(this);
        object department = posterboy.assigned_role.paycheck_department;
        if (Dm.eq(department, ACCOUNT_CIV)) //if you are not part of a department you instead get 3 neutral posters
        {
            for (int i = 1; i <= 2; i++)
                Dm.@new<obj_item_poster_quirk_crew_random>(this);
            return;
        }
        foreach (Type potential_poster in Dm.each<Type>(subtypesof(typeof(obj_item_poster_quirk))))
        {
            if (!Dm.eq(Dm.initial(potential_poster, (obj_item_poster_quirk p) => p.quirk_poster_department), department))
                continue;
            Dm.@new(potential_poster, this);
        }
    }
}
