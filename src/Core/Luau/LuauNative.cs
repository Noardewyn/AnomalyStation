using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Anomaly.Core.Luau;

// Luau 0.749's C API (lua.h, lualib.h, luacode.h of that release; VM and compiler built as one library by tools/luau, with
// LUA_USE_LONGJMP: an error inside the VM is a longjmp to the nearest protected call of the VM).
//
// Never let a longjmp cross a managed frame: a callback the VM calls must not call anything that can raise an error (lua_error,
// luaL_*error, the calls that run metamethods, lua_call outside a protected call, a write to a read-only table) and must not let an
// exception leave it. LuaVm keeps to that: its callbacks answer with a status the Lua side turns into error(), and calls into Lua
// are protected (lua_pcall, lua_resume).

/// <summary>The functions of the native library, by their C names. Pointers are <see cref="IntPtr"/> or <c>byte*</c>.</summary>
public static unsafe class LuauNative
{
    public const string Library = "luau";

    // pseudo-indices (LUAI_MAXCSTACK 8000)
    public const int REGISTRYINDEX = -10000;
    public const int GLOBALSINDEX = -10002;

    public const int TNIL = 0, TBOOLEAN = 1, TLIGHTUSERDATA = 2, TNUMBER = 3, TVECTOR = 4, TSTRING = 5, TTABLE = 6, TFUNCTION = 7,
        TUSERDATA = 8, TTHREAD = 9, TBUFFER = 10;

    public const int OK = 0, YIELD = 1, ERRRUN = 2, ERRSYNTAX = 3, ERRMEM = 4, ERRERR = 5, BREAK = 6;

    public const int MULTRET = -1;

    // lua_costatus
    public const int CORUN = 0, COSUS = 1, CONOR = 2, COFIN = 3, COERR = 4;

    public const int GCCOLLECT = 2, GCCOUNT = 3, GCSTOP = 0, GCRESTART = 1;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int CFunction(IntPtr L);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void Interrupt(IntPtr L, int gc);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void ResumeHook(IntPtr L);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void Destructor(IntPtr L, IntPtr userdata);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate IntPtr Alloc(IntPtr ud, IntPtr ptr, nuint osize, nuint nsize);

    static LuauNative()
    {
        NativeLibrary.SetDllImportResolver(typeof(LuauNative).Assembly, Resolve);
        Handle = Probe();
    }

    /// <summary>The loaded library, or zero when this platform has none (the editor is then unavailable).</summary>
    private static readonly IntPtr Handle;

    /// <summary>Whether the native library loaded.</summary>
    public static bool IsAvailable => Handle != IntPtr.Zero;

    /// <summary>
    /// The address of the library's <c>anomaly_timeout_interrupt</c>: an interrupt that raises "Lua execution limit exceeded" at the VM's
    /// own safepoints and leaves the collector's calls alone (raising from those would corrupt it).
    /// </summary>
    public static IntPtr TimeoutInterruptFunction => Handle == IntPtr.Zero ? IntPtr.Zero : NativeLibrary.TryGetExport(Handle, "anomaly_timeout_interrupt", out IntPtr p) ? p : IntPtr.Zero;

    private static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
        => name == Library ? Handle : IntPtr.Zero;

    private static IntPtr Probe()
    {
        string file = OperatingSystem.IsWindows() ? "luau.dll" : OperatingSystem.IsLinux() ? "libluau.so" : null;
        string rid = OperatingSystem.IsWindows() ? "win-x64" : "linux-x64";
        if (file == null || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            return IntPtr.Zero;
        string baseDirectory = AppContext.BaseDirectory;
        foreach (string candidate in new[] { Path.Combine(baseDirectory, "runtimes", rid, "native", file), Path.Combine(baseDirectory, file) })
        {
            if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out IntPtr handle))
                return handle;
        }
        return IntPtr.Zero;
    }

    // state
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr lua_newstate(IntPtr allocator, IntPtr ud);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_close(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr lua_newthread(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_resetthread(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_costatus(IntPtr L, IntPtr co);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr lua_callbacks(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void luaL_openlibs(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_setmemcat(IntPtr L, int category);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_gc(IntPtr L, int what, int data);

    // stack
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_gettop(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_settop(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_pushvalue(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_remove(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_insert(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_checkstack(IntPtr L, int sz);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_xmove(IntPtr from, IntPtr to, int n);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_absindex(IntPtr L, int idx);

    // access
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_type(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern double lua_tonumberx(IntPtr L, int idx, int* isnum);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_toboolean(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern byte* lua_tolstring(IntPtr L, int idx, nuint* len);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr lua_touserdata(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr lua_tothread(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr lua_topointer(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_rawequal(IntPtr L, int a, int b);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_objlen(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_isyieldable(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_status(IntPtr L);

    // push
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_pushnil(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_pushnumber(IntPtr L, double n);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_pushboolean(IntPtr L, int b);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_pushlstring(IntPtr L, byte* s, nuint len);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_pushcclosurek(IntPtr L, IntPtr fn, byte* debugname, int nup, IntPtr cont);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_pushthread(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr lua_newuserdatatagged(IntPtr L, nuint size, int tag);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr lua_newuserdatataggedwithmetatable(IntPtr L, nuint size, int tag);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_setuserdatadtor(IntPtr L, int tag, IntPtr dtor);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_setuserdatametatable(IntPtr L, int tag);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_userdatatag(IntPtr L, int idx);

    // tables
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_createtable(IntPtr L, int narr, int nrec);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_rawget(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_rawgeti(IntPtr L, int idx, int n);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_rawset(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_rawseti(IntPtr L, int idx, int n);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_rawgetfield(IntPtr L, int idx, byte* k);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_rawsetfield(IntPtr L, int idx, byte* k);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_next(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_setmetatable(IntPtr L, int objindex);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_getmetatable(IntPtr L, int objindex);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void lua_setreadonly(IntPtr L, int idx, int enabled);

    // references
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_ref(IntPtr L, int idx);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_unref(IntPtr L, int @ref);

    // running code
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_pcall(IntPtr L, int nargs, int nresults, int errfunc);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_resume(IntPtr L, IntPtr from, int narg);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_break(IntPtr L);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int luau_load(IntPtr L, byte* chunkname, byte* data, nuint size, int env);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern byte* luau_compile(byte* source, nuint size, IntPtr options, nuint* outsize);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void luaL_traceback(IntPtr L, IntPtr L1, byte* msg, int level);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern int lua_stackdepth(IntPtr L);

    // the library's own helpers (tools/luau/anomaly_shim.cpp)
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] public static extern void anomaly_free(byte* p);
}
