using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// <summary>What the SS14-style use in hand does with the held item (<see cref="ClientSeam.UseHeld"/>).</summary>
public enum HeldUse
{
    /// <summary>tg's activate-in-hand keybinding (<c>attack_self</c>).</summary>
    InHand,
    /// <summary>tg's Alt-click on the item, which opens its storage (<c>open_storage</c>, its checks).</summary>
    Open,
    /// <summary>tg's click on oneself with the item: eating it, drinking from it.</summary>
    OnSelf,
}

public static partial class ClientSeam
{
    /// <summary>
    /// DEVIATION(DV723): the verb path of the SS14-style use in hand, sent over <c>ActionKind.Verb</c>. A port verb with no tg metadata and no
    /// category: <see cref="CommandVerbs"/> never lists it, so the stat panel does not show it.
    /// </summary>
    public const string UseHeldVerb = "/mob/proc/use_held";

    /// <summary>
    /// DV723: the SS14-style use in hand of the active hand's item, decided here by tg's own types and vars at the moment it runs: held food
    /// or an open cup whose own use in hand would do nothing is tg's click on oneself (<see cref="HeldUseOf"/>); a held storage whose use in hand does nothing in tg is tg's Alt-click, which opens it;
    /// anything else, and an empty hand, is tg's activate-in-hand keybinding. Each goes through the same entry point the client's own click
    /// or key would, so tg's cooldowns, do-afters and checks all apply.
    /// </summary>
    public static void UseHeld(client player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!player.dm_connected || player.gc_destroyed != null || player.mob == null)
            return;
        obj_item item = player.mob.get_active_held_item() as obj_item;
        switch (item == null || QDELETED(item) ? HeldUse.InHand : HeldUseOf(item))
        {
            case HeldUse.Open:
                Click(player, item, ClickParams(LEFT_CLICK, false, false, true, ICON_SIZE_PIXELS / 2, ICON_SIZE_PIXELS / 2));
                break;
            case HeldUse.OnSelf:
                Click(player, player.mob, ClickParams(LEFT_CLICK, false, false, false, ICON_SIZE_PIXELS / 2, ICON_SIZE_PIXELS / 2));
                break;
            default:
                PressKeybinding(player, typeof(datum_keybinding_mob_activate_inhand));
                break;
        }
    }

    /// <summary>
    /// DV723: what the SS14-style use in hand does with <paramref name="item"/>. A storage: tg's use in hand where it acts (locked or hidden
    /// contents, quick empty, an empty box's folding, the type's own <c>attack_self</c> or another listener of it), else opening it; a
    /// non-empty box opens (its <c>attack_self</c> only refuses to fold). Not a storage: food (<c>IS_EDIBLE</c>) and a drink (<see cref="DrinksFrom"/>)
    /// that can be drunk from (<c>is_drainable</c>: a closed can or a lidded cup keeps tg's use in hand, which opens it) on oneself, but only where tg's
    /// own use in hand would do nothing for it now: no <c>attack_self</c> of its own below the item base, no other listener of it, no
    /// interface of its own that the base <c>attack_self</c> opens (a crayon's decal menu). An unlit cigarette's own <c>attack_self</c> does
    /// nothing (it only puts a lit one out), so it is eaten; so is an apple's with no worm in it (it only pulls the worm out). A cup (with no lid assembly) is drunk from only once drainable, and then a cup
    /// type's own <c>attack_self</c> has nothing left: each one opens a sealed cup (a can, a corked bottle, an ampoule) and otherwise falls to
    /// the cup base, whose transfer-amount cycle counts as nothing; except where it still acts on an open one (<see cref="ActsOpen"/>).
    /// Else tg's use in hand.
    /// </summary>
    public static HeldUse HeldUseOf(obj_item item)
    {
        if (item.atom_storage is datum_storage storage)
        {
            if (Dm.truthy(storage.locked) || !Dm.truthy(storage.display_contents) || Dm.truthy(storage.allow_quick_empty))
                return HeldUse.InHand;
            if (item is obj_item_storage_box)
                return item.contents.len == 0 ? HeldUse.InHand : HeldUse.Open;
            return OwnUseInHand(item, storage, typeof(obj_item)) ? HeldUse.InHand : HeldUse.Open;
        }
        obj_item_reagent_containers_cup cup = item as obj_item_reagent_containers_cup;
        // food with nothing in it is not eaten (edible.dm IsFoodGone): a strange plant that rolled no chemicals
        bool consumed = IS_EDIBLE(item) && item.reagents is datum_reagents food && Dm.truthy(food.total_volume) || cup != null && DrinksFrom(cup);
        Type floor = cup == null ? typeof(obj_item) : ActsOpen(cup) ? typeof(obj_item_reagent_containers_cup) : null;
        if (consumed && !OwnUseInHand(item, null, floor) && !OwnInterface(item.GetType()))
            return HeldUse.OnSelf;
        return HeldUse.InHand;
    }

    /// <summary>
    /// DV723: a drainable cup whose own <c>attack_self</c> still acts while it is open: a lit molotov's snuffs it out, a can with a lit fuse's
    /// refuses. tg's other cup overrides (soda cans, champagne, the blastoff ampoule) only open a sealed one (<c>is_drainable</c>,
    /// <c>is_open_container</c>).
    /// </summary>
    public static bool ActsOpen(obj_item_reagent_containers_cup cup)
        => cup is obj_item_reagent_containers_cup_glass_bottle_molotov molotov && Dm.truthy(molotov.active)
            || cup is obj_item_reagent_containers_cup_soda_cans can && can.fuse_timer != null;

    /// <summary>
    /// DV723: a cup the use in hand drinks from, where its own use in hand does nothing more (<see cref="HeldUseOf"/>): an open drink with no lid
    /// assembly, by tg's own type tree: the drinks (<c>/obj/item/reagent_containers/cup/glass</c>: glasses, drink bottles, mugs, flasks) and the
    /// soda cans. A chemistry cup (a beaker, a test tube, a chem bottle, a bucket, a mortar and the rest of the cup family) keeps tg's use in hand,
    /// the transfer-amount cycle; it is drunk from by tg's click on oneself with it. Which cups count is decided here alone.
    /// </summary>
    public static bool DrinksFrom(obj_item_reagent_containers_cup cup)
        => cup is obj_item_reagent_containers_cup_glass or obj_item_reagent_containers_cup_soda_cans && cup.lid_assembly == null && Dm.truthy(cup.is_drainable());

    /// <summary>DV723: the verb path of the SS14-style alt use in hand (Alt+Z), sent over <c>ActionKind.Verb</c>; never listed, as <see cref="UseHeldVerb"/>.</summary>
    public const string AltUseHeldVerb = "/mob/proc/alt_use_held";

    /// <summary>
    /// DV723: the SS14-style alt use in hand of the active hand's item. A held smokable that wears in the mouth (a cigarette, a cigar, a pipe, a
    /// vape) whose alt-click does nothing of its own goes on the mouth by tg's click on the mask slot (the Tab inventory's move, CarriedStorages:
    /// attack_ui and equip_to_slot_if_possible, with their checks, warnings and delay), while the mask slot is free; anything else is tg's Alt-click
    /// on the item, as the key sends without the fill-ins.
    /// </summary>
    public static void AltUseHeld(client player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!player.dm_connected || player.gc_destroyed != null || player.mob?.get_active_held_item() is not obj_item item || QDELETED(item))
            return;
        if (player.mob is mob_living_carbon_human wearer && GoesInMouth(item) && wearer.get_item_by_slot(ITEM_SLOT_MASK) == null)
            CarriedStorages.Move(player, item.dm_id, MoveTarget.Slot, 0, ITEM_SLOT_MASK);
        else
            Click(player, item, ClickParams(LEFT_CLICK, false, false, true, ICON_SIZE_PIXELS / 2, ICON_SIZE_PIXELS / 2));
    }

    /// <summary>DV723: a smokable worn in the mouth (tg's cigarettes and vapes) whose alt-click does nothing of its own (no type override, no listener).</summary>
    public static bool GoesInMouth(obj_item item)
        => item is obj_item_cigarette or obj_item_vape && Dm.truthy(Dm.bitand(item.slot_flags, ITEM_SLOT_MASK))
            && !(InertSeam.TgDefiningClass(item, "click_alt") is Type own && own != typeof(atom)) && !Dm.truthy(item._listen_lookup?[COMSIG_CLICK_ALT]);

    // tg's attack_self does something of its own: the type overrides it below floor (none counts with no floor: an open cup's; an unlit
    // cigarette's own does nothing), or something
    // besides the storage's own mass_empty (a no-op without quick empty) listens to COMSIG_ITEM_ATTACK_SELF. For food and cups (no storage)
    // the effects of merely handling the item do not count: its materials' touch effect and raw meat's blood on the hands (bloody_spreader,
    // which also fires on dropping it); every other listener of tg's is a use of its own (a squeak, a wield, a wrapper opened)
    private static bool OwnUseInHand(obj_item item, datum_storage storage, Type floor)
    {
        if (floor != null && InertSeam.TgDefiningClass(item, "attack_self") is Type defining && defining != floor
            && !(defining == typeof(obj_item_cigarette) && !Dm.truthy(((obj_item_cigarette)item).lit))
            && !(defining == typeof(obj_item_food_grown_apple) && ((obj_item_food_grown_apple)item).appleworm == null))
            return true;
        object listeners = item._listen_lookup?[COMSIG_ITEM_ATTACK_SELF];
        bool Acts(object listener) => listener != storage && !(storage == null && listener is datum_material or datum_material_slot or datum_component_bloody_spreader);
        if (listeners is DmList list)
        {
            foreach (object listener in Dm.each(list))
            {
                if (Acts(listener))
                    return true;
            }
            return false;
        }
        return listeners != null && Acts(listeners);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, bool> OwnInterfaces = new();

    // tg's base attack_self calls interact, which opens ui_interact: an item type below obj_item that overrides either has a use in hand
    private static bool OwnInterface(Type type) => OwnInterfaces.GetOrAdd(type, static t =>
    {
        for (; t != null && t != typeof(obj_item); t = t.BaseType)
            foreach (System.Reflection.MethodInfo m in t.GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                if (m.Name is "interact" or "ui_interact" && m.GetBaseDefinition() != m)
                    return true;
        return false;
    });
}
