// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/lua/lua_state.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_lua_state))]

namespace Anomaly.Core.Tg;

// The whole file. The type is the port's own (tg compiles it only with dreamluau): its vars are declared by hand. The DREAMLUAU_* macros
// are the calls of DreamLuau (the call table of tg's library, Infrastructure/DreamLuau). A state is closed when it is deleted (Destroy),
// which tg leaves to the library's handle (a leak until the world ends).

public partial class datum_controller_global_vars
{
    // tg: code/modules/admin/verbs/lua/lua_state.dm:5  GLOBAL_DATUM(lua_usr, /mob), GLOBAL_PROTECT(lua_usr)
    public mob lua_usr;

    // tg: code/modules/admin/verbs/lua/lua_state.dm:8  GLOBAL_LIST_EMPTY_TYPED(lua_state_stack, /datum/weakref), GLOBAL_PROTECT(lua_state_stack)
    public DmList lua_state_stack;

    // DEVIATION(DV1059): the initializers of the two globals above (their GLOBAL_PROTECT lines and the empty list): the port's scan for global initializers
    // reads tg's list of procs, which has none for them (tg compiles them only with dreamluau), so SSlua's Initialize calls this.
    [DmCallable]
    public void InitLuaGlobals()
    {
        lua_state_stack = Dm.truthy(lua_state_stack) ? lua_state_stack : Dm.list();
        if (gvars_datum_protected_varlist == null)
            return;
        gvars_datum_protected_varlist["lua_usr"] = TRUE;
        gvars_datum_protected_varlist["lua_state_stack"] = TRUE;
    }
}

// tg: code/modules/admin/verbs/lua/lua_state.dm:11
[DmPath("/datum/lua_state")]
public partial class datum_lua_state : datum
{
    public const float MAX_LOG_REPEAT_LOOKBACK = 5;

    /// The most entries a state's log keeps (the oldest go first): a script's prints and results are the script's to produce.
    public const float MAX_LOG_ENTRIES = 2000;

    // tg: code/modules/admin/verbs/lua/lua_state.dm:12
    public object display_name;

    /// The internal ID of the lua state stored in dreamluau's state list
    // tg: code/modules/admin/verbs/lua/lua_state.dm:15
    public object internal_id;

    /// A log of every return, yield, and error for each chunk execution and function call
    // tg: code/modules/admin/verbs/lua/lua_state.dm:18
    public DmList log;

    /// A list of all the variables in the state's environment
    // tg: code/modules/admin/verbs/lua/lua_state.dm:21
    public DmList globals;

    /// Ckey of the last user who ran a script on this lua state.
    // tg: code/modules/admin/verbs/lua/lua_state.dm:24
    public object ckey_last_runner = "";

    /// Whether the timer.lua script has been included into this lua context state.
    // tg: code/modules/admin/verbs/lua/lua_state.dm:27
    public float timer_enabled = FALSE;

    /// Whether to supress logging BYOND runtimes for this state.
    // tg: code/modules/admin/verbs/lua/lua_state.dm:30
    public float supress_runtimes = FALSE;

    /// Callbacks that need to be ran on next tick
    // tg: code/modules/admin/verbs/lua/lua_state.dm:33
    public DmList functions_to_execute;

    // DEVIATION(DV1060): a script can print and finish runs as fast as it likes, and every entry of the log refreshes the open editors and
    // reaches the round log. The editors are refreshed at most once a tick per state (the rest at SSlua's next fire), and a state keeps at
    // most MAX_PRINTS_PER_TICK prints a tick.
    public const float MAX_PRINTS_PER_TICK = 100;
    private float editors_updated_at = -1;
    internal bool editors_update_pending;
    private float prints_this_tick;
    private float print_tick = -1;

    /// Whether a print may be kept now (the budget of the tick is not used up).
    internal bool print_budget()
    {
        if (print_tick != world.time)
        {
            print_tick = world.time;
            prints_this_tick = 0;
        }
        return ++prints_this_tick <= MAX_PRINTS_PER_TICK;
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:18
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        log = Dm.list();
        globals = Dm.list();
        functions_to_execute = Dm.list();
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:36
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        object dot = await base.vv_edit_var(var_name, var_value);
        if (Dm.eq(var_name, "internal_id"))
            return FALSE;
        return dot;
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:41
    [DmParams("_name")]
    public override async DmTask New(params object[] __extra)
    {
        object _name = Dm.arg(__extra, 0);
        if (!Dm.eq(SSlua?.initialized, TRUE))
        {
            qdel(this);
            return;
        }
        display_name = _name;
        internal_id = DreamLuau.new_state();
        if (internal_id == null)
        {
            stack_trace("dreamluau is not loaded", "code/modules/admin/verbs/lua/lua_state.dm", 47);
            qdel(this);
        }
        else if (!isnum(internal_id))
        {
            stack_trace(Dm.str(internal_id), "code/modules/admin/verbs/lua/lua_state.dm", 50);
            qdel(this);
        }
        await DmTask.CompletedTask;
    }

    // The state's native memory goes with it, and the references from its scripts' userdata.
    // tg: code/datums/datum.dm:Destroy (the library's handle is freed by DREAMLUAU_KILL_STATE, which tg's lua code never calls)
    public override object Destroy(float? force = null)
    {
        if (isnum(internal_id))
            DreamLuau.kill_state(internal_id);
        if (SSlua != null)
        {
            SSlua.states.Remove(this);
            SSlua.needs_gc_cycle.Remove(this);
            SSlua.sleeps.RemoveAll(this);
        }
        return base.Destroy(force);
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:54
    public virtual void check_if_slept(object result = null)
    {
        if (result is DmList result_list && Dm.eq(result_list["status"], "sleep"))
            Dm.append(ref SSlua.sleeps, this);
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:58
    [DmCallable]
    public virtual object log_result(object result = null, object verbose = null)
    {
        verbose ??= TRUE;
        if (!islist(result))
            return null;
        DmList result_list = result as DmList;
        object status = result_list["status"];
        if (!Dm.truthy(verbose) && !Dm.eq(status, "error") && !Dm.eq(status, "panic") && !Dm.eq(status, "runtime")
            && !(Dm.eq(result_list["name"], "input") && (Dm.eq(status, "finished") || Dm.truthy(length(result_list["return_values"])))))
            return null;
        if (Dm.eq(status, "runtime") && Dm.truthy(supress_runtimes))
            return null;
        bool append_to_log = true;
        object index_of_log = null;
        if (Dm.truthy(log.len))
        {
            for (float index = log.len; index >= max(log.len - MAX_LOG_REPEAT_LOOKBACK, 1); index--)
            {
                DmList entry = log[index] as DmList;
                if (!Dm.truthy(compare_lua_logs(entry, result_list)))
                    continue;
                if (!Dm.truthy(entry["repeats"]))
                    entry["repeats"] = 0;
                index_of_log = index;
                entry["repeats"] = Dm.num(entry["repeats"]) + 1;
                append_to_log = false;
                break;
            }
        }
        if (append_to_log)
        {
            if (islist(result_list["return_values"]))
            {
                add_lua_return_value_variants(result_list["return_values"] as DmList, result_list["variants"] as DmList);
                result_list["return_values"] = weakrefify_list(result_list["return_values"] as DmList);
            }
            log.Add(Dm.list(result_list));
            if (log.len > MAX_LOG_ENTRIES)
                log.Cut(1, log.len - MAX_LOG_ENTRIES + 1);
            index_of_log = log.len;
        }
        Waiting.DetachSync(() => update_editors());
        return index_of_log;
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:89
    public virtual DmList parse_error(object message = null, object name = null)
    {
        if (copytext(message, 1, 7) == "PANIC:")
            return Dm.list(Dm.kv("status", "panic"), Dm.kv("message", copytext(message, 7)), Dm.kv("name", name));
        else
            return Dm.list(Dm.kv("status", "error"), Dm.kv("message", message), Dm.kv("name", name));
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:95
    [DmCallable]
    public virtual DmList load_script(object script = null)
    {
        mob tmp_usr = GLOB.lua_usr;
        GLOB.lua_usr = usr;
        DreamLuau.set_usr(usr);
        Dm.append(ref GLOB.lua_state_stack, WEAKREF(this));
        object result = DreamLuau.load(internal_id, script, "input");
        needs_gc();
        pop(GLOB.lua_state_stack);
        GLOB.lua_usr = tmp_usr;

        // Internal errors unrelated to the code being executed are returned as text rather than lists
        if (result == null)
            result = Dm.list(Dm.kv("status", "error"), Dm.kv("message", "load returned null (it may have runtimed - check the runtime logs)"), Dm.kv("name", "input"));
        if (istext(result))
            result = parse_error(result, "input");
        DmList result_list = result as DmList;
        result_list["chunk"] = script;
        check_if_slept(result_list);

        log_lua(Dm.text("[] executed the following lua code:\n<code>[]</code>", key_name(usr), script));

        return result_list;
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:117
    public virtual void process(float seconds_per_tick = 0)
    {
        if (Dm.truthy(timer_enabled))
        {
            object result = call_function("__Timer_timer_process", seconds_per_tick);
            log_result(result, FALSE);
            foreach (object function in Dm.each(functions_to_execute))
            {
                result = call_function(Dm.list("__Timer_callbacks", function));
                log_result(result, FALSE);
            }
            functions_to_execute.Cut();
        }
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:127
    [DmCallable]
    public virtual DmList call_function(object function = null, params object[] __extra)
    {
        DmList call_args = Dm.list(__extra);
        if (islist(function))
        {
            DmList new_function_path = Dm.list();
            foreach (object path_element in Dm.each(function as DmList))
            {
                if (isweakref(path_element))
                {
                    datum_weakref weak_ref = path_element as datum_weakref;
                    object resolved = weak_ref.hard_resolve();
                    if (!Dm.truthy(resolved))
                        return Dm.list(Dm.kv("status", "error"), Dm.kv("message", Dm.text("Weakref in function path ([] []) resolved to null.", weak_ref, text_ref(weak_ref))), Dm.kv("name", (function as DmList).Join(".")));
                    new_function_path.Add(resolved);
                }
                else
                {
                    new_function_path.Add(path_element);
                }
            }
            function = new_function_path;
        }
        else
        {
            function = Dm.list(function);
        }

        mob tmp_usr = GLOB.lua_usr;
        GLOB.lua_usr = usr;
        DreamLuau.set_usr(usr);
        Dm.append(ref GLOB.lua_state_stack, WEAKREF(this));
        object result = DreamLuau.call_function(internal_id, function as DmList, call_args);
        needs_gc();
        pop(GLOB.lua_state_stack);
        GLOB.lua_usr = tmp_usr;

        if (result == null)
            result = Dm.list(Dm.kv("status", "error"), Dm.kv("message", "call_function returned null (it may have runtimed - check the runtime logs)"), Dm.kv("name", (function as DmList).Join(".")));
        if (istext(result))
            result = parse_error(result, (function as DmList).Join("."));
        check_if_slept(result);
        return result as DmList;
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:162
    [DmCallable]
    [ShouldNotSleep]
    public virtual object call_function_return_first(object function = null, params object[] __extra)
    {
        // This function is meant to be used for signal handlers.
        DmList result = call_function(function, __extra);
        DmList logged = deep_copy_list(result) as DmList;
        Waiting.DetachSync(() => log_result(logged, FALSE));
        if (Dm.truthy(length(result)))
        {
            if (islist(result["return_values"]) && Dm.truthy(length(result["return_values"])))
            {
                object return_value = (result["return_values"] as DmList)[1];
                object variant = (islist(result["variants"]) && Dm.truthy(length(result["variants"]))) ? (result["variants"] as DmList)[1] : FALSE;
                if (islist(return_value) && islist(variant))
                    remove_non_dm_variants(return_value as DmList, variant as DmList);
                return return_value;
            }
        }
        return null;
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:175
    [DmCallable]
    public virtual object awaken()
    {
        DreamLuau.set_usr(usr);
        Dm.append(ref GLOB.lua_state_stack, WEAKREF(this));
        object result = DreamLuau.awaken(internal_id);
        needs_gc();
        pop(GLOB.lua_state_stack);

        if (result == null)
            result = Dm.list(Dm.kv("status", "error"), Dm.kv("message", "awaken returned null (it may have runtimed - check the runtime logs)"), Dm.kv("name", "An attempted awaken"));
        if (istext(result))
            result = parse_error(result, "An attempted awaken");
        check_if_slept(result);
        return result;
    }

    /// Prefer calling SSlua.queue_resume over directly calling this
    // tg: code/modules/admin/verbs/lua/lua_state.dm:190
    [DmCallable]
    public virtual object resume(object index = null, params object[] __extra)
    {
        DmList call_args = Dm.list(__extra);

        DreamLuau.set_usr(usr);
        Dm.append(ref GLOB.lua_state_stack, WEAKREF(this));
        object result = DreamLuau.resume(internal_id, index, call_args);
        needs_gc();
        pop(GLOB.lua_state_stack);

        if (result == null)
            result = Dm.list(Dm.kv("status", "error"), Dm.kv("param", "resume returned null (it may have runtimed - check the runtime logs)"), Dm.kv("name", "An attempted resume"));
        if (istext(result))
            result = parse_error(result, "An attempted resumt");
        check_if_slept(result);
        return result;
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:207
    [DmCallable]
    public virtual void get_globals()
    {
        object result = DreamLuau.get_globals(internal_id);
        if (result == null)
            throw Dm.CRASH("get_globals returned null", "code/modules/admin/verbs/lua/lua_state.dm", 210);
        if (istext(result))
            throw Dm.CRASH(Dm.str(result), "code/modules/admin/verbs/lua/lua_state.dm", 212);
        DmList new_globals = result as DmList;
        DmList values = new_globals["values"] as DmList;
        DmList variants = new_globals["variants"] as DmList;
        add_lua_editor_variants(values, variants);
        globals = Dm.list(Dm.kv("values", weakrefify_list(values)), Dm.kv("variants", variants));
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:220
    [DmCallable]
    public virtual object get_tasks()
    {
        object result = DreamLuau.list_threads(internal_id);
        if (result == null)
            throw Dm.CRASH("list_threads returned null", "code/modules/admin/verbs/lua/lua_state.dm", 223);
        if (istext(result))
            throw Dm.CRASH(Dm.str(result), "code/modules/admin/verbs/lua/lua_state.dm", 225);
        return result;
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:229
    [DmCallable]
    public virtual object kill_task(object is_sleep = null, object index = null)
    {
        object result = Dm.truthy(is_sleep) ? DreamLuau.kill_sleeping_thread(internal_id, index) : DreamLuau.kill_yielded_thread(internal_id, index);
        needs_gc();
        return result;
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:234
    [DmCallable]
    public virtual void collect_garbage()
    {
        object result = DreamLuau.collect_garbage(internal_id);
        if (result != null)
            throw Dm.CRASH(Dm.str(result), "code/modules/admin/verbs/lua/lua_state.dm", 237);
    }

    // tg: code/modules/admin/verbs/lua/lua_state.dm:239
    [DmCallable]
    public virtual void update_editors()
    {
        if (editors_updated_at == world.time)
        {
            editors_update_pending = true;
            return;
        }
        editors_updated_at = world.time;
        editors_update_pending = false;
        DmList editor_list = LAZYACCESS(SSlua.editors, text_ref(this)) as DmList;
        if (Dm.truthy(editor_list))
        {
            foreach (datum_lua_editor editor in Dm.each_cast<datum_lua_editor>(editor_list))
                SStgui.update_uis(editor);
        }
    }

    // SSlua.needs_gc_cycle |= src
    private void needs_gc()
    {
        if (SSlua != null && !Dm.truthy(SSlua.needs_gc_cycle.Find(this)))
            SSlua.needs_gc_cycle.Add(this);
    }
}
