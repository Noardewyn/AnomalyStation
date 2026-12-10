using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// DEVIATION(DV697) (ui-overhaul.md section 12, "The hints, improved"; protocol version 100's ContextHints tail): what the prompt beside the crosshair
// and the hint strip over the hands show beyond tg's screentip of the hovered thing: tg's screentip line for the same thing with an empty hand (the
// world interact key's), the held item's own lines (tg's screentip of the item hovered in hand), whether tg's quick equip would put it anywhere, and
// whether the empty hand's click on a turf moves the pulled thing. Host code, not tg code: it asks tg's own context builders and checks, as tg's
// on_mouse_enter (_atom.dm:868) and quick equip (inventory.dm:600) would, without acting. Called in the tick, from the screentip sink.

public static class HintExtras
{
    /// <summary>
    /// tg's screentip context of <paramref name="target"/> for <paramref name="user"/> holding <paramref name="held"/> (null: an empty hand), gathered
    /// as tg's <c>on_mouse_enter</c> gathers it (the target's <c>COMSIG_ATOM_REQUESTING_CONTEXT_FROM_ITEM</c> and the held item's
    /// <c>COMSIG_ITEM_REQUESTING_CONTEXT_FOR_TARGET</c>, behind the same flags); null when tg would show no context.
    /// </summary>
    public static DmList Context(atom target, mob user, obj_item held)
    {
        if (target == null || user == null || QDELETED(target))
            return null;
        // tg: _atom.dm:908
        if (!Dm.truthy(Dm.bitand(target.flags_1, HAS_CONTEXTUAL_SCREENTIPS_1)) && !Dm.truthy(Dm.bitand(held?.item_flags, ITEM_HAS_CONTEXTUAL_SCREENTIPS)))
            return null;
        DmList context = Dm.list();
        object returns = Dm.bitor(
            !Dm.truthy(target._listen_lookup?[COMSIG_ATOM_REQUESTING_CONTEXT_FROM_ITEM]) ? (object)NONE : target._SendSignal(COMSIG_ATOM_REQUESTING_CONTEXT_FROM_ITEM, Dm.list(target, context, held, user)),
            held == null || !Dm.truthy(held._listen_lookup?[COMSIG_ITEM_REQUESTING_CONTEXT_FOR_TARGET]) ? (object)NONE : held._SendSignal(COMSIG_ITEM_REQUESTING_CONTEXT_FOR_TARGET, Dm.list(held, context, target, user)));
        return Dm.truthy(Dm.bitand(returns, CONTEXTUAL_SCREENTIP_SET)) ? context : null;
    }

    // The label tg's context gives the key, or null.
    private static string Label(DmList context, string key) => context != null && Dm.@in(key, context) && context[key] is string { Length: > 0 } label ? label : null;

    /// <summary>
    /// The world interact key's line on <paramref name="target"/>: tg's left-click label for it with an empty hand, only while the active hand holds an
    /// item (with an empty hand the left click's own line says it) and the key would act there (<see cref="WorldInteract.Acts"/>, in reach of an empty
    /// hand); null otherwise or when tg gives that click no label.
    /// </summary>
    public static string EmptyHandLabel(mob_living user, atom target)
    {
        if (user == null || target == null || user.get_active_held_item() == null || !WorldInteract.Acts(user, target))
            return null;
        if (!Dm.@in(target, user.DirectAccess()) && !Dm.truthy(Waiting.NoSleep(target.IsReachableBy(user, null))))
            return null;
        return Label(Context(target, user, null), SCREENTIP_CONTEXT_LMB);
    }

    /// <summary>
    /// The held item's own lines: tg's activate in hand (the label tg's screentip gives the item hovered in hand, else "Eat" or "Drink" where the use
    /// in hand consumes it, else "Use" where its type or a component has an <c>attack_self</c>), tg's alt-click on it (likewise, else "Alt use" where it has a <c>click_alt</c>), and whether tg's quick equip would put
    /// it somewhere (a human's only: tg's quick-equip key is the human's). Nulls and false with an empty active hand.
    /// </summary>
    public static (string Use, string Alt, bool Equips) Held(mob_living user)
    {
        if (user?.get_active_held_item() is not obj_item item || QDELETED(item))
            return (null, null, false);
        DmList context = Context(item, user, item);
        string use = Label(context, SCREENTIP_CONTEXT_LMB);
        // DV723: the use in hand eats held food and drinks from an open drink (tg's click on oneself), which no attack_self names
        if (use == null && ClientSeam.HeldUseOf(item) == HeldUse.OnSelf)
            use = IS_EDIBLE(item) ? I18n.T("Eat") : I18n.T("Drink");
        if (use == null && (InertSeam.TgDefiningClass(item, "attack_self") is Type self && self != typeof(obj_item) || ActsOnAttackSelf(item)))
            use = I18n.T("Use");
        // DEVIATION(DV764): tg's line, else the click's written name; none where its tg proc does nothing now; else the generic "Alt use"
        string alt = Label(context, SCREENTIP_CONTEXT_ALT_LMB) ?? HintNames.Of(user, item, HintNames.AltClick);
        if (alt == null && !HintNames.DoesNothing(user, item, HintNames.AltClick)
            && (InertSeam.TgDefiningClass(item, "click_alt") is Type click && click != typeof(atom) || Dm.truthy(item._listen_lookup?[COMSIG_CLICK_ALT])))
            alt = I18n.T("Alt use");
        return (use, alt, user is mob_living_carbon_human && QuickEquips(user, item));
    }

    /// <summary>
    /// DEVIATION(DV762): what a left click with the held tool on <paramref name="target"/> operates, by tg's own check (item_attack.dm:184
    /// item_interaction, _operation.dm:97 get_available_operations): the one operation's name, "Operate" where tg would offer a choice of several,
    /// null where the click would not operate (combat mode, an empty hand, a patient not ready, nothing to do with that tool).
    /// </summary>
    public static string SurgeryLabel(mob_living user, atom target)
    {
        if (target is not mob_living patient || Dm.truthy(user.combat_mode) || !HAS_TRAIT(patient, TRAIT_READY_TO_OPERATE)
            || user.get_active_held_item() is not obj_item tool || QDELETED(tool))
            return null;
        DmList operations = (DmList)Waiting.NoSleep(user.get_available_operations(patient, tool));
        return Dm.length(operations) switch
        {
            0 => null,
            1 => (Dm.each<datum_radial_menu_choice>(operations).First().name as string) is { Length: > 0 } name ? name : I18n.T("Operate"),
            _ => I18n.T("Operate"),
        };
    }

    // DEVIATION(DV761): a listener on the item's activate in hand that would act. Every storage listens (storage.dm:713's mass_empty), but tg's base
    // handler returns at once unless the storage allows a quick empty, so a medkit's in-hand use does nothing and is not named.
    private static bool ActsOnAttackSelf(obj_item item)
    {
        object listeners = item._listen_lookup?[COMSIG_ITEM_ATTACK_SELF];
        bool Inert(object listener) => listener == item.atom_storage && item.atom_storage is datum_storage storage && !Dm.truthy(storage.allow_quick_empty)
            && InertSeam.TgDefiningClass(storage, "mass_empty") == typeof(datum_storage);
        return listeners is DmList list ? Dm.each<object>(list).Any(l => !Inert(l)) : Dm.truthy(listeners) && !Inert(listeners);
    }

    /// <summary>
    /// DEVIATION(DV694): the wheels' clicks on <paramref name="target"/> (an item of the own inventory, or a thing in the view) for
    /// <paramref name="user"/>, each with a plain label naming the click, in tg's order of lines: every click whose tg handler, where tg's click
    /// would land now, the target's class (or, for a click with the held item, that item's class) has code of its own for, beyond the generic
    /// definitions of atoms, objects, items, machines, structures, turfs and mobs. "Left click": with the active hand empty <c>attack_hand</c>,
    /// <c>interact</c> or <c>ui_interact</c>; with an item in it the target's <c>attackby</c>, <c>item_interaction</c> or the held tool's act
    /// (<c>wrench_act</c>), or the held item's <c>interact_with_atom</c> or <c>pre_attack</c>; none on the held item itself (activate in hand is its
    /// own entry). "Right click": the same procs' <c>_secondary</c> ones, and on the active hand's own item <c>attack_self_secondary</c>.
    /// "Ctrl-click" (<c>click_ctrl</c>, an item's <c>item_ctrl_click</c>), "Alt-click" (<c>click_alt</c>), "Alt+right click"
    /// (<c>click_alt_secondary</c>), "Ctrl+Shift-click" (<c>click_ctrl_shift</c>). tg's screentip names few of them here, its <c>add_context</c>
    /// being deferred (D291); the caller leaves out a click tg's own context names. A left click the held item takes first (<see cref="HeldTakesLeftClick"/>)
    /// is not one of the target's. Pure: no world access but the hands.
    /// </summary>
    public static List<ScreentipHint> Clicks(mob user, atom target)
    {
        var clicks = new List<ScreentipHint>();
        if (user == null || target == null || QDELETED(target))
            return clicks;
        obj_item held = user.get_active_held_item() as obj_item;
        if (held != target && !HeldTakesLeftClick(user, held, target) && (held == null ? Handles(target, "attack_hand", "interact", "ui_interact") : UsedOn(held, target, "")))
            clicks.Add(new ScreentipHint(LEFT_CLICK, false, false, false, I18n.T("Left click")));
        if (held == target ? Handles(target, "attack_self_secondary") : held == null ? Handles(target, "attack_hand_secondary") : UsedOn(held, target, "_secondary"))
            clicks.Add(new ScreentipHint(RIGHT_CLICK, false, false, false, I18n.T("Right click")));
        if (Handles(target, "click_ctrl", "item_ctrl_click"))
            clicks.Add(new ScreentipHint(LEFT_CLICK, false, true, false, I18n.T("Ctrl-click")));
        if (Handles(target, "click_alt"))
            clicks.Add(new ScreentipHint(LEFT_CLICK, false, false, true, I18n.T("Alt-click")));
        if (Handles(target, "click_alt_secondary"))
            clicks.Add(new ScreentipHint(RIGHT_CLICK, false, false, true, I18n.T("Alt+right click")));
        if (Handles(target, "click_ctrl_shift"))
            clicks.Add(new ScreentipHint(LEFT_CLICK, true, true, false, I18n.T("Ctrl+Shift-click")));
        return clicks;
    }

    // DEVIATION(DVnew-2): tg's order for a left click with a held item (item_attack.dm:32, base_item_interaction): the target's item_interaction first,
    // then the held item's interact_with_atom. An export scanner or a price tagger takes the click on an object there (universal_scanner.dm:62), so
    // the object's own left-click entries are not offered, unless the target's item_interaction takes the click first (TargetLetsToolThrough). Asked
    // from the scanner's mode and the target's state without running either proc; the signals that run first must have no listeners. Only this class
    // is known so far: any other held item keeps its entries.
    private static bool HeldTakesLeftClick(mob user, obj_item held, atom target)
        => held != null && target is obj && InertSeam.TgDefiningClass(held, "interact_with_atom") == typeof(obj_item_universal_scanner)
            && (Dm.eq(((obj_item_universal_scanner)held).scanning_mode, SCAN_EXPORTS) || Dm.eq(((obj_item_universal_scanner)held).scanning_mode, SCAN_PRICE_TAG))
            && TargetLetsToolThrough(user, target)
            && !Dm.truthy(target._listen_lookup?[COMSIG_ATOM_ITEM_INTERACTION]) && !Dm.truthy(held._listen_lookup?[COMSIG_ITEM_INTERACTING_WITH_ATOM])
            && !Dm.truthy(user._listen_lookup?[COMSIG_USER_ITEM_INTERACTION]);

    // tg's closet item_interaction (closets.dm:695-810) returns NONE for a tool that is no painter, electronics, card reader or ID while the closet is
    // shut and the user is outside it, and a scanner is none of those (its GetID is none). Open, or with the user inside, it returns a value first
    // (SKIP_TO_ATTACK, BLOCKING or SUCCESS), so the scanner never gets the click. Any other class with its own item_interaction (a large crate
    // blocks, a bin or a body bag may take the tool) may return a value first too, so it keeps its entries.
    private static bool TargetLetsToolThrough(mob user, atom target)
    {
        Type defining = InertSeam.TgDefiningClass(target, "item_interaction");
        if (defining == null || Generic.Contains(defining))
            return true;
        return target is obj_structure_closet closet && defining == typeof(obj_structure_closet) && !Dm.truthy(closet.opened) && !Dm.@in(user, closet.contents);
    }

    // the held item used on the target: the target's handler for an item (or for the held tool's behaviour), or the held item's own
    private static bool UsedOn(obj_item held, atom target, string secondary)
        => Handles(target, "attackby" + secondary, "item_interaction" + secondary) || held.tool_behaviour is string { Length: > 0 } tool && Handles(target, tool + "_act" + secondary)
            || Handles(held, "interact_with_atom" + secondary, "pre_attack" + secondary);

    // The generic definitions: a handler defined only there does what tg does for any such thing, not something of this one's own.
    private static readonly System.Collections.Frozen.FrozenSet<Type> Generic = System.Collections.Frozen.FrozenSet.ToFrozenSet(new[]
    {
        typeof(atom), typeof(atom_movable), typeof(obj), typeof(obj_item), typeof(obj_machinery), typeof(obj_structure), typeof(turf), typeof(mob),
        typeof(mob_living), typeof(mob_living_carbon), typeof(mob_living_carbon_human),
    });

    // Whether the thing's class has tg code of its own for one of the procs below the generic definitions (the hints' "Use" test, Held);
    // an override left untranslated is refused by D132's guard, so it is not offered.
    private static bool Handles(atom thing, params string[] procs)
    {
        foreach (string proc in procs)
        {
            if (InertSeam.TgDefiningClass(thing, proc) is Type defining && !Generic.Contains(defining) && !InertSeam.HasUndeclaredOverride(thing, proc))
                return true;
        }
        return false;
    }

    // tg's equip_to_best_slot (inventory.dm:600) asked without acting: a slot of equip_to_appropriate_slot's order whose mob_can_equip takes it,
    // else (not for an item with an equip delay) the open storage, the other held items and the storages worn on the belt, the back, the dextrous
    // storage, the suit and the uniform, whose can_insert takes it, all with tg's messages off.
    private static bool QuickEquips(mob_living user, obj_item item)
    {
        DmList slots = Dm.truthy(item.slot_equipment_priority) ? item.slot_equipment_priority : Dm.list(
            ITEM_SLOT_BACK, ITEM_SLOT_ID, ITEM_SLOT_ICLOTHING, ITEM_SLOT_OCLOTHING, ITEM_SLOT_MASK, ITEM_SLOT_HEAD, ITEM_SLOT_NECK,
            ITEM_SLOT_FEET, ITEM_SLOT_GLOVES, ITEM_SLOT_EARS, ITEM_SLOT_EYES, ITEM_SLOT_BELT, ITEM_SLOT_SUITSTORE, ITEM_SLOT_LPOCKET, ITEM_SLOT_RPOCKET,
            ITEM_SLOT_DEX_STORAGE);
        foreach (object slot in Dm.each(slots))
        {
            if (Dm.truthy(Waiting.NoSleep(item.mob_can_equip(user, slot, disable_warning: 1))))
                return true;
        }
        if (Dm.truthy(item.equip_delay_self))
            return false;
        if (Dm.truthy(user.active_storage?.can_insert(item, user, messages: 0)))
            return true;
        var gear = new List<obj_item>();
        foreach (obj_item other in Dm.each_cast<obj_item>(user.held_items))
        {
            if (other != item)
                gear.Add(other);
        }
        foreach (object slot in new object[] { ITEM_SLOT_BELT, ITEM_SLOT_BACK, ITEM_SLOT_DEX_STORAGE, ITEM_SLOT_OCLOTHING, ITEM_SLOT_ICLOTHING })
        {
            if (user.get_item_by_slot(slot) is obj_item worn)
                gear.Add(worn);
        }
        foreach (obj_item g in gear)
        {
            if (Dm.truthy(g?.atom_storage?.can_insert(item, user, messages: 0)))
                return true;
        }
        return false;
    }

    /// <summary>
    /// DEVIATION(DV760): an empty hand's left click on <paramref name="target"/> picks it up, by the checks that click runs: an item lying on a turf,
    /// not anchored, whose class leaves tg's <c>/obj/item/attack_hand</c> (items.dm) as it is (or a ballistic gun's, which calls it for a gun off the
    /// hands) and that nothing intercepts (<c>COMSIG_ATOM_ATTACK_HAND</c>),
    /// marked for tg's pickup on that click (<c>INTERACT_ITEM_ATTACK_HAND_PICKUP</c>, <c>attempt_pickup</c>) with its pickup code translated (D132),
    /// for a carbon that is not an alien (whose unarmed click is tg's <c>attack_hand</c>) and is able to pick up (<c>MOBILITY_PICKUP</c>), the active
    /// hand empty. tg's screentip never names this click. Reach is the hover's (DV691).
    /// </summary>
    public static bool PicksUp(mob_living user, atom target)
        => target is obj_item item && !QDELETED(item) && isturf(item.loc) && !Dm.truthy(item.anchored)
            && user is mob_living_carbon and not mob_living_carbon_alien && user.get_active_held_item() == null && Dm.truthy(Dm.bitand(user.mobility_flags, MOBILITY_PICKUP))
            && InertSeam.TgDefiningClass(item, "attack_hand") is Type hand && (hand == typeof(obj_item) || hand == typeof(obj_item_gun_ballistic)) // ballistic.dm:700: its parent's, off the hands
            && !Dm.truthy(item._listen_lookup?[COMSIG_ATOM_ATTACK_HAND])
            && Dm.truthy(Dm.bitand(item.interaction_flags_item, INTERACT_ITEM_ATTACK_HAND_PICKUP))
            && !InertSeam.HasUndeclaredOverride(item, "pickup") && !InertSeam.HasUndeclaredOverride(item, "equipped") && !InertSeam.HasUndeclaredOverride(item, "dropped");

    /// <summary>
    /// The move-pulled key's line on <paramref name="target"/>: a turf, while <paramref name="user"/> pulls something with the active hand empty (tg's
    /// empty-hand click on a turf is <c>Move_Pulled</c>, turf.dm:248). Reach is the hover's (DV691: an answer out of reach is empty).
    /// </summary>
    public static bool MovesPulled(mob_living user, atom target)
        => target is turf && user?.pulling != null && user.get_active_held_item() == null;
}
