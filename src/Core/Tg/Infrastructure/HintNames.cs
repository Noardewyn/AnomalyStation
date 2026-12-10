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
/// that apply to the chord, the first that names it now wins, so one chord can have a row per state. A row whose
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
        // tg: code/modules/vending/vendor/ui_data.dm:9 (ui_interact, the vend window: an empty hand on an upright, working machine; tilted,
        // tg's own context names "Right machine")
        (typeof(obj_machinery_vending), "ui_interact", Chord(LEFT_CLICK), (user, target) => target is obj_machinery_vending vendor && user.get_active_held_item() == null
            && !Dm.truthy(vendor.tilted) && !Dm.truthy(Dm.bitand(vendor.machine_stat, NOPOWER | BROKEN)) ? I18n.T("Browse") : null, false),
        .. AltClicks(),
    ];

    private static ScreentipHint Chord(string button, bool alt = false) => new(button, false, false, alt, null);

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
