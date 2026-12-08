// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/lua.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_controller_subsystem_lua))]

namespace Anomaly.Core.Tg;

// The whole file but OnConfigLoad (DEVIATION(DV1059)): tg writes the Luau module search path (config LUA_PATH) into the BYOND environment for dreamluau;
// the port's library finds a script's modules in the world's own files (lua/, the files of tg's lua folder), never on a path of the disk.
// The subsystem is the port's own type here (tg's compiles it only with dreamluau): its vars are declared by hand.

// tg: code/controllers/subsystem/lua.dm:2  SUBSYSTEM_DEF(lua)
[DmPath("/datum/controller/subsystem/lua")]
public partial class datum_controller_subsystem_lua : datum_controller_subsystem
{
    // tg: code/controllers/subsystem/lua.dm:5  name = "Lua Scripting", runlevels = RUNLEVEL_LOBBY | RUNLEVELS_DEFAULT, wait = 0.1 SECONDS
    public datum_controller_subsystem_lua()
    {
        name = "Lua Scripting";
        runlevels = RUNLEVEL_LOBBY | RUNLEVELS_DEFAULT;
        wait = 0.1f * SECONDS;
    }

    /// A list of all lua states
    // tg: code/controllers/subsystem/lua.dm:9
    public DmList states;

    /// A list of open editors, with each key in the list associated with a list of editors.
    /// Tracks which UIs are open for each state so that they can be updated whenever
    /// code is run in the state.
    // tg: code/controllers/subsystem/lua.dm:14
    public DmList editors;

    // tg: code/controllers/subsystem/lua.dm:16
    public DmList sleeps;

    // tg: code/controllers/subsystem/lua.dm:17
    public DmList resumes;

    // tg: code/controllers/subsystem/lua.dm:19
    public DmList current_run;

    // tg: code/controllers/subsystem/lua.dm:20
    public DmList current_states_run;

    // tg: code/controllers/subsystem/lua.dm:22
    public DmList needs_gc_cycle;

    // tg: code/controllers/subsystem/lua.dm:9
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        states = Dm.list();
        sleeps = Dm.list();
        resumes = Dm.list();
        current_run = Dm.list();
        current_states_run = Dm.list();
        needs_gc_cycle = Dm.list();
    }

    // The New() that SUBSYSTEM_DEF(lua) defines (__DEFINES/MC.dm), with NEW_SS_GLOBAL(SSlua) (__DEFINES/MC.dm:29) expanded inline.
    // tg: code/controllers/subsystem/lua.dm:2
    public override async DmTask New(params object[] __extra)
    {
        if (SSlua != this)
        {
            if (SSlua is datum_controller_subsystem_lua)
            {
                Recover();
                qdel(SSlua);
            }
            SSlua = this;
        }
        await DmTask.CompletedTask;
    }

    // tg: code/controllers/subsystem/lua.dm:24
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        GLOB.InitLuaGlobals();
        DreamLuau.set_execution_limit_secs(5);
        // Set wrappers to ensure that lua scripts are subject to the same safety restrictions as other admin tooling
        DreamLuau.set_wrapper("New", "/proc/_new");
        DreamLuau.set_wrapper("VarGet", "/proc/wrap_lua_get_var");
        DreamLuau.set_wrapper("VarSet", "/proc/wrap_lua_set_var");
        DreamLuau.set_wrapper("ObjectCall", "/proc/wrap_lua_datum_proc_call");
        DreamLuau.set_wrapper("GlobalCall", "/proc/wrap_lua_global_proc_call");
        // Set the print wrapper, as otherwise, the print function is meaningless
        DreamLuau.set_wrapper("Print", "/proc/wrap_lua_print");
        await DmTask.CompletedTask;
        return SS_INIT_SUCCESS;
    }

    // tg: code/controllers/subsystem/lua.dm:40
    [DmCallable]
    public virtual void queue_resume(datum_lua_state state = null, object index = null, object arguments = null)
    {
        if (!Dm.truthy(initialized))
            return;
        if (state == null)
            return;
        if (!Dm.truthy(arguments))
            arguments = Dm.list();
        else if (!islist(arguments))
            arguments = Dm.list(arguments);
        else
        {
            DmList args_list = arguments as DmList;
            arguments = args_list.Copy();
        }
        Dm.append(ref resumes, Dm.list(Dm.list(Dm.kv("state", state), Dm.kv("index", index), Dm.kv("arguments", arguments))));
    }

    // tg: code/controllers/subsystem/lua.dm:51
    [DmCallable]
    public virtual void kill_task(datum_lua_state state = null, object is_sleep = null, object index = null)
    {
        if (state == null)
            return;
        if (Dm.truthy(is_sleep))
        {
            float state_index = 1;

            // Get the nth sleep in the sleep list corresponding to the target state
            for (float i = 1, i__end = Dm.length(sleeps); i <= i__end; i++)
            {
                object sleeping_state = sleeps[i];
                if (Dm.eq(sleeping_state, state))
                {
                    if (Dm.eq(state_index, index))
                    {
                        sleeps.Cut(i, i + 1);
                        break;
                    }
                    state_index++;
                }
            }
        }
        else
        {
            // Remove the resumt from the resumt list
            for (float i = 1, i__end = Dm.length(resumes); i <= i__end; i++)
            {
                DmList resume = resumes[i] as DmList;
                if (Dm.eq(resume["state"], state) && Dm.eq(resume["index"], index))
                {
                    resumes.Cut(i, i + 1);
                    break;
                }
            }
        }
        state.kill_task(is_sleep, index);
    }

    // tg: code/controllers/subsystem/lua.dm:79
    public override async DmTask fire(float? resumed = null, params object[] __extra)
    {
        // Each fire of SSlua awakens every sleeping task in the order they slept,
        // then resumes every yielded task in the order their resumes were queued
        if (!Dm.truthy(resumed))
        {
            current_run = Dm.list(Dm.kv("sleeps", sleeps.Copy()), Dm.kv("resumes", resumes.Copy()));
            current_states_run = states.Copy();
            sleeps.Cut();
            resumes.Cut();
        }

        DmList current_sleeps = current_run["sleeps"] as DmList;
        DmList affected_states = Dm.list();
        while (Dm.truthy(length(current_sleeps)))
        {
            datum_lua_state state = current_sleeps[1] as datum_lua_state;
            current_sleeps.Cut(1, 2);
            if (state == null)
                continue;
            if (!Dm.truthy(affected_states.Find(state)))
                affected_states.Add(state);
            object result = state.awaken();
            state.log_result(result, FALSE);

            if (Dm.truthy((world.tick_usage > datum_controller_master.current_ticklimit || !Dm.eq(this.state, SS_RUNNING)) ? pause() : 0)) // MC_TICK_CHECK (__DEFINES/MC.dm:6), inline (rules 11.3)
                break;
        }

        if (!Dm.truthy(length(current_sleeps)))
        {
            DmList current_resumes = current_run["resumes"] as DmList;
            while (Dm.truthy(length(current_resumes)))
            {
                DmList resume_params = current_resumes[1] as DmList;
                current_resumes.Cut(1, 2);
                datum_lua_state state = resume_params["state"] as datum_lua_state;
                if (state == null)
                    continue;
                object index = resume_params["index"];
                if (index == null || !isnum(index))
                    continue;
                object arguments = resume_params["arguments"];
                if (!islist(arguments))
                    continue;
                if (!Dm.truthy(affected_states.Find(state)))
                    affected_states.Add(state);
                object result = state.resume(index, (arguments as DmList).Copy());
                state.log_result(result, FALSE);

                if (Dm.truthy((world.tick_usage > datum_controller_master.current_ticklimit || !Dm.eq(this.state, SS_RUNNING)) ? pause() : 0))
                    break;
            }
        }

        while (Dm.truthy(length(current_states_run)))
        {
            datum_lua_state state = current_states_run[current_states_run.len] as datum_lua_state;
            current_states_run.len--;
            state.process(wait);
            if (Dm.truthy((world.tick_usage > datum_controller_master.current_ticklimit || !Dm.eq(this.state, SS_RUNNING)) ? pause() : 0))
                break;
        }

        while (Dm.truthy(length(needs_gc_cycle)))
        {
            datum_lua_state state = needs_gc_cycle[needs_gc_cycle.len] as datum_lua_state;
            needs_gc_cycle.len--;
            state.collect_garbage();
        }

        // the editors a state held back this tick (update_editors refreshes a state's editors once a tick)
        foreach (datum_lua_state state in Dm.each_cast<datum_lua_state>(states))
        {
            if (state.editors_update_pending && !Dm.truthy(affected_states.Find(state)))
                affected_states.Add(state);
        }

        // Update every lua editor TGUI open for each state that had a task awakened or resumed
        foreach (datum_lua_state state in Dm.each_cast<datum_lua_state>(affected_states))
        {
            datum_lua_state to_update = state;
            Waiting.DetachSync(() => to_update.update_editors());
        }
        await DmTask.CompletedTask;
    }

    // tg: code/controllers/subsystem/lua.dm:140
    [DmCallable]
    public virtual void log_involved_runtime(object runtime = null, DmList desclines = null, DmList lua_stacks = null)
    {
        // The port's runtimes are .NET exceptions reported to the world's runtime sink, not DM exception objects with a stack of
        // proc lines; a runtime inside a proc a script called reaches the script as a Lua error (DV1057).
        Dm.Deferred("code/controllers/subsystem/lua.dm:141", "log_involved_runtime: BYOND's runtime handler hands the subsystem an exception and the DM stack; a runtime in a called proc is raised in the script instead");
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/lua.dm:2  SUBSYSTEM_DEF(lua): GLOBAL_REAL(SSlua, /datum/controller/subsystem/lua)
    internal datum_controller_subsystem_lua SSlua;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_lua SSlua => ref TgState.Current.SSlua;
}
