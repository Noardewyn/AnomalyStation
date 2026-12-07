// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/lag_switch.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The measures whose effect the port does not have are kept as switches that announce themselves: the view range of a
// ghost (the client's view is the 3D camera) and parallax.

// tg: code/controllers/subsystem/lag_switch.dm:2 SUBSYSTEM_DEF(lag_switch)
public partial class datum_controller_subsystem_lag_switch : datum_controller_subsystem
{
    // The New() that SUBSYSTEM_DEF(lag_switch) defines (__DEFINES/MC.dm:93-96), with NEW_SS_GLOBAL(SSlag_switch) (__DEFINES/MC.dm:29) expanded inline.
    // tg: code/controllers/subsystem/lag_switch.dm:2
    public override async DmTask New(params object[] __extra)
    {
        if (SSlag_switch != this)
        {
            if (SSlag_switch is datum_controller_subsystem_lag_switch)
            {
                Recover();
                qdel(SSlag_switch);
            }
            SSlag_switch = this;
        }
        PreInit();
    }

    /// List of bools corresponding to code/__DEFINES/lag_switch.dm (tg keeps it static: there is one subsystem)
    // tg: code/controllers/subsystem/lag_switch.dm:11
    public DmList measures = Dm.list();

    // tg: code/controllers/subsystem/lag_switch.dm:21
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        measures = Dm.list();
        for (float i = 1; i <= MEASURES_AMOUNT; i++)
            Dm.append(measures, FALSE);
        object auto_switch_pop = config.Get(typeof(datum_config_entry_number_auto_lag_switch_pop));
        if (Dm.truthy(auto_switch_pop))
        {
            auto_switch = TRUE;
            trigger_pop = Dm.num(auto_switch_pop);
            RegisterSignal(SSdcs, COMSIG_GLOB_CLIENT_CONNECT, nameof(client_connected));
        }
        return SS_INIT_SUCCESS;
    }

    /// The state of a measure; false for an index the list does not have (tg's LAZYACCESS(SSlag_switch.measures, index))
    public bool measure(float measure_key) => measure_key >= 1 && measure_key <= Dm.length(measures) && Dm.truthy(measures[measure_key]);

    // tg: code/controllers/subsystem/lag_switch.dm:31
    public virtual void client_connected(datum source = null, client connected = null)
    {
        if (Dm.length(GLOB.clients) < trigger_pop) // TGS_CLIENT_COUNT
            return;

        auto_switch = FALSE;
        UnregisterSignal(SSdcs, COMSIG_GLOB_CLIENT_CONNECT);
        veto_timer_id = _addtimer(Dm.@new<datum_callback>(this, nameof(set_all_measures), TRUE, TRUE), 20 * SECONDS, TIMER_STOPPABLE, file: "code/controllers/subsystem/lag_switch.dm", line: 37);
        message_admins(Dm.text("Lag Switch population threshold reached. Automatic activation of lag mitigation measures occuring in 20 seconds. (<a href='byond://?_src_=holder;[];change_lag_switch_option=CANCEL'>CANCEL</a>)", HrefToken()));
        log_admin("Lag Switch population threshold reached. Automatic activation of lag mitigation measures occuring in 20 seconds.");
    }

    /// (En/Dis)able automatic triggering of switches based on client count
    // tg: code/controllers/subsystem/lag_switch.dm:43
    public virtual void toggle_auto_enable()
    {
        auto_switch = Dm.truthy(auto_switch) ? FALSE : TRUE;
        if (Dm.truthy(auto_switch))
            RegisterSignal(SSdcs, COMSIG_GLOB_CLIENT_CONNECT, nameof(client_connected));
        else
            UnregisterSignal(SSdcs, COMSIG_GLOB_CLIENT_CONNECT);
    }

    /// Called from an admin chat link
    // tg: code/controllers/subsystem/lag_switch.dm:51
    public virtual object cancel_auto_enable_in_progress()
    {
        if (veto_timer_id == null)
            return FALSE;

        deltimer(veto_timer_id);
        veto_timer_id = null;
        return TRUE;
    }

    /// Update the slowmode timer length and clear existing ones if reduced
    // tg: code/controllers/subsystem/lag_switch.dm:60
    public virtual object change_slowmode_cooldown(object length = null)
    {
        if (!Dm.truthy(length))
            return FALSE;

        float length_secs = Dm.num(length) * SECONDS;
        if (length_secs <= 0)
            length_secs = 1; // one tick because cooldowns do not like 0

        if (length_secs < slowmode_cooldown)
        {
            foreach (client C in Dm.each_cast<client>(GLOB.clients))
                C.say_slowmode = 0; // COOLDOWN_RESET(C, say_slowmode)
        }

        slowmode_cooldown = length_secs;
        if (measure(SLOWMODE_SAY))
            to_chat(Dm.world, span_boldannounce(I18n.T("Slowmode timer has been changed to [] seconds by an admin.", length)));
        return TRUE;
    }

    /// Handle the state change for individual measures
    // tg: code/controllers/subsystem/lag_switch.dm:76
    public virtual object set_measure(object measure_key = null, object state = null)
    {
        if (measure_key == null || state == null)
        {
            stack_trace("SSlag_switch.set_measure() was called with a null arg", "code/controllers/subsystem/lag_switch.dm", 78);
            return FALSE;
        }
        float key = Dm.num(measure_key);
        // isnull(LAZYACCESS(measures, measure_key)): the key is a whole index into the list
        if (key != Dm.floor(key) || key < 1 || key > Dm.length(measures))
        {
            stack_trace("SSlag_switch.set_measure() was called with a measure_key not in the list of measures", "code/controllers/subsystem/lag_switch.dm", 81);
            return FALSE;
        }
        if (Dm.eq(measures[key], state))
            return TRUE;

        measures[key] = state;

        switch ((int)key)
        {
            case DISABLE_DEAD_KEYLOOP:
                if (Dm.truthy(state))
                {
                    DmList all_observers = Dm.add(GLOB.dead_player_list, GLOB.current_observers_list) as DmList;
                    foreach (mob observer in Dm.each_cast<mob>(all_observers))
                    {
                        if (observer.client?.holder != null) // Don't freeze admins
                            continue;
                        Dm.remove(ref GLOB.keyloop_list, observer);
                    }
                    deadchat_broadcast(span_big(I18n.T("To increase performance Observer freelook is now disabled. Please use Orbit, Teleport, and Jump to look around.")), message_type: DEADCHAT_ANNOUNCEMENT);
                }
                else
                {
                    Dm.combine(ref GLOB.keyloop_list, GLOB.player_list);
                    deadchat_broadcast(I18n.T("Observer freelook has been re-enabled. Enjoy your wooshing."), message_type: DEADCHAT_ANNOUNCEMENT);
                }
                break;
            case DISABLE_GHOST_ZOOM_TRAY:
                // tg: :95-100  a ghost's view range is reset to the default: the client's view is the 3D camera (no zoomed view to reset)
                break;
            case SLOWMODE_SAY:
                if (Dm.truthy(state))
                    to_chat(Dm.world, span_boldannounce(I18n.T("Slowmode for IC/dead chat has been enabled with [] seconds between messages.", slowmode_cooldown / 10)));
                else
                {
                    foreach (client C in Dm.each_cast<client>(GLOB.clients))
                        C.say_slowmode = 0; // COOLDOWN_RESET(C, say_slowmode)
                    to_chat(Dm.world, span_boldannounce(I18n.T("Slowmode for IC/dead chat has been disabled by an admin.")));
                }
                break;
            case DISABLE_NON_OBSJOBS:
                Dm.world.update_status();
                break;
            case DISABLE_PARALLAX:
                if (Dm.truthy(state))
                    to_chat(Dm.world, span_boldannounce(I18n.T("Parallax has been disabled for performance concerns.")));
                else
                    to_chat(Dm.world, span_boldannounce(I18n.T("Parallax has been re-enabled.")));
                // mob.client?.update_parallax_prefs(): the 3D client has no parallax layers
                Dm.Deferred("code/controllers/subsystem/lag_switch.dm:117", "set_measure: DISABLE_PARALLAX's update_parallax_prefs (the 3D client has no parallax)");
                break;
            case DISABLE_FOOTSTEPS:
                if (Dm.truthy(state))
                    to_chat(Dm.world, span_boldannounce(I18n.T("Footstep sounds have been disabled for performance concerns.")));
                else
                    to_chat(Dm.world, span_boldannounce(I18n.T("Footstep sounds have been re-enabled.")));
                break;
        }

        return TRUE;
    }

    /// Helper to loop over all measures for mass changes
    // tg: code/controllers/subsystem/lag_switch.dm:134
    public virtual object set_all_measures(object state = null, object automatic = null)
    {
        automatic ??= FALSE;
        if (state == null)
        {
            stack_trace("SSlag_switch.set_all_measures() was called with a null state arg", "code/controllers/subsystem/lag_switch.dm", 136);
            return FALSE;
        }

        if (Dm.truthy(automatic))
        {
            message_admins("Lag Switch enabling automatic measures now.");
            log_admin("Lag Switch enabling automatic measures now.");
            veto_timer_id = null;
            foreach (object auto_measure in Dm.each(auto_measures))
                set_measure(auto_measure, state);
            return TRUE;
        }

        for (float i = 1, i__end = Dm.length(measures); i <= i__end; i++)
            set_measure(i, state);
        return TRUE;
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/lag_switch.dm:2  SUBSYSTEM_DEF(lag_switch): GLOBAL_REAL(SSlag_switch, /datum/controller/subsystem/lag_switch)
    internal datum_controller_subsystem_lag_switch SSlag_switch;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_lag_switch SSlag_switch => ref TgState.Current.SSlag_switch;

    /// SSlag_switch.measures[key], false while the subsystem is not made (a world without the master controller)
    public static bool lag_switch_measure(float key) => SSlag_switch != null && SSlag_switch.measure(key);
}
