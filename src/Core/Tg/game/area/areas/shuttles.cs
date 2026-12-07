// Translated from tgstation (snapshot 1d99bd7f): code/game/area/areas/shuttles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the [DmPath] of /area/shuttle (written by package B, wave 4) and its place_on_top_react: plating placed on a shuttle
// keeps the shuttle's skipover under it and asks ChangeTurf for the hull ceiling on the level above; and the Arena shuttle's portals.
// The rest of the file is the areas' vars (generated).

// tg: code/game/area/areas/shuttles.dm:5
[DmPath("/area/shuttle")]
public partial class area_shuttle : area
{
    // tg: code/game/area/areas/shuttles.dm:21
    public override object place_on_top_react(DmList new_baseturfs = null, Type added_layer = null, object flags = null)
    {
        object dot = base.place_on_top_react(new_baseturfs, added_layer, flags);
        if (ispath(added_layer, typeof(turf_open_floor_plating)))
        {
            new_baseturfs.Add(typeof(turf_baseturf_skipover_shuttle));
            dot = Dm.bitor(dot, CHANGETURF_GENERATE_SHUTTLE_CEILING);
        }
        else if (ispath(new_baseturfs[1], typeof(turf_open_floor_plating)))
        {
            new_baseturfs.Insert(1, typeof(turf_baseturf_skipover_shuttle));
            dot = Dm.bitor(dot, CHANGETURF_GENERATE_SHUTTLE_CEILING);
        }
        return dot;
    }
}

// ----------- Arena Shuttle
// tg: code/game/area/areas/shuttles.dm:271
public partial class obj_effect_forcefield_arena_shuttle : obj_effect_forcefield
{
    // tg: code/game/area/areas/shuttles.dm:276
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        foreach (obj_effect_landmark_shuttle_arena_safe exit in Dm.each<obj_effect_landmark_shuttle_arena_safe>(GLOB.landmarks_list))
            warp_points.Add(exit);
        return dot;
    }

    // tg: code/game/area/areas/shuttles.dm:281  (Bumped is sync: the wrapper of waiting-model.md 5.4)
    public override object Bumped(atom_movable AM = null)
    {
        return Waiting.WaitforFalse(Bumped__body(AM), null);
    }

    private async DmTask<object> Bumped__body(atom_movable AM)
    {
        if (!isliving(AM))
            return null;

        var L = (mob_living)AM;
        if (L.pulling != null && istype(L.pulling, typeof(obj_item_bodypart_head)))
        {
            to_chat(L, span_notice(I18n.T("Your offering is accepted. You may pass.")), confidential: TRUE);
            qdel(L.pulling);
            var LA = get_turf(pick(warp_points) as atom);
            await L.forceMove(LA);
            L.remove_status_effect(typeof(datum_status_effect_hallucination));
            to_chat(L, Dm.text("<span class='reallybig redtext'>[]</span>", I18n.T("The battle is won. Your bloodlust subsides.")), confidential: TRUE);
            foreach (obj_item_chainsaw_doomslayer chainsaw in Dm.each<obj_item_chainsaw_doomslayer>(L.contents))
                qdel(chainsaw);
            var key = Dm.@new<obj_item_skeleton_key>(L);
            await L.put_in_hands(key);
        }
        else
        {
            to_chat(L, span_warning(I18n.T("You are not yet worthy of passing. Drag a severed head to the barrier to be allowed entry to the hall of champions.")), confidential: TRUE);
        }
        return null;
    }
}

// tg: code/game/area/areas/shuttles.dm:308
public partial class obj_effect_forcefield_arena_shuttle_entrance : obj_effect_forcefield
{
    // tg: code/game/area/areas/shuttles.dm:313  (Bumped is sync: the wrapper of waiting-model.md 5.4)
    public override object Bumped(atom_movable AM = null)
    {
        return Waiting.WaitforFalse(Bumped__body(AM), null);
    }

    private async DmTask<object> Bumped__body(atom_movable AM)
    {
        if (!isliving(AM))
            return null;

        if (!Dm.truthy(warp_points.len))
        {
            foreach (obj_effect_landmark_shuttle_arena_entrance S in Dm.each<obj_effect_landmark_shuttle_arena_entrance>(GLOB.landmarks_list))
                Dm.combine(warp_points, S);
        }

        var LA = (obj_effect_landmark)pick(warp_points);
        var M = (mob_living)AM;
        await M.forceMove(get_turf(LA));
        to_chat(M, Dm.text("<span class='reallybig redtext'>[]</span>", I18n.T("You're trapped in a deadly arena! To escape, you'll need to drag a severed head to the escape portals.")), confidential: TRUE);
        await M.apply_status_effect(typeof(datum_status_effect_mayhem));
        return null;
    }
}
