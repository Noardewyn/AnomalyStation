// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/ai_swap_combat_mode.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var block is generated.

/**
 * Attached to a mob with an AI controller, updates combat mode when the affected mob acquires or loses targets
 */
// tg: code/datums/elements/ai_swap_combat_mode.dm:4
public partial class datum_element_ai_swap_combat_mode : datum_element
{
    // tg: code/datums/elements/ai_swap_combat_mode.dm:16
    [DmParams("target", "target_key", "battle_start_barks", "battle_end_barks")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object target_key = Dm.arg(__extra, 0);
        DmList battle_start_barks = Dm.arg<DmList>(__extra, 1);
        DmList battle_end_barks = Dm.arg<DmList>(__extra, 2);
        object dot = await base.Attach(target, __extra);
        if (!isliving(target))
            return ELEMENT_INCOMPATIBLE;
        var living_target = (mob_living)target;
        if (!Dm.truthy(living_target.ai_controller))
            return ELEMENT_INCOMPATIBLE;

        if (battle_start_barks == null)
            battle_start_barks = Dm.list("En Garde!");

        if (battle_end_barks == null)
            battle_end_barks = Dm.list("Never should have come here");

        this.battle_start_barks = battle_start_barks;
        this.battle_end_barks = battle_end_barks;
        this.target_key = target_key;
        RegisterSignal(target, COMSIG_AI_BLACKBOARD_KEY_SET(target_key), nameof(on_target_gained));
        RegisterSignal(target, COMSIG_AI_BLACKBOARD_KEY_CLEARED(target_key), nameof(on_target_cleared));
        return dot;
    }

    // tg: code/datums/elements/ai_swap_combat_mode.dm:37
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        UnregisterSignal(source, Dm.list(
            COMSIG_AI_BLACKBOARD_KEY_SET(target_key),
            COMSIG_AI_BLACKBOARD_KEY_CLEARED(target_key)));
        return dot;
    }

    /// When the mob gains a target, and it was not already in combat mode, enter it
    // tg: code/datums/elements/ai_swap_combat_mode.dm:45
    [SignalHandler]
    public virtual void on_target_gained(mob_living source = null)
    {
        if (swap_mode(source, TRUE))
            Waiting.Detach(speak_bark(source, battle_start_barks)); // INVOKE_ASYNC
    }

    /// When the mob loses its target, and it was not already out of combat mode, exit it
    // tg: code/datums/elements/ai_swap_combat_mode.dm:52
    [SignalHandler]
    public virtual void on_target_cleared(mob_living source = null)
    {
        if (swap_mode(source, FALSE))
            Waiting.Detach(speak_bark(source, battle_end_barks)); // INVOKE_ASYNC
    }

    ///Says a quip, if the RNG allows it
    // tg: code/datums/elements/ai_swap_combat_mode.dm:59
    public virtual async DmTask speak_bark(mob_living source = null, object line = null)
    {
        await source.say(pick(line));
    }

    ///If the combat mode would be changed into a different state, updates it and returns TRUE, otherwise returns FALSE
    // tg: code/datums/elements/ai_swap_combat_mode.dm:63
    public virtual bool swap_mode(mob_living source = null, object new_mode = null)
    {
        if (Dm.eq(source.combat_mode, new_mode))
            return false;
        source.set_combat_mode(new_mode);
        return true;
    }
}
