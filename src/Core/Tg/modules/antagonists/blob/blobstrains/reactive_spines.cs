// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/blobstrains/reactive_spines.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the reactive spines strain, which lashes out at everything in reach when it is hurt, and its reagent. The var
// blocks are generated (D111).

//does brute damage through armor and bio resistance
// tg: code/modules/antagonists/blob/blobstrains/reactive_spines.dm:2
public partial class datum_blobstrain_reagent_reactive_spines : datum_blobstrain_reagent
{
    // tg: code/modules/antagonists/blob/blobstrains/reactive_spines.dm:15
    [DmParams("B", "damage", "damage_type", "damage_flag")]
    public override async DmTask<object> damage_reaction(obj_structure_blob B = null, object damage = null, object damage_type = null, object damage_flag = null, float? coefficient = null)
    {
        if (Dm.truthy(damage) && ((Dm.eq(damage_type, BRUTE)) || (Dm.eq(damage_type, BURN))) && Dm.num(B.get_integrity()) - Dm.num(damage) > 0 && retaliate_cooldown <= world.time) // Is there any damage, is it burn or brute, will we be alive, and has the cooldown finished?
        {
            retaliate_cooldown = world.time + 2.5f * SECONDS; // COOLDOWN_START(src, retaliate_cooldown, 2.5 SECONDS): 2.5 seconds before auto-retaliate can whack everything within 1 tile again
            B.visible_message(span_boldwarning(I18n.T("The blob retaliates, lashing out!")));
            foreach (atom thing in Dm.each<atom>(range(1, B)))
            {
                if (!Dm.truthy(thing.can_blob_attack()))
                    continue;
                object attacked_turf = get_turf(thing);
                if (isliving(thing) && !HAS_TRAIT(thing, TRAIT_BLOB_ALLY)) // Make sure to inject strain-reagents with automatic attacks when needed.
                {
                    B.blob_attack_animation(attacked_turf as atom, overmind);
                    await attack_living((mob_living)thing);
                }

                else if (Dm.truthy(await thing.blob_act(B))) // After checking for mobs, whack everything else with the standard attack
                    B.blob_attack_animation(attacked_turf as atom, overmind); // Only play the animation if the attack did something meaningful
            }
        }

        return await base.damage_reaction(B, damage, damage_type, damage_flag, coefficient);
    }
}

// tg: code/modules/antagonists/blob/blobstrains/reactive_spines.dm:32
public partial class datum_reagent_blob_reactive_spines : datum_reagent_blob
{
    // tg: code/modules/antagonists/blob/blobstrains/reactive_spines.dm:37
    public override object return_mob_expose_reac_volume(mob_living exposed_mob = null, float? methods = null, object reac_volume = null, object show_message = null, object touch_protection = null, mob_eye_blob overmind = null)
    {
        methods ??= TOUCH;
        if (exposed_mob.stat == DEAD || HAS_TRAIT(exposed_mob, TRAIT_BLOB_ALLY))
            return 0; //the dead, and blob mobs, don't cause reactions
        return reac_volume;
    }

    // tg: code/modules/antagonists/blob/blobstrains/reactive_spines.dm:42
    [DmParams("exposed_mob", "methods", "reac_volume", "show_message", "touch_protection", "overmind")]
    public override async DmTask expose_mob(mob_living exposed_mob = null, float? methods = null, object reac_volume = null, float? show_message = null, float? touch_protection = null, params object[] __extra)
    {
        mob_eye_blob overmind = Dm.arg<mob_eye_blob>(__extra, 0);
        methods ??= TOUCH;
        await base.expose_mob(exposed_mob, methods, reac_volume, show_message, touch_protection, Dm.forward(__extra, overmind));
        reac_volume = return_mob_expose_reac_volume(exposed_mob, methods, reac_volume, show_message, touch_protection, overmind);
        await exposed_mob.adjust_brute_loss(reac_volume);
    }
}
