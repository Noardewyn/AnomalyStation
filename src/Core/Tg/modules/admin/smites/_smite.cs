// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/_smite.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// A smite, used by admins to punish players, or for their own amusement
public partial class datum_smite : datum
{
    /// Called once after either choosing the option to smite a player, or when selected in smite build mode.
    /// Use this to prompt the user configuration options.
    /// Return FALSE if the smite should not be used.
    // tg: code/modules/admin/smites/_smite.dm:13
    public virtual async DmTask<object> configure(client user = null)
    {
        await DmTask.CompletedTask;
        return null;
    }

    /// Invoked externally to actually perform the smite
    // tg: code/modules/admin/smites/_smite.dm:16
    public virtual async DmTask do_effect(client user = null, mob_living target = null)
    {
        if (Dm.truthy(Dm.bitand(smite_flags, SMITE_DIVINE)))
        {
            playsound(target, Dm.resource("sound/effects/pray.ogg"), 50, FALSE, -1);
            await target.apply_status_effect(
                typeof(datum_status_effect_spotlight_light_divine),
                3 * SECONDS,
                mutable_appearance(Dm.resource("icons/mob/effects/genetics.dmi"), "servitude", -MUTATIONS_LAYER));
        }

        if (Dm.truthy(Dm.bitand(smite_flags, SMITE_STUN)))
            await target.Stun(3 * SECONDS, ignore_canstun: TRUE);
        if (Dm.truthy(Dm.bitand(smite_flags, SMITE_DELAY)))
            _addtimer(Dm.@new<datum_callback>(this, nameof(delayed_effect), user, target), 2 * SECONDS, TIMER_UNIQUE, file: "code/modules/admin/smites/_smite.dm", line: 28);
        else
            await effect(user, target);
    }

    /// Called after a delay if the smite has the SMITE_DELAY flag
    // tg: code/modules/admin/smites/_smite.dm:33
    public virtual async DmTask delayed_effect(client user = null, mob_living target = null)
    {
        if (QDELETED(target))
            return;
        await effect(user, target);
    }

    /// The effect of the smite, make sure to call this in your own smites
    // tg: code/modules/admin/smites/_smite.dm:39
    public virtual async DmTask effect(client user = null, mob_living target = null)
    {
        if (Dm.truthy(should_log))
            user.punish_log(target, name);
        await DmTask.CompletedTask;
    }
}
