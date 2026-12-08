using System.Collections.Frozen;
using System.Reflection;

namespace Anomaly.Core.DmShim;

/// <summary>
/// Marks a public method of the Tg assembly that the port itself calls by name (a signal listener, a callback, a timer
/// target, a verb dispatch) and that tg does not define as a proc, so the binder may bind it. Without it a method of the
/// Tg assembly binds only under a name tg defines (<see cref="DmProcAllowList"/>).
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class DmCallableAttribute : Attribute
{
}

/// <summary>
/// Which methods of the Tg assembly a call by name may reach. A name can come from data (a signal, timer or callback
/// holding a proc name, an admin's proc call), and BYOND's call() reaches only the procs the DM code declares, so a
/// public method of the translated code that tg does not define as a proc (a macro expansion, an engine helper:
/// <c>rustg_file_write</c>) must not bind. The table is tg's own list of proc names (the generated <c>DmProcNames</c>
/// of the Tg assembly, found by reflection because the shim does not reference that assembly): global procs for a
/// global call, the procs of a type and its DM parents for an instance call, the procs of <c>/world</c> for a world
/// call. A method declared in any other assembly (the shim's builtins, a test's classes) is not tg code and is not
/// restricted; where no assembly has the table, nothing is restricted. DEVIATION(DV1056): BYOND's call() reaches only what the DM code
/// declares, which the port's binder, finding any public method, would not without this list.
/// </summary>
internal static class DmProcAllowList
{
    private sealed class Table
    {
        internal Assembly Owner;
        internal FrozenSet<string> Global;
        internal FrozenDictionary<string, FrozenSet<string>> ByType;
    }

    // Built once: immutable, null when no scanned assembly has DmProcNames.
    private static readonly Lazy<Table> s_table = new(Build);

    // BYOND's own procs that tg's types override: tg's list has no entry for an override of a proc the language defines, and a call by
    // name (New of Dm.@new, call(x, "Enter")) reaches them on any type.
    private static readonly FrozenSet<string> s_builtinProcs = new[]
    {
        "New", "Del", "Topic", "Stat", "Read", "Write", "Click", "DblClick", "MouseDown", "MouseUp", "MouseDrag", "MouseDrop", "MouseEntered",
        "MouseExited", "MouseMove", "MouseWheel", "Enter", "Exit", "Entered", "Exited", "Cross", "Crossed", "Uncross", "Uncrossed", "Bump", "Move",
        "Login", "Logout",
    }.ToFrozenSet(StringComparer.Ordinal);

    private static Table Build()
    {
        foreach (Assembly assembly in DmAssemblyScan.Assemblies)
        {
            Type names = assembly.GetType("Anomaly.Core.Tg.DmProcNames", throwOnError: false);
            if (names == null) continue;
            var global = names.GetField("Global", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as FrozenSet<string>;
            var byType = names.GetField("ByType", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as FrozenDictionary<string, FrozenSet<string>>;
            if (global != null && byType != null) return new Table { Owner = assembly, Global = global, ByType = byType };
        }
        return null;
    }

    private static bool Restricted(MethodInfo method, out Table table)
    {
        table = s_table.Value;
        return table != null && method.DeclaringType.Assembly == table.Owner && !method.IsDefined(typeof(DmCallableAttribute), inherit: false);
    }

    // The DM name of a method: the renamed x__proc is the proc x (rules 2.4).
    private static string ProcName(MethodInfo method)
        => method.Name.EndsWith("__proc", StringComparison.Ordinal) ? method.Name[..^"__proc".Length] : method.Name;

    /// <summary>Whether a static method of a global-proc holder may bind as a global proc.</summary>
    internal static bool PermitsGlobal(MethodInfo method)
        => !Restricted(method, out Table table) || table.Global.Contains(ProcName(method));

    /// <summary>Whether a method may bind as a proc of <paramref name="receiverType"/>: tg defines it on the type or a DM parent.</summary>
    internal static bool PermitsInstance(MethodInfo method, Type receiverType)
    {
        if (!Restricted(method, out Table table)) return true;
        string name = ProcName(method);
        if (s_builtinProcs.Contains(name)) return true;
        for (Type t = DmTypes.Registry.DmTypeOf(receiverType); t != null; t = DmTypes.ParentOf(t))
        {
            string path = DmTypes.PathOf(t);
            if (path != null && table.ByType.TryGetValue(path, out FrozenSet<string> names) && names.Contains(name)) return true;
        }
        return false;
    }

    /// <summary>Whether an extension method of <see cref="DmWorld"/> may bind as a proc of <c>/world</c>.</summary>
    internal static bool PermitsWorld(MethodInfo method)
        => !Restricted(method, out Table table) || (table.ByType.TryGetValue("/world", out FrozenSet<string> names) && names.Contains(ProcName(method)));
}
