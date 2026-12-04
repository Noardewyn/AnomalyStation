// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/blobstrains/networked_fibers.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the networked fibers strain, which grows only by hand and moves its core or node along when it does, and its
// reagent. The var blocks are generated (D111).

//does massive brute and burn damage, but can only expand manually
// tg: code/modules/antagonists/blob/blobstrains/networked_fibers.dm:2
public partial class datum_blobstrain_reagent_networked_fibers : datum_blobstrain_reagent
{
    // tg: code/modules/antagonists/blob/blobstrains/networked_fibers.dm:14
    [DmParams("spawning_blob", "new_blob", "chosen_turf", "overmind")]
    public override async DmTask<object> expand_reaction(obj_structure_blob spawning_blob = null, obj_structure_blob new_blob = null, turf chosen_turf = null, mob_eye_blob overmind = null, float? coefficient = null)
    {
        // the overmind parameter (the expanding player, null for automatic growth) hides the strain's own overmind, as in tg
        if (overmind == null && new_blob.overmind != null)
        {
            new_blob.overmind.add_points(1);
            qdel(new_blob);
            return null;
        }
        if (isspaceturf(chosen_turf))
            return null;
        foreach (obj_structure_blob possible_expander in Dm.each<obj_structure_blob>(range(1, new_blob)))
        {
            if (possible_expander.overmind == overmind && (possible_expander is obj_structure_blob_special_core || possible_expander is obj_structure_blob_special_node))
            {
                await new_blob.forceMove(get_turf(possible_expander) as atom);
                await possible_expander.forceMove(chosen_turf);
                await possible_expander.setDir(get_dir(new_blob, possible_expander));
                return null;
            }
        }
        overmind.add_points(4);
        qdel(new_blob);
        return null;
    }
}

//does massive brute and burn damage, but can only expand manually
// tg: code/modules/antagonists/blob/blobstrains/networked_fibers.dm:31
public partial class datum_reagent_blob_networked_fibers : datum_reagent_blob
{
    // tg: code/modules/antagonists/blob/blobstrains/networked_fibers.dm:36
    [DmParams("exposed_mob", "methods", "reac_volume", "show_message", "touch_protection", "overmind")]
    public override async DmTask expose_mob(mob_living exposed_mob = null, float? methods = null, object reac_volume = null, float? show_message = null, float? touch_protection = null, params object[] __extra)
    {
        mob_eye_blob overmind = Dm.arg<mob_eye_blob>(__extra, 0);
        methods ??= TOUCH;
        await base.expose_mob(exposed_mob, methods, reac_volume, show_message, touch_protection, Dm.forward(__extra, overmind));
        reac_volume = return_mob_expose_reac_volume(exposed_mob, methods, reac_volume, show_message, touch_protection, overmind);
        await exposed_mob.apply_damage(0.6f * Dm.num(reac_volume), BRUTE, wound_bonus: CANT_WOUND);
        if (!QDELETED(exposed_mob))
            await exposed_mob.apply_damage(0.6f * Dm.num(reac_volume), BURN, wound_bonus: CANT_WOUND);
    }
}
