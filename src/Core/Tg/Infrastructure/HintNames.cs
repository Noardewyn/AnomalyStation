using System;
using System.Collections.Immutable;
using System.Linq;
using Anomaly.Core.DmShim;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

/// <summary>
/// DEVIATION(DV764): written names for clicks tg's screentip leaves unnamed, on chosen types. These are the clicks <see cref="HintExtras.Clicks"/>
/// can only label by the click itself ("Left click", "Alt-click"). Each name says what the click's tg proc does, in the words of its feedback text.
/// A row applies where the target's own tg proc for the click is the row type's (a subtype that overrides it is not named by it); of the rows
/// that apply to the chord, the first that names it now wins, so one chord can have a row per state (an empty hand's, a held tool's). A row whose
/// state check fails names nothing; where no row names the click and one that applies says its proc then does nothing or only refuses, the
/// click is no action at all (<see cref="DoesNothing"/>). Add rows one at a time, the more derived type first.
/// </summary>
public static partial class HintNames
{
    /// <summary>The Alt click, the chord the held item's strip names besides its in-hand use (<see cref="HintExtras.Held"/>).</summary>
    public static readonly ScreentipHint AltClick = Chord(LEFT_CLICK, alt: true);

    // DeadWithoutName: only for an Alt click (click_alt, click_alt_secondary), where tg's handler that blocks is the end of the click
    private static readonly ImmutableArray<(Type Type, string Proc, ScreentipHint Chord, Func<mob, atom, string> Name, bool DeadWithoutName)> Rows =
    [
        // tg: code/modules/projectiles/guns/ballistic/revolver.dm:230 (click_alt_secondary: only while held; off the hands only the refusal at :232)
        (typeof(obj_item_gun_ballistic_revolver_russian), "click_alt_secondary", Chord(RIGHT_CLICK, alt: true),
            (user, gun) => gun.loc == user ? I18n.T("Set trigger pause") : null, true),
        // tg: code/modules/projectiles/guns/ballistic/revolver.dm:43, :63 (spin_chamber: in range; its spin_delay cooldown is not checked)
        (typeof(obj_item_gun_ballistic_revolver), "click_alt", AltClick, (_, _) => I18n.T("Spin chamber"), false),
        // tg: code/modules/projectiles/guns/ballistic.dm:666 (click_alt: a removable suppressor, the gun held; else CLICK_ACTION_BLOCKING at :668
        // and :670 with nothing done, which also keeps the loot panel shut, _onclick/click_alt.dm:23)
        (typeof(obj_item_gun_ballistic), "click_alt", AltClick, (user, target) => target is obj_item_gun_ballistic gun && Dm.truthy(gun.suppressed)
            && Dm.truthy(gun.can_unsuppress) && Dm.truthy(user.is_holding(gun)) ? I18n.T("Remove suppressor") : null, true),
        // tg: code/modules/projectiles/guns/ballistic.dm:700 (attack_hand: a detachable magazine, the gun in the other hand, this one empty; else
        // the parent's attack_hand at :704, the pickup)
        (typeof(obj_item_gun_ballistic), "attack_hand", Chord(LEFT_CLICK), (user, target) => target is obj_item_gun_ballistic gun && !Dm.truthy(gun.internal_magazine)
            && gun.magazine != null && gun.loc == user && Dm.truthy(user.is_holding(gun)) && user.get_active_held_item() == null ? I18n.T("Eject magazine") : null, false),
        // tg: code/modules/projectiles/guns/ballistic.dm:549 item_interaction, the held tool's left click; refusals (a magazine that does not fit,
        // already loaded, not in hand, already suppressed) stay unnamed. :575-:594, "[name] attached": a suppressor on a held gun that takes one
        (typeof(obj_item_gun_ballistic), "item_interaction", Chord(LEFT_CLICK), (user, target) => target is obj_item_gun_ballistic gun
            && user.get_active_held_item() is obj_item_suppressor && Dm.truthy(gun.can_suppress) && Dm.truthy(user.is_holding(gun)) && !Dm.truthy(gun.suppressed)
            ? I18n.T("Attach suppressor") : null, false),
        // :554-:557, insert_magazine :507-:514, "[magazine_wording] loaded": a magazine of the gun's type into an empty detachable well
        (typeof(obj_item_gun_ballistic), "item_interaction", Chord(LEFT_CLICK), (user, target) => target is obj_item_gun_ballistic gun && !Dm.truthy(gun.internal_magazine)
            && user.get_active_held_item() is obj_item_ammo_box_magazine mag && gun.magazine == null && gun.accepted_magazine_type.IsInstanceOfType(mag)
            ? I18n.T("Load []", gun.magazine_wording) : null, false),
        // :559-:561, eject_magazine :537-:539, "[magazine_wording] swapped": a tactical reload with one of the gun's type
        (typeof(obj_item_gun_ballistic), "item_interaction", Chord(LEFT_CLICK), (user, target) => target is obj_item_gun_ballistic gun && !Dm.truthy(gun.internal_magazine)
            && user.get_active_held_item() is obj_item_ammo_box_magazine mag && gun.magazine != null && Dm.truthy(gun.tac_reloads) && gun.accepted_magazine_type.IsInstanceOfType(mag)
            ? I18n.T("Swap []", gun.magazine_wording) : null, false),
        // :566-:573, load_gun :599-:610, "[n] [cartridge_wording]s loaded": a round, or a box's first round, that fits an internal magazine (or a
        // gun with no bolt) with room for it; must_hold_to_load in the other hand (check_if_held, :618)
        (typeof(obj_item_gun_ballistic), "item_interaction", Chord(LEFT_CLICK), (user, target) => target is obj_item_gun_ballistic gun && Loads(user, gun)
            ? I18n.T("Load []s", gun.cartridge_wording) : null, false),
        // tg: code/modules/vending/vendor/ui_data.dm:9 (ui_interact, the vend window: an empty hand on an upright, working machine; tilted,
        // tg's own context names "Right machine")
        (typeof(obj_machinery_vending), "ui_interact", Chord(LEFT_CLICK), (user, target) => target is obj_machinery_vending vendor && user.get_active_held_item() == null
            && !Dm.truthy(vendor.tilted) && !Dm.truthy(Dm.bitand(vendor.machine_stat, NOPOWER | BROKEN)) ? I18n.T("Browse") : null, false),
        .. AltClicks(),
    ];

    private static ScreentipHint Chord(string button, bool alt = false) => new(button, false, false, alt, null);

    // ballistic.dm:566-:573 and the magazine's try_load (_box_magazine.dm:215, give_round :161), asked without loading
    private static bool Loads(mob user, obj_item_gun_ballistic gun)
    {
        obj_item tool = user.get_active_held_item() as obj_item;
        if (tool is obj_item_ammo_box_magazine && !Dm.truthy(gun.internal_magazine))
            return false; // the magazine's own branch, :554
        if (tool is not (obj_item_ammo_casing or obj_item_ammo_box) || Dm.truthy(gun.must_hold_to_load) && !gun.check_if_held(user))
            return false;
        if (!(Dm.eq(gun.bolt_type, BOLT_TYPE_NO_BOLT) || Dm.truthy(gun.internal_magazine)) || gun.magazine is not obj_item_ammo_box_magazine well
            || !Dm.truthy(well.can_load(user)) || !Room(well))
            return false;
        // the round tg's try_load tries first (_box_magazine.dm:222), read without the box's ammo_list(), which would make its stored type paths
        // into casings: a looked-at gun changes nothing. A path is matched as is_compatible_round matches a casing (:193), by its initial caliber.
        object first = tool is obj_item_ammo_box box ? Enumerable.Range(1, (int)Dm.length(box.stored_ammo)).Select(i => box.stored_ammo[i]).FirstOrDefault(r => r != null) : tool;
        return first switch
        {
            obj_item_ammo_casing round => Dm.truthy(well.is_compatible_round(round)),
            Type path when typeof(obj_item_ammo_casing).IsAssignableFrom(path) => well.caliber != null
                ? Dm.eq(well.caliber, Dm.initial(path, (obj_item_ammo_casing p) => p.caliber)) : well.ammo_type == path,
            _ => false,
        };
    }

    // whether give_round would take a fitting round: a cylinder's empty or spent chamber (_cylinder.dm:41); an internal magazine's free place or,
    // full, a spent round to replace (_internal.dm:10); any other magazine's free place (_box_magazine.dm:166)
    private static bool Room(obj_item_ammo_box_magazine well)
    {
        bool Spent(object slot) => slot is obj_item_ammo_casing casing && casing.loaded_projectile == null;
        var slots = Enumerable.Range(1, (int)Dm.length(well.stored_ammo)).Select(i => well.stored_ammo[i]).ToList(); // nulls kept: a cylinder's empty chambers
        if (well is obj_item_ammo_box_magazine_internal_cylinder)
            return slots.Any(slot => slot == null || Spent(slot));
        return slots.Count < well.max_ammo || well is obj_item_ammo_box_magazine_internal && slots.Any(Spent);
    }

    /// <summary>The written name of <paramref name="click"/> on <paramref name="target"/> for <paramref name="user"/>, or null when it has none now.</summary>
    public static string Of(mob user, atom target, ScreentipHint click) => Find(user, target, click).Name;

    /// <summary>
    /// Whether <paramref name="click"/> on <paramref name="target"/> does nothing for <paramref name="user"/> now, by its row's tg proc: it returns
    /// without acting or only refuses, and nothing listens for the click's signal, which tg sends first (_onclick/click_alt.dm:18, :85); so no line
    /// or wheel entry names it.
    /// </summary>
    public static bool DoesNothing(mob user, atom target, ScreentipHint click)
        => Find(user, target, click) is { Name: null, DeadProc: string proc }
            && !Dm.truthy(target._listen_lookup?[proc == "click_alt_secondary" ? COMSIG_CLICK_ALT_SECONDARY : COMSIG_CLICK_ALT]);

    // the first applying row's name, else the proc of the first applying row that is dead without one
    private static (string Name, string DeadProc) Find(mob user, atom target, ScreentipHint click)
    {
        string deadProc = null;
        foreach ((Type type, string proc, ScreentipHint chord, Func<mob, atom, string> name, bool dead) in Rows)
        {
            if (!type.IsInstanceOfType(target) || click with { Label = null } != chord || InertSeam.TgDefiningClass(target, proc) != type)
                continue;
            if (name(user, target) is string named)
                return (named, null);
            if (dead)
                deadProc ??= proc;
        }
        return (null, deadProc);
    }
}
