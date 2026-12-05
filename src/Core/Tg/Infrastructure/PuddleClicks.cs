// Anomaly Station code, not a translation of tg: which clicks a floor puddle keeps, and which pass to what lies under it (DV957).

using Anomaly.Core.DmShim;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// <summary>
/// DEVIATION(DV957): a click on a URC floor puddle keeps the puddle as its target only for the puddle's own uses; any other tool acts on
/// what lies under it (<see cref="ClientSeam.Click"/>). tg's cleanables take every click (cleanable.dm:97-132) and do nothing with a tool.
/// </summary>
public static class PuddleClicks
{
    /// <summary>
    /// True when <paramref name="user"/>'s click on <paramref name="target"/> passes to what lies under it: the target is a floor puddle,
    /// or a powder pile that does not yet cover its tile (DV964), and the held item is one it has no use for (<see cref="Takes"/>).
    /// </summary>
    public static bool PassesThrough(atom target, mob user, DmList modifiers)
        => target is obj_effect_decal_cleanable_mixed_spill or obj_effect_decal_cleanable_powder_pile { Covers: false }
        && ToolPasses(user, modifiers);

    public static bool ToolPasses(mob user, DmList modifiers = null)
        => user is mob_living living && living.get_active_held_item() is obj_item tool && !Takes(user, tool, modifiers);

    // DV964: only the turf and the floor-plane fittings underneath the pile can lose a tool click when it fills.
    public static obj_effect_decal_cleanable_powder_pile CoveringPile(atom target)
    {
        turf floor = target as turf;
        if (floor == null && target is obj fitting && fitting.loc is turf tile
            && BelowPile(Dm.num(PLANE_TO_TRUE(fitting.plane)), fitting.layer))
            floor = tile;
        return floor != null && PowderPile.On(floor) is { Covers: true } pile ? pile : null;
    }

    public static bool BelowPile(float truePlane, float layer)
        => truePlane == FLOOR_PLANE && layer >= Dm.TOPDOWN_LAYER && layer < CLEANABLE_FLOOR_OBJECT_LAYER;

    /// <summary>True when <paramref name="user"/>'s click with <paramref name="tool"/> (null: an empty hand) stays on the puddle.</summary>
    public static bool Takes(mob user, obj_item tool, DmList modifiers)
        => tool == null // drinking (DV937) and the bare hand's touches
        || Dm.truthy(LAZYACCESS(modifiers, SHIFT_CLICK)) || Dm.truthy(LAZYACCESS(modifiers, CTRL_CLICK))
        || Dm.truthy(LAZYACCESS(modifiers, ALT_CLICK)) || Dm.truthy(LAZYACCESS(modifiers, MIDDLE_CLICK))
        || Dm.truthy(user.throw_mode)
        || tool is obj_item_reagent_containers_cup // the cup's scoop (cleanable.dm:97; tg's rag is no cup in this snapshot, rag.dm:2)
        || tool is obj_item_reagent_containers_syringe or obj_item_reagent_containers_dropper // the draw (DV932)
        || Dm.num(tool.get_temperature()) > 0 // the held flame's heat (DV940) and lighting (DV951)
        || tool is obj_item_extinguisher extinguisher && !Dm.truthy(extinguisher.safety) // cooling and putting out
        || tool.GetComponent(typeof(datum_component_cleaner)) != null; // the mop, the soap, the rag
}
