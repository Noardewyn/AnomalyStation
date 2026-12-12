// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/augury.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the doom list (the meteors and the immovable rods register themselves), the ghosts' Auto Follow Debris action
// while anything is on it, and the watchers who follow the biggest doom. The var block is generated.

// tg: code/controllers/subsystem/augury.dm:1  SUBSYSTEM_DEF(augury)
public partial class datum_controller_subsystem_augury : datum_controller_subsystem
{
    // The New() that SUBSYSTEM_DEF(augury) defines (__DEFINES/MC.dm), with NEW_SS_GLOBAL(SSaugury) (__DEFINES/MC.dm:29) expanded inline
    // tg: code/controllers/subsystem/augury.dm:1
    public override async DmTask New(params object[] __extra)
    {
        if (SSaugury != this)
        {
            if (SSaugury is datum_controller_subsystem_augury)
            {
                Recover();
                qdel(SSaugury);
            }
            SSaugury = this;
        }
        PreInit();
        await DmTask.CompletedTask;
    }

    // tg: code/controllers/subsystem/augury.dm:13
    public override object stat_entry(object msg = null)
    {
        msg = Dm.text("W:[]|D:[]", length(watchers), length(doombringers));
        return base.stat_entry(msg);
    }

    // tg: code/controllers/subsystem/augury.dm:17
    public virtual void register_doom(atom new_doom = null, object severity = null)
    {
        doombringers[new_doom] = severity;
        RegisterSignal(new_doom, COMSIG_QDELETING, nameof(unregister_doom));
    }

    // tg: code/controllers/subsystem/augury.dm:21
    public virtual void unregister_doom(atom old_doom = null)
    {
        UnregisterSignal(old_doom, COMSIG_QDELETING);
        Dm.remove(ref doombringers, old_doom);
    }

    // tg: code/controllers/subsystem/augury.dm:26
    public override async DmTask fire(float? resumed = null, params object[] __extra)
    {
        datum biggest_doom = null;
        object biggest_threat = null;

        foreach (object doombringer in Dm.each(doombringers))
        {
            var doom = doombringer as datum;
            if (QDELETED(doom))
            {
                Dm.remove(ref doombringers, doom);
                continue;
            }
            object threat = doombringers[doom];
            if (biggest_threat == null || Dm.num(biggest_threat) < Dm.num(threat))
            {
                biggest_doom = doom;
                biggest_threat = threat;
            }
        }

        if (Dm.truthy(length(doombringers)))
        {
            foreach (object i in Dm.each(GLOB.player_list))
            {
                if (isobserver(i) && !Dm.truthy(observers_given_action[i]))
                {
                    var augury_action = Dm.@new<datum_action_innate_augury>();
                    await augury_action.Grant((mob)i);
                    observers_given_action[i] = TRUE;
                }
            }
        }
        else
        {
            foreach (mob_dead_observer key in Dm.each<mob_dead_observer>(observers_given_action))
            {
                if (Dm.truthy(observers_given_action[key]))
                {
                    foreach (datum_action_innate_augury augury_action in Dm.each<datum_action_innate_augury>(key.actions))
                        qdel(augury_action);
                }
                Dm.remove(ref observers_given_action, key);
            }
        }

        foreach (object watcher in Dm.each(watchers))
        {
            if (!Dm.truthy(watcher) || QDELETED(watcher)) // a deleted ghost's reference reads null in BYOND
            {
                Dm.remove(ref watchers, watcher);
                continue;
            }
            var orbitter = (mob_dead_observer)watcher;
            if (biggest_doom != null && (orbitter.orbiting == null || orbitter.orbiting.parent != biggest_doom))
                await orbitter.ManualFollow(biggest_doom as atom_movable);
        }
    }
}

// tg: code/controllers/subsystem/augury.dm:60
public partial class datum_action_innate_augury : datum_action_innate
{
    // tg: code/controllers/subsystem/augury.dm:65
    public override object Destroy(float? force = null)
    {
        if (owner != null)
            Dm.remove(ref SSaugury.watchers, owner);
        return base.Destroy(force);
    }

    // tg: code/controllers/subsystem/augury.dm:70
    public override async DmTask<object> Activate()
    {
        Dm.append(ref SSaugury.watchers, owner);
        to_chat(owner, span_notice(I18n.T("You are now auto-following debris.")));
        active = TRUE;
        await DmTask.CompletedTask;
        return null;
    }

    // tg: code/controllers/subsystem/augury.dm:75
    public override async DmTask<object> Deactivate()
    {
        Dm.remove(ref SSaugury.watchers, owner);
        to_chat(owner, span_notice(I18n.T("You are no longer auto-following debris.")));
        active = FALSE;
        await DmTask.CompletedTask;
        return null;
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/augury.dm:1  SUBSYSTEM_DEF(augury): GLOBAL_REAL(SSaugury, /datum/controller/subsystem/augury)
    internal datum_controller_subsystem_augury SSaugury;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_augury SSaugury => ref TgState.Current.SSaugury;
}
