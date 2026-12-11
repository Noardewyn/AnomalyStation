using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// M8y slice D (D230): the radial context menu's Buckle, Unbuckle, Pull and Stop pulling, beyond tg's screentips; M8z adds Climb (slice C) and Strip (slice B, D238);
// ui-overhaul.md section 6, slice E adds Offer item (tg's give, which was the give key's). Not tg code: the host's
// screentip sink adds them after tg's own entries (a label tg already gives is not repeated). They are advisory, as tg's are: the choice
// runs tg's own action (the drag of oneself onto the thing, the empty hand's click, the ctrl-click, the stop-pulling keybinding), which
// checks everything again. DEVIATION(DV139).

/// <summary>An entry of the radial beyond tg's context (D230).</summary>
public enum RadialExtra : byte
{
    /// <summary>Oneself buckled to the thing: tg's drag of oneself onto it (<c>mouse_buckle_handling</c>, <c>user_buckle_mob</c>).</summary>
    Buckle = 1,

    /// <summary>The one buckled to the thing unbuckled: tg's empty hand's click (<c>/atom/movable/attack_hand</c>, <c>user_unbuckle_mob</c>).</summary>
    Unbuckle = 2,

    /// <summary>The thing pulled: tg's ctrl-click (<c>base_click_ctrl</c>, <c>start_pulling</c>).</summary>
    Pull = 3,

    /// <summary>The pulled thing let go: tg's stop-pulling keybinding (<c>stop_pulling</c>).</summary>
    StopPulling = 4,

    /// <summary>D238: oneself climbed onto (or over) the thing: tg's drag of oneself onto a climbable (<c>/datum/element/climbable</c>'s <c>mousedrop_receive</c>).</summary>
    Climb = 5,
    /// <summary>A human dragged onto oneself: tg's strip menu (<c>/datum/element/strippable</c>'s <c>mouse_drop_onto</c>, M8z slice B, D238).</summary>
    Strip = 6,

    /// <summary>
    /// DV898: the held or looked-at thing dragged onto oneself where one of tg's receivers of that drag acts (a bag opened, a watertank taken off
    /// the back, a wheelchair folded, a pet's strip menu; <see cref="OntoSelf"/>), labelled by what it does.
    /// </summary>
    OntoSelf = 17,

    /// <summary>DV639: oneself into (or onto) the thing whose tg <c>mouse_drop_receive</c> would take him: tg's drag of oneself onto it (an exosuit's <c>mob_try_enter</c>, a netpod's, a scanner's or a chair's <c>close_machine</c>, a disposal bin's <c>stuff_mob_in</c>, the photocopier, a morgue tray; <see cref="atom_movable.dm_climb_in_label"/>).</summary>
    Enter = 7,

    /// <summary>DV503: the table flipped over or back upright (tg's empty hand's right click, which no longer flips: <c>radial_flip</c>).</summary>
    Flip = 8,

    /// <summary>DV640: oneself into an open closet: tg's step onto its tile and the hand's close from there (<see cref="ClimbIn.StepInto"/>).</summary>
    StepIn = 9,

    /// <summary>DV690 (package T, slice T4c): a lying carbon turned face up or face down (not in tg: <c>mob_living.radial_turn_over</c>, a do_after).</summary>
    TurnOver = 10,

    /// <summary>
    /// DV139 (ui-overhaul.md section 6, slice E): the held item offered to the mob, tg's <c>/mob/living/proc/give(offered)</c>
    /// (living_item_handling.dm:130), which was the give key's.
    /// </summary>
    Offer = 11,

    /// <summary>
    /// DV694 (the inventory's right-click wheel): one of tg's action buttons of an item the player holds or wears (tg grants an item's actions
    /// there only: <c>item_action_slot_check</c>), by the action's name; picking it is tg's click on that button (<c>action_button/Click</c>).
    /// </summary>
    ItemAction = 12,

    /// <summary>
    /// DV694 (both wheels): one of the thing's tg verbs that the player could use on it now (a src verb, <see cref="TargetVerbs"/>), by the verb's
    /// name; picking it is tg's verb call on the thing (SSverbs' <c>invoke_verb</c>).
    /// </summary>
    Verb = 13,

    /// <summary>
    /// DV703: a standing body turned to face the user after a do_after (a player's view turned by their client), so its front can be aimed at in 3D
    /// (<see cref="LocomotionSeam.TurnAround"/>); a lying one has <see cref="TurnOver"/>.
    /// </summary>
    TurnAround = 14,

    /// <summary>
    /// DV891: the lying body the user holds in an aggressive grab lifted over his shoulders: tg's drag of that body onto oneself
    /// (<c>/mob/living/carbon/human/mouse_buckle_handling</c>, human.dm:870, which starts <c>fireman_carry</c>).
    /// </summary>
    Carry = 15,

    /// <summary>
    /// DV891: oneself onto the back of the human who holds him in an aggressive grab: tg's drag of oneself onto that human
    /// (<c>mouse_buckle_handling</c>, which starts <c>piggyback</c>).
    /// </summary>
    Piggyback = 16,

    /// <summary>
    /// DV1340: the grip on the mob the user pulls tightened outside combat mode, where his ctrl-click on it lets go (DV66): tg's ctrl-click on the
    /// pulled mob (<c>grab</c>, <c>grabbedby</c>, <c>grippedby</c>, living_defense.dm:359-392), labelled with tg's own words for that click
    /// (human_context.dm:12-17: Grip, Choke, Strangle).
    /// </summary>
    Grip = 18,
}

public static class RadialExtras
{
    /// <summary>The label of <see cref="RadialExtra.Offer"/>: the words of tg's own screentip for it (carbon_context.dm), which the host leaves out of tg's entries.</summary>
    public static string OfferLabel => I18n.T("Offer item");

    /// <summary>
    /// The entries of D230 and D238 that <paramref name="user"/> can use on <paramref name="target"/> now, with their labels, in this order: Buckle
    /// (a thing he can buckle himself to, as tg's <c>is_user_buckle_possible</c> of a drag), Unbuckle (a thing with someone buckled to it,
    /// his active hand empty), Climb in or Climb on (a thing whose tg drop of him would take him, DV639, or an open closet, DV640), Climb (a climbable tg's drag would start climbing), Pull (a thing tg lets him pull) or Stop pulling (the thing he pulls), and Strip (a human whose strip menu
    /// tg's drag of him onto oneself would open: <c>should_strip</c> and <c>can_perform_action</c>), Offer item (slice E: a living mob tg's
    /// <c>give</c> would offer his held item to, <see cref="CanOffer"/>), Turn over (DV690: a lying carbon), and Carry and Piggyback (DV891: the
    /// human carries, <see cref="CanCarry"/> and <see cref="CanPiggyback"/>). Only for a movable on a turf next to him (tg's <c>Adjacent</c>);
    /// none for himself. Before them (DV694): an own item's action
    /// buttons, and the thing's tg verbs he could use on it where it is (<see cref="TargetVerbs"/>, an item of his inventory too). Called in the tick (the hover).
    /// </summary>
    public static List<(RadialExtra Kind, string Label)> Of(mob user, atom target)
    {
        var entries = new List<(RadialExtra, string)>();
        // DV694: an item of the own inventory offers its action buttons (none for one in a bag, as tg grants none there); the rest is for things on a turf
        if (target is obj_item own)
        {
            foreach ((datum_action action, _) in ItemButtons(user, own))
                entries.Add((RadialExtra.ItemAction, action.name));
        }
        // DV694: the thing's tg verbs the player could use on it where it is (both wheels)
        foreach (TargetVerb verb in TargetVerbs.For(user, target))
            entries.Add((RadialExtra.Verb, verb.Name));
        // DEVIATION(DV898): tg's drags of the thing onto the own sprite, which first person never shows (the held thing too)
        if (user is mob_living dragger && target is atom_movable dragged)
            entries.AddRange(OntoSelf.Of(dragger, dragged));
        if (user is not mob_living living || target is not atom_movable thing || thing == user || QDELETED(thing) || QDELETED(user)
            || !isturf(thing.loc) || !Dm.truthy(Waiting.NoSleep(thing.Adjacent(user))))
            return entries;
        if (Dm.truthy(thing.can_buckle) && thing is not mob)
        {
            if (living.buckled != thing && Dm.truthy(Waiting.NoSleep(thing.is_user_buckle_possible(living, user, check_loc: Dm.FALSE))))
                entries.Add((RadialExtra.Buckle, I18n.T("Buckle")));
            if (Dm.truthy(thing.has_buckled_mobs()) && user.get_active_held_item() == null)
                entries.Add((RadialExtra.Unbuckle, I18n.T("Unbuckle")));
        }
        // DEVIATION(DV639): the thing's own receiver would take him (asked quietly; it speaks on the choice), and tg's drag reaches it;
        // a type whose receiver is not ported keeps none (the drag would be refused, D132)
        if (thing.dm_climb_in_label(living) is string climb_in && !InertSeam.HasUndeclaredOverride(thing, "mouse_drop_receive"))
        {
            if (thing is obj_structure_closet)
                entries.Add((RadialExtra.StepIn, climb_in)); // DEVIATION(DV640): no drop; the step in and the close
            else if (ClimbIn.DropPasses(living, thing))
                entries.Add((RadialExtra.Enter, climb_in));
        }
        if (CanClimb(living, thing))
            entries.Add((RadialExtra.Climb, I18n.T("Climb")));
        if (thing is obj_structure_table table && Dm.truthy(table.can_flip))
            entries.Add((RadialExtra.Flip, Dm.truthy(table.is_flipped) ? I18n.T("Flip upright") : I18n.T("Flip")));
        if (living.pulling == thing)
        {
            entries.Add((RadialExtra.StopPulling, I18n.T("Stop pulling")));
            if (thing is mob_living gripped && GripLabel(living, gripped) is string grip) // DEVIATION(DV1340)
                entries.Add((RadialExtra.Grip, grip));
        }
        else if (Dm.truthy(Dm.bitand(living.mobility_flags, MOBILITY_PULL)) && Dm.truthy(thing.can_be_pulled(user, living.pull_force)))
            entries.Add((RadialExtra.Pull, I18n.T("Pull")));
        // DEVIATION(DV703): tg's 2D sprite shows a body's front from any side; in 3D its back hides it until it is turned to face the user (a lying
        // body has Turn over instead)
        // Turn around and Strip ask tg's same check of the same thing: asked once, so a refusal is said once (tg's line, muted on a hover)
        bool? canAct = null;
        bool CanAct() => canAct ??= Dm.truthy(Waiting.NoSleep(user.can_perform_action(thing, Dm.bitor(FORBID_TELEKINESIS_REACH, ALLOW_RESTING))));
        if (thing is mob_living body && body.body_position == STANDING_UP && CanAct())
            entries.Add((RadialExtra.TurnAround, I18n.T("Turn around")));
        if (thing is mob_living_carbon_human victim && Dm.truthy(victim.should_strip(user)) && CanAct())
            entries.Add((RadialExtra.Strip, I18n.T("Strip")));
        if (thing is mob_living taker && CanOffer(living, taker)) // DEVIATION(DV139): slice E's Offer item, the give key's
            entries.Add((RadialExtra.Offer, OfferLabel));
        if (thing is mob_living lying && lying.dm_can_be_turned_over) // DEVIATION(DV690)
            entries.Add((RadialExtra.TurnOver, I18n.T("Turn over")));
        // DEVIATION(DV891): the drags tg starts the carries with go onto the own sprite, which first person never shows
        if (living is mob_living_carbon_human holder && thing is mob_living_carbon carried && CanCarry(holder, carried))
            entries.Add((RadialExtra.Carry, CarryLabel));
        if (thing is mob_living_carbon_human carrier && living is mob_living_carbon rider && CanPiggyback(rider, carrier))
            entries.Add((RadialExtra.Piggyback, PiggybackLabel));
        return entries;
    }

    /// <summary>
    /// DV1340: the label of <see cref="RadialExtra.Grip"/> for <paramref name="puller"/> and the mob he pulls, or null when it is not offered: only
    /// outside combat mode (in it his ctrl-click tightens the grip itself, with tg's own entry for it), while the grip can tighten (tg's
    /// <c>max_grab</c>, grippedby) and tg's grabbedby would go on to tighten it (the mob pushable and not push immune, no pacifist past the
    /// aggressive grab). The words are tg's screentip's for the next grip (human_context.dm:12-17).
    /// </summary>
    public static string GripLabel(mob_living puller, mob_living pulled)
    {
        if (puller == pulled || puller.pulling != pulled || Dm.truthy(puller.combat_mode) || puller.grab_state >= puller.max_grab
            || !Dm.truthy(Dm.bitand(pulled.status_flags, CANPUSH)) || HAS_TRAIT(pulled, TRAIT_PUSHIMMUNE)
            || puller.grab_state >= GRAB_AGGRESSIVE && HAS_TRAIT(puller, TRAIT_PACIFISM))
            return null;
        return puller.grab_state switch
        {
            GRAB_PASSIVE => I18n.T("Grip"),
            GRAB_AGGRESSIVE => I18n.T("Choke"),
            GRAB_NECK => I18n.T("Strangle"),
            _ => null,
        };
    }

    /// <summary>The label of <see cref="RadialExtra.Carry"/>.</summary>
    public static string CarryLabel => I18n.T("Carry");

    /// <summary>The label of <see cref="RadialExtra.Piggyback"/>.</summary>
    public static string PiggybackLabel => I18n.T("Piggyback");

    /// <summary>
    /// DV891: whether <paramref name="holder"/>'s drag of <paramref name="body"/> onto himself would start tg's fireman carry now, asked quietly:
    /// the drag's checks (drag_drop.dm:27; the body's strip menu stays shut, as <c>should_strip</c> says no to a carrier, human_stripping.dm:26)
    /// and <c>mouse_buckle_handling</c>'s way to <c>fireman_carry</c> (human.dm:870): he holds the body in an aggressive grab, is conscious, and
    /// the body is a lying human that rides no one.
    /// </summary>
    public static bool CanCarry(mob_living_carbon_human holder, mob_living_carbon body)
        => holder != body && holder.pulling == body && holder.grab_state == GRAB_AGGRESSIVE && !IS_UNCONSCIOUS_OR_CRIT(holder)
            && body.buckled == null && Dm.truthy(holder.can_be_firemanned(body)) && ClimbIn.DragPasses(holder, body, holder);

    /// <summary>
    /// DV891: whether <paramref name="rider"/>'s drag of himself onto <paramref name="carrier"/> would start tg's piggyback now, asked quietly: the
    /// drag's checks (<see cref="ClimbIn.DropPasses"/>) and <c>mouse_buckle_handling</c>'s way to <c>piggyback</c> (human.dm:870): the carrier
    /// holds him in an aggressive grab and is conscious, and <c>can_piggyback</c> takes him; one who rides already is not offered it.
    /// </summary>
    public static bool CanPiggyback(mob_living_carbon rider, mob_living_carbon_human carrier)
        => rider != carrier && carrier.pulling == rider && carrier.grab_state == GRAB_AGGRESSIVE && !IS_UNCONSCIOUS_OR_CRIT(carrier)
            && rider.buckled == null && Dm.truthy(carrier.can_piggyback(rider)) && ClimbIn.DropPasses(rider, carrier);

    /// <summary>
    /// DV503, DV640, DV703: the radial's entry <paramref name="label"/> that is no click (<c>ContextHintAction.Extra</c>: Flip, a closet's Climb in) picked on <paramref name="target"/>: run only
    /// when <see cref="Of"/> offers it for the target now, with usr the player's mob, detached as BYOND runs a verb.
    /// </summary>
    public static void Pick(client player, atom target, string label)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!player.dm_connected || player.gc_destroyed != null || player.mob is not mob user || target == null)
            return;
        if (target is obj_item own)
        {
            // DV694: tg's click on the item's action button of that name, as the button's own click (its can_use, cooldown and Trigger)
            foreach ((datum_action action, atom_movable_screen_movable_action_button button) in ItemButtons(user, own))
            {
                if (action.name != label)
                    continue;
                ClientSeam.Click(player, button, ClientSeam.ClickParams(LEFT_CLICK, false, false, false, 0, 0, button.screen_loc));
                return;
            }
        }
        // DV694: a verb of the thing the wheels offer now: tg's verb call on it with usr the player's mob (SSverbs' invoke_verb, as BYOND runs a verb)
        foreach (TargetVerb verb in TargetVerbs.For(user, target))
        {
            if (verb.Name != label || SSverbs == null)
                continue;
            World verbWorld = World.Current;
            object verbUsr = verbWorld.usr;
            try
            {
                verbWorld.usr = user;
                Waiting.Detach(SSverbs.invoke_verb(target, verb.Path, Dm.list(), user));
            }
            finally
            {
                verbWorld.usr = verbUsr;
            }
            return;
        }
        // DV694: a click of the world wheel (HintExtras.Clicks): tg's click with its modifiers on the thing, as the client's own click sends it
        foreach (ScreentipHint click in HintExtras.Clicks(user, target))
        {
            if (click.Label != label)
                continue;
            string screenLoc = target is atom_movable shown && ClientSeam.IsScreenTarget(player, target)
                ? (Dm.@in(shown, player.screen) ? shown : ClientSeam.ScreenHolderOf(player, shown))?.screen_loc
                : null;
            ClientSeam.Click(player, target, ClientSeam.ClickParams(click.Button, click.Shift, click.Ctrl, click.Alt, 16, 16, screenLoc));
            return;
        }
        foreach ((RadialExtra kind, string offered) in Of(user, target))
        {
            if (offered != label || !(kind == RadialExtra.Grip && target is mob_living && user is mob_living || kind == RadialExtra.Flip && target is obj_structure_table || kind == RadialExtra.StepIn && target is obj_structure_closet && user is mob_living
                || kind is RadialExtra.TurnOver or RadialExtra.Offer && target is mob_living || kind == RadialExtra.TurnAround && target is mob_living && user is mob_living))
                continue;
            World world = World.Current;
            object caller_usr = world.usr;
            try
            {
                world.usr = user;
                if (kind == RadialExtra.Grip)
                    Waiting.Detach(Grip((mob_living)user, (mob_living)target));
                else if (kind == RadialExtra.TurnAround)
                    Waiting.Detach(LocomotionSeam.TurnAround(world, (mob_living)user, (mob_living)target));
                else if (target is obj_structure_table table)
                    Waiting.Detach(table.radial_flip(user));
                else if (kind == RadialExtra.StepIn)
                    Waiting.Detach(ClimbIn.StepInto((obj_structure_closet)target, (mob_living)user));
                else if (kind == RadialExtra.Offer)
                    Waiting.Detach(((mob_living)user).give((mob_living)target)); // DV139: tg's give, which checks everything again
                else
                    Waiting.Detach(((mob_living)target).radial_turn_over(user)); // DV690
            }
            finally
            {
                world.usr = caller_usr;
            }
            return;
        }
    }

    // DEVIATION(DV1340): what tg's ctrl-click on the pulled mob does (mob_living.base_click_ctrl in combat mode, click_ctrl.dm:50): tg's grab and
    // its click delay
    private static async DmTask Grip(mob_living puller, mob_living pulled)
    {
        if (!Dm.eq(await puller.grab(pulled), GRAB_SKIP))
            puller.changeNext_move(CLICK_CD_MELEE);
    }

    // DEVIATION(DV139): slice E's Offer item: exactly when tg's give(offered) would go through to the offer (living_item_handling.dm:130-166): the
    // giver not offering already and not incapacitated, an item in his active hand that give takes (not an abstract one, unless a borg's to give, one
    // offered when pulled or a hand item), the taker not incapacitated and able to hold items. The adjacency is Of's (tg's IsReachableBy from beside him).
    private static bool CanOffer(mob_living giver, mob_living taker)
    {
        if (Dm.truthy(giver.has_status_effect(typeof(datum_status_effect_offering))) || Dm.truthy(giver.incapacitated) || Dm.truthy(taker.incapacitated)
            || !HAS_TRAIT(taker, TRAIT_CAN_HOLD_ITEMS))
            return false;
        return giver.get_active_held_item() is obj_item item && (!Dm.truthy(Dm.bitand(item.item_flags, ABSTRACT)) || HAS_TRAIT(item, TRAIT_BORG_GIVE)
            || HAS_TRAIT(item, TRAIT_OFFERED_WHEN_PULLED) || Dm.truthy(Dm.bitand(item.item_flags, HAND_ITEM)));
    }

    // DV694: the action buttons tg shows the user for the item: his own actions whose target it is, each with its button on his HUD
    // (action.viewers[hud], what the action bar draws; the client's screen entry names the same item, ScreenEntry.ActionTarget)
    private static IEnumerable<(datum_action Action, atom_movable_screen_movable_action_button Button)> ItemButtons(mob user, obj_item item)
    {
        if (user == null || item == null || QDELETED(user) || QDELETED(item) || user.hud_used is not datum_hud hud)
            yield break;
        foreach (datum_action action in Dm.each_cast<datum_action>(user.actions))
        {
            if (action != null && action.target == item && action.owner == user
                && action.viewers?[hud] is atom_movable_screen_movable_action_button button && !QDELETED(button))
                yield return (action, button);
        }
    }

    // DEVIATION(DV156): tg's climbable element would start a climb on the drag (mousedrop_receive's checks and can_climb, asked of the thing's own element).
    private static bool CanClimb(mob_living user, atom_movable thing)
    {
        if (!HAS_TRAIT(thing, TRAIT_CLIMBABLE) || LocomotionSeam.ListenerOf<datum_element_climbable>(thing, COMSIG_MOUSEDROPPED_ONTO) is not { } element)
            return false;
        if (!HAS_TRAIT(user, TRAIT_FENCE_CLIMBER) && !HAS_TRAIT(user, TRAIT_CAN_HOLD_ITEMS))
            return false;
        return Dm.truthy(Dm.bitand(user.mobility_flags, MOBILITY_MOVE)) && Dm.truthy(Waiting.NoSleep(element.can_climb(thing, user)));
    }
}
