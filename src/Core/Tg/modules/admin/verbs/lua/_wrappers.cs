// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/lua/_wrappers.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Reflection;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. These are the wrappers the Lua library calls instead of reading and writing vars and calling procs directly (the
// subsystem sets them, controllers/subsystem/lua.dm), so that scripts keep to the same limits as the other admin tools: a var is read
// only where can_vv_get allows, written through vv_edit_var, a proc is called through WrapAdminProcCall, which reaches only tg's procs.
// The global holder and the world are the stand-ins of a Lua state's dm.global_vars and dm.world. A name is a DM name that is not one of
// the port's own members (the SDQL2 rule, sdql_var_name), so a script cannot read or write a .NET field.
public static partial class GlobalProcs
{
    /// <summary>The longest message of a script's <c>print</c> the editor keeps.</summary>
    public const int MAX_PRINT_LENGTH = 10000;

    // tg: code/modules/admin/verbs/lua/_wrappers.dm:2
    [DmCallable]
    [ShouldNotSleep]
    public static object wrap_lua_get_var(object thing = null, object var_name = null)
    {
        if (!datum_sdql2_query.sdql_var_name(var_name))
            throw new DmRuntimeException(Dm.text("[] is no variable name", var_name));
        string name = Dm.str(var_name);
        if (Dm.eq(thing, world))
            return Dm.get_var(Dm.world, name);
        if (is_lua_global_ref(thing)) //This weird fucking thing is like global.vars, but it's not a list and vars is not a valid index for it and I really don't fucking know.
            return lua_global_var(name);
        if (thing is datum datum_thing && Dm.truthy(datum_thing.can_vv_get(name)))
            return Dm.get_var(datum_thing, name);
        return null;
    }

    // The global vars a script reads through dm.global_vars: the datums that tg's GLOBAL_REAL vars hold (GLOB, Master, the subsystems, config),
    // which are the fields of the world's TgState that hold one.
    private static object lua_global_var(string name)
    {
        FieldInfo field = typeof(TgState).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null || !typeof(datum).IsAssignableFrom(field.FieldType))
            return null;
        return field.GetValue(TgState.Current);
    }

    // tg: code/modules/admin/verbs/lua/_wrappers.dm:10
    [DmCallable]
    [ShouldNotSleep]
    public static void wrap_lua_set_var(object thing_to_set = null, object var_name = null, object value = null)
    {
        if (!datum_sdql2_query.sdql_var_name(var_name))
            throw new DmRuntimeException(Dm.text("[] is no variable name", var_name));
        if (thing_to_set is not datum datum_to_set)
            throw new DmRuntimeException("only the vars of a datum can be set");
        Waiting.NoSleep(datum_to_set.vv_edit_var(var_name, value));
    }

    // tg: code/modules/admin/verbs/lua/_wrappers.dm:14
    [DmCallable]
    [ShouldNotSleep]
    public static object wrap_lua_datum_proc_call(object thing_to_call = null, object proc_name = null, DmList arguments = null)
    {
        mob usr__caller = usr;
        try
        {
            if (usr == null)
                usr = GLOB.lua_usr;
            object ret;
            if (usr != null)
                ret = Waiting.NoSleep(WrapAdminProcCall(thing_to_call, proc_name, arguments));
            else
                ret = Waiting.NoSleep(HandleUserlessProcCall("lua", thing_to_call, proc_name, arguments));
            return ret;
        }
        finally
        {
            usr = usr__caller;
        }
    }

    // tg: code/modules/admin/verbs/lua/_wrappers.dm:25
    [DmCallable]
    [ShouldNotSleep]
    public static object wrap_lua_global_proc_call(object proc_name = null, DmList arguments = null)
    {
        mob usr__caller = usr;
        try
        {
            if (usr == null)
                usr = GLOB.lua_usr;
            object ret;
            if (usr != null)
                ret = Waiting.NoSleep(WrapAdminProcCall(GLOBAL_PROC, proc_name, arguments));
            else
                ret = Waiting.NoSleep(HandleUserlessProcCall("lua", GLOBAL_PROC, proc_name, arguments));
            return ret;
        }
        finally
        {
            usr = usr__caller;
        }
    }

    // tg: code/modules/admin/verbs/lua/_wrappers.dm:36
    [DmCallable]
    [ShouldNotSleep]
    public static void wrap_lua_print(object state_id = null, DmList arguments = null)
    {
        datum_lua_state target_state = null;
        foreach (datum_lua_state state in Dm.each_cast<datum_lua_state>(SSlua.states))
        {
            if (Dm.eq(state.internal_id, state_id))
            {
                target_state = state;
                break;
            }
        }
        if (target_state == null || !target_state.print_budget())
            return;
        // a message is bounded: a script can print as much as it likes within its time
        string print_message = copytext(arguments.Join("\t"), 1, MAX_PRINT_LENGTH + 1);
        DmList result = Dm.list(Dm.kv("status", "print"), Dm.kv("message", print_message));
        Waiting.DetachSync(() => target_state.log_result(result, TRUE));
        log_lua(Dm.text("[]: []", target_state, print_message));
    }
}
