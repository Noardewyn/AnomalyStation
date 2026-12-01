// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/equipment_bodypart_texture.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: worn clothing puts its texture on one of the wearer's limbs (the mesh of a suit on the tail, the wings and
// the other limb overlays that show through it); the limb's appearance takes the texture's filters. The var block and the
// element flags are generated (D111).

/// Attached to clothing items to have them apply a texture to bodyparts when worn."
// tg: code/datums/elements/equipment_bodypart_texture.dm:2
public partial class datum_element_equipment_bodypart_texture : datum_element
{
    // tg: code/datums/elements/equipment_bodypart_texture.dm:11
    [DmParams("target", "body_zone", "bodypart_overlay_type")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object body_zone = Dm.arg(__extra, 0);
        object bodypart_overlay_type = Dm.arg(__extra, 1);
        object dot = await base.Attach(target, Dm.forward(__extra, body_zone, bodypart_overlay_type));
        if (!isitem(target))
            return ELEMENT_INCOMPATIBLE;

        this.body_zone = body_zone;
        this.bodypart_overlay_type = bodypart_overlay_type;

        obj_item target_item = target as obj_item;
        RegisterSignal(target_item, COMSIG_ITEM_EQUIPPED, nameof(item_equipped));
        RegisterSignal(target_item, COMSIG_ITEM_DROPPED, nameof(item_dropped));
        if (isliving(target_item.loc))
        {
            mob_living wearer = target_item.loc as mob_living;
            item_equipped(target_item, wearer, wearer.get_slot_by_item(target_item));
        }
        return dot;
    }

    // tg: code/datums/elements/equipment_bodypart_texture.dm:26
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        obj_item target_item = source as obj_item;
        UnregisterSignal(target_item, COMSIG_ITEM_EQUIPPED);
        UnregisterSignal(target_item, COMSIG_ITEM_DROPPED);
        if (isliving(target_item.loc))
        {
            mob_living wearer = target_item.loc as mob_living;
            item_dropped(target_item, wearer);
        }
        return dot;
    }

    // tg: code/datums/elements/equipment_bodypart_texture.dm:35
    [SignalHandler]
    public virtual void item_equipped(obj_item equipped_item = null, mob_living equipper = null, object slot = null)
    {
        if (!Dm.truthy(Dm.bitand(slot, equipped_item.slot_flags)))
            return;
        if (!Dm.truthy(check_ignored_bodyshapes(equipper, equipped_item)))
            return;

        obj_item_bodypart affected_bodypart = equipper.get_bodypart((string)body_zone) as obj_item_bodypart;
        if (affected_bodypart != null)
            Waiting.NoSleep(affected_bodypart.add_bodypart_texture(bodypart_overlay_type));
        RegisterSignal(equipper, COMSIG_CARBON_POST_REMOVE_LIMB, nameof(limb_removed));
        RegisterSignal(equipper, COMSIG_CARBON_POST_ATTACH_LIMB, nameof(limb_added));
    }

    // tg: code/datums/elements/equipment_bodypart_texture.dm:48
    [SignalHandler]
    public virtual void item_dropped(obj_item dropped_item = null, mob_living dropper = null)
    {
        if (dropper.get_item_by_slot(dropped_item.slot_flags) != dropped_item)
            return;

        obj_item_bodypart affected_bodypart = dropper.get_bodypart((string)body_zone) as obj_item_bodypart;
        if (affected_bodypart != null)
            Waiting.NoSleep(affected_bodypart.remove_bodypart_texture(bodypart_overlay_type));
        UnregisterSignal(dropper, COMSIG_CARBON_POST_REMOVE_LIMB);
        UnregisterSignal(dropper, COMSIG_CARBON_POST_ATTACH_LIMB);
    }

    // tg: code/datums/elements/equipment_bodypart_texture.dm:59
    [SignalHandler]
    public virtual void limb_removed(mob_living_carbon limb_owner = null, obj_item_bodypart removed_limb = null)
    {
        Waiting.NoSleep(removed_limb.remove_bodypart_texture(bodypart_overlay_type));
    }

    // tg: code/datums/elements/equipment_bodypart_texture.dm:64
    [SignalHandler]
    public virtual void limb_added(mob_living_carbon limb_owner = null, obj_item_bodypart added_limb = null)
    {
        Waiting.NoSleep(added_limb.add_bodypart_texture(bodypart_overlay_type));
    }

    // tg: code/datums/elements/equipment_bodypart_texture.dm:69
    public virtual object check_ignored_bodyshapes(mob_living equipper = null, obj_item item_to_check = null)
    {
        // equipper.bodyshape: a carbon's var; the limbs read here are a carbon's too
        float bodyshape = (equipper as mob_living_carbon)?.bodyshape ?? NONE;
        if (Dm.truthy(Dm.bitand(bodyshape, BODYSHAPE_CERULEAN)))
        {
            if (Dm.truthy(Dm.bitand(item_to_check.supports_variations_flags, CERULEAN_MASKING)) || Dm.truthy(Dm.bitand(item_to_check.bodyshapes_with_variations, BODYSHAPE_CERULEAN)))
                return FALSE;
        }
        return TRUE;
    }
}
