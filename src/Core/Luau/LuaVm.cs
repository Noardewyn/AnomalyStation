using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Anomaly.Core.Luau;

/// <summary>
/// One Luau state with the safety the embedding needs: a memory limit, an execution time limit, and a host function the scripts call.
///
/// The VM runs on the thread that calls it; nothing here is thread-safe, and every state belongs to one world. A callback of the VM
/// (the host function, a userdata destructor) never lets an exception out, and never raises a Lua error: the host function answers
/// with a status the script's own wrapper turns into <c>error()</c> (see <see cref="LuauNative"/> on why).
/// </summary>
public sealed unsafe class LuaVm : IDisposable
{
    /// <summary>The tag of the userdata that stand for host objects.</summary>
    public const int ObjectTag = 1;

    // What the native callbacks need, in memory the finalizer can read after the managed object is unreachable.
    private struct Context
    {
        public IntPtr Self;          // weak GCHandle to the LuaVm (zero once the VM is closed)
        public long Used;            // bytes the VM holds
        public long Limit;           // 0: none
        public int Strict;           // how many lua_resume calls the VM runs inside of (an allocation may fail there), 0 inside a host callback
        public int TimedOut;
        public long Deadline;        // Stopwatch timestamp, 0: none
        public long Start;
        public long Grace;
        public int Counter;
        public IntPtr NormalInterrupt;
    }

    private static readonly LuauNative.Alloc s_alloc = AllocCallback;
    private static readonly LuauNative.CFunction s_host = HostCallback;
    private static readonly LuauNative.Interrupt s_interrupt = InterruptCallback;
    private static readonly LuauNative.Destructor s_destructor = DestructorCallback;
    private static readonly LuauNative.ResumeHook s_preResume = PreResumeCallback;
    private static readonly LuauNative.ResumeHook s_postResume = PostResumeCallback;
    private static readonly IntPtr s_allocPtr = Marshal.GetFunctionPointerForDelegate(s_alloc);
    private static readonly IntPtr s_hostPtr = Marshal.GetFunctionPointerForDelegate(s_host);
    private static readonly IntPtr s_interruptPtr = Marshal.GetFunctionPointerForDelegate(s_interrupt);
    private static readonly IntPtr s_destructorPtr = Marshal.GetFunctionPointerForDelegate(s_destructor);
    private static readonly IntPtr s_preResumePtr = Marshal.GetFunctionPointerForDelegate(s_preResume);
    private static readonly IntPtr s_postResumePtr = Marshal.GetFunctionPointerForDelegate(s_postResume);

    // The most a string or a table may hold before Luau itself raises an error from inside the push (luaS_newlstr's MAXSSIZE, the table size limit).
    private const long MaxStringBytes = 1L << 30, MaxTableEntries = 1L << 26;

    private Context* _context;
    private GCHandle _self;
    private int _runDepth;

    /// <summary>The main thread of the state.</summary>
    public IntPtr Main { get; private set; }

    /// <summary>
    /// The host function's body: it reads its arguments from the stack of its thread and returns how many results it left on top.
    /// It may throw; the exception becomes the status (false, message) the caller sees.
    /// </summary>
    public Func<IntPtr, int> Host { get; set; }

    /// <summary>Called with the id inside a host object's userdata when the collector frees it.</summary>
    public Action<long> ObjectFreed { get; set; }

    /// <summary>Whether the native library is there: false on a platform it was not built for.</summary>
    public static bool IsAvailable => LuauNative.IsAvailable;

    /// <summary>How long the script may run once the last <see cref="BeginRun"/> started.</summary>
    public bool TimedOut => _context != null && _context->TimedOut != 0;

    /// <summary>The bytes the state holds, the VM's own data included.</summary>
    public long UsedBytes => _context == null ? 0 : _context->Used;

    /// <summary>Whether the state is closed.</summary>
    public bool Closed => Main == IntPtr.Zero;

    private LuaVm() { }

    /// <summary>A new state with the standard libraries open, or null when the native library is not available.</summary>
    public static LuaVm Create(long memoryLimitBytes)
    {
        if (!LuauNative.IsAvailable)
            return null;
        var vm = new LuaVm();
        vm._self = GCHandle.Alloc(vm, GCHandleType.Weak);
        vm._context = (Context*)NativeMemory.AllocZeroed((nuint)sizeof(Context));
        vm._context->Self = GCHandle.ToIntPtr(vm._self);
        vm._context->Limit = memoryLimitBytes;
        vm._context->Strict = 0;
        vm.Main = LuauNative.lua_newstate(s_allocPtr, (IntPtr)vm._context);
        if (vm.Main == IntPtr.Zero)
        {
            vm.FreeContext();
            return null;
        }
        IntPtr callbacks = LuauNative.lua_callbacks(vm.Main);
        Marshal.WriteIntPtr(callbacks, 0, (IntPtr)vm._context);       // lua_Callbacks.userdata
        Marshal.WriteIntPtr(callbacks, IntPtr.Size, s_interruptPtr);   // .interrupt
        // The memory limit holds only while the VM runs a resume: lua_resume allocates its start-up error strings outside its protected
        // region, so the hooks (not a flag around the call) mark where a failed allocation is safe.
        Marshal.WriteIntPtr(callbacks, 11 * IntPtr.Size, s_preResumePtr);   // .preresume
        Marshal.WriteIntPtr(callbacks, 12 * IntPtr.Size, s_postResumePtr);  // .postresume
        vm._context->NormalInterrupt = s_interruptPtr;
        LuauNative.lua_setuserdatadtor(vm.Main, ObjectTag, s_destructorPtr);
        LuauNative.luaL_openlibs(vm.Main);
        return vm;
    }

    /// <summary>Pushes the host function (a C function whose body is <see cref="Host"/>).</summary>
    public void PushHostFunction(IntPtr L) => LuauNative.lua_pushcclosurek(L, s_hostPtr, null, 0, IntPtr.Zero);

    /// <summary>Starts the clock of a run of scripts (the outermost one only): they may take <paramref name="limitMilliseconds"/> (0: no limit).</summary>
    public void BeginRun(double limitMilliseconds)
    {
        if (_context == null)
            return;
        if (_runDepth++ == 0)
        {
            _context->Start = Stopwatch.GetTimestamp();
            _context->Deadline = limitMilliseconds > 0 ? _context->Start + (long)(limitMilliseconds * Stopwatch.Frequency / 1000.0) : 0;
            _context->Grace = Stopwatch.Frequency / 20; // 50 ms
            _context->TimedOut = 0;
            _context->Counter = 0;
        }
    }

    /// <summary>Ends a run begun by <see cref="BeginRun"/>; the outermost one stops the clock.</summary>
    public void EndRun()
    {
        if (_context == null || _runDepth == 0)
            return;
        if (--_runDepth == 0)
        {
            _context->Deadline = 0;
        }
        // The raising interrupt a timed-out run installed must never stay while managed code runs: the host function of an outer script
        // pushes values (the collector calls the interrupt from every allocation), and the outer script's own safepoints use the managed one.
        Marshal.WriteIntPtr(LuauNative.lua_callbacks(Main), IntPtr.Size, _context->NormalInterrupt);
    }

    /// <summary>The milliseconds since the outermost run began.</summary>
    public double ElapsedMilliseconds => _context == null || _runDepth == 0 ? 0 : (Stopwatch.GetTimestamp() - _context->Start) * 1000.0 / Stopwatch.Frequency;

    /// <summary>The limit of the run in progress in milliseconds (0: none).</summary>
    public double LimitMilliseconds => _context == null || _context->Deadline == 0 ? 0 : (_context->Deadline - _context->Start) * 1000.0 / Stopwatch.Frequency;

    /// <summary>
    /// <c>lua_resume</c>: an allocation past the memory limit fails inside it, where the VM catches the failure (the resume hooks mark that
    /// region, see <see cref="Create"/>).
    /// </summary>
    public int Resume(IntPtr thread, IntPtr from, int nargs)
        // from: the thread that is running (the VM counts the C calls that nest through it, which bounds the nesting); Main when none is
        => LuauNative.lua_resume(thread, from == IntPtr.Zero ? Main : from, nargs);

    /// <summary>
    /// <c>lua_pcall</c>, with the memory limit in force inside it. Before its protected region it only grows the stack when there are more
    /// results than arguments, which is done here first by a call that cannot raise; the result is then ERRMEM with nothing on the stack.
    /// </summary>
    public int PCall(IntPtr L, int nargs, int nresults)
    {
        if (nresults > nargs + 1 && LuauNative.lua_checkstack(L, nresults - nargs - 1) == 0)
            return LuauNative.ERRMEM;
        int saved = _context->Strict;
        _context->Strict = 1;
        try { return LuauNative.lua_pcall(L, nargs, nresults, 0); }
        finally { _context->Strict = saved; }
    }

    /// <summary>
    /// Whether the host may push <paramref name="bytes"/> more without passing the memory limit. A host callback's allocations never fail (a
    /// failure there would unwind through managed frames), so what it pushes is checked before it is pushed.
    /// </summary>
    public bool CanHold(long bytes)
        => _context != null && bytes <= MaxStringBytes && (_context->Limit <= 0 || _context->Used + bytes <= _context->Limit);

    /// <summary>The most entries a table the host builds may have.</summary>
    public static bool TableFits(long entries) => entries < MaxTableEntries;

    /// <summary>Compiles <paramref name="source"/> to bytecode (a syntax error is an error chunk that <see cref="Load"/> reports).</summary>
    public static byte[] Compile(string source)
    {
        byte[] text = Encoding.UTF8.GetBytes(source);
        nuint size = 0;
        byte* bytecode;
        fixed (byte* p = text)
            bytecode = LuauNative.luau_compile(p, (nuint)text.Length, IntPtr.Zero, &size);
        if (bytecode == null)
            throw new InvalidOperationException("luau_compile returned nothing");
        // the library's own free(): its output belongs to the C runtime the library was built with
        try { return new ReadOnlySpan<byte>(bytecode, (int)size).ToArray(); }
        finally { LuauNative.anomaly_free(bytecode); }
    }

    /// <summary>Loads bytecode as a function onto the stack of <paramref name="L"/>; on failure leaves the error message there and returns false.</summary>
    public static bool Load(IntPtr L, string chunkName, byte[] bytecode)
    {
        byte[] name = Encoding.UTF8.GetBytes(chunkName + "\0");
        fixed (byte* n = name)
        fixed (byte* b = bytecode)
            return LuauNative.luau_load(L, n, b, (nuint)bytecode.Length, 0) == 0;
    }

    /// <summary>A new thread, anchored in the registry; returns its reference (release it with <see cref="Unref"/>) and the thread.</summary>
    public int NewThread(out IntPtr thread)
    {
        thread = LuauNative.lua_newthread(Main);
        int reference = LuauNative.lua_ref(Main, -1);
        LuauNative.lua_settop(Main, -2);
        return reference;
    }

    /// <summary>Releases a reference made by <see cref="NewThread"/> or <c>lua_ref</c>.</summary>
    public void Unref(int reference)
    {
        if (!Closed)
            LuauNative.lua_unref(Main, reference);
    }

    /// <summary>The traceback of <paramref name="thread"/>, printed on the main thread's stack and popped.</summary>
    public static string Traceback(IntPtr main, IntPtr thread)
    {
        LuauNative.luaL_traceback(main, thread, null, 0);
        string text = Lua.ToText(main, -1);
        LuauNative.lua_settop(main, -2);
        return text;
    }

    /// <summary>A full collection, and the heap size after it.</summary>
    public void Collect() => LuauNative.lua_gc(Main, LuauNative.GCCOLLECT, 0);

    /// <summary>Closes the state and frees what it holds. Safe to call twice.</summary>
    public void Dispose()
    {
        Close();
        GC.SuppressFinalize(this);
    }

    ~LuaVm() => Close();

    private void Close()
    {
        if (Main == IntPtr.Zero)
            return;
        IntPtr main = Main;
        Main = IntPtr.Zero;
        Host = null;
        ObjectFreed = null;
        if (_context != null)
            _context->Strict = 0;
        try { LuauNative.lua_close(main); }
        finally { FreeContext(); }
    }

    private void FreeContext()
    {
        if (_self.IsAllocated)
            _self.Free();
        if (_context != null)
        {
            NativeMemory.Free(_context);
            _context = null;
        }
    }

    // ---- callbacks (static, so a finalizer closing a state never meets a collected thunk) ----

    private static IntPtr AllocCallback(IntPtr ud, IntPtr ptr, nuint osize, nuint nsize)
    {
        Context* c = (Context*)ud;
        try
        {
            if (nsize == 0)
            {
                if (ptr != IntPtr.Zero)
                {
                    NativeMemory.Free((void*)ptr);
                    c->Used -= (long)osize;
                }
                return IntPtr.Zero;
            }
            long old = ptr == IntPtr.Zero ? 0 : (long)osize;
            long delta = (long)nsize - old;
            // Inside a host callback an allocation always succeeds: a failure there would be a longjmp across the callback's frame.
            if (delta > 0 && c->Limit > 0 && c->Strict != 0 && c->Used + delta > c->Limit)
                return IntPtr.Zero;
            void* block = ptr == IntPtr.Zero ? NativeMemory.Alloc(nsize) : NativeMemory.Realloc((void*)ptr, nsize);
            c->Used += delta;
            return (IntPtr)block;
        }
        catch
        {
            // An exception must not leave a reverse P/Invoke. Where the VM can take a failed allocation (inside a resume) it is one;
            // elsewhere there is no way to report it, and continuing would unwind through managed frames.
            if (c->Strict != 0)
                return IntPtr.Zero;
            Environment.FailFast("the Luau allocator failed outside a protected region");
            return IntPtr.Zero;
        }
    }

    private static void PreResumeCallback(IntPtr L)
    {
        Context* c = (Context*)Marshal.ReadIntPtr(LuauNative.lua_callbacks(L), 0);
        if (c != null)
            c->Strict++;
    }

    private static void PostResumeCallback(IntPtr L)
    {
        Context* c = (Context*)Marshal.ReadIntPtr(LuauNative.lua_callbacks(L), 0);
        if (c != null && c->Strict > 0)
            c->Strict--;
    }

    private static void InterruptCallback(IntPtr L, int gc)
    {
        try
        {
            Context* c = (Context*)Marshal.ReadIntPtr(LuauNative.lua_callbacks(L), 0);
            if (gc >= 0 || c == null || c->Deadline == 0)
                return;
            if (c->TimedOut == 0 && (++c->Counter & 0x3FF) != 0)
                return;
            long now = Stopwatch.GetTimestamp();
            if (now < c->Deadline)
                return;
            c->TimedOut = 1;
            // lua_break is clean only where the thread can yield; anywhere else it would raise an error through this frame.
            if (LuauNative.lua_isyieldable(L) != 0)
            {
                LuauNative.lua_break(L);
                return;
            }
            // A metamethod, a sort comparator or a gsub callback that never ends cannot be broken: the next safepoint raises the error
            // from inside the VM, by the library's own interrupt (a native function, no managed frame; the collector's calls it ignores).
            // EndRun puts this one back.
            if (now > c->Deadline + c->Grace)
            {
                IntPtr raise = LuauNative.TimeoutInterruptFunction;
                if (raise != IntPtr.Zero)
                    Marshal.WriteIntPtr(LuauNative.lua_callbacks(L), IntPtr.Size, raise);
            }
        }
        catch
        {
            // never an exception into the VM
        }
    }

    private static int HostCallback(IntPtr L)
    {
        Context* c = null;
        int savedStrict = 0;
        try
        {
            c = (Context*)Marshal.ReadIntPtr(LuauNative.lua_callbacks(L), 0);
            savedStrict = c->Strict;
            c->Strict = 0;
            LuaVm vm = c->Self == IntPtr.Zero ? null : GCHandle.FromIntPtr(c->Self).Target as LuaVm;
            Func<IntPtr, int> host = vm?.Host;
            if (host == null)
                return Fail(L, "the state is closed");
            return host(L);
        }
        catch (Exception e)
        {
            return Fail(L, e.Message);
        }
        finally
        {
            if (c != null)
                c->Strict = savedStrict;
        }
    }

    private static int Fail(IntPtr L, string message)
    {
        try
        {
            LuauNative.lua_pushboolean(L, 0);
            Lua.PushString(L, message);
            return 2;
        }
        catch
        {
            return 0;
        }
    }

    private static void DestructorCallback(IntPtr L, IntPtr userdata)
    {
        try
        {
            Context* c = (Context*)Marshal.ReadIntPtr(LuauNative.lua_callbacks(L), 0);
            if (c == null || c->Self == IntPtr.Zero)
                return;
            LuaVm vm = GCHandle.FromIntPtr(c->Self).Target as LuaVm;
            vm?.ObjectFreed?.Invoke(Marshal.ReadInt64(userdata));
        }
        catch
        {
            // never an exception into the collector
        }
    }
}

/// <summary>Small stack helpers over <see cref="LuauNative"/> (UTF-8 text, numbers, reading a value).</summary>
public static unsafe class Lua
{
    public static void PushString(IntPtr L, string text)
    {
        // Luau raises an error from inside a push of a string over its size limit: never let it get there
        if (text.Length > (1 << 30) / 3 && Encoding.UTF8.GetByteCount(text) >= 1 << 30)
            throw new InvalidOperationException("the string is too long");
        if (text.Length == 0)
        {
            byte empty = 0;
            LuauNative.lua_pushlstring(L, &empty, 0);
            return;
        }
        int bytes = Encoding.UTF8.GetByteCount(text);
        if (bytes <= 512)
        {
            byte* buffer = stackalloc byte[bytes];
            Encoding.UTF8.GetBytes(text, new Span<byte>(buffer, bytes));
            LuauNative.lua_pushlstring(L, buffer, (nuint)bytes);
            return;
        }
        byte[] array = Encoding.UTF8.GetBytes(text);
        fixed (byte* p = array)
            LuauNative.lua_pushlstring(L, p, (nuint)array.Length);
    }

    /// <summary>The text of the string at <paramref name="index"/>; null for any other value (<c>lua_tolstring</c> would convert a number in place, allocating).</summary>
    public static string ToText(IntPtr L, int index)
    {
        if (LuauNative.lua_type(L, index) != LuauNative.TSTRING)
            return null;
        nuint length;
        byte* p = LuauNative.lua_tolstring(L, index, &length);
        return p == null ? null : Encoding.UTF8.GetString(p, (int)length);
    }

    public static double ToNumber(IntPtr L, int index) => LuauNative.lua_tonumberx(L, index, null);

    public static bool ToBoolean(IntPtr L, int index) => LuauNative.lua_toboolean(L, index) != 0;

    public static int Type(IntPtr L, int index) => LuauNative.lua_type(L, index);

    public static int Top(IntPtr L) => LuauNative.lua_gettop(L);

    public static void Pop(IntPtr L, int n = 1) => LuauNative.lua_settop(L, -n - 1);

    public static void SetField(IntPtr L, int table, string name)
    {
        byte[] key = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* k = key)
            LuauNative.lua_rawsetfield(L, table, k);
    }

    public static int GetField(IntPtr L, int table, string name)
    {
        byte[] key = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* k = key)
            return LuauNative.lua_rawgetfield(L, table, k);
    }

    /// <summary>The userdata's payload id of the host object at <paramref name="index"/>, or -1 when it is not one.</summary>
    public static long ObjectId(IntPtr L, int index)
    {
        if (LuauNative.lua_type(L, index) != LuauNative.TUSERDATA || LuauNative.lua_userdatatag(L, index) != LuaVm.ObjectTag)
            return -1;
        return Marshal.ReadInt64(LuauNative.lua_touserdata(L, index));
    }

    /// <summary>Pushes a new host object userdata holding <paramref name="id"/> (the tag's metatable is set).</summary>
    public static void PushObject(IntPtr L, long id)
    {
        IntPtr block = LuauNative.lua_newuserdatataggedwithmetatable(L, 8, LuaVm.ObjectTag);
        Marshal.WriteInt64(block, id);
    }
}
