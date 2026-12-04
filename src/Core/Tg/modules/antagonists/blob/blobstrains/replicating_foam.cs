// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/blobstrains/replicating_foam.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the replicating foam strain, which expands when burnt and sometimes expands again, and its reagent. The var
// blocks are generated (D111).

// tg: code/modules/antagonists/blob/blobstrains/replicating_foam.dm:1
public partial class datum_blobstrain_reagent_replicating_foam : datum_blobstrain_reagent
{
    // tg: code/modules/antagonists/blob/blobstrains/replicating_foam.dm:13
    [DmParams("B", "damage", "damage_type", "damage_flag")]
    public override async DmTask<object> damage_reaction(obj_structure_blob B = null, object damage = null, object damage_type = null, object damage_flag = null, float? coefficient = null)
    {
        if (Dm.eq(damage_type, BRUTE))
            damage = Dm.num(damage) * 2;
        else if (Dm.eq(damage_type, BURN) && Dm.num(damage) > 0 && Dm.num(B.get_integrity()) - Dm.num(damage) > 0 && prob(60))
        {
            obj_structure_blob newB = await B.expand(null, null, 0) as obj_structure_blob;
            if (newB != null)
            {
                newB.update_integrity(Dm.num(B.get_integrity()) - Dm.num(damage));
                newB.update_appearance();
            }
        }
        return await base.damage_reaction(B, damage, damage_type, damage_flag, coefficient);
    }

    // tg: code/modules/antagonists/blob/blobstrains/replicating_foam.dm:24
    public override async DmTask<object> expand_reaction(obj_structure_blob B = null, obj_structure_blob newB = null, turf T = null, mob_eye_blob O = null, float? coefficient = null)
    {
        if (prob(30))
            await newB.expand(null, null, 0); //do it again!
        return null;
    }
}

// tg: code/modules/antagonists/blob/blobstrains/replicating_foam.dm:28
public partial class datum_reagent_blob_replicating_foam : datum_reagent_blob
{
    // tg: code/modules/antagonists/blob/blobstrains/replicating_foam.dm:33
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
