// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/paraplegic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/paraplegic.dm:1
public partial class datum_quirk_paraplegic : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/paraplegic.dm:16
    public override async DmTask add_unique(client client_source = null)
    {
        await quirk_holder.put_in_wheelchair();
        // During the spawning process, they may have dropped what they were holding, due to the paralysis
        // So put the things back in their hands.
        foreach (obj_item dropped_item in Dm.each<obj_item>(get_turf(quirk_holder)))
        {
            if (Dm.eq(dropped_item.fingerprintslast, quirk_holder.ckey))
                await quirk_holder.put_in_hands(dropped_item);
        }

        // Finally, removes their legs if they have opted as such, deleting the shoes
        var amputee = GLOB.paraplegic_choice[client_source?.prefs?.read_preference(typeof(datum_preference_choiced_paraplegic))];
        if (Dm.truthy(amputee))
            delete_legs(quirk_holder as mob_living_carbon_human);
    }

    // tg: code/datums/quirks/negative_quirks/paraplegic.dm:29
    public virtual void delete_legs(mob_living_carbon_human human_holder = null)
    {
        qdel(human_holder.get_item_by_slot(ITEM_SLOT_FEET));
        qdel(human_holder.get_bodypart(BODY_ZONE_L_LEG));
        qdel(human_holder.get_bodypart(BODY_ZONE_R_LEG));
    }

    // tg: code/datums/quirks/negative_quirks/paraplegic.dm:34
    public override async DmTask add(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        await human_holder.gain_trauma(typeof(datum_brain_trauma_severe_paralysis_paraplegic), TRAUMA_RESILIENCE_ABSOLUTE);
    }

    // tg: code/datums/quirks/negative_quirks/paraplegic.dm:38
    public override DmTask remove(params object[] __extra)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        human_holder.cure_trauma_type(typeof(datum_brain_trauma_severe_paralysis_paraplegic), TRAUMA_RESILIENCE_ABSOLUTE);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/paraplegic.dm:42
    public override object is_species_appropriate(object mob_species = null)
    {
        // tg bug kept: the species comes as a type path, which istype never matches, so a cerulean can still take the quirk
        if (istype(mob_species, typeof(datum_species_human_cerulean))) //prevent weird interactions
            return FALSE;
        return base.is_species_appropriate(mob_species);
    }
}

public partial class mob_living
{
    /// Put a mob in a wheelchair, simple as
    // tg: code/datums/quirks/negative_quirks/paraplegic.dm:48
    public virtual async DmTask put_in_wheelchair()
    {
        // more than 5k score? you unlock the gamer wheelchair.
        bool gold = false;
        if (client != null && Dm.num(client.get_award_status(typeof(datum_award_score_hardcore_random))) >= 5000)
            gold = true;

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
