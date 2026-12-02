// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Enters a vent stored in entry_vent_key. Sets BB_EXIT_VENT_TARGET and BB_VENT_ENTRY_TIME on success.
// tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:7
public partial class datum_bt_node_ai_behavior_enter_vent : datum_bt_node_ai_behavior
{
    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:14
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        mob_living cached_pawn = controller.pawn as mob_living;

        // We kicked off the crawl on a previous tick; report its result once it resolves. Flags reset in finish_action.
        if (Dm.truthy(failed_ventcrawl))
            return AI_BEHAVIOR_INSTANT | AI_BEHAVIOR_FAILED;
        if (Dm.truthy(is_starting_crawl))
        {
            if (!HAS_TRAIT(cached_pawn, TRAIT_MOVE_VENTCRAWLING))
                return AI_BEHAVIOR_DELAY; // still climbing in
            controller.set_blackboard_key(BB_VENT_ENTRY_TIME, world.time);
            if (prob(50))
                cached_pawn.visible_message(
                    span_warning(I18n.T("[] scrambles into the ventilation ducts!", cached_pawn)),
                    span_hear(I18n.T("You hear something scampering through the ventilation ducts.")));
            return AI_BEHAVIOR_INSTANT | AI_BEHAVIOR_SUCCEEDED;
        }

        if (HAS_TRAIT(cached_pawn, TRAIT_MOVE_VENTCRAWLING))
            return AI_BEHAVIOR_INSTANT | AI_BEHAVIOR_FAILED;

        obj_machinery_atmospherics_components_unary_vent_pump entry_vent = controller.blackboard[entry_vent_key] as obj_machinery_atmospherics_components_unary_vent_pump;
        if (!is_vent_valid(entry_vent) || !isliving(cached_pawn))
            return AI_BEHAVIOR_INSTANT | AI_BEHAVIOR_FAILED;

        if (!Dm.truthy(Waiting.NoSleep(cached_pawn.can_enter_vent(entry_vent, provide_feedback: FALSE))))
            return AI_BEHAVIOR_INSTANT | AI_BEHAVIOR_FAILED;

        obj_machinery_atmospherics_components_unary_vent_pump exit_vent = calculate_exit_vent(controller);
        if (exit_vent == null)
            return AI_BEHAVIOR_INSTANT | AI_BEHAVIOR_FAILED;

        controller.set_blackboard_key(BB_EXIT_VENT_TARGET, exit_vent);
        is_starting_crawl = TRUE;
        Waiting.Detach(perform_ventcrawl_action(controller, entry_vent));
        return AI_BEHAVIOR_DELAY;
    }

    /// Runs the sleeping ventcrawl off the tick. Flags failure if we didn't end up in the vent, so perform() never has to sleep.
    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:51
    public virtual async DmTask perform_ventcrawl_action(datum_ai_controller controller = null, obj_machinery_atmospherics_components_unary_vent_pump entry_vent = null)
    {
        mob_living cached_pawn = controller.pawn as mob_living;
        await cached_pawn.handle_ventcrawl(entry_vent);
        if (!HAS_TRAIT(cached_pawn, TRAIT_MOVE_VENTCRAWLING)) //something failed and we ARE NOT IN THE VENT even though the earlier check said we were good to go! odd.
            failed_ventcrawl = TRUE;
    }

    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:57
    public override async DmTask finish_action(datum_ai_controller controller = null, object succeeded = null)
    {
        await base.finish_action(controller, succeeded);
        is_starting_crawl = FALSE;
        failed_ventcrawl = FALSE;
        if (!Dm.truthy(succeeded))
            controller.clear_blackboard_key(entry_vent_key);
    }

    /// Returns TRUE if the vent exists and isn't welded shut.
    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:65
    public virtual bool is_vent_valid(obj_machinery_atmospherics_components_unary_vent_pump vent = null)
        => !QDELETED(vent) && !Dm.truthy(vent.welded);

    /// Picks a random valid vent on the same pipeline as the entry vent. Falls back to the entry vent itself; returns null if nothing is usable.
    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:69
    public virtual obj_machinery_atmospherics_components_unary_vent_pump calculate_exit_vent(datum_ai_controller controller = null)
    {
        obj_machinery_atmospherics_components_unary_vent_pump entry_vent = controller.blackboard[entry_vent_key] as obj_machinery_atmospherics_components_unary_vent_pump;
        if (QDELETED(entry_vent))
            return null;
        return VentcrawlExits.pick_exit_vent(entry_vent, is_vent_valid);
    }
}

/// Waits inside a vent for a randomised duration, then exits. Handles the give-up timeout.
// tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:90
public partial class datum_bt_node_ai_behavior_exit_vent : datum_bt_node_ai_behavior
{
    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:98
    public override async DmTask<object> setup(datum_ai_controller controller = null)
    {
        await base.setup(controller);
        object lower = controller.blackboard[BB_LOWER_VENT_TIME_LIMIT];
        object upper = controller.blackboard[BB_UPPER_VENT_TIME_LIMIT];
        float entry_time = Dm.truthy(controller.blackboard[BB_VENT_ENTRY_TIME]) ? Dm.num(controller.blackboard[BB_VENT_ENTRY_TIME]) : world.time;
        target_exit_time = entry_time + Dm.num(rand(Dm.num(lower), Dm.num(upper)));
        return TRUE;
    }

    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:106
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        mob_living cached_pawn = controller.pawn as mob_living;

        // We kicked off the crawl-out on a previous tick; report its result once it resolves. Flags reset in finish_action.
        if (Dm.truthy(failed_ventcrawl))
            return suicide_pill(cached_pawn);
        if (Dm.truthy(is_exiting_crawl))
        {
            if (HAS_TRAIT(cached_pawn, TRAIT_MOVE_VENTCRAWLING))
                return AI_BEHAVIOR_DELAY; // still climbing out
            return AI_BEHAVIOR_INSTANT | AI_BEHAVIOR_SUCCEEDED;
        }

        if (world.time < target_exit_time)
        {
            object give_up = controller.blackboard[BB_TIME_TO_GIVE_UP_ON_VENT_PATHING];
            object entry_time = controller.blackboard[BB_VENT_ENTRY_TIME];
            if (Dm.truthy(give_up) && Dm.truthy(entry_time) && world.time > Dm.num(entry_time) + Dm.num(give_up))
                return suicide_pill(cached_pawn);
            return AI_BEHAVIOR_DELAY;
        }

        obj_machinery_atmospherics_components_unary_vent_pump exit_vent = controller.blackboard[BB_EXIT_VENT_TARGET] as obj_machinery_atmospherics_components_unary_vent_pump;
        if (!is_vent_valid(exit_vent))
        {
            exit_vent = calculate_exit_vent(controller);
            if (exit_vent == null)
                return suicide_pill(cached_pawn);
            controller.set_blackboard_key(BB_EXIT_VENT_TARGET, exit_vent);
        }

        Waiting.NoSleep(cached_pawn.forceMove(exit_vent));
        if (!Dm.truthy(Waiting.NoSleep(cached_pawn.can_enter_vent(exit_vent, provide_feedback: FALSE))))
        {
            // vent became unusable while we waited; try an emergency exit next tick
            obj_machinery_atmospherics_components_unary_vent_pump emergency = calculate_exit_vent(controller);
            if (emergency == null)
                return suicide_pill(cached_pawn);
            controller.set_blackboard_key(BB_EXIT_VENT_TARGET, emergency);
            target_exit_time = world.time; // retry immediately next tick
            return AI_BEHAVIOR_DELAY;
        }

        is_exiting_crawl = TRUE;
        Waiting.Detach(perform_ventcrawl_action(controller, exit_vent));
        return AI_BEHAVIOR_DELAY;
    }

    /// Runs the sleeping ventcrawl off the tick. Flags failure if we're somehow still in the vent, so perform() never has to sleep.
    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:146
    public virtual async DmTask perform_ventcrawl_action(datum_ai_controller controller = null, obj_machinery_atmospherics_components_unary_vent_pump exit_vent = null)
    {
        mob_living cached_pawn = controller.pawn as mob_living;
        await cached_pawn.handle_ventcrawl(exit_vent);
        if (HAS_TRAIT(cached_pawn, TRAIT_MOVE_VENTCRAWLING))
        {
            stack_trace(Dm.text("[] []: exited vent but still has TRAIT_MOVE_VENTCRAWLING", cached_pawn, type), "code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm", 150);
            failed_ventcrawl = TRUE;
        }
    }

    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:153
    public override async DmTask finish_action(datum_ai_controller controller = null, object succeeded = null)
    {
        await base.finish_action(controller, succeeded);
        is_exiting_crawl = FALSE;
        failed_ventcrawl = FALSE;
        controller.clear_blackboard_key(BB_VENT_ENTRY_TIME);
        controller.clear_blackboard_key(BB_EXIT_VENT_TARGET);
        controller.clear_blackboard_key(BB_ENTRY_VENT_TARGET);
    }

    /// Kills the pawn if it has no client, then returns INSTANT FAILED.
    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:162
    public virtual object suicide_pill(mob_living pawn = null)
    {
        if (pawn != null && pawn.client == null)
            Waiting.NoSleep(pawn.death(TRUE));
        return AI_BEHAVIOR_INSTANT | AI_BEHAVIOR_FAILED;
    }

    /// Returns TRUE if the vent exists and isn't welded shut.
    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:168
    public virtual bool is_vent_valid(obj_machinery_atmospherics_components_unary_vent_pump vent = null)
        => !QDELETED(vent) && !Dm.truthy(vent.welded);

    /// Picks a random valid vent on the same pipeline as BB_ENTRY_VENT_TARGET. Returns null if nothing is usable.
    // tg: code/datums/ai/basic_mobs/basic_ai_behaviors/ventcrawling.dm:172
    public virtual obj_machinery_atmospherics_components_unary_vent_pump calculate_exit_vent(datum_ai_controller controller = null)
    {
        obj_machinery_atmospherics_components_unary_vent_pump entry_vent = controller.blackboard[BB_ENTRY_VENT_TARGET] as obj_machinery_atmospherics_components_unary_vent_pump;
        if (QDELETED(entry_vent))
            return null;
        return VentcrawlExits.pick_exit_vent(entry_vent, is_vent_valid);
    }
}

/// The candidate search both vent leaves share (tg repeats it in each, ventcrawling.dm:69 and :172).
internal static class VentcrawlExits
{
    public static obj_machinery_atmospherics_components_unary_vent_pump pick_exit_vent(obj_machinery_atmospherics_components_unary_vent_pump entry_vent, System.Func<obj_machinery_atmospherics_components_unary_vent_pump, bool> is_vent_valid)
    {
        datum_pipeline parent_pipe = entry_vent.parents?[1] as datum_pipeline;
        DmList candidates = Dm.list();
        // a vent with no pipeline (nothing attached) has no candidates; tg would read other_atmos_machines of null here
        if (parent_pipe != null)
            foreach (obj_machinery_atmospherics_components_unary_vent_pump vent in Dm.each<obj_machinery_atmospherics_components_unary_vent_pump>(parent_pipe.other_atmos_machines))
                if (is_vent_valid(vent))
                    candidates.Add(vent);

        if (Dm.length(candidates) > 0)
            return pick(candidates) as obj_machinery_atmospherics_components_unary_vent_pump;

        if (is_vent_valid(entry_vent))
            return null; // in the pipeline already; let the caller handle it

        return entry_vent;
    }
}
