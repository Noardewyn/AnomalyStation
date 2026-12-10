// Translated from tgstation (snapshot 1d99bd7f): code/datums/status_effects/debuffs/dizziness.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// M8 slice B: the whole file. The wobble animates the player's client (its pixel_x and pixel_y, as shake_camera does); the
// replicator sends the chain to that player as a view turn (DV106). The var block is generated.

// tg: code/datums/status_effects/debuffs/dizziness.dm:1
public partial class datum_status_effect_dizziness : datum_status_effect
{
    // tg: code/datums/status_effects/debuffs/dizziness.dm:7
    [DmParams("new_owner", "duration")]
    public override async DmTask<object> on_creation(mob_living new_owner = null, params object[] __extra)
    {
        object duration = Dm.arg(__extra, 0);
        duration ??= 10 * SECONDS;
        this.duration = Dm.num_or_null(duration);
        return await base.on_creation(new_owner, Dm.forward(__extra, duration));
    }

    // tg: code/datums/status_effects/debuffs/dizziness.dm:11
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        RegisterSignal(owner, COMSIG_LIVING_DEATH, nameof(clear_dizziness));
        return TRUE;
    }

    // tg: code/datums/status_effects/debuffs/dizziness.dm:15
    public override async DmTask<object> on_remove()
    {
        UnregisterSignal(owner, COMSIG_LIVING_DEATH);
        // In case our client's offset is somewhere wacky from the dizziness effect
        if (owner.client != null)
        {
            owner.client.pixel_x = 0; // initial(owner.client?.pixel_x)
            owner.client.pixel_y = 0;
        }
        return null;
    }

    /// Signal proc that self deletes our dizziness effect
    // tg: code/datums/status_effects/debuffs/dizziness.dm:22
    [SignalHandler]
    public virtual void clear_dizziness(datum source = null)
    {
        qdel(this);
    }

    // tg: code/datums/status_effects/debuffs/dizziness.dm:27
    public override async DmTask<object> tick(object seconds_between_ticks = null)
    {
        float seconds = Dm.num(seconds_between_ticks);
        // How much time is left, in seconds
        float amount = Dm.num(duration) / 10;
        if (amount <= 0)
            return null;

        // How strong the dizziness effect is on us.
        // If we're resting, the effect is 5x as strong, but also decays 5x fast.
        // Meaning effectively, 1 tick is actually dizziness_strength ticks of duration
        float dizziness_strength = Dm.truthy(owner.resting) ? 5 : 1;

        // How much time will be left, in seconds, next tick
        float next_amount = max(amount - (dizziness_strength * seconds * 0.1f), 0);

        // If we have a dizziness strength > 1, we will subtract ticks off of the total duration
        if (Dm.truthy(remove_duration((dizziness_strength - 1) * seconds)))
            return null;

        // Now we can do the actual dizzy effects.
        // Don't bother animating if they're clientless.
        if (owner.client == null)
            return null;

        // Want to be able to offset things by the time the animation should be "playing" at
        float time = Dm.num(world.time);
        float delay = 0;
        float pixel_x_diff = 0;
        float pixel_y_diff = 0;

        // This shit is annoying at high strengthvar/pixel_x_diff = 0
        DmList view_range_list = getviewsize(owner.client.view);
        float view_range = Dm.num(view_range_list[1]);
        float amplitude = amount * (sin(amount * time) + 1);
        float x_diff = clamp(amplitude * sin(amount * time), -view_range, view_range);
        float y_diff = clamp(amplitude * cos(amount * time), -view_range, view_range);
        pixel_x_diff += x_diff;
        pixel_y_diff += y_diff;
        // DEVIATION(DV1436): tg snaps the client's pixel_x and pixel_y between three points each tick (:68-81); in first person the
        // own view sways by the time left instead (MotionParams.Sway, ViewEffects.Unsteady), so the three animate() calls are not made.
        _ = (pixel_x_diff, pixel_y_diff, x_diff, y_diff, delay, next_amount);
        return null;
    }
}
