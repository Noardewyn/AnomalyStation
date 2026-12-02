// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/nuclear_bomb_operator.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a handless mob (Cayenne, the nuclear operatives' carp) picks up the nuke disk in its mouth, drops it, uses
// it on what it clicks, opens the nuke's panel, and shows the disk it holds. The var block is generated (D111).

/**
 * # Nuclear Bomb Operator
 *
 * Component applied to handless non-carbon mobs to allow them to perform the function of a nuclear operative.
 * Effectively this means they need to be able to:
 * * Strip people
 * * Pick up the nuke disc, without having hands
 * * Place the nuke disc into the nuke
 * * Activate the nuke
 *
 * Human mobs do not need this component because they can already do all of those things.
 */
// tg: code/datums/components/nuclear_bomb_operator.dm:13
public partial class datum_component_nuclear_bomb_operator : datum_component
{
    // tg: code/datums/components/nuclear_bomb_operator.dm:21
    [DmParams("on_disk_collected", "add_disk_overlays")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        await DmTask.CompletedTask;
        var on_disk_collected = Dm.arg(__extra, 0) as datum_callback;
        var add_disk_overlays = Dm.arg(__extra, 1) as datum_callback;
        if (!ismob(parent))
            return COMPONENT_INCOMPATIBLE;
        if (iscarbon(parent)) // Redundant
            return COMPONENT_INCOMPATIBLE;

        this.on_disk_collected = on_disk_collected;
        this.add_disk_overlays = add_disk_overlays;
        return null;
    }

    // tg: code/datums/components/nuclear_bomb_operator.dm:30
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        RegisterSignals(parent, Dm.list(COMSIG_LIVING_DEATH, COMSIG_QDELETING), nameof(on_death));
        RegisterSignal(parent, COMSIG_LIVING_UNARMED_ATTACK, nameof(owner_attacked_atom)); // This only works for players, but I am not sure this should have AI anyway
        RegisterSignal(parent, COMSIG_ATOM_EXITED, nameof(atom_exited_owner));
        RegisterSignal(parent, COMSIG_ATOM_UPDATE_OVERLAYS, nameof(on_update_overlays));
        ((atom)parent).add_traits(Dm.list(TRAIT_DISK_VERIFIER, TRAIT_CAN_STRIP, TRAIT_CAN_USE_NUKE), NUKE_OP_MINION_TRAIT);
    }

    // tg: code/datums/components/nuclear_bomb_operator.dm:39
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        // tg unregisters COMSIG_ATOM_ATTACK_HAND here, not the COMSIG_LIVING_UNARMED_ATTACK it registered: kept as tg has it
        UnregisterSignal(parent, Dm.list(
            COMSIG_ATOM_EXAMINE,
            COMSIG_LIVING_DEATH,
            COMSIG_QDELETING,
            COMSIG_ATOM_ATTACK_HAND,
            COMSIG_ATOM_EXITED,
            COMSIG_ATOM_UPDATE_OVERLAYS));
        ((atom)parent).remove_traits(Dm.list(TRAIT_DISK_VERIFIER, TRAIT_CAN_STRIP, TRAIT_CAN_USE_NUKE), NUKE_OP_MINION_TRAIT);
    }

    // tg: code/datums/components/nuclear_bomb_operator.dm:51
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref disky);
        on_disk_collected = null;
        add_disk_overlays = null;
        return base.Destroy(force);
    }

    /// Drop the disk on the floor, if we have it
    // tg: code/datums/components/nuclear_bomb_operator.dm:58
    public virtual void drop_disky()
    {
        var held_disk = disky?.resolve() as obj_item_disk_nuclear;
        if (held_disk == null)
            return;
        var mob_parent = (mob)parent;
        Waiting.NoSleep(held_disk.forceMove(mob_parent.drop_location() as atom));
        mob_parent.visible_message(span_danger(I18n.T("[] drops [] onto the ground!", mob_parent, held_disk)));
        disky = null;
        mob_parent.update_appearance(updates: UPDATE_ICON);
    }

    /// Add details about carrying the nuke disc to examination.
    // tg: code/datums/components/nuclear_bomb_operator.dm:69
    [SignalHandler]
    public virtual void on_examine(atom parent_atom = null, mob examiner = null, DmList examine_list = null)
    {
        var held_disk = disky?.resolve() as obj_item_disk_nuclear;
        if (held_disk == null)
            return;
        var mob_parent = (mob)parent;
        Dm.append(ref examine_list, span_notice(I18n.T("Wait... [] [] holding []?", mob_parent.p_are(), mob_parent.p_they(), held_disk)));
    }

    /// Drop the disk when we are killed
    // tg: code/datums/components/nuclear_bomb_operator.dm:78
    [SignalHandler]
    public virtual void on_death(atom parent_atom = null)
    {
        drop_disky();
    }

    /// Try to pick up the disk, put it down, or open the nuke panel
    // tg: code/datums/components/nuclear_bomb_operator.dm:83
    [SignalHandler]
    public virtual object owner_attacked_atom(atom parent_atom = null, atom attacked_target = null, object proximity = null, DmList modifiers = null)
    {
        if (!Dm.truthy(proximity))
            return null;
        if (!Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK)))
            return null;
        var held_disk = disky?.resolve() as obj_item_disk_nuclear;
        if (held_disk != null)
            return try_put_down_disk(held_disk, attacked_target);

        if (attacked_target is obj_item_disk_nuclear potential_disky)
            return try_pick_up_disk(potential_disky);

        if (attacked_target is obj_machinery_nuclearbomb)
        {
            Waiting.NoSleep(attacked_target.ui_interact(parent as mob));
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }
        return null;
    }

    /// Picks up the nuke disk, if it can be picked up
    // tg: code/datums/components/nuclear_bomb_operator.dm:100
    public virtual object try_pick_up_disk(obj_item_disk_nuclear potential_disky = null)
    {
        if (Dm.truthy(potential_disky.anchored))
            return null;
        var mob_parent = (mob)parent;
        Waiting.NoSleep(potential_disky.forceMove(mob_parent));
        disky = WEAKREF(potential_disky) as datum_weakref;
        mob_parent.update_appearance(updates: UPDATE_ICON);
        mob_parent.balloon_alert(mob_parent, I18n.T("disk secured!"));
        on_disk_collected?.InvokeAsync(potential_disky);
        return null;
    }

    /// Uses the disk on clicked atom, or places it on the ground
    // tg: code/datums/components/nuclear_bomb_operator.dm:111
    public virtual object try_put_down_disk(obj_item_disk_nuclear held_disk = null, atom attacked_target = null)
    {
        var mob_parent = (mob)parent;
        if (!isopenturf(attacked_target))
        {
            Waiting.Detach(held_disk.melee_attack_chain(mob_parent, attacked_target)); // INVOKE_ASYNC(held_disk, TYPE_PROC_REF(/obj/item, melee_attack_chain), mob_parent, attacked_target)
            mob_parent.do_item_attack_animation(attacked_target, used_item: held_disk, animation_type: ATTACK_ANIMATION_BLUNT);
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }

        Waiting.NoSleep(held_disk.forceMove(attacked_target));
        disky = null;
        mob_parent.balloon_alert(mob_parent, I18n.T("disk dropped!"));
        mob_parent.update_appearance(updates: UPDATE_ICON);
        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    /// Don't hold onto the reference if we lose the disk somehow
    // tg: code/datums/components/nuclear_bomb_operator.dm:125
    [SignalHandler]
    public virtual void atom_exited_owner(atom parent_atom = null, atom_movable gone = null)
    {
        var held_disk = disky?.resolve() as obj_item_disk_nuclear;
        if (held_disk != gone)
            return;
        disky = null;
        var mob_parent = (mob)parent;
        mob_parent.update_appearance(updates: UPDATE_ICON);
    }

    /// Display any disk-related overlays which need displaying
    // tg: code/datums/components/nuclear_bomb_operator.dm:135
    [SignalHandler]
    public virtual void on_update_overlays(atom parent_atom = null, DmList overlays = null)
    {
        if (disky?.resolve() == null)
            return;
        if (parent is not mob mob_parent || mob_parent.stat == DEAD)
            return;
        add_disk_overlays?.InvokeAsync(overlays);
    }
}
