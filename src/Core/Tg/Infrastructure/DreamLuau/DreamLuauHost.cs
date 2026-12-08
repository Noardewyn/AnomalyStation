using System.Text.RegularExpressions;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Luau;

namespace Anomaly.Core.Tg;

/// <summary>
/// The stand-in for <c>global</c> in a Lua state (<c>dm.global_vars</c>): tg's <c>ref(global)</c> is "[0xe000001]". Indexing it reads a
/// global var: the world's <c>GLOB</c>, <c>Master</c>, <c>config</c>, <c>Failsafe</c> and the subsystems (<c>SSlua</c>).
/// </summary>
public sealed class LuaGlobalRef
{
    public override string ToString() => "global";
}

public sealed partial class TgState
{
    /// <summary>The Lua states of this world and the settings of the DM-facing Luau library (tg's dreamluau). Not world state.</summary>
    [NotHashed]
    internal DreamLuauHost dreamluau;

    /// <summary>The Luau library of this world, made on first use.</summary>
    internal DreamLuauHost DreamLuau => dreamluau ??= new DreamLuauHost();
}

/// <summary>
/// What tg's dreamluau library holds for a world: the Lua states by handle, the execution limit, the wrapper procs the DM side sets
/// (<c>DREAMLUAU_SET_*_WRAPPER</c>). The calls of its call table are the methods of <see cref="DreamLuau"/>.
/// </summary>
internal sealed class DreamLuauHost
{
    public enum Wrapper { New, VarGet, VarSet, ObjectCall, GlobalCall, Print }

    /// <summary>The longest script (and module) a state compiles.</summary>
    public const int MaxScriptLength = 1_000_000;

    /// <summary>The most states a world holds at once.</summary>
    public const int MaxStates = 32;

    private static readonly Regex s_moduleName = new("^[A-Za-z0-9_]{1,64}$", RegexOptions.Compiled);

    private readonly Dictionary<int, DreamLuauState> _states = new();
    private readonly string[] _wrappers = new string[6];
    private int _nextId = 1;

    /// <summary>How long a script may run per call from DM, in milliseconds (0: no limit).</summary>
    public double LimitMilliseconds { get; set; }

    /// <summary>The memory a state may hold.</summary>
    public long MemoryLimitBytes { get; set; } = 64L * 1024 * 1024;

    /// <summary><c>dm.global_vars</c>.</summary>
    public LuaGlobalRef GlobalVars { get; } = new();

    public int StateCount => _states.Count;

    /// <summary>The most scripts that may run inside one another (a script calls DM, which runs a script, ...).</summary>
    public const int MaxRunDepth = 12;

    private int _runDepth;

    /// <summary>A script is about to run: false when too many are running inside one another already.</summary>
    public bool EnterRun()
    {
        if (_runDepth >= MaxRunDepth)
            return false;
        _runDepth++;
        return true;
    }

    public void LeaveRun() => _runDepth--;

    public IEnumerable<DreamLuauState> States => _states.Values;

    public void SetWrapper(Wrapper kind, string path) => _wrappers[(int)kind] = string.IsNullOrEmpty(path) ? null : path;

    public DreamLuauState Find(object handle)
        => handle is float or double or int && _states.TryGetValue((int)Dm.num(handle), out DreamLuauState state) ? state : null;

    /// <summary>A new state's handle, or why there is none.</summary>
    public object NewState()
    {
        if (_states.Count >= MaxStates)
            return "too many Lua states";
        var state = new DreamLuauState(this, _nextId);
        string error = state.Open();
        if (error != null)
        {
            state.Close();
            return error;
        }
        _states[_nextId] = state;
        return (float)_nextId++;
    }

    public void KillState(DreamLuauState state)
    {
        _states.Remove(state.Id);
        state.Close();
    }

    /// <summary>Closes every state: the world is going away (a state's memory is native, the collector does not see it).</summary>
    public void CloseAll()
    {
        foreach (DreamLuauState state in _states.Values)
            state.Close();
        _states.Clear();
    }

    public void ClearReference(object obj)
    {
        foreach (DreamLuauState state in _states.Values)
            state.ClearReference(obj);
    }

    /// <summary>Calls the wrapper proc the DM side set for <paramref name="kind"/>; it must finish without sleeping.</summary>
    public object CallWrapper(Wrapper kind, params object[] args)
    {
        string path = _wrappers[(int)kind];
        if (path == null)
            throw new DmRuntimeException("no " + kind + " wrapper is set");
        return Waiting.NoSleep(Dm.Call(null, path, args));
    }

    /// <summary>DEVIATION(DV1059): the source of module <paramref name="name"/> of the Lua library (<c>lua/&lt;name&gt;.lua</c> in the world's files), or null.</summary>
    public string ModuleSource(string name)
    {
        if (name == null || !s_moduleName.IsMatch(name))
            return null;
        return DmWorldState.Of(World.Current).Files.ReadText("lua/" + name + ".lua");
    }
}

/// <summary>
/// tg's dreamluau call table (<c>code/__HELPERS/_dreamluau.dm</c>): what each <c>DREAMLUAU_*</c> macro calls. A call that fails
/// answers a text (dreamluau's panic, "PANIC:" first), as the library does.
/// </summary>
public static class DreamLuau
{
    private static DreamLuauHost Host => TgState.Current.DreamLuau;

    /// <summary>Whether the native library is there.</summary>
    public static bool IsAvailable => LuaVm.IsAvailable;

    /// <summary>How many native states this world holds open (a state closes when its datum is deleted).</summary>
    public static int OpenStates => TgState.Current.dreamluau?.StateCount ?? 0;

    private static object Guard(Func<object> body)
    {
        try
        {
            return body();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return "PANIC:" + e.Message;
        }
    }

    /// <summary>Closes the Lua states of <paramref name="world"/>, which a host is about to drop.</summary>
    public static void CloseAll(World world) => TgState.Of(world).dreamluau?.CloseAll();

    // tg: DREAMLUAU_SET_USR: usr is the caller's, as the nested calls inherit it; nothing to store.
    public static object set_usr(object usr) => null;

    // tg: DREAMLUAU_SET_EXECUTION_LIMIT_MILLIS
    public static object set_execution_limit_millis(object limit)
    {
        Host.LimitMilliseconds = Math.Max(0, Dm.num(limit));
        return null;
    }

    // tg: DREAMLUAU_SET_EXECUTION_LIMIT_SECS
    public static object set_execution_limit_secs(object limit)
    {
        Host.LimitMilliseconds = Math.Max(0, Dm.num(limit)) * 1000;
        return null;
    }

    // tg: DREAMLUAU_CLEAR_EXECUTION_LIMIT
    public static object clear_execution_limit()
    {
        Host.LimitMilliseconds = 0;
        return null;
    }

    // tg: DREAMLUAU_SET_NEW_WRAPPER and its four siblings
    public static object set_wrapper(string kind, object path)
    {
        Host.SetWrapper(Enum.Parse<DreamLuauHost.Wrapper>(kind), path as string);
        return null;
    }

    // tg: DREAMLUAU_NEW_STATE
    public static object new_state() => Guard(() => Host.NewState());

    // tg: DREAMLUAU_LOAD
    public static object load(object state, object code, object name)
        => Guard(() => Host.Find(state)?.Load(code as string, name as string ?? "input") ?? (object)"invalid state");

    // tg: DREAMLUAU_AWAKEN
    public static object awaken(object state) => Guard(() => Host.Find(state)?.Awaken() ?? (object)"invalid state");

    // tg: DREAMLUAU_RESUME
    public static object resume(object state, object index, DmList arguments)
        => Guard(() => Host.Find(state)?.Resume((int)Dm.num(index), arguments) ?? (object)"invalid state");

    // tg: DREAMLUAU_CALL_FUNCTION
    public static object call_function(object state, DmList function, DmList arguments)
        => Guard(() => Host.Find(state)?.CallFunction(function, arguments) ?? (object)"invalid state");

    // tg: DREAMLUAU_GET_GLOBALS
    public static object get_globals(object state) => Guard(() => Host.Find(state)?.GetGlobals() ?? (object)"invalid state");

    // tg: DREAMLUAU_LIST_THREADS
    public static object list_threads(object state) => Guard(() => Host.Find(state)?.ListThreads() ?? (object)"invalid state");

    // tg: DREAMLUAU_COLLECT_GARBAGE
    public static object collect_garbage(object state)
        => Guard(() =>
        {
            Host.Find(state)?.CollectGarbage();
            return null;
        });

    // tg: DREAMLUAU_KILL_SLEEPING_THREAD
    public static object kill_sleeping_thread(object state, object index)
        => Guard(() =>
        {
            Host.Find(state)?.KillSleeping((int)Dm.num(index));
            return null;
        });

    // tg: DREAMLUAU_KILL_YIELDED_THREAD
    public static object kill_yielded_thread(object state, object index)
        => Guard(() =>
        {
            Host.Find(state)?.KillYielded((int)Dm.num(index));
            return null;
        });

    // tg: DREAMLUAU_KILL_STATE
    public static object kill_state(object state)
        => Guard(() =>
        {
            DreamLuauState found = Host.Find(state);
            if (found != null)
                Host.KillState(found);
            return null;
        });

    // tg: DREAMLUAU_GET_TRACEBACK
    public static object get_traceback(object level)
        => Guard(() =>
        {
            foreach (DreamLuauState state in AllStates())
            {
                string text = state.Traceback((int)Dm.num(level));
                if (text != null)
                    return text;
            }
            return null;
        });

    // tg: DREAMLUAU_CLEAR_REF_USERDATA
    public static object clear_ref_userdata(object thing)
    {
        TgState.Current.dreamluau?.ClearReference(thing);
        return null;
    }

    private static IEnumerable<DreamLuauState> AllStates() => Host.States;
}
