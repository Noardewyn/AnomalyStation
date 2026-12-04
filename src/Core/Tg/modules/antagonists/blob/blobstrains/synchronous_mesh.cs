// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/blobstrains/synchronous_mesh.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the synchronous mesh strain, which spreads a hit between the blobs around the one hit and strikes with every
// blob around its target, and its reagent. The var blocks are generated (D111).

//does brute damage, bonus damage for each nearby blob, and spreads damage out
// tg: code/modules/antagonists/blob/blobstrains/synchronous_mesh.dm:2
public partial class datum_blobstrain_reagent_synchronous_mesh : datum_blobstrain_reagent
{
    // tg: code/modules/antagonists/blob/blobstrains/synchronous_mesh.dm:14
    [DmParams("B", "damage", "damage_type", "damage_flag")]
    public override async DmTask<object> damage_reaction(obj_structure_blob B = null, object damage = null, object damage_type = null, object damage_flag = null, float? coefficient = null)
    {
        if (Dm.eq(damage_flag, MELEE) || Dm.eq(damage_flag, BULLET) || Dm.eq(damage_flag, LASER)) //the cause isn't fire or bombs, so split the damage
        {
            float damagesplit = 1; //maximum split is 9, reducing the damage each blob takes to 11% but doing that damage to 9 blobs
            DmList blob_structures = orange(1, B);
            foreach (obj_structure_blob C in Dm.each<obj_structure_blob>(blob_structures))
            {
                if (!Dm.truthy(C.ignore_syncmesh_share) && C.overmind != null && C.overmind.blobstrain.type == B.overmind.blobstrain.type) //if it doesn't have the same chemical or is a core or node, don't split damage to it
                    damagesplit += 1;
            }
            foreach (obj_structure_blob C in Dm.each<obj_structure_blob>(blob_structures))
            {
                if (!Dm.truthy(C.ignore_syncmesh_share) && C.overmind != null && C.overmind.blobstrain.type == B.overmind.blobstrain.type) //only hurt blobs that have the same overmind chemical and aren't cores or nodes
                    await C.take_damage(Dm.num(damage) / damagesplit, (string)damage_type, 0, 0);
            }
            return Dm.num(damage) / damagesplit;
        }
        else
            return Dm.num(damage) * 1.25f;
    }
}

// tg: code/modules/antagonists/blob/blobstrains/synchronous_mesh.dm:28
public partial class datum_reagent_blob_synchronous_mesh : datum_reagent_blob
{
    // tg: code/modules/antagonists/blob/blobstrains/synchronous_mesh.dm:33
    [DmParams("exposed_mob", "methods", "reac_volume", "show_message", "touch_protection", "overmind")]
    public override async DmTask expose_mob(mob_living exposed_mob = null, float? methods = null, object reac_volume = null, float? show_message = null, float? touch_protection = null, params object[] __extra)
    {
        mob_eye_blob overmind = Dm.arg<mob_eye_blob>(__extra, 0);
        methods ??= TOUCH;
        await base.expose_mob(exposed_mob, methods, reac_volume, show_message, touch_protection, Dm.forward(__extra, overmind));
        reac_volume = return_mob_expose_reac_volume(exposed_mob, methods, reac_volume, show_message, touch_protection, overmind);
        await exposed_mob.apply_damage(0.2f * Dm.num(reac_volume), BRUTE, wound_bonus: CANT_WOUND);
        if (exposed_mob != null && Dm.truthy(reac_volume))
        {
            foreach (obj_structure_blob nearby_blob in Dm.each<obj_structure_blob>(range(1, exposed_mob))) //if the target is completely surrounded, this is 2.4*reac_volume bonus damage, total of 2.6*reac_volume
            {
                if (exposed_mob != null)
                {
                    nearby_blob.blob_attack_animation(exposed_mob); //show them they're getting a bad time
                    await exposed_mob.apply_damage(0.3f * Dm.num(reac_volume), BRUTE, wound_bonus: CANT_WOUND);
                }
            }
        }
    }
}
