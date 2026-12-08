using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Luau;
using static Anomaly.Core.Luau.LuauNative;

namespace Anomaly.Core.Tg;

/// <summary>
/// One Luau state of the admin Lua editor, with what dreamluau (tg's Rust library, which the DM side drives through
/// <c>DREAMLUAU_*</c>) does around it: scripts run as coroutines, a script that calls <c>sleep()</c> waits in the sleeping queue
/// until <c>awaken</c>, one that yields waits in the yield table until <c>resume</c>; DM objects, lists and typepaths are userdata
/// whose operations call the host. See <see cref="DreamLuauHost"/> for the entry points.
///
/// DEVIATION(DV1057): dreamluau is a Rust library on Luau; this is a C# binding to the same Luau, written from its README. The
/// differences: a DM runtime raised by a proc a script called is a Lua error the script can catch (dreamluau aborts the whole call);
/// a vector, buffer or function that a script returns shows as a variant and becomes null in DM; pointers are not supported.
/// </summary>
internal sealed class DreamLuauState
{
    // the host function's operations (the numbers the prelude passes)
    private const int OP_INDEX = 1, OP_NEWINDEX = 2, OP_LEN = 3, OP_TOSTRING = 4, OP_EQ = 5, OP_CALL_PROC = 6, OP_CALL_GLOBAL = 7,
        OP_NEW = 8, OP_GET_VAR = 9, OP_IS_VALID = 10, OP_USR = 11, OP_LIST = 12, OP_PRINT = 13, OP_LOADSTRING = 14, OP_SLEEP = 15,
        OP_REQUIRE = 16, OP_EXEC = 18, OP_ITER = 20, OP_POINTER = 21;

    /// <summary>The most nested lists a script's table converts to, and the most values it may hold (cycles are kept as they are).</summary>
    private const int MaxDepth = 16, MaxNodes = 100000;

    private sealed class Entry
    {
        public object Object;
        public int Count;
    }

    private sealed class TaskThread
    {
        public IntPtr Thread;
        public int Reference;
        public string Name;
    }

    private readonly DreamLuauHost _host;
    private LuaVm _vm;
    private readonly Dictionary<long, Entry> _objects = new();
    private readonly Dictionary<object, long> _ids = new(ReferenceEqualityComparer.Instance);
    private long _nextObjectId = 1;
    private int _objectsReference;
    private readonly List<TaskThread> _sleeping = new();
    private readonly SortedDictionary<int, TaskThread> _yielded = new();
    private bool _pendingSleep;
    private readonly List<IntPtr> _running = new();
    private IntPtr _caller; // the thread whose host call is running, so a script it starts counts against that thread's C-call budget
    private bool _closePending;

    public int Id { get; }

    public DreamLuauState(DreamLuauHost host, int id)
    {
        _host = host;
        Id = id;
    }

    /// <summary>Opens the state; returns null on success, else why it cannot (the native library is missing).</summary>
    public string Open()
    {
        _vm = LuaVm.Create(_host.MemoryLimitBytes);
        if (_vm == null)
            return "the Luau library is not available on this platform";
        _vm.Host = HostCall;
        _vm.ObjectFreed = ObjectFreed;
        IntPtr L = _vm.Main;

        // the weak table that keeps one userdata per object while a script holds it
        lua_createtable(L, 0, 0);
        lua_createtable(L, 0, 1);
        Lua.PushString(L, "v");
        Lua.SetField(L, -2, "__mode");
        lua_setmetatable(L, -2);
        _objectsReference = lua_ref(L, -1);
        Lua.Pop(L);

        byte[] prelude = LuaVm.Compile(DreamLuauPrelude.Source);
        if (!LuaVm.Load(L, "=prelude", prelude))
            return "the prelude does not load: " + Lua.ToText(L, -1);
        _vm.PushHostFunction(L);
        lua_pushnumber(L, Id);
        if (_vm.PCall(L, 2, 2) != OK)
            return "the prelude failed: " + Lua.ToText(L, -1);
        // [meta, dm]
        lua_pushvalue(L, -2);
        lua_setuserdatametatable(L, ObjectTag);
        PushValue(L, Dm.world);
        Lua.SetField(L, -2, "world");
        PushValue(L, _host.GlobalVars);
        Lua.SetField(L, -2, "global_vars");
        Lua.Pop(L, 2);
        return null;
    }

    private const int ObjectTag = LuaVm.ObjectTag;

    public bool Closed => _vm == null || _vm.Closed;

    // ---- objects ----

    private void ObjectFreed(long id)
    {
        if (!_objects.TryGetValue(id, out Entry entry))
            return;
        if (--entry.Count > 0)
            return;
        _objects.Remove(id);
        if (entry.Object != null && _ids.TryGetValue(entry.Object, out long current) && current == id)
            _ids.Remove(entry.Object);
    }

    /// <summary>Makes every userdata of <paramref name="obj"/> in this state stand for nothing (the object is being deleted).</summary>
    public void ClearReference(object obj)
    {
        if (obj == null || !_ids.TryGetValue(obj, out long id))
            return;
        _ids.Remove(obj);
        if (_objects.TryGetValue(id, out Entry entry))
            entry.Object = null;
    }

    private object ObjectAt(IntPtr L, int index)
    {
        long id = Lua.ObjectId(L, index);
        if (id < 0)
            throw new DmRuntimeException("expected a DM object");
        if (!_objects.TryGetValue(id, out Entry entry) || entry.Object == null)
            throw new DmRuntimeException("this reference is to an object that no longer exists");
        return entry.Object;
    }

    // ---- DM to Lua ----

    private void PushValue(IntPtr L, object value)
    {
        switch (value)
        {
            case null:
                lua_pushnil(L);
                return;
            case bool b:
                lua_pushnumber(L, b ? 1 : 0);
                return;
            case string s:
                Reserve(System.Text.Encoding.UTF8.GetByteCount(s) + 40);
                Lua.PushString(L, s);
                return;
            case float or double or int or long or short or byte or sbyte or uint or ushort or ulong or decimal:
                lua_pushnumber(L, Convert.ToDouble(value));
                return;
        }
        PushObject(L, value);
    }

    // What a host operation pushes is not held to the memory limit by the allocator (an allocation inside a host callback never fails), so
    // it is checked against what is left before it is pushed.
    private void Reserve(long bytes)
    {
        if (!_vm.CanHold(bytes))
            throw new DmRuntimeException("not enough memory");
    }

    // Object ids are keyed by number in the weak table: a double holds an integer exactly up to 2^53.
    private const long MaxObjectId = 1L << 53;

    private void PushObject(IntPtr L, object obj)
    {
        if (_ids.TryGetValue(obj, out long id))
        {
            lua_rawgeti(L, REGISTRYINDEX, _objectsReference);
            lua_pushnumber(L, id);
            lua_rawget(L, -2);
            if (lua_type(L, -1) == TUSERDATA)
            {
                lua_remove(L, -2);
                return;
            }
            Lua.Pop(L, 2);
        }
        else
        {
            if (_nextObjectId >= MaxObjectId)
                throw new DmRuntimeException("too many objects were given to Lua");
            id = _nextObjectId++;
            _ids[obj] = id;
            _objects[id] = new Entry { Object = obj };
        }
        Reserve(128);
        _objects[id].Count++;
        Lua.PushObject(L, id);
        lua_rawgeti(L, REGISTRYINDEX, _objectsReference);
        lua_pushnumber(L, id);
        lua_pushvalue(L, -3);
        lua_rawset(L, -3);
        Lua.Pop(L);
    }

    // ---- Lua to DM ----

    private sealed class Conversion
    {
        public readonly Dictionary<IntPtr, DmList> Seen = new();
        public int Nodes;
    }

    /// <summary>The DM value of the Lua value at <paramref name="index"/>; a value DM cannot hold raises an error (it is for arguments).</summary>
    private object ToDm(IntPtr L, int index, Conversion c, int depth = 0)
    {
        object value = FromLua(L, index, c, depth, out object variant, strict: true);
        if (variant is string kind)
            throw new DmRuntimeException("cannot convert a Lua " + kind + " to a DM value");
        return value;
    }

    /// <summary>
    /// The DM value of the Lua value at <paramref name="index"/> and its variant (null when there is nothing to say; "function", "thread",
    /// "userdata" or "error" for what DM cannot hold; the variants of a table's pairs for a list), as dreamluau reports them.
    /// </summary>
    private object FromLua(IntPtr L, int index, Conversion c, int depth, out object variant, bool strict = false)
    {
        variant = null;
        if (++c.Nodes > MaxNodes)
        {
            variant = "error";
            return null;
        }
        switch (lua_type(L, index))
        {
            case TNIL:
                return null;
            case TBOOLEAN:
                return Lua.ToBoolean(L, index) ? 1f : 0f;
            case TNUMBER:
                return (float)Lua.ToNumber(L, index);
            case TSTRING:
                return Lua.ToText(L, index);
            case TUSERDATA:
            {
                long id = Lua.ObjectId(L, index);
                if (id < 0)
                {
                    variant = "userdata";
                    return Placeholder(L, index, "userdata");
                }
                if (!_objects.TryGetValue(id, out Entry entry) || entry.Object == null)
                {
                    if (strict)
                        throw new DmRuntimeException("this reference is to an object that no longer exists");
                    variant = "error";
                    return null;
                }
                return entry.Object;
            }
            case TTABLE:
                return TableToList(L, index, c, depth, out variant);
            case TFUNCTION:
                variant = "function";
                return Placeholder(L, index, "function");
            case TTHREAD:
                variant = "thread";
                return Placeholder(L, index, "thread");
            default:
                variant = "userdata";
                return Placeholder(L, index, "userdata");
        }
    }

    // What a value DM cannot hold becomes in DM: a text naming its kind (non-null, so a table's pair with it keeps its place in the list and the
    // editor can call it); its variant tells the editor what it is.
    private static string Placeholder(IntPtr L, int index, string kind) => kind + ": 0x" + lua_topointer(L, index).ToString("x");

    // The list of a table: the array part as items, then the pairs of the hash part as items with assoc values. The variants are the
    // list of {key, value} variant pairs, one per list item, in the same order.
    private DmList TableToList(IntPtr L, int index, Conversion c, int depth, out object variants)
    {
        index = lua_absindex(L, index);
        IntPtr identity = lua_topointer(L, index);
        if (c.Seen.TryGetValue(identity, out DmList seen))
        {
            variants = null;
            return seen;
        }
        var list = new DmList();
        var variantList = new DmList();
        variants = variantList;
        c.Seen[identity] = list;
        if (depth >= MaxDepth || lua_checkstack(L, 8) == 0)
            return list;
        int n = lua_objlen(L, index);
        for (int i = 1; i <= n && c.Nodes < MaxNodes; i++)
        {
            lua_rawgeti(L, index, i);
            object item = FromLua(L, -1, c, depth + 1, out object itemVariant);
            Lua.Pop(L);
            list.Add(Dm.list(item));
            variantList.Add(Dm.list(Pair(itemVariant, null)));
        }
        lua_pushnil(L);
        while (lua_next(L, index) != 0 && c.Nodes < MaxNodes)
        {
            // [.. key value]
            if (lua_type(L, -2) == TNUMBER)
            {
                double number = Lua.ToNumber(L, -2);
                if (number >= 1 && number <= n && number == Math.Floor(number))
                {
                    Lua.Pop(L);
                    continue;
                }
            }
            object value = FromLua(L, -1, c, depth + 1, out object valueVariant);
            // the key is converted from a copy: lua_next needs the original
            lua_pushvalue(L, -2);
            object key = FromLua(L, -1, c, depth + 1, out object keyVariant);
            Lua.Pop(L);
            if (key == null)
            {
                list.Add(Dm.list(key));
                variantList.Add(Dm.list(Pair(keyVariant, null)));
            }
            else
            {
                list.Add(Dm.list(key));
                if (value != null && !Dm.isnum(key))
                    list[key] = value;
                variantList.Add(Dm.list(Pair(keyVariant, valueVariant)));
            }
            Lua.Pop(L);
        }
        return list;
    }

    private static object Pair(object key, object value)
    {
        if (key == null && value == null)
            return null;
        var pair = new DmList();
        if (key != null)
            pair["key"] = key;
        if (value != null)
            pair["value"] = value;
        return pair;
    }

    /// <summary>A Lua table made from a DM list: the items in order, an item with an assoc value as that pair (<c>deep</c>: lists inside too).</summary>
    private void PushTable(IntPtr L, DmList list, bool deep, int depth = 0)
    {
        // an array part and a hash part per item at the most; Luau raises "table overflow" from lua_createtable past its own limit
        if (!LuaVm.TableFits(list.Count))
            throw new DmRuntimeException("the list is too long for a table");
        Reserve(64L + 56L * list.Count);
        lua_createtable(L, list.Count, 0);
        if (depth >= MaxDepth || lua_checkstack(L, 6) == 0)
            return;
        int next = 1;
        for (int i = 1; i <= list.Count; i++)
        {
            object item = list[(float)i];
            object assoc = item == null || Dm.isnum(item) || item is DmList ? null : list[item];
            if (assoc != null)
            {
                PushTableValue(L, item, deep, depth);
                PushTableValue(L, assoc, deep, depth);
                lua_rawset(L, -3);
            }
            else
            {
                PushTableValue(L, item, deep, depth);
                lua_rawseti(L, -2, next++);
            }
        }
    }

    private void PushTableValue(IntPtr L, object value, bool deep, int depth)
    {
        if (deep && value is DmList inner)
            PushTable(L, inner, true, depth + 1);
        else
            PushValue(L, value);
    }

    // ---- the host function ----

    private int HostCall(IntPtr L)
    {
        if (_closePending)
            return Fail(L, "this Lua state was deleted");
        int op = (int)Lua.ToNumber(L, 1);
        if (lua_checkstack(L, 24) == 0)
            return Fail(L, "the Lua stack is full");
        IntPtr savedCaller = _caller;
        _caller = L;
        try
        {
            switch (op)
            {
                case OP_INDEX: return Index(L);
                case OP_NEWINDEX: return NewIndex(L);
                case OP_LEN: return Ok(L, ObjectAt(L, 2) is DmList list ? list.len : throw new DmRuntimeException("only lists have a length"));
                case OP_TOSTRING: return Ok(L, Dm.text("[]", ObjectAt(L, 2)));
                case OP_EQ: return Equal(L);
                case OP_CALL_PROC: return CallProc(L);
                case OP_CALL_GLOBAL: return CallGlobal(L);
                case OP_NEW: return New(L);
                case OP_GET_VAR: return GetVar(L);
                case OP_IS_VALID: return Ok(L, IsValidReference(L, 2) ? 1f : 0f);
                case OP_USR: return Ok(L, GlobalProcs.usr);
                case OP_LIST: return ListOp(L);
                case OP_PRINT: return Print(L);
                case OP_LOADSTRING: return LoadString(L);
                case OP_SLEEP:
                    // only the task's own thread waits in the sleeping queue; a coroutine the script made just yields to its resumer
                    _pendingSleep = _running.Count > 0 && L == _running[^1];
                    lua_pushboolean(L, 1);
                    return 1;
                case OP_REQUIRE: return Require(L);
                case OP_EXEC: return Exec(L);
                case OP_ITER: return Iterate(L);
                case OP_POINTER: return Pointer(L);
                default: return Fail(L, "unknown host operation " + op);
            }
        }
        catch (DmRuntimeException e)
        {
            return Fail(L, e.Message);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return Fail(L, e.GetType().Name + ": " + e.Message);
        }
        finally
        {
            _caller = savedCaller;
        }
    }

    private static int Fail(IntPtr L, string message)
    {
        lua_pushboolean(L, 0);
        Lua.PushString(L, message != null && message.Length > 4096 ? message[..4096] : message ?? "");
        return 2;
    }

    // the answer (true, value)
    private int Ok(IntPtr L, object value)
    {
        lua_pushboolean(L, 1);
        PushValue(L, value);
        return 2;
    }

    private int OkNone(IntPtr L)
    {
        lua_pushboolean(L, 1);
        return 1;
    }

    private bool IsValidReference(IntPtr L, int index)
    {
        long id = Lua.ObjectId(L, index);
        return id >= 0 && _objects.TryGetValue(id, out Entry entry) && entry.Object != null;
    }

    // the key of a datum's index: a string naming a var or a proc
    private static string NameAt(IntPtr L, int index)
    {
        if (lua_type(L, index) != TSTRING)
            throw new DmRuntimeException("an object is indexed by name");
        return Lua.ToText(L, index);
    }

    private int Index(IntPtr L)
    {
        object target = ObjectAt(L, 2);
        if (target is DmList list)
        {
            if (lua_type(L, 3) == TNUMBER)
            {
                double number = Lua.ToNumber(L, 3);
                if (number != Math.Floor(number) || number < 1 || number > list.Count)
                    throw new DmRuntimeException("list index " + number + " is out of bounds (the list has " + list.Count + " elements)");
                return Ok1(L, list[(float)number]);
            }
            return Ok1(L, list[ToDm(L, 3, new Conversion())]);
        }
        if (target is Type)
            return Ok1(L, null);
        string name = NameAt(L, 3);
        if (AdminProcs.Exists(target, name))
        {
            lua_pushboolean(L, 1);
            lua_pushnumber(L, 2);
            Lua.PushString(L, name);
            return 3;
        }
        return Ok1(L, ReadVar(target, name));
    }

    // (true, 1, value): an index that is a value
    private int Ok1(IntPtr L, object value)
    {
        lua_pushboolean(L, 1);
        lua_pushnumber(L, 1);
        PushValue(L, value);
        return 3;
    }

    private object ReadVar(object target, string name)
    {
        object value = _host.CallWrapper(DreamLuauHost.Wrapper.VarGet, target, name);
        return value;
    }

    private int GetVar(IntPtr L)
    {
        object target = ObjectAt(L, 2);
        return Ok(L, ReadVar(target, NameAt(L, 3)));
    }

    private int NewIndex(IntPtr L)
    {
        object target = ObjectAt(L, 2);
        if (target is DmList list)
        {
            object value = ToDm(L, 4, new Conversion());
            if (lua_type(L, 3) == TNUMBER)
            {
                double number = Lua.ToNumber(L, 3);
                if (number != Math.Floor(number) || number < 1 || number > list.Count + 1)
                    throw new DmRuntimeException("list index " + number + " is out of bounds (the list has " + list.Count + " elements)");
                list[(float)number] = value;
            }
            else
            {
                list[ToDm(L, 3, new Conversion())] = value;
            }
            return OkNone(L);
        }
        if (target is Type)
            throw new DmRuntimeException("a typepath has no vars to set");
        string name = NameAt(L, 3);
        _host.CallWrapper(DreamLuauHost.Wrapper.VarSet, target, name, ToDm(L, 4, new Conversion()));
        return OkNone(L);
    }

    private int Equal(IntPtr L)
    {
        long a = Lua.ObjectId(L, 2), b = Lua.ObjectId(L, 3);
        bool equal = false;
        if (a >= 0 && b >= 0)
        {
            _objects.TryGetValue(a, out Entry ea);
            _objects.TryGetValue(b, out Entry eb);
            equal = ea?.Object != null && eb?.Object != null && Dm.eq(ea.Object, eb.Object);
        }
        lua_pushboolean(L, 1);
        lua_pushboolean(L, equal ? 1 : 0);
        return 2;
    }

    private DmList Arguments(IntPtr L, int first)
    {
        var args = new DmList();
        var conversion = new Conversion();
        int top = Lua.Top(L);
        for (int i = first; i <= top; i++)
            args.Add(Dm.list(ToDm(L, i, conversion)));
        return args;
    }

    private int CallProc(IntPtr L)
    {
        object target = ObjectAt(L, 2);
        string name = NameAt(L, 3);
        DmList args = Arguments(L, 4);
        return Ok(L, _host.CallWrapper(DreamLuauHost.Wrapper.ObjectCall, target, name, args));
    }

    private int CallGlobal(IntPtr L)
    {
        string name = NameAt(L, 2);
        DmList args = Arguments(L, 3);
        return Ok(L, _host.CallWrapper(DreamLuauHost.Wrapper.GlobalCall, name, args));
    }

    private int New(IntPtr L)
    {
        object path = lua_type(L, 2) == TUSERDATA ? ObjectAt(L, 2) : Dm.text2path(Lua.ToText(L, 2));
        if (path is not Type)
            throw new DmRuntimeException("invalid typepath");
        DmList args = Arguments(L, 3);
        return Ok(L, _host.CallWrapper(DreamLuauHost.Wrapper.New, path, args));
    }

    private int Print(IntPtr L)
    {
        var parts = new DmList();
        int top = Lua.Top(L);
        for (int i = 2; i <= top; i++)
            parts.Add(Lua.ToText(L, i) ?? "");
        _host.CallWrapper(DreamLuauHost.Wrapper.Print, (float)Id, parts);
        return OkNone(L);
    }

    private int LoadString(IntPtr L)
    {
        string code = Lua.ToText(L, 2);
        string name = Lua.ToText(L, 3) ?? "loadstring";
        if (code == null)
            throw new DmRuntimeException("loadstring expects a string");
        if (code.Length > DreamLuauHost.MaxScriptLength)
            throw new DmRuntimeException("the script is too long");
        byte[] bytecode = LuaVm.Compile(code);
        Reserve(3L * bytecode.Length + 4096);
        lua_pushboolean(L, 1);
        if (LuaVm.Load(L, "=" + name, bytecode))
            return 2;
        // [true, message]: loadstring answers nil and the message
        lua_pushnil(L);
        lua_insert(L, -2);
        return 3;
    }

    private int Require(IntPtr L)
    {
        string name = Lua.ToText(L, 2);
        string source = _host.ModuleSource(name);
        if (source == null)
            throw new DmRuntimeException("module '" + name + "' was not found");
        byte[] bytecode = LuaVm.Compile(source);
        Reserve(3L * bytecode.Length + 4096);
        lua_pushboolean(L, 1);
        if (LuaVm.Load(L, "=" + name, bytecode))
            return 2;
        string message = Lua.ToText(L, -1);
        throw new DmRuntimeException(message);
    }

    private int Exec(IntPtr L)
    {
        string key = Lua.ToText(L, 2);
        switch (key)
        {
            case "next_yield_index":
            case "_next_yield_index":
                return Ok(L, (float)NextYieldIndex());
            case "limit":
            case "_limit":
                return Ok(L, _host.LimitMilliseconds > 0 ? (float)Math.Round(_host.LimitMilliseconds) : null);
            case "time":
            case "_time":
                return Ok(L, (float)Math.Round(_vm.ElapsedMilliseconds));
            default:
                return Ok(L, null);
        }
    }

    private int Iterate(IntPtr L)
    {
        if (ObjectAt(L, 2) is not DmList list)
            throw new DmRuntimeException("only lists can be iterated");
        int next = (int)Lua.ToNumber(L, 3) + 1;
        lua_pushboolean(L, 1);
        if (next > list.Count)
        {
            lua_pushnil(L);
            return 2;
        }
        lua_pushnumber(L, next);
        PushValue(L, list[(float)next]);
        return 3;
    }

    private int Pointer(IntPtr L)
    {
        string what = Lua.ToText(L, 2);
        if (what == "unwrap")
        {
            lua_pushboolean(L, 1);
            lua_pushvalue(L, 3);
            return 2;
        }
        throw new DmRuntimeException("DM pointers are not supported");
    }

    private int ListOp(IntPtr L)
    {
        string what = Lua.ToText(L, 2);
        if (what == "from_table")
        {
            if (lua_type(L, 3) != TTABLE)
                throw new DmRuntimeException("from_table expects a table");
            return Ok(L, ToDm(L, 3, new Conversion()));
        }
        if (ObjectAt(L, 3) is not DmList list)
            throw new DmRuntimeException("expected a list");
        var conversion = new Conversion();
        object[] Rest(int from)
        {
            var items = new List<object>();
            for (int i = from; i <= Lua.Top(L); i++)
                items.Add(ToDm(L, i, conversion));
            return items.ToArray();
        }
        float Optional(int index, float fallback) => lua_type(L, index) == TNUMBER ? (float)Lua.ToNumber(L, index) : fallback;

        switch (what)
        {
            case "add":
                list.Add(Rest(4));
                return OkNone(L);
            case "copy":
                return Ok(L, list.Copy(Optional(4, 1), Optional(5, 0)));
            case "cut":
                list.Cut(Optional(4, 1), Optional(5, 0));
                return OkNone(L);
            case "find":
                return Ok(L, list.Find(ToDm(L, 4, conversion), Optional(5, 1), Optional(6, 0)));
            case "insert":
                return Ok(L, list.Insert(Optional(4, 1), Rest(5)));
            case "join":
                return Ok(L, list.Join(Lua.ToText(L, 4) ?? "", Optional(5, 1), Optional(6, 0)));
            case "remove":
                return Ok(L, list.Remove(Rest(4)));
            case "remove_all":
                return Ok(L, list.RemoveAll(Rest(4)));
            case "splice":
                list.Splice(Optional(4, 1), Optional(5, 0), Rest(6));
                return OkNone(L);
            case "swap":
                list.Swap(Optional(4, 1), Optional(5, 1));
                return OkNone(L);
            case "to_table":
                lua_pushboolean(L, 1);
                PushTable(L, list, Lua.ToBoolean(L, 4));
                return 2;
            case "filter":
            {
                object path = Dm.text2path(Lua.ToText(L, 4));
                if (path is not Type type)
                    throw new DmRuntimeException("invalid typepath");
                var filtered = new DmList();
                foreach (object item in Dm.each(list))
                {
                    if (item != null && type.IsInstanceOfType(item))
                        filtered.Add(item);
                }
                return Ok(L, filtered);
            }
            default:
                throw new DmRuntimeException("unknown list function " + what);
        }
    }

    // ---- running code ----

    private int NextYieldIndex()
    {
        int index = 1;
        while (_yielded.ContainsKey(index))
            index++;
        return index;
    }

    /// <summary>Runs <paramref name="chunk"/> as a new task; the result is dreamluau's result list.</summary>
    public DmList Load(string code, string name)
    {
        if (code == null)
            return Error(name, "no code");
        if (code.Length > DreamLuauHost.MaxScriptLength)
            return Error(name, "the script is longer than " + DreamLuauHost.MaxScriptLength + " characters");
        TaskThread task = NewTask(name);
        byte[] bytecode = LuaVm.Compile(code);
        if (!LuaVm.Load(task.Thread, "=" + name, bytecode))
        {
            string message = Lua.ToText(task.Thread, -1) ?? "the script does not load";
            Release(task);
            return Error(name, message);
        }
        return Run(task, 0);
    }

    /// <summary>Calls the function at <paramref name="path"/> from the globals with <paramref name="arguments"/> as a new task.</summary>
    public DmList CallFunction(DmList path, DmList arguments)
    {
        string name = JoinPath(path);
        TaskThread task = NewTask(name);
        IntPtr T = task.Thread;
        if (lua_checkstack(T, 8) == 0)
            return Fail(task, name, "the Lua stack is full");
        lua_pushvalue(T, GLOBALSINDEX);
        try
        {
            foreach (object element in Dm.each(path))
            {
                if (lua_type(T, -1) != TTABLE)
                    return Fail(task, name, "attempt to index a non-table value in the function path");
                PushValue(T, element);
                lua_rawget(T, -2);
                lua_remove(T, -2);
            }
        }
        catch (DmRuntimeException e)
        {
            return Fail(task, name, e.Message);
        }
        if (lua_type(T, -1) != TFUNCTION)
            return Fail(task, name, "attempt to call a non-function value (" + name + ")");
        int nargs = PushArguments(T, arguments);
        if (nargs < 0)
            return Fail(task, name, "too many arguments");
        return Run(task, nargs);
    }

    /// <summary>Resumes the yielded task at <paramref name="index"/> with <paramref name="arguments"/> as what its yield returns.</summary>
    public DmList Resume(int index, DmList arguments)
    {
        if (!_yielded.TryGetValue(index, out TaskThread task))
            return Error("An attempted resume", "no yielded thread has index " + index);
        _yielded.Remove(index);
        if (!Suspended(task))
            return Abandon(task);
        int nargs = PushArguments(task.Thread, arguments);
        if (nargs < 0)
        {
            Release(task);
            return Error(task.Name, "too many arguments");
        }
        return Run(task, nargs);
    }

    /// <summary>Resumes the sleeping task that has waited longest; null when none waits.</summary>
    public DmList Awaken()
    {
        if (_sleeping.Count == 0)
            return Finished("An attempted awaken", new DmList(), new DmList());
        TaskThread task = _sleeping[0];
        _sleeping.RemoveAt(0);
        if (!Suspended(task))
            return Abandon(task);
        return Run(task, 0);
    }

    private int PushArguments(IntPtr T, DmList arguments)
    {
        int n = arguments == null ? 0 : arguments.Count;
        if (lua_checkstack(T, n + 4) == 0)
            return -1;
        try
        {
            for (int i = 1; i <= n; i++)
                PushValue(T, arguments[(float)i]);
        }
        catch (DmRuntimeException)
        {
            return -1;
        }
        return n;
    }

    // Whether the task's thread waits to be resumed. A script can resume a task's thread itself (coroutine.resume of a thread it took from
    // coroutine.running()), so a thread the host thinks is waiting may be running, or finished; touching the stack of a running thread, or
    // resetting it, corrupts the VM.
    private bool Suspended(TaskThread task) => lua_costatus(_vm.Main, task.Thread) == COSUS;

    // A task whose thread is not waiting any more is let go: only its reference goes (a running thread stays alive on its resumer's stack).
    private DmList Abandon(TaskThread task)
    {
        _vm.Unref(task.Reference);
        return Error(task.Name, "the task is not waiting to be resumed");
    }

    private static string JoinPath(DmList path)
    {
        var parts = new List<string>();
        foreach (object element in Dm.each(path))
            parts.Add(element is string s ? s : Dm.text("[]", element));
        return string.Join(".", parts);
    }

    private TaskThread NewTask(string name)
    {
        int reference = _vm.NewThread(out IntPtr thread);
        return new TaskThread { Thread = thread, Reference = reference, Name = name };
    }

    private void Release(TaskThread task)
    {
        lua_settop(task.Thread, 0);
        _vm.Unref(task.Reference);
    }

    private DmList Fail(TaskThread task, string name, string message)
    {
        Release(task);
        return Error(name, message);
    }

    private static DmList Error(string name, string message)
        => Dm.list(Dm.kv("status", "error"), Dm.kv("message", message), Dm.kv("name", name));

    private static DmList Finished(string name, DmList values, DmList variants)
        => Dm.list(Dm.kv("status", "finished"), Dm.kv("return_values", values), Dm.kv("variants", variants), Dm.kv("name", name));

    // Resumes a task whose arguments are on its stack and reports what it did.
    private DmList Run(TaskThread task, int nargs)
    {
        IntPtr T = task.Thread;
        // scripts that call DM that runs scripts nest on the stack of this process: bounded across every state of the world
        if (_closePending || !_host.EnterRun())
        {
            Release(task);
            return Error(task.Name, _closePending ? "this Lua state was deleted" : "too many nested Lua calls");
        }
        _vm.BeginRun(_host.LimitMilliseconds);
        _pendingSleep = false;
        IntPtr from = _caller;
        _running.Add(T);
        int status;
        try
        {
            status = _vm.Resume(T, from, nargs);
        }
        finally
        {
            _running.RemoveAt(_running.Count - 1);
            _host.LeaveRun();
        }
        bool timedOut = _vm.TimedOut;
        _vm.EndRun();
        if (_closePending && _running.Count == 0)
        {
            // the script deleted its own state: it is closed now that nothing of it runs
            Close();
            return Error(task.Name, "this Lua state was deleted");
        }
        switch (status)
        {
            case OK:
            {
                DmList values = ResultValues(T, out DmList variants);
                Release(task);
                return Finished(task.Name, values, variants);
            }
            case YIELD:
            {
                DmList values = ResultValues(T, out DmList variants);
                lua_settop(T, 0);
                if (_pendingSleep)
                {
                    _pendingSleep = false;
                    _sleeping.Add(task);
                    return Dm.list(Dm.kv("status", "sleep"), Dm.kv("name", task.Name));
                }
                _yielded[NextYieldIndex()] = task;
                return Dm.list(Dm.kv("status", "yield"), Dm.kv("return_values", values), Dm.kv("variants", variants), Dm.kv("name", task.Name));
            }
            default:
            {
                string message = status == BREAK || timedOut
                    ? "Lua execution limit exceeded (" + Math.Round(_host.LimitMilliseconds) + " ms)"
                    : ErrorMessage(T, status);
                if (status == BREAK)
                    lua_resetthread(T);
                Release(task);
                return Error(task.Name, message);
            }
        }
    }

    private static string ErrorMessage(IntPtr T, int status)
    {
        if (lua_gettop(T) == 0)
            return status == ERRMEM ? "not enough memory" : "error";
        int type = lua_type(T, -1);
        if (type == TSTRING)
            return Lua.ToText(T, -1);
        return status == ERRMEM ? "not enough memory" : "error object is a " + (type == TTABLE ? "table" : type == TUSERDATA ? "userdata" : "non-string") + " value";
    }

    private DmList ResultValues(IntPtr T, out DmList variants)
    {
        var values = new DmList();
        variants = new DmList();
        int n = lua_gettop(T);
        var conversion = new Conversion();
        for (int i = 1; i <= n; i++)
        {
            values.Add(Dm.list(FromLua(T, i, conversion, 0, out object variant)));
            variants.Add(Dm.list(variant));
        }
        return values;
    }

    // ---- information, cleanup ----

    /// <summary>A copy of the globals as a DM list and its variants.</summary>
    public DmList GetGlobals()
    {
        IntPtr L = _vm.Main;
        if (lua_checkstack(L, 8) == 0)
            return Dm.list(Dm.kv("values", new DmList()), Dm.kv("variants", new DmList()));
        lua_pushvalue(L, GLOBALSINDEX);
        DmList values = TableToList(L, -1, new Conversion(), 0, out object variants);
        Lua.Pop(L);
        return Dm.list(Dm.kv("values", values), Dm.kv("variants", variants ?? new DmList()));
    }

    /// <summary>The sleeping and yielded tasks as dreamluau lists them.</summary>
    public DmList ListThreads()
    {
        var sleeps = new DmList();
        for (int i = 0; i < _sleeping.Count; i++)
            sleeps.Add(Dm.list(Dm.list(Dm.kv("index", (float)(i + 1)), Dm.kv("name", _sleeping[i].Name))));
        var yields = new DmList();
        foreach (KeyValuePair<int, TaskThread> pair in _yielded)
            yields.Add(Dm.list(Dm.list(Dm.kv("index", (float)pair.Key), Dm.kv("name", pair.Value.Name))));
        return Dm.list(Dm.kv("sleeps", sleeps), Dm.kv("yields", yields));
    }

    public void CollectGarbage() => _vm.Collect();

    public void KillSleeping(int index)
    {
        if (index < 1 || index > _sleeping.Count)
            return;
        TaskThread task = _sleeping[index - 1];
        _sleeping.RemoveAt(index - 1);
        Kill(task);
    }

    private void Kill(TaskThread task)
    {
        if (!Suspended(task))
        {
            _vm.Unref(task.Reference);
            return;
        }
        lua_resetthread(task.Thread);
        Release(task);
    }

    public void KillYielded(int index)
    {
        if (!_yielded.TryGetValue(index, out TaskThread task))
            return;
        _yielded.Remove(index);
        Kill(task);
    }

    /// <summary>The traceback of the script that is running <paramref name="level"/> levels from the innermost, or null.</summary>
    public string Traceback(int level)
    {
        int index = _running.Count - level;
        if (index < 0 || index >= _running.Count)
            return null;
        return LuaVm.Traceback(_vm.Main, _running[index]);
    }

    /// <summary>Closes the state: its threads, its memory, its userdata. A state that is running a script (the script deleted it) closes when the script stops.</summary>
    public void Close()
    {
        if (_running.Count > 0)
        {
            _closePending = true;
            return;
        }
        _sleeping.Clear();
        _yielded.Clear();
        _objects.Clear();
        _ids.Clear();
        _vm?.Dispose();
    }
}
