// Anomaly Station code, not a translation of tg: the radial's entries for tg's drags of a thing onto oneself.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// DEVIATION(DV898): tg does several things when a player drags an item or a mob onto his own sprite: a bag opens, a defibrillator or
// a watertank comes off the back into the hand, a skateboard or a desk bell is picked up, a wheelchair folds, a headset or a PDA is
// used, a page comes out of the pH booklet, a grabbed small animal is held, a pet's strip menu opens, a xenomorph devours its grabbed
// prey, a cyborg gives a ride, a MULEbot loads a crate. First person never shows the own body under the pointer, so the radial offers
// each of those drags on the held or looked-at thing, labelled by what it does. Choosing it sends tg's own drag of the thing onto the
// player's mob (the client's DropOntoSelf), which runs every check again and says the receiver's messages.
//
// The answers are asked quietly in tg's order (drag_drop.dm:27 base_mouse_drop_handler): the thing's COMSIG_MOUSEDROP_ONTO listeners
// first (the first to cancel decides), then the drag's reach and usability checks, then the thing's mouse_drop_dragged and the own
// mob's mouse_drop_receive. A human's strip menu (Strip) and the fireman carry (Carry) have entries of their own in RadialExtras.

public static class OntoSelf
{
    /// <summary>The label of a drag that opens the thing's storage.</summary>
    public static string OpenLabel => I18n.T("Open");

    /// <summary>The label of a drag that puts the thing (or what it folds into) in the hand.</summary>
    public static string PickUpLabel => I18n.T("Pick up");

    /// <summary>The label of a drag that uses the thing in hand (tg's <c>attack_self</c>).</summary>
    public static string UseLabel => I18n.T("Use in hand");

    /// <summary>
    /// The radial's entries for <paramref name="user"/>'s drag of <paramref name="thing"/> onto his own mob, as tg's receivers of that drag
    /// would act on it now (at most one: the drag runs one receiver's action), empty when none would. Quiet: no message, no change.
    /// </summary>
    public static List<(RadialExtra Kind, string Label)> Of(mob_living user, atom_movable thing)
    {
        var entries = new List<(RadialExtra, string)>();
        if (user == null || thing == null || thing == user || QDELETED(thing) || QDELETED(user) || thing.loc == null)
            return entries;
        // tg's MouseDrop takes a drag only of a thing the client sees (a map object or one on the HUD): his own or within reach
        if (thing.loc != user && !isturf(thing.loc) && thing.loc.loc != user)
            return entries;
        if (Answer(user, thing) is { } entry)
            entries.Add(entry);
        return entries;
    }

    private static (RadialExtra, string)? Answer(mob_living user, atom_movable thing)
    {
        // drag_drop.dm:29: SEND_SIGNAL(src, COMSIG_MOUSEDROP_ONTO, over, user), each listener in the order it registered
        object listeners = thing._listen_lookup?[COMSIG_MOUSEDROP_ONTO];
        if (listeners is DmList list)
        {
            for (int i = 1; i <= list.Count; i++)
            {
                if (OnMousedropOnto(list[i] as datum, user, thing, out (RadialExtra, string)? answer))
                    return answer;
            }
        }
        else if (OnMousedropOnto(listeners as datum, user, thing, out (RadialExtra, string)? answer))
            return answer;

        // drag_drop.dm:43: the thing's mouse_drop_dragged, then the own mob's mouse_drop_receive, where one would act (asked first: they are
        // quiet), behind the drag's reach and usability (drag_drop.dm:34-41; tg's can_perform_action speaks its refusal, which the server
        // mutes on a hover). The own mob's COMSIG_MOUSEDROPPED_ONTO (drag_drop.dm:31) has no listener on a mob.
        (RadialExtra, string)? receiver = Dragged(user, thing) ?? Received(user, thing);
        return receiver != null && DragPasses(user, thing) ? receiver : null;
    }

    // Whether the listener would cancel the drag (COMPONENT_CANCEL_MOUSEDROP_ONTO), with the entry for what it does then (null: nothing).
    private static bool OnMousedropOnto(datum listener, mob_living user, atom_movable thing, out (RadialExtra, string)? answer)
    {
        answer = null;
        switch (listener)
        {
            case datum_storage storage when storage.parent == thing:
                // storage.dm:801 on_mousedrop_onto, over == user: tg's open_storage
                if (Dm.truthy(ismecha(user.loc)) || Dm.truthy(user.incapacitated) || !Dm.truthy(user.canUseStorage()))
                    return false;
                if (!Dm.truthy(Waiting.NoSleep(user.can_perform_action(thing, Dm.bitor(FORBID_TELEKINESIS_REACH, ALLOW_RESTING)))))
                    return false;
                answer = (RadialExtra.OntoSelf, OpenLabel);
                return true;
            case datum_element_drag_pickup:
                // drag_pickup.dm:20 pick_up, over == user: put_in_hands (an item already in a hand stays where it is)
                if (!Dm.truthy(Waiting.NoSleep(user.can_perform_action(thing, FORBID_TELEKINESIS_REACH))) || Dm.truthy(thing.anchored))
                    return false;
                if (thing.loc == user && thing is obj_item worn && !Dm.truthy(worn.can_mob_unequip(user)))
                    return true;
                if (thing is not obj_item held || !Dm.truthy(user.is_holding(held)))
                    answer = (RadialExtra.OntoSelf, PickUpLabel);
                return true;
            case datum_element_can_be_held holdable:
                // can_be_held.dm:24 on_mousedrop_onto: the aggressively grabbed mob picked up (mob_try_pickup)
                if (thing is not mob_living small || !Dm.truthy(holdable.trying_to_hold_mob(user, small)))
                    return false;
                answer = (RadialExtra.OntoSelf, PickUpLabel);
                return true;
            case datum_element_drag_to_activate:
                // drag_activation.dm:19 activate: attack_self, the own mob being no screen object
                if (!Dm.truthy(Waiting.NoSleep(user.can_perform_action(thing, FORBID_TELEKINESIS_REACH))))
                    return false;
                answer = (RadialExtra.OntoSelf, UseLabel);
                return true;
            case datum_element_strippable strippable when thing is not mob_living_carbon_human:
                return StripMenu(strippable, user, thing, out answer); // a human's is RadialExtras' own Strip, asked once there
            default:
                return false;
        }
    }

    // strippable.dm:36 mouse_drop_onto, over == user: the strip menu of a mob that is no human opens.
    private static bool StripMenu(datum_element_strippable strippable, mob_living user, atom_movable thing, out (RadialExtra, string)? answer)
    {
        answer = null;
        // COMSIG_MOB_STRIP_MENU_OPEN: can_be_held blocks it for the mob being grabbed to be picked up (can_be_held.dm:33)
        if (thing is mob_living small && LocomotionSeam.ListenerOf<datum_element_can_be_held>(thing, COMSIG_MOB_STRIP_MENU_OPEN) is { } holdable
            && Dm.truthy(holdable.trying_to_hold_mob(user, small)))
            return false;
        if (!Dm.truthy(Waiting.NoSleep(user.can_perform_action(thing, Dm.bitor(FORBID_TELEKINESIS_REACH, ALLOW_RESTING)))))
            return false;
        if ((iscyborg(user) || isbot(user)) && !Dm.truthy(user.combat_mode))
            return false;
        if (user is mob_living_carbon_alien_adult alien && Dm.eq(alien.grab_state, GRAB_AGGRESSIVE) && alien.pulling == thing)
            return false;
        if (strippable.should_strip_proc_path != null && !Dm.truthy(Waiting.NoSleep(Dm.Call(thing, strippable.should_strip_proc_path as string, user))))
            return false;
        answer = (RadialExtra.Strip, I18n.T("Strip"));
        return true;
    }

    // drag_drop.dm:34-41: both within reach of the user and the user able to act with both sides' mouse drop flags, asked without the messages
    private static bool DragPasses(mob_living user, atom_movable thing)
    {
        object combined_atom_flags = Dm.bitor(thing.interaction_flags_atom, user.interaction_flags_atom);
        if (Dm.truthy(Dm.bitand(combined_atom_flags, INTERACT_ATOM_MOUSEDROP_IGNORE_CHECKS)))
            return true;
        if (!Dm.truthy(Dm.bitand(combined_atom_flags, INTERACT_ATOM_MOUSEDROP_IGNORE_ADJACENT))
            && (!Dm.truthy(Waiting.NoSleep(thing.IsReachableBy(user))) || !Dm.truthy(Waiting.NoSleep(user.IsReachableBy(user)))))
            return false;
        if (Dm.truthy(Dm.bitand(combined_atom_flags, INTERACT_ATOM_MOUSEDROP_IGNORE_USABILITY)))
            return true;
        return Dm.truthy(Waiting.NoSleep(user.can_perform_action(thing, Dm.bitor(Dm.bitor(thing.interaction_flags_mouse_drop, user.interaction_flags_mouse_drop), BYPASS_ADJACENCY))));
    }

    // The thing's own mouse_drop_dragged with over the user's mob, where it acts
    private static (RadialExtra, string)? Dragged(mob_living user, atom_movable thing)
    {
        switch (thing)
        {
            case obj_item_radio_headset:
                // headset.dm:105: attack_self
                return (RadialExtra.OntoSelf, UseLabel);
            case obj_vehicle_ridden_scooter_skateboard board when user is mob_living_carbon:
                // scooter.dm:170 pick_up_board (scooter.dm:177): not incapacitated, beside it, no one on it
                if (Dm.truthy(user.incapacitated) || !Dm.truthy(Waiting.NoSleep(board.Adjacent(user))) || Dm.truthy(board.has_buckled_mobs()))
                    return null;
                return (RadialExtra.OntoSelf, PickUpLabel);
            case obj_vehicle_ridden_wheelchair chair:
                // wheelchair.dm:100: a foldable chair no one sits in, folded into a human's hand
                if (chair.foldabletype == null || !ishuman(user) || Dm.truthy(chair.has_buckled_mobs()))
                    return null;
                return (RadialExtra.OntoSelf, I18n.T("Fold up"));
            case obj_structure_desk_bell:
                // desk_bell.dm:117: the bell taken into the hand
                return (RadialExtra.OntoSelf, PickUpLabel);
            case obj_item_ph_booklet booklet:
                // chemistry/items.dm:47: a page torn out into the active hand
                return Dm.truthy(booklet.number_of_pages) ? (RadialExtra.OntoSelf, I18n.T("Take a page")) : null;
            default:
                return null;
        }
    }

    // The own mob's mouse_drop_receive of the thing, where it acts (a human's buckle handling is the carries')
    private static (RadialExtra, string)? Received(mob_living user, atom_movable thing)
    {
        switch (user)
        {
            case mob_living_carbon_alien_adult alien when thing is mob_living:
                // alien adult.dm:108 devour_lad: the grabbed prey it faces (can_consume)
                return Dm.truthy(alien.can_consume(thing)) ? (RadialExtra.OntoSelf, I18n.T("Devour")) : null;
            case mob_living_basic_bot_mulebot mule:
                // mulebot_delivery.dm:22 load (mulebot_delivery.dm:46): nothing loaded yet, a crate on the floor (anything when its load check
                // wire is cut) with no one on it or in it
                if (mule.load != null || Dm.truthy(thing.anchored) || !isturf(thing.loc) || Dm.truthy(isdead(thing)) || thing is obj_effect_dummy_phased_mob)
                    return null;
                if (thing is not obj_structure_closet_crate && !Dm.truthy(mule.wires?.is_cut(WIRE_LOADCHECK)))
                    return null;
                if (thing is obj && (Dm.truthy(thing.has_buckled_mobs()) || HoldsMob(thing)))
                    return null;
                return (RadialExtra.OntoSelf, I18n.T("Load"));
            case mob_living_silicon_robot borg when thing is mob_living rider:
                // buckling.dm:49 mouse_drop_receive, robot.dm:926 mouse_buckle_handling: out of combat mode, the rider buckled to him; robot.dm:931
                // is_buckle_possible's refusals are asked first, as they speak to the room, and so are the lockdown and the low power its
                // can_perform_action refuses (robot.dm:612)
                if (Dm.truthy(borg.lockcharge) || Dm.truthy(borg.low_power_mode) || !Dm.truthy(borg.can_buckle) || Dm.truthy(borg.combat_mode) || Dm.@in(rider, borg.buckled_mobs) || Dm.truthy(borg.incapacitated)
                    || !HAS_TRAIT(rider, TRAIT_CAN_MOUNT_CYBORGS) || borg.model != null && !Dm.truthy(borg.model.allow_riding))
                    return null;
                return Dm.truthy(Waiting.NoSleep(borg.is_user_buckle_possible(rider, user, check_loc: Dm.FALSE))) ? (RadialExtra.OntoSelf, I18n.T("Give a ride")) : null;
            default:
                // a human's buckle handling starts the carries (RadialExtras' Carry and Piggyback)
                return null;
        }
    }

    // locate(/mob) in the thing's contents
    private static bool HoldsMob(atom_movable thing)
    {
        foreach (mob _ in Dm.each<mob>(thing.contents))
            return true;
        return false;
    }
}
