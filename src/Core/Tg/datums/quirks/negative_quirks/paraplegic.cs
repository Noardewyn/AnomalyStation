// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/paraplegic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only /mob/living/proc/put_in_wheelchair, which the cerulean's job outfit calls; the quirk datum waits for the quirks.

public partial class mob_living
{
    /// Put a mob in a wheelchair, simple as
    // tg: code/datums/quirks/negative_quirks/paraplegic.dm:48
    public virtual async DmTask put_in_wheelchair()
    {
        // more than 5k score? you unlock the gamer wheelchair.
        // tg: client?.get_award_status(/datum/award/score/hardcore_random) >= 5000; the achievements are not ported (D332), so no
        // client has the score and the chair is never the gold one.
        bool gold = false;

        // early return for if we spawn inside a closet. its more likely than you think
        if (istype(loc, typeof(obj_structure_closet)))
        {
            if (gold)
                Dm.@new<obj_item_wheelchair_gold>(loc);
            else
                Dm.@new<obj_item_wheelchair>(loc);
            return;
        }

        var turf = get_turf(this) as turf;
        var chair_in_turf = Dm.locate<obj_structure_chair>(turf);
        obj_vehicle_ridden_wheelchair wheelchair = gold ? Dm.@new<obj_vehicle_ridden_wheelchair_gold>(turf) : Dm.@new<obj_vehicle_ridden_wheelchair>(turf);

        // align with a chair already in the turf (if there is one)
        if (chair_in_turf != null && !ReferenceEquals(chair_in_turf, wheelchair))
        {
            await wheelchair.setDir(chair_in_turf.dir);
            // unbuckle from the chair that already exists
            if (Dm.truthy(Dm.length(chair_in_turf.buckled_mobs)) && Dm.@in(this, chair_in_turf.buckled_mobs))
                await chair_in_turf.unbuckle_mob(this);
        }

        // buckle to the wheelchair!
        await wheelchair.buckle_mob(this);
    }
}
