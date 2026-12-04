// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/blobstrains/shifting_fragments.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the shifting fragments strain, whose blobs swap places when they grow or are hurt, and its reagent. The var
// blocks are generated (D111).

//does brute damage, shifts away when damaged
// tg: code/modules/antagonists/blob/blobstrains/shifting_fragments.dm:2
public partial class datum_blobstrain_reagent_shifting_fragments : datum_blobstrain_reagent
{
    // tg: code/modules/antagonists/blob/blobstrains/shifting_fragments.dm:12
    public override async DmTask<object> expand_reaction(obj_structure_blob B = null, obj_structure_blob newB = null, turf T = null, mob_eye_blob O = null, float? coefficient = null)
    {
        if (B is obj_structure_blob_normal || (B is obj_structure_blob_shield))
        {
            await newB.forceMove(get_turf(B) as atom);
            await B.forceMove(T);
        }
        return null;
    }

    // tg: code/modules/antagonists/blob/blobstrains/shifting_fragments.dm:17
    [DmParams("B", "damage", "damage_type", "damage_flag")]
    public override async DmTask<object> damage_reaction(obj_structure_blob B = null, object damage = null, object damage_type = null, object damage_flag = null, float? coefficient = null)
    {
        if ((Dm.eq(damage_flag, MELEE) || Dm.eq(damage_flag, BULLET) || Dm.eq(damage_flag, LASER)) && Dm.num(damage) > 0 && Dm.num(B.get_integrity()) - Dm.num(damage) > 0 && prob(60 - Dm.num(damage)))
        {
            DmList blobstopick = Dm.list();
            foreach (obj_structure_blob OB in Dm.each<obj_structure_blob>(orange(1, B)))
            {
                if ((OB is obj_structure_blob_normal || (OB is obj_structure_blob_shield && prob(25))) && OB.overmind != null && OB.overmind.blobstrain.type == B.overmind.blobstrain.type)
                    Dm.append(ref blobstopick, OB); //as long as the blob picked is valid; ie, a normal or shield blob that has the same chemical as we do, we can swap with it
            }
            if (blobstopick.len > 0)
            {
                obj_structure_blob targeted = pick(blobstopick) as obj_structure_blob; //randomize the blob chosen, because otherwise it'd tend to the lower left
                turf T = get_turf(targeted) as turf;
                await targeted.forceMove(get_turf(B) as atom);
                await B.forceMove(T); //swap the blobs
            }
        }
        return await base.damage_reaction(B, damage, damage_type, damage_flag, coefficient);
    }
}

// tg: code/modules/antagonists/blob/blobstrains/shifting_fragments.dm:30
public partial class datum_reagent_blob_shifting_fragments : datum_reagent_blob
{
    // tg: code/modules/antagonists/blob/blobstrains/shifting_fragments.dm:35
    [DmParams("exposed_mob", "methods", "reac_volume", "show_message", "touch_protection", "overmind")]
    public override async DmTask expose_mob(mob_living exposed_mob = null, float? methods = null, object reac_volume = null, float? show_message = null, float? touch_protection = null, params object[] __extra)
    {
        mob_eye_blob overmind = Dm.arg<mob_eye_blob>(__extra, 0);
        methods ??= TOUCH;
        await base.expose_mob(exposed_mob, methods, reac_volume, show_message, touch_protection, Dm.forward(__extra, overmind));
        reac_volume = return_mob_expose_reac_volume(exposed_mob, methods, reac_volume, show_message, touch_protection, overmind);
        await exposed_mob.apply_damage(0.7f * Dm.num(reac_volume), BRUTE, wound_bonus: CANT_WOUND);
    }
}
