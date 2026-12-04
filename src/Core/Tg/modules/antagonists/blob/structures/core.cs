// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/structures/core.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the blob core (its point of interest, the station-loving component, the core's process with the strain's points,
// regeneration, pulse and reinforcement, and its overlays). The var blocks are generated (D111).

// tg: code/modules/antagonists/blob/structures/core.dm:1
public partial class obj_structure_blob_special_core : obj_structure_blob_special
{
    // tg: code/modules/antagonists/blob/structures/core.dm:23
    [DmParams("mapload", "new_overmind", "placed")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object new_overmind = Dm.arg(__extra, 0);
        object placed = Dm.arg(__extra, 1);
        placed ??= 0;
        Dm.append(ref GLOB.blob_cores, this);
        START_PROCESSING(SSobj, this);
        Waiting.NoSleep(SSpoints_of_interest.make_point_of_interest(this));
        update_appearance(); //so it at least appears
        if (!Dm.truthy(placed) && overmind == null)
            return INITIALIZE_HINT_QDEL;
        if (overmind != null)
        {
            Waiting.NoSleep(overmind.blobstrain.on_gain());
            update_appearance();
        }
        Waiting.NoSleep(AddComponent(typeof(datum_component_stationloving), FALSE, TRUE));
        Waiting.NoSleep(AddElement(typeof(datum_element_blocks_explosives)));
        return base.Initialize(mapload, Dm.forward(__extra, new_overmind, placed));
    }

    // tg: code/modules/antagonists/blob/structures/core.dm:37
    public override object Destroy(float? force = null)
    {
        Dm.remove(ref GLOB.blob_cores, this);
        if (overmind != null)
        {
            overmind.blob_core = null;
            overmind = null;
        }
        STOP_PROCESSING(SSobj, this);
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/blob/structures/core.dm:45
    public override object scannerreport()
    {
        return I18n.T("Directs the blob's expansion, gradually expands, and sustains nearby blob spores and blobbernauts.");
    }

    // tg: code/modules/antagonists/blob/structures/core.dm:48
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        mutable_appearance blob_overlay = mutable_appearance(Dm.resource("icons/mob/nonhuman-player/blob.dmi"), "blob") as mutable_appearance;
        if (overmind != null)
            blob_overlay.color = overmind.blobstrain.color;
        Dm.append(ref dot, blob_overlay);
        Dm.append(ref dot, mutable_appearance(Dm.resource("icons/mob/nonhuman-player/blob.dmi"), "blob_core_overlay"));
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/core.dm:56
    [DmParams()]
    public override async DmTask<object> update_icon(float? updates = null, params object[] __extra)
    {
        object dot = await base.update_icon(updates, __extra);
        color = null;
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/core.dm:60  (set waitfor = FALSE, inherited from /atom/ex_act: take_damage may
    // sleep, so the wrapper of waiting-model.md 5.4)
    public override object ex_act(object severity = null, object target = null, params object[] __extra)
    {
        return Waiting.WaitforFalse(ex_act__body(severity, target), null);
    }

    private async DmTask<object> ex_act__body(object severity, object target)
    {
        float damage = 10 * (Dm.num(severity) + 1); //remember, the core takes half brute damage, so this is 20/15/10 damage based on severity
        await take_damage(damage, BRUTE, BOMB, 0);
        return TRUE;
    }

    // tg: code/modules/antagonists/blob/structures/core.dm:65
    [DmParams("damage_amount", "damage_type", "damage_flag", "sound_effect", "attack_dir", "overmind_reagent_trigger")]
    public override async DmTask<object> take_damage(object damage_amount = null, string damage_type = null, object damage_flag = null, float? sound_effect = null, object attack_dir = null, float? armour_penetration = null)
    {
        damage_type ??= BRUTE;
        damage_flag ??= 0;
        sound_effect ??= 1;
        float? overmind_reagent_trigger = armour_penetration;
        overmind_reagent_trigger ??= 1;
        object dot = await base.take_damage(damage_amount, damage_type, damage_flag, sound_effect, attack_dir, overmind_reagent_trigger);
        if (Dm.num(atom_integrity) > 0)
        {
            if (overmind != null) //we should have an overmind, but...
                overmind.update_health_hud();
        }
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/core.dm:71
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        return Waiting.WaitforFalse(process__body(seconds_per_tick), null); // the slot's set waitfor = FALSE (processing.dm:48)
    }

    private async DmTask<object> process__body(object seconds_per_tick)
    {
        if (QDELETED(this))
            return null;
        if (overmind == null)
            qdel(this);
        if (overmind != null)
        {
            await overmind.blobstrain.core_process();
            overmind.update_health_hud();
        }
        await pulse_area(overmind, claim_range, pulse_range, expand_range);
        reinforce_area(seconds_per_tick);
        base.process(seconds_per_tick);
        return null;
    }

    // tg: code/modules/antagonists/blob/structures/core.dm:83
    [DmParams("old_turf", "new_turf")]
    public override async DmTask on_changed_z_level(turf old_turf = null, turf new_turf = null, object same_z_layer = null, float? notify_contents = null)
    {
        if (overmind != null && Dm.truthy(is_station_level(new_turf?.z)))
            await overmind.forceMove(get_turf(this) as atom);
        await base.on_changed_z_level(old_turf, new_turf, same_z_layer, notify_contents);
    }
}
