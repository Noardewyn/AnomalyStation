// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/callproc/callproc.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Collections.Frozen;
using System.Linq;
using System.Reflection;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1052): the dynamic call reaches
// only the procs translated from tg (AdminProcs), a proc that throws is reported to the admin and leaves the call counters balanced,
// the argument count and the returned text are bounded.

public partial class datum_controller_global_vars
{
    // tg: code/modules/admin/callproc/callproc.dm:2  GLOBAL_DATUM_INIT(AdminProcCallHandler, /mob/proccall_handler, new())
    public mob_proccall_handler AdminProcCallHandler;

    // tg: code/modules/admin/callproc/callproc.dm:2  (GLOBAL_MANAGED(AdminProcCallHandler, new /mob/proccall_handler), __DEFINES/__globals.dm:5; the
    // earlier of two definitions on this type, rules 7.5)
    // DEVIATION(DV1053): the handler mob is made on the first userless proc call (HandleUserlessProcCall), not at global init: a mob
    // made before the world's subsystems exist breaks worlds without a spatial grid and shifts every mob's numbering.
    public void InitGlobalAdminProcCallHandler__d0()
    {
        Dm.append(ref gvars_datum_init_order, "AdminProcCallHandler");
    }

    // tg: code/modules/admin/callproc/callproc.dm:3  GLOBAL_PROTECT(AdminProcCallHandler) (__DEFINES/__globals.dm:15)
    public virtual void InitGlobalAdminProcCallHandler()
    {
        InitGlobalAdminProcCallHandler__d0();
        gvars_datum_protected_varlist["AdminProcCallHandler"] = TRUE;
    }

    // tg: code/modules/admin/callproc/callproc.dm:170  GLOBAL_VAR(AdminProcCaller)
    public object AdminProcCaller;

    // tg: code/modules/admin/callproc/callproc.dm:170  (GLOBAL_UNMANAGED(AdminProcCaller), __DEFINES/__globals.dm:11; the earlier
    // of two definitions on this type, rules 7.5)
    public void InitGlobalAdminProcCaller__d0()
    {
        return;
    }

    // tg: code/modules/admin/callproc/callproc.dm:171  GLOBAL_PROTECT(AdminProcCaller) (__DEFINES/__globals.dm:15)
    public virtual void InitGlobalAdminProcCaller()
    {
        InitGlobalAdminProcCaller__d0();
        gvars_datum_protected_varlist["AdminProcCaller"] = TRUE;
    }

    // tg: code/modules/admin/callproc/callproc.dm:172  GLOBAL_VAR_INIT(AdminProcCallCount, 0)
    public float AdminProcCallCount;

    // tg: code/modules/admin/callproc/callproc.dm:172  (GLOBAL_MANAGED(AdminProcCallCount, 0), __DEFINES/__globals.dm:5)
    public void InitGlobalAdminProcCallCount__d0()
    {
        AdminProcCallCount = 0;
        Dm.append(ref gvars_datum_init_order, "AdminProcCallCount");
    }

    // tg: code/modules/admin/callproc/callproc.dm:173  GLOBAL_PROTECT(AdminProcCallCount)
    public virtual void InitGlobalAdminProcCallCount()
    {
        InitGlobalAdminProcCallCount__d0();
        gvars_datum_protected_varlist["AdminProcCallCount"] = TRUE;
    }

    // tg: code/modules/admin/callproc/callproc.dm:174  GLOBAL_VAR(LastAdminCalledTargetRef)
    public object LastAdminCalledTargetRef;

    // tg: code/modules/admin/callproc/callproc.dm:174  (GLOBAL_UNMANAGED(LastAdminCalledTargetRef))
    public void InitGlobalLastAdminCalledTargetRef__d0()
    {
        return;
    }

    // tg: code/modules/admin/callproc/callproc.dm:175  GLOBAL_PROTECT(LastAdminCalledTargetRef)
    public virtual void InitGlobalLastAdminCalledTargetRef()
    {
        InitGlobalLastAdminCalledTargetRef__d0();
        gvars_datum_protected_varlist["LastAdminCalledTargetRef"] = TRUE;
    }

    // tg: code/modules/admin/callproc/callproc.dm:176  GLOBAL_VAR(LastAdminCalledTarget)
    public object LastAdminCalledTarget;

    // tg: code/modules/admin/callproc/callproc.dm:176  (GLOBAL_UNMANAGED(LastAdminCalledTarget))
    public void InitGlobalLastAdminCalledTarget__d0()
    {
        return;
    }

    // tg: code/modules/admin/callproc/callproc.dm:177  GLOBAL_PROTECT(LastAdminCalledTarget)
    public virtual void InitGlobalLastAdminCalledTarget()
    {
        InitGlobalLastAdminCalledTarget__d0();
        gvars_datum_protected_varlist["LastAdminCalledTarget"] = TRUE;
    }

    // tg: code/modules/admin/callproc/callproc.dm:178  GLOBAL_VAR(LastAdminCalledProc)
    public object LastAdminCalledProc;

    // tg: code/modules/admin/callproc/callproc.dm:178  (GLOBAL_UNMANAGED(LastAdminCalledProc))
    public void InitGlobalLastAdminCalledProc__d0()
    {
        return;
    }

    // tg: code/modules/admin/callproc/callproc.dm:179  GLOBAL_PROTECT(LastAdminCalledProc)
    public virtual void InitGlobalLastAdminCalledProc()
    {
        InitGlobalLastAdminCalledProc__d0();
        gvars_datum_protected_varlist["LastAdminCalledProc"] = TRUE;
    }
}


/// <summary>
/// What an admin's call by name may reach. BYOND's call() reaches only the procs the DM code declares; the port's binder resolves any
/// public method of a DM class, so this narrows it to the methods declared by the translated tg code (the Tg namespace: the procs and
/// the engine part of the datum, atom, mob and client types, and GlobalProcs) under a valid DM name. A .NET member (GetType, ToString,
/// MemberwiseClone), the kernel's and the shim's own methods, the port's hooks (dm_*, name__d0) and private or protected methods
/// are never reached.
/// </summary>
public static class AdminProcs
{
    /// <summary>The longest proc name an admin may type.</summary>
    public const int MaxProcNameLength = 64;

    /// <summary>The last segment of a proc path an admin typed ("/proc/fake_blood" is "fake_blood"), trimmed.</summary>
    public static string NameOf(string procpath)
    {
        if (string.IsNullOrWhiteSpace(procpath))
            return null;
        string[] parts = procpath.Trim().Split('/');
        return parts[^1];
    }

    /// <summary>Whether <paramref name="name"/> is a DM identifier (ASCII letters, digits and underscores, not starting with a digit).</summary>
    public static bool IsValidName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxProcNameLength || char.IsAsciiDigit(name[0]))
            return false;
        foreach (char c in name)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c != '_')
                return false;
        }
        return true;
    }

    /// <summary>
    /// Whether a call by <paramref name="name"/> on <paramref name="receiver"/> (null: a global proc) resolves to a proc translated from tg
    /// that tg itself defines (<see cref="DmProcNames"/>): a global proc by a name of tg's global procs, an instance proc by a name
    /// defined on the receiver's type or one of its parents. A global proc path ("/proc/x") names a global proc whatever the receiver, as in
    /// <c>call(object, delegate)</c>. The names are checked before the binder is asked, so it never caches a name an admin typed.
    /// </summary>
    public static bool Exists(object receiver, string name)
    {
        string plain = NameOf(name);
        if (!IsValidName(plain))
            return false;
        bool global = receiver == null || receiver is string || name.TrimStart().StartsWith("/proc/", StringComparison.Ordinal);
        if (global ? !DmProcNames.Global.Contains(plain) : !DefinedOnChain(receiver.GetType(), plain) && !PortProc(receiver.GetType(), plain))
            return false;
        string ns = Dm.proc_owner(global ? null : receiver, plain)?.Namespace;
        return ns == "Anomaly.Core.Tg" || (ns != null && ns.StartsWith("Anomaly.Core.Tg.", StringComparison.Ordinal));
    }

    private static readonly FrozenDictionary<string, int> s_typeIndex = Enumerable.Range(0, TypeOrder.Paths.Length)
        .ToFrozenDictionary(i => TypeOrder.Paths[i], i => i, StringComparer.Ordinal);

    // Whether tg defines the proc on the DM type of the class (the first [DmPath] on its class chain that tg has) or on a parent of it.
    private static bool DefinedOnChain(Type type, string plain)
    {
        for (Type t = type; t != null; t = t.BaseType)
        {
            string path = t.GetCustomAttribute<DmPathAttribute>(inherit: false)?.Path;
            if (path == null || !s_typeIndex.TryGetValue(path, out int index))
                continue;
            for (; index >= 0; index = TypeOrder.Parents[index])
            {
                if (DmProcNames.ByType.TryGetValue(TypeOrder.Paths[index], out var names) && names.Contains(plain))
                    return true;
            }
            return false;
        }
        return false;
    }

    // DEVIATION(DV1061): tg compiles the Lua editor's types only with dreamluau, so tg's list of procs lacks the procs of the three types
    // the Lua library calls (the state, the editor, the subsystem). Their [DmCallable] procs are the ones reachable by name, and only on
    // those types: no other port type opens its methods to a call by name. Computed once from the types alone.
    private static readonly FrozenDictionary<Type, FrozenSet<string>> s_luaProcs = new[]
    {
        typeof(datum_lua_state), typeof(datum_lua_editor), typeof(datum_controller_subsystem_lua),
    }.ToFrozenDictionary(t => t, t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(m => m.IsDefined(typeof(DmCallableAttribute), inherit: false) && !m.Name.StartsWith("dm_", StringComparison.Ordinal) && !m.Name.Contains("__", StringComparison.Ordinal))
        .Select(m => m.Name)
        .ToFrozenSet(StringComparer.Ordinal));

    // Whether the name is a [DmCallable] proc of the Lua type that is the receiver's type or its parent, stopping at the first type tg lists.
    private static bool PortProc(Type type, string plain)
    {
        for (Type t = type; t != null; t = t.BaseType)
        {
            if (s_luaProcs.TryGetValue(t, out FrozenSet<string> names))
                return names.Contains(plain);
            string path = t.GetCustomAttribute<DmPathAttribute>(inherit: false)?.Path;
            if (path != null && s_typeIndex.ContainsKey(path))
                return false;
        }
        return false;
    }

    /// <summary><c>hascall(target, procname)</c> narrowed to the procs an admin may reach.</summary>
    public static bool HasCall(object target, string procname)
        => target != null && Exists(target, procname) && Dm.hascall(target, procname); // Exists first: the binder caches the names it is asked
}

/// Used to handle proccalls called indirectly by an admin (e.g. tgs, circuits).
/// Has to be a mob because IsAdminAdvancedProcCall() checks usr, which is a mob variable.
/// So usr is set to this for any proccalls that don't have any usr mob/client to refer to.
// tg: code/modules/admin/callproc/callproc.dm:8
[DmPath("/mob/proccall_handler")]
public partial class mob_proccall_handler : mob
{
    /// Adds a caller.
    // tg: code/modules/admin/callproc/callproc.dm:18
    public virtual void add_caller(object caller_name = null)
    {
        Dm.append(ref callers, caller_name);
        name = Dm.text("[] ([])", Dm.initial(this, "name"), callers.Join(") ("));
    }

    /// Removes a caller.
    // tg: code/modules/admin/callproc/callproc.dm:23
    public virtual void remove_caller(object caller_name = null)
    {
        Dm.remove(ref callers, caller_name);
        name = Dm.text("[] ([])", Dm.initial(this, "name"), callers.Join(") ("));
    }

    // tg: code/modules/admin/callproc/callproc.dm:27
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (GLOB.AdminProcCallHandler != null && GLOB.AdminProcCallHandler != this)
            return INITIALIZE_HINT_QDEL;
        GLOB.AdminProcCallHandler = this;
        return dot;
    }

    // tg: code/modules/admin/callproc/callproc.dm:33
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        if (GLOB.AdminProcCallHandler != this)
            return await base.vv_edit_var(var_name, var_value);
        return FALSE;
    }

    // tg: code/modules/admin/callproc/callproc.dm:38
    public override async DmTask<object> vv_do_topic(DmList href_list = null)
    {
        if (GLOB.AdminProcCallHandler != this)
            return await base.vv_do_topic(href_list);
        return FALSE;
    }

    // tg: code/modules/admin/callproc/callproc.dm:43
    public override object CanProcCall(object procname = null)
    {
        if (GLOB.AdminProcCallHandler != this)
            return base.CanProcCall(procname);
        return FALSE;
    }

    // Shit will break if this is allowed to be deleted
    // tg: code/modules/admin/callproc/callproc.dm:49
    public override object Destroy(float? force = null)
    {
        if (GLOB.AdminProcCallHandler != this)
            return base.Destroy(force);
        if (!Dm.truthy(force))
        {
            stack_trace(Dm.text("Attempted deletion on [] - [], aborting.", type, name), "code/modules/admin/callproc/callproc.dm", 53);
            return QDEL_HINT_LETMELIVE;
        }
        return base.Destroy(force);
    }
}

public partial class client
{
    // tg: code/__DEFINES/admin_verb.dm:1
    public override object CanProcCall(object procname = null)
    {
        if (Dm.eq(findtext(Dm.str(procname), "__avd_"), 1))
        {
            message_admins(Dm.text("[] attempted to directly call admin verb '[]'.", key_name_admin(usr), procname));
            log_admin(Dm.text("[] attempted to directly call admin verb '[]'.", key_name(usr), procname));
            return FALSE;
        }
        return base.CanProcCall(procname);
    }
}

public static partial class GlobalProcs
{
    /**
     * Handles a userless proccall, used by circuits.
     *
     * Arguments:
     * * user - a string used to identify the user
     * * target - the target to proccall on
     * * proc - the proc to call
     * * arguments - any arguments
     */
    // tg: code/modules/admin/callproc/callproc.dm:66
    public static async DmTask<object> HandleUserlessProcCall(object user = null, object target = null, object procname = null, DmList arguments = null)
    {
        if (Dm.truthy(IsAdminAdvancedProcCall()))
            return null;
        mob_proccall_handler handler = GLOB.AdminProcCallHandler ??= Dm.@new<mob_proccall_handler>();
        handler.add_caller(user);
        mob lastusr = usr;
        usr = handler;
        try
        {
            return await WrapAdminProcCall(target, procname, arguments);
        }
        finally
        {
            usr = lastusr;
            handler.remove_caller(user);
        }
    }

    /**
     * Handles a userless sdql, used by circuits and tgs.
     *
     * Arguments:
     * * user - a string used to identify the user
     * * query_text - the query text
     */
    // tg: code/modules/admin/callproc/callproc.dm:84
    public static async DmTask<object> HandleUserlessSDQL(object user = null, object query_text = null)
    {
        if (Dm.truthy(IsAdminAdvancedProcCall()))
            return null;
        mob_proccall_handler handler = GLOB.AdminProcCallHandler ??= Dm.@new<mob_proccall_handler>();
        handler.add_caller(user);
        mob lastusr = usr;
        usr = handler;
        try
        {
            return await Dm.world.SDQL2_query(query_text, user, user);
        }
        finally
        {
            usr = lastusr;
            handler.remove_caller(user);
        }
    }

    /// Wrapper for proccalls where the datum is flagged as vareditted
    // tg: code/modules/admin/callproc/callproc.dm:182
    public static async DmTask<object> WrapAdminProcCall(object target = null, object procname = null, DmList arguments = null)
    {
        // Every check below and every echo sees the plain name the binder resolves, never the typed path ("x/Del" is Del, a markup name is refused)
        string plain = AdminProcs.NameOf(Dm.str(procname));
        if (!AdminProcs.IsValidName(plain))
        {
            to_chat(usr, "Proccall with an invalid proc name is disallowed!", confidential: TRUE);
            return null;
        }
        procname = plain;
        if (Dm.truthy(target) && Dm.eq(procname, "Del"))
        {
            to_chat(usr, "Calling Del() is not allowed", confidential: TRUE);
            return null;
        }

        bool global_proc = Dm.eq(target, GLOBAL_PROC);
        if (!global_proc && !(target is datum called && Dm.truthy(called.CanProcCall(procname))))
        {
            to_chat(usr, Dm.text("Proccall on []/proc/[] is disallowed!", (target as datum)?.type, procname), confidential: TRUE);
            return null;
        }
        object current_caller = GLOB.AdminProcCaller;
        object user_identifier = usr != null ? usr.client?.ckey : GLOB.AdminProcCaller;
        bool is_remote_handler = usr != null && usr == GLOB.AdminProcCallHandler;
        if (is_remote_handler)
            user_identifier = GLOB.AdminProcCallHandler.name;

        if (!Dm.truthy(user_identifier))
            throw Dm.CRASH(Dm.text("WrapAdminProcCall with no ckey: [] [] []", target, procname, english_list(arguments)), "code/modules/admin/callproc/callproc.dm", 197);

        if (!is_remote_handler && Dm.truthy(current_caller) && !Dm.eq(current_caller, user_identifier))
        {
            to_chat(usr, span_adminnotice("Another set of admin called procs are still running. Try again later."), confidential: TRUE);
            return null;
        }

        GLOB.LastAdminCalledProc = procname;
        if (!global_proc)
            GLOB.LastAdminCalledTargetRef = REF(target);

        if (is_remote_handler)
            return await Dm.world.WrapAdminProcCall(target, procname, arguments);

        GLOB.AdminProcCaller = user_identifier; //tg: "if this runtimes, too bad for you"; the port releases the call whatever the proc does
        GLOB.AdminProcCallCount++;
        try
        {
            return await Dm.world.WrapAdminProcCall(target, procname, arguments);
        }
        finally
        {
            GLOB.AdminProcCallCount--;
            if (GLOB.AdminProcCallCount == 0)
                GLOB.AdminProcCaller = null;
        }
    }

    //adv proc call this, ya nerds
    // tg: code/modules/admin/callproc/callproc.dm:218
    public static async DmTask<object> WrapAdminProcCall(this DmWorld world, object target = null, object procname = null, DmList arguments = null)
    {
        string name = AdminProcs.NameOf(Dm.str(procname));
        if (!AdminProcs.IsValidName(name))
            throw new DmRuntimeException("callproc(): invalid proc name");
        if (Dm.eq(target, GLOBAL_PROC))
        {
            if (!AdminProcs.Exists(null, name))
                throw new DmRuntimeException(Dm.text("callproc(): /proc/[] does not exist", name));
            return await Dm.Call(null, "/proc/" + name, Dm.arglist(arguments));
        }
        if (target is DmWorld)
        {
            log_admin(Dm.text("[] attempted to call world/proc/[] with arguments: []", key_name(usr), name, english_list(arguments)));
            return null;
        }
        // the port's addition: only a proc translated from tg is called (AdminProcs)
        if (!AdminProcs.Exists(target, name))
            throw new DmRuntimeException(Dm.text("callproc(): type [] has no proc named []", (target as datum)?.type, name));
        return await Dm.Call(target, name, Dm.arglist(arguments));
    }

    // tg: code/modules/admin/callproc/callproc.dm:226
    public static object IsAdminAdvancedProcCall()
    {
        // tg: #ifdef TESTING ... #else: TESTING is not defined in production (rules 1.7)
        return Dm.num((Dm.truthy(GLOB.AdminProcCaller) && Dm.eq(GLOB.AdminProcCaller, usr?.client?.ckey)) || (Dm.truthy(GLOB.AdminProcCallHandler) && usr == GLOB.AdminProcCallHandler));
    }
}

/// <summary>What a proc call that threw leaves: it is reported to the admin and to the runtime log, and the call returns no value.</summary>
public sealed class AdminProcResult
{
    public bool Ok;
    public object Value;
}

public partial class client
{
    /// The most arguments an admin may give a proc (tg's prompt takes any number).
    private const int MAX_CALLPROC_ARGS = 50;

    /// The most entries of a returned list, and the longest text of an entry or a value, that the admin is shown.
    private const int MAX_CALLPROC_RETURN_ENTRIES = 250;
    private const int MAX_CALLPROC_RETURN_TEXT = 1000;

    /// Calls the proc as the admin: an exception of the callee is reported (the admin's chat, the runtime log) and does not leave the verb.
    // The port's wrapper of WrapAdminProcCall (tg's call kills the verb on a runtime).
    public virtual async DmTask<AdminProcResult> run_admin_proc(object target, object procname, DmList lst)
    {
        try
        {
            return new AdminProcResult { Ok = true, Value = await WrapAdminProcCall(target, procname, lst) };
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            World.Current.ReportRuntime(e);
            to_chat(this, span_danger(Dm.text("Runtime in []: []", procname, html_encode(e.Message))), confidential: TRUE);
            return new AdminProcResult { Ok = false };
        }
    }

    // tg: code/modules/admin/callproc/callproc.dm:98
    public virtual async DmTask<object> callproc_blocking(DmList get_retval = null)
    {
        if (!Dm.truthy(check_rights(R_DEBUG)))
            return null;

        datum target = null;
        bool targetselected = false;

        switch (await tgui_alert(this, "Proc owned by something?", null, Dm.list("Yes", "No")))
        {
            case "Yes":
                targetselected = true;
                DmList value = await vv_get_value(default_class: VV_ATOM_REFERENCE, classes: Dm.list(VV_ATOM_REFERENCE, VV_DATUM_REFERENCE, VV_MOB_REFERENCE, VV_CLIENT, VV_MARKED_DATUM, VV_TEXT_LOCATE, VV_PROCCALL_RETVAL));
                if (!Dm.truthy(value["class"]) || !Dm.truthy(value["value"]))
                    return null;
                target = value["value"] as datum;
                if (target == null)
                {
                    to_chat(this, span_danger("Invalid target."), confidential: TRUE);
                    return null;
                }
                break;
            case "No":
                target = null;
                targetselected = false;
                break;
            default:
                return null; // the alert was closed: tg's switch matches nothing and goes on with the global proc dialog; a closed dialog cancels here
        }
        if (!Dm.truthy(check_rights_for(this, R_DEBUG)))
            return null;

        object procpath = await tgui_input_text(this, "Proc path, eg: /proc/fake_blood", "Path:", encode: FALSE, max_length: AdminProcs.MaxProcNameLength * 2);
        if (!Dm.truthy(procpath) || !Dm.truthy(check_rights_for(this, R_DEBUG)))
            return null;

        //strip away everything but the proc name
        string procname = AdminProcs.NameOf(Dm.str(procpath));
        if (procname == null)
            return null;
        string proctype = Dm.str(procpath).Split('/').Contains("verb") ? "verb" : "proc";

        if (!AdminProcs.IsValidName(procname))
        {
            to_chat(this, span_warning(Dm.text("Error: callproc(): [] is not a proc name.", html_encode(procname))), confidential: TRUE);
            return null;
        }
        if (targetselected)
        {
            if (!AdminProcs.HasCall(target, procname))
            {
                to_chat(this, span_warning(Dm.text("Error: callproc(): type [] has no [] named []. (Only the procs translated from tg can be called.)", target.type, proctype, html_encode(Dm.str(procpath)))), confidential: TRUE);
                return null;
            }
        }
        else if (!AdminProcs.Exists(null, procname))
        {
            to_chat(this, span_warning(Dm.text("Error: callproc(): /[]/[] does not exist.", proctype, procname)), confidential: TRUE);
            return null;
        }

        DmList lst = await get_callproc_args();
        if (lst == null || !Dm.truthy(check_rights_for(this, R_DEBUG)))
            return null;

        AdminProcResult result;
        if (targetselected)
        {
            if (QDELETED(target))
            {
                to_chat(this, "<font color='red'>Error: callproc(): owner of proc no longer exists.</font>", confidential: TRUE);
                return null;
            }
            string msg = Dm.text("[] called []'s []() with []", key_name(this), target, procname, Dm.truthy(lst.Count) ? Dm.text("the arguments []", list2params(lst)) : "no arguments") + ".";
            log_admin(msg);
            message_admins(msg); //Proccall announce removed.
            admin_ticket_log(target, msg);
            result = await run_admin_proc(target, procname, lst); // Pass the lst as an argument list to the proc
        }
        else
        {
            //this currently has no hascall protection. wasn't able to get it working.
            string msg = Dm.text("[] called []() with []", key_name(this), procname, Dm.truthy(lst.Count) ? Dm.text("the arguments []", list2params(lst)) : "no arguments") + ".";
            log_admin(msg);
            message_admins(msg); //Proccall announce removed.
            result = await run_admin_proc(GLOBAL_PROC, procname, lst); // Pass the lst as an argument list to the proc
        }
        // BLACKBOX_LOG_ADMIN_VERB("Advanced ProcCall"): the blackbox (not translated)
        if (!result.Ok)
            return null;
        object returnval = result.Value;
        if (get_retval != null)
        {
            Dm.append(ref get_retval, LIST_VALUE_WRAP_LISTS(returnval)); // Wrap to stop BYOND from concat-ing the lists
        }
        object dot = get_callproc_returnval(returnval, procname);
        if (Dm.truthy(dot))
            to_chat(this, dot, confidential: TRUE);
        return dot;
    }

    // tg: code/modules/admin/callproc/callproc.dm:259
    public virtual async DmTask<DmList> get_callproc_args()
    {
        object argnum = await tgui_input_number(this, "Number of arguments", "Number:", 0, max_value: MAX_CALLPROC_ARGS, min_value: 0);
        if (argnum == null)
            return null;

        DmList dot = Dm.list();
        DmList named_args = Dm.list();
        int count = Math.Clamp((int)Dm.num(argnum), 0, MAX_CALLPROC_ARGS);
        while (count-- > 0)
        {
            object named_arg = await tgui_input_text(this, "Leave blank for positional argument. Positional arguments will be considered as if they were added first.", "Named argument", encode: FALSE);
            DmList value = await vv_get_value(restricted_classes: Dm.list(VV_RESTORE_DEFAULT));
            if (!Dm.truthy(value["class"]))
                return null;
            if (Dm.truthy(named_arg))
                named_args[named_arg] = value["value"];
            else
                Dm.append(ref dot, LIST_VALUE_WRAP_LISTS(value["value"]));
        }
        if (Dm.truthy(LAZYLEN(named_args)))
            Dm.append(ref dot, named_args);
        return dot;
    }

    // tg: code/modules/admin/callproc/callproc.dm:278
    public virtual object get_callproc_returnval(object returnval = null, object procname = null)
    {
        string dot = "";
        if (returnval is DmList returnedlist)
        {
            dot = "<font color='blue'>";
            if (returnedlist.Count > 0)
            {
                object assoc_check = returnedlist[1];
                int shown = 0;
                if (assoc_check is string && returnedlist[assoc_check] != null)
                {
                    dot += Dm.text("[] returned an associative list:", procname);
                    foreach (object key in Dm.each(returnedlist))
                    {
                        if (shown++ >= MAX_CALLPROC_RETURN_ENTRIES)
                            break;
                        dot += Dm.text("\n[] = []", bounded_return_text(key), bounded_return_text(returnedlist[key]));
                    }
                }
                else
                {
                    dot += Dm.text("[] returned a list:", procname);
                    foreach (object elem in Dm.each(returnedlist))
                    {
                        if (shown++ >= MAX_CALLPROC_RETURN_ENTRIES)
                            break;
                        dot += Dm.text("\n[]", bounded_return_text(elem));
                    }
                }
                if (returnedlist.Count > MAX_CALLPROC_RETURN_ENTRIES)
                    dot += Dm.text("\n... and [] more", returnedlist.Count - MAX_CALLPROC_RETURN_ENTRIES);
            }
            else
                dot = Dm.text("[] returned an empty list", procname);
            dot += "</font>";
        }
        else
            dot = Dm.text("<font color='blue'>[] returned: []</font>", procname, returnval != null ? html_encode(bounded_return_text(returnval)) : "null");
        return dot;
    }

    // a returned value's text, cut to MAX_CALLPROC_RETURN_TEXT characters (the port's bound: a returned list or text can be huge)
    private static string bounded_return_text(object value)
    {
        string text = Dm.text("[]", value);
        return text.Length > MAX_CALLPROC_RETURN_TEXT ? text[..MAX_CALLPROC_RETURN_TEXT] + "..." : text;
    }
}

// tg: code/modules/admin/callproc/callproc.dm:95  ADMIN_VERB(advanced_proc_call, R_DEBUG, "Advanced ProcCall", "Call a proc on any datum in the server.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_advanced_proc_call : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.callproc_blocking();
    }
}

// tg: code/modules/admin/callproc/callproc.dm:233  ADMIN_VERB_ONLY_CONTEXT_MENU(call_proc_datum, R_DEBUG, "Atom ProcCall", /datum)
public partial class datum_admin_verb_call_proc_datum : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_call_proc_datum), "/datum/admin_verb/call_proc_datum/proc/__avd_do_verb", "thing", VERB_ARG_TYPE_AREA | VERB_ARG_TYPE_OBJ | VERB_ARG_TYPE_TURF | VERB_ARG_TYPE_MOB, typeof(datum), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var thing = structured_args["thing"] as datum;
        object procname = await tgui_input_text(user, "Proc name, eg: fake_blood", "Proc:", encode: FALSE, max_length: AdminProcs.MaxProcNameLength);
        if (!Dm.truthy(procname) || !Dm.truthy(check_rights_for(user, R_DEBUG)))
            return;
        if (!AdminProcs.IsValidName(Dm.str(procname)) || !AdminProcs.HasCall(thing, Dm.str(procname)))
        {
            to_chat(user, Dm.text("<font color='red'>Error: callproc_datum(): type [] has no proc named [].</font>", thing?.type, html_encode(Dm.str(procname))), confidential: TRUE);
            return;
        }
        DmList lst = await user.get_callproc_args();
        if (lst == null || !Dm.truthy(check_rights_for(user, R_DEBUG)))
            return;

        if (thing == null || !Dm.truthy(is_valid_src(thing)))
        {
            to_chat(user, span_warning("Error: callproc_datum(): owner of proc no longer exists."), confidential: TRUE);
            return;
        }
        string msg = Dm.text("[] called []'s []() with []", key_name(user), thing, procname, Dm.truthy(lst.Count) ? Dm.text("the arguments []", list2params(lst)) : "no arguments") + ".";
        log_admin(msg);
        message_admins(msg);
        admin_ticket_log(thing, msg);
        // BLACKBOX_LOG_ADMIN_VERB("Atom ProcCall"): the blackbox (not translated)

        AdminProcResult result = await user.run_admin_proc(thing, procname, lst); // Pass the lst as an argument list to the proc
        if (!result.Ok)
            return;
        object dot = user.get_callproc_returnval(result.Value, procname);
        if (Dm.truthy(dot))
            to_chat(user, dot, confidential: TRUE);
    }
}
