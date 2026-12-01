// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/clothing_dirt.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: pepper spray or spray paint on a visor adds its dirt to the clothing's tint (the wearer's view darkens
// through the "tint" fullscreen), drawn as the dirt overlay on the item and on the wearer; washing it clears both. The var
// block is generated (D111).

/// This component applies tint to clothing when its exposed to pepperspray or spraycans
// tg: code/datums/components/clothing_dirt.dm:3
public partial class datum_component_clothing_dirt : datum_component
{
    // tg: code/datums/components/clothing_dirt.dm:13
    [DmParams("dirt_state")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object dirt_state = Dm.arg(__extra, 0);
        if (!isclothing(parent))
            return COMPONENT_INCOMPATIBLE;
        this.dirt_state = dirt_state;
        return null;
    }

    // tg: code/datums/components/clothing_dirt.dm:18
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        RegisterSignal(parent, COMSIG_ITEM_EQUIPPED, nameof(on_equip));
        RegisterSignal(parent, COMSIG_ITEM_DROPPED, nameof(on_drop));
        RegisterSignal(parent, COMSIG_COMPONENT_CLEAN_ACT, nameof(on_clean));
        RegisterSignal(parent, COMSIG_ATOM_EXPOSE_REAGENTS, nameof(on_expose), TRUE);
        RegisterSignal(parent, COMSIG_ATOM_UPDATE_OVERLAYS, nameof(on_overlays_updated));
        RegisterSignal(parent, COMSIG_ITEM_GET_SEPARATE_WORN_OVERLAYS, nameof(on_separate_worn_overlays));
        RegisterSignal(parent, COMSIG_CLOTHING_VISOR_TOGGLE, nameof(on_visor_move));
    }

    // tg: code/datums/components/clothing_dirt.dm:28
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        obj_item_clothing clothing = parent as obj_item_clothing;
        clothing.tint -= dirtiness;
        if (iscarbon(clothing.loc))
        {
            mob_living_carbon wearer = clothing.loc as mob_living_carbon;
            await wearer.update_tint();
            UnregisterSignal(wearer, Dm.list(COMSIG_ATOM_EXPOSE_REAGENTS, COMSIG_CARBON_SPRAYPAINTED));
        }
        else
            UnregisterSignal(parent, COMSIG_ATOM_EXPOSE_REAGENTS);
        UnregisterSignal(parent, Dm.list(
            COMSIG_ATOM_EXAMINE,
            COMSIG_ITEM_EQUIPPED,
            COMSIG_MOB_UNEQUIPPED_ITEM,
            COMSIG_COMPONENT_CLEAN_ACT,
            COMSIG_ATOM_UPDATE_OVERLAYS,
            COMSIG_ITEM_GET_SEPARATE_WORN_OVERLAYS,
            COMSIG_CLOTHING_VISOR_TOGGLE));
        await base.UnregisterFromParent(__extra);
    }

    // tg: code/datums/components/clothing_dirt.dm:48
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (!Dm.truthy(dirtiness))
            return PROCESS_KILL;
        if (!SPT_PROB(1, seconds_per_tick))
            return null;
        obj_item_clothing clothing = parent as obj_item_clothing;
        if (!iscarbon(clothing.loc) || !Dm.truthy(Dm.bitand(clothing.flags_cover, PEPPERPROOF)) || clothing.tint < dirtiness || clothing.tint < TINT_MILD)
            return null;
        mob_living_carbon wearer = clothing.loc as mob_living_carbon;
        if (Dm.truthy(wearer.is_blind()) && !Dm.truthy(wearer.is_blind_from(EYES_COVERED)))
            return null;
        to_chat(wearer, span_warning(I18n.T("It's hard to see with all the stuff covering your []...", clothing.name)));
        return null;
    }

    // tg: code/datums/components/clothing_dirt.dm:61
    [SignalHandler]
    public virtual void on_equip(datum source = null, mob user = null, object slot = null)
    {
        obj_item_clothing clothing = parent as obj_item_clothing;
        if (!Dm.truthy(Dm.bitand(slot, clothing.slot_flags)))
            return;
        UnregisterSignal(parent, COMSIG_ATOM_EXPOSE_REAGENTS);
        RegisterSignal(user, COMSIG_ATOM_EXPOSE_REAGENTS, nameof(on_expose), TRUE);
        RegisterSignal(user, COMSIG_CARBON_SPRAYPAINTED, nameof(on_spraypaint), TRUE);
    }

    // tg: code/datums/components/clothing_dirt.dm:70
    [SignalHandler]
    public virtual void on_drop(datum source = null, mob holder = null)
    {
        UnregisterSignal(holder, Dm.list(COMSIG_ATOM_EXPOSE_REAGENTS, COMSIG_CARBON_SPRAYPAINTED));
        RegisterSignal(parent, COMSIG_ATOM_EXPOSE_REAGENTS, nameof(on_expose), TRUE);
        RegisterSignal(parent, COMSIG_CARBON_SPRAYPAINTED, nameof(on_spraypaint), TRUE);
    }

    // tg: code/datums/components/clothing_dirt.dm:76
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        obj_item_clothing clothing = parent as obj_item_clothing;
        if (dirtiness > 0)
            Dm.append(ref examine_list, span_warning(I18n.T("It appears to be covered in something. []", clothing.tint >= TINT_MILD ? I18n.T("Won't see much while wearing it until you wash it off.") : I18n.T("Any more and you might struggle to see through it."))));
    }

    // tg: code/datums/components/clothing_dirt.dm:82
    [SignalHandler]
    public virtual void on_overlays_updated(obj_item_clothing source = null, DmList overlays = null)
    {
        // !dirtiness || !dirt_state && !(flags_cover & PEPPERPROOF): DM's && binds tighter than ||
        if (!Dm.truthy(dirtiness) || (!Dm.truthy(dirt_state) && !Dm.truthy(Dm.bitand(source.flags_cover, PEPPERPROOF))))
            return;

        mutable_appearance dirt_overlay = mutable_appearance(source.icon, (string)dirt_state, appearance_flags: Dm.bitor(KEEP_APART, RESET_COLOR)) as mutable_appearance;
        dirt_overlay.color = dirt_color;
        Dm.append(ref overlays, dirt_overlay);
    }

    // tg: code/datums/components/clothing_dirt.dm:92
    [SignalHandler]
    public virtual void on_separate_worn_overlays(obj_item source = null, DmList overlays = null, mutable_appearance standing = null, mutable_appearance draw_target = null, object isinhands = null, object icon_file = null, float? bodyshape = null)
    {
        bodyshape ??= NONE;
        if (Dm.truthy(isinhands) || !Dm.truthy(dirtiness) || !Dm.truthy(dirt_state) || !Dm.truthy(Dm.bitand(source.flags_cover, PEPPERPROOF)))
            return;

        mutable_appearance dirt_overlay = mutable_appearance(source.worn_icon, (string)dirt_state) as mutable_appearance;
        dirt_overlay.color = dirt_color;
        Dm.append(ref overlays, dirt_overlay);
    }

    // tg: code/datums/components/clothing_dirt.dm:102
    [SignalHandler]
    public virtual void on_expose(atom target = null, DmList reagents = null, datum_reagents source = null, object methods = null)
    {
        obj_item_clothing clothing = parent as obj_item_clothing;
        if (iscarbon(target))
        {
            mob_living_carbon wearer = target as mob_living_carbon;
            if (Dm.truthy(is_protected(wearer)))
                return;

            if (!Dm.truthy(Dm.bitand(wearer.get_slot_by_item(clothing), clothing.slot_flags)))
                return;
        }

        if (!Dm.truthy(Dm.bitand(clothing.flags_cover, PEPPERPROOF)))
            return;

        datum_reagent_consumable_condensedcapsaicin pepper = Dm.locate_type(typeof(datum_reagent_consumable_condensedcapsaicin), reagents) as datum_reagent_consumable_condensedcapsaicin;
        if (pepper == null || !Dm.truthy(Dm.bitand(methods, Dm.bitor(TOUCH, VAPOR))))
            return;

        if (!Dm.truthy(dirtiness))
            START_PROCESSING(SSobj, this);

        dirt_color = pepper.color;
        remove_tint(FALSE);
        dirtiness = Dm.min(dirtiness + Dm.round(Dm.num(reagents[pepper]) / 5, 0.25f), 3);
        apply_tint(TRUE);
    }

    // tg: code/datums/components/clothing_dirt.dm:129
    public virtual object is_protected(mob_living_carbon wearer = null)
    {
        obj_item head_cover = wearer.get_item_by_slot(ITEM_SLOT_HEAD) as obj_item;
        return head_cover != null && head_cover != parent && Dm.truthy(Dm.bitand(head_cover.flags_cover, PEPPERPROOF)) ? TRUE : FALSE;
    }

    // tg: code/datums/components/clothing_dirt.dm:133
    public virtual void remove_tint(float? updates = null)
    {
        updates ??= TRUE;
        if (!Dm.truthy(tint_applied))
            return;

        tint_applied = FALSE;
        obj_item_clothing clothing = parent as obj_item_clothing;
        clothing.tint -= dirtiness;
        if (!Dm.truthy(updates))
            return;
        clothing.update_appearance();
        clothing.update_slot_icon();
        if (iscarbon(clothing.loc))
        {
            mob_living_carbon wearer = clothing.loc as mob_living_carbon;
            Waiting.NoSleep(wearer.update_tint());
        }
    }

    // tg: code/datums/components/clothing_dirt.dm:148
    public virtual void apply_tint(float? updates = null)
    {
        updates ??= TRUE;
        if (Dm.truthy(tint_applied) || !Dm.truthy(dirtiness))
            return;

        tint_applied = TRUE;
        obj_item_clothing clothing = parent as obj_item_clothing;
        clothing.tint += dirtiness;
        if (!Dm.truthy(updates))
            return;
        clothing.update_appearance();
        clothing.update_slot_icon();
        if (iscarbon(clothing.loc))
        {
            mob_living_carbon wearer = clothing.loc as mob_living_carbon;
            Waiting.NoSleep(wearer.update_tint());
        }
    }

    // tg: code/datums/components/clothing_dirt.dm:163
    [SignalHandler]
    public virtual object on_spraypaint(mob_living_carbon wearer = null, mob user = null, obj_item_toy_crayon_spraycan spraycan = null)
    {
        if (Dm.truthy(is_protected(wearer)))
            return null;

        obj_item_clothing clothing = parent as obj_item_clothing;
        if (!Dm.truthy(Dm.bitand(wearer.get_slot_by_item(clothing), clothing.slot_flags)))
            return null;

        if (!Dm.truthy(dirtiness))
            START_PROCESSING(SSobj, this);

        dirt_color = Dm.str(spraycan.paint_color);
        remove_tint(FALSE);
        dirtiness = Dm.min(3, dirtiness + Dm.num(rand(2, 3)));
        apply_tint(TRUE);
        user.visible_message(span_danger(I18n.T("[] sprays [] into the face of []!", user, spraycan, wearer)));
        to_chat(wearer, span_userdanger(I18n.T("[] sprays [] into your face!", user, spraycan)));
        return COMPONENT_CANCEL_SPRAYPAINT;
    }

    // tg: code/datums/components/clothing_dirt.dm:184
    [SignalHandler]
    public virtual object on_clean(obj_item_clothing source = null, object clean_types = null)
    {
        if (!Dm.truthy(dirtiness) || !Dm.truthy(Dm.bitand(clean_types, Dm.bitor(CLEAN_WASH, CLEAN_SCRUB))))
            return NONE;

        remove_tint(TRUE);
        STOP_PROCESSING(SSobj, this);
        dirtiness = 0;
        return Dm.bitor(COMPONENT_CLEANED, COMPONENT_CLEANED_GAIN_XP);
    }

    // tg: code/datums/components/clothing_dirt.dm:195
    [SignalHandler]
    public virtual void on_visor_move(obj_item_clothing source = null, object up = null)
    {
        if (dirtiness <= 0)
            return;

        if (Dm.truthy(Dm.bitand(source.flags_cover, PEPPERPROOF)))
            apply_tint(TRUE);
        else
            remove_tint(TRUE);
    }
}
