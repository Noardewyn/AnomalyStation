using System.Collections.Frozen;
using System.Linq;
using System.Reflection;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;

namespace Anomaly.Core.Tg;

// Protocol version 78 (silicons SI4, D326): the stat panel's command verbs. tg declares a verb with GAME_VERB, which makes a
// /datum/verb_metadata of it (its name, category, verb and body paths, __DEFINES/verb.dm); BYOND lists a mob's verbs that have a
// category in the stat panel's tabs (the AI's "AI Commands"): the verbs its type declares and the ones tg gives it at run time
// (add_verb, SSverbs' assign_verb: the mob's verbs list). A verb clicked there runs with usr the mob, and its proc hands itself to
// SSverbs' invoke_verb (__DEFINES/verb.dm:12). The port's client draws the tabs from the list the replicator sends (CommandVerbs.For)
// and sends the clicked verb's path back (ClientSeam.RunVerb).

/// <summary>One command verb: tg's metadata of it.</summary>
public sealed record CommandVerb(string Category, string Name, string Path, Type Owner);

/// <summary>
/// The command verbs tg declares (its /datum/verb_metadata types) that a player can run from the stat panel: a category, no arguments
/// the verb itself takes (a context verb's target comes from a right click, not the panel), the verb proc and its body translated on
/// its owner type. Read once, from the types' initial values (no world needed).
/// </summary>
public static class CommandVerbs
{
    private static readonly Lazy<Dictionary<string, CommandVerb>> s_byPath = new(Load);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, IReadOnlyList<CommandVerb>> s_byType = new();

    /// <summary>
    /// The command verbs of <paramref name="holder"/>: those in its <see cref="atom_movable.verbs"/> (its type's and its ancestors', less the
    /// ones tg took away, and those tg gave it at run time), by category then name.
    /// </summary>
    public static IReadOnlyList<CommandVerb> For(mob holder)
    {
        if (holder == null)
            return Array.Empty<CommandVerb>();
        Type type = holder.GetType();
        IReadOnlyList<CommandVerb> declared = s_byType.GetOrAdd(type, static t => s_byPath.Value.Values
            .Where(v => v.Path.Contains("/verb/", StringComparison.Ordinal) && v.Owner.IsAssignableFrom(t))
            .OrderBy(v => v.Category, StringComparer.Ordinal).ThenBy(v => v.Name, StringComparer.Ordinal).ToList());
        DmList own = holder.dm_own_verbs; // null: the mob still has its type's verbs
        if (own == null)
            return declared;
        var all = declared.Where(v => Dm.@in(v.Path, own)).ToList();
        foreach (object item in Dm.each(own))
        {
            if (item is string path && s_byPath.Value.TryGetValue(path, out CommandVerb verb) && verb.Owner.IsAssignableFrom(type) && !all.Contains(verb))
                all.Add(verb);
        }
        return all.OrderBy(v => v.Category, StringComparer.Ordinal).ThenBy(v => v.Name, StringComparer.Ordinal).ToList();
    }

    // the runnable verbs a mob owns (a client's and a thing's are listed in tg's stat panel through VerbPaths and init_verbs)
    private static Dictionary<string, CommandVerb> Load() => VerbPaths.All
        .Where(kv => kv.Value.Runnable && !string.IsNullOrEmpty(kv.Value.Category) && !kv.Value.Admin && typeof(mob).IsAssignableFrom(kv.Value.Owner))
        .ToDictionary(kv => kv.Key, kv => new CommandVerb(kv.Value.Category, kv.Value.Name, kv.Key, kv.Value.Owner), StringComparer.Ordinal);
}

/// <summary>
/// BYOND's procpath vars for the port's verb lists, which hold a verb's path: the verb's <c>set name</c> and <c>set category</c> are its
/// GAME_VERB metadata's (/datum/verb_metadata) or its ADMIN_VERB datum's (/datum/admin_verb), which the macros set from the same
/// arguments (__DEFINES/verb.dm, admin_verb.dm); a hidden verb has no category there (GAME_VERB_HIDDEN, the native verbs,
/// ADMIN_CATEGORY_HIDDEN). BYOND's verbs list of an object holds the verbs its type declares too (<see cref="Declared"/>).
/// </summary>
public static class VerbPaths
{
    /// <summary>
    /// A verb: its category (null: hidden), name, owner type (an admin verb's: its /datum/admin_verb type), whether it is an admin
    /// verb, and whether a click can run it (a GAME_VERB whose verb proc takes no argument but a context target and whose body is
    /// translated; an admin verb).
    /// </summary>
    public sealed record Info(string Category, string Name, Type Owner, bool Admin, bool Runnable);

    private static readonly Lazy<Dictionary<string, Info>> s_byPath = new(Load);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, string[]> s_declared = new();

    /// <summary>Every verb with metadata, by its path.</summary>
    public static IReadOnlyDictionary<string, Info> All => s_byPath.Value;

    /// <summary>The verb <paramref name="path"/> (null: not a verb the port knows).</summary>
    public static Info Of(object path) => path is string p && s_byPath.Value.TryGetValue(p, out Info info) ? info : null;

    /// <summary>The verbs (<c>/owner/verb/x</c>) that <paramref name="type"/> and its ancestors declare, by path.</summary>
    public static IReadOnlyList<string> Declared(Type type) => s_declared.GetOrAdd(type, static t => s_byPath.Value
        .Where(kv => !kv.Value.Admin && kv.Key.Contains("/verb/", StringComparison.Ordinal) && kv.Value.Owner.IsAssignableFrom(t))
        .Select(kv => kv.Key).OrderBy(p => p, StringComparer.Ordinal).ToArray());

    /// <summary>
    /// tg's init_verbs' verbs (client_procs.dm:1135-1139): the client's, its mob's and those of each thing in the mob, each with the
    /// object whose verb it is, without repeats.
    /// </summary>
    public static List<(datum Holder, string Path)> OfClient(client player)
    {
        var all = new List<(datum, string)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Add(all, seen, player, player.verbs);
        if (player.mob != null)
        {
            Add(all, seen, player.mob, player.mob.dm_own_verbs);
            foreach (object thing in Dm.each(player.mob.contents))
                if (thing is atom_movable movable)
                    Add(all, seen, movable, null);
        }
        return all;
    }

    private static void Add(List<(datum, string)> all, HashSet<string> seen, datum holder, DmList verbs)
    {
        if (holder is not client) // a client's list starts with its declared verbs (client.verbs)
            foreach (string path in Declared(holder.GetType()))
                if ((holder is not atom_movable thing || thing.dm_has_verb(path)) && seen.Add(path))
                    all.Add((holder, path));
        if (verbs == null)
            return;
        foreach (object item in Dm.each(verbs))
            if (item is string path && seen.Add(path))
                all.Add((holder, path));
    }

    private static Dictionary<string, Info> Load()
    {
        var verbs = new Dictionary<string, Info>(StringComparer.Ordinal);
        foreach (Type type in typeof(datum_verb_metadata).Assembly.GetTypes())
        {
            if (type.IsAbstract)
                continue;
            if (type.IsSubclassOf(typeof(datum_admin_verb)))
            {
                if (Dm.initial(type, (datum_admin_verb m) => m.verb_path) is string adminPath && Dm.initial(type, (datum_admin_verb m) => m.name) is string adminName)
                    verbs[adminPath] = new Info(Dm.initial(type, (datum_admin_verb m) => m.category) as string, adminName, type, true, true);
                continue;
            }
            if (!type.IsSubclassOf(typeof(datum_verb_metadata)))
                continue;
            string name = Dm.initial(type, (datum_verb_metadata m) => m.name) as string;
            string path = Dm.initial(type, (datum_verb_metadata m) => m.verb_path) as string;
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path))
                continue;
            // GAME_VERB's /owner/verb/x, GAME_VERB_PROC's /owner/proc/x (a global verb, /proc/x, belongs to no type)
            int at = path.IndexOf("/verb/", StringComparison.Ordinal);
            int length = "/verb/".Length;
            if (at <= 0)
            {
                at = path.IndexOf("/proc/", StringComparison.Ordinal);
                length = "/proc/".Length;
            }
            if (at <= 0)
                continue;
            Type owner = DmTypes.FromPath(path.Substring(0, at));
            if (owner == null)
                continue;
            // the verb proc, `X(params object[] __extra)` or a context verb's `X(atom __context_target = null, params object[] __extra)`
            // (typed without a target, SSverbs' argument picker asks for it), and its body (/owner/proc/__gvb_x), which SSverbs.invoke_verb calls
            bool proc = owner.GetMember(path.Substring(at + length), MemberTypes.Method, BindingFlags.Public | BindingFlags.Instance)
                .Cast<MethodInfo>().Any(m => m.GetParameters() is var ps && ps.Length > 0 && ps[^1].ParameterType == typeof(object[])
                    && (ps.Length == 1 || ps.Length == 2 && ps[0].Name == "__context_target"));
            string body = Dm.initial(type, (datum_verb_metadata m) => m.body_path) as string;
            int bodyAt = body?.IndexOf("/proc/", StringComparison.Ordinal) ?? -1;
            bool runnable = proc && bodyAt > 0
                && owner.GetMember(body.Substring(bodyAt + "/proc/".Length), MemberTypes.Method, BindingFlags.Public | BindingFlags.Instance).Length > 0;
            verbs[path] = new Info(Dm.initial(type, (datum_verb_metadata m) => m.category) as string, name, owner, false, runnable);
        }
        return verbs;
    }
}

/// <summary>One verb of a thing (tg's GAME_VERB_SRC): its name, verb path, owner type and BYOND's <c>set src in</c> setting.</summary>
public sealed record TargetVerb(string Name, string Path, Type Owner, string Src);

/// <summary>
/// DEVIATION(DV694): the verbs tg gives a thing (GAME_VERB_SRC: a /datum/verb_metadata with <c>src_based</c>) that the wheels list, as BYOND's
/// right-click verb menu would show them: the thing's type has the verb, its body is translated (<see cref="SrcSettings"/>), and BYOND's <c>set src in</c> setting admits
/// the thing for the player (<c>usr</c>: in his contents; <c>usr.loc</c>: beside him in his container or on his turf; <c>view(1)</c>: in his
/// contents or on a turf within a tile; <c>oview(1)</c>: the same but not his own contents). A verb taken out of the thing's own <c>verbs</c> is not listed.
/// </summary>
public static class TargetVerbs
{
    // shortcut: BYOND's `set src in` setting of each src verb with a C# body (GAME_VERB_SRC's third argument, copied from its tg line), as the types
    // converter does not record it; null where the body is a Dm.NotTranslated stub, which is not listed either. A verb with no row is not listed;
    // RadialVerbsTests checks every one has a row. Upgrade when the converter records the setting.
    public static readonly FrozenDictionary<string, string> SrcSettings = new Dictionary<string, string>
    {
        ["/obj/machinery/iv_drip/verb/eject_beaker"] = "view(1)",
        // a GAME_VERB of an obj has BYOND's default setting for an obj verb, `set src in usr`
        ["/obj/item/clothing/head/soft/verb/flipcap"] = "usr",
        ["/obj/item/gun/ballistic/revolver/verb/spin"] = "usr",
        ["/obj/machinery/iv_drip/verb/toggle_mode"] = "view(1)",
        ["/obj/item/pipe/verb/flip"] = "view(1)",
        ["/obj/item/verb/move_to_top"] = "oview(1)",
        ["/obj/item/verb/verb_pickup"] = "oview(1)",
        ["/obj/structure/closet/verb/verb_toggleopen"] = "view(1)",
        ["/obj/item/clothing/mask/gas/sechailer/verb/halt"] = "usr",
        ["/obj/item/clothing/shoes/magboots/verb/toggle"] = "usr",
        ["/obj/item/clothing/under/verb/toggle"] = "usr",
        ["/obj/item/clothing/under/verb/jumpsuit_adjust"] = "usr",
        ["/obj/machinery/gibber/verb/eject"] = "oview(1)",
        ["/obj/machinery/processor/verb/eject"] = "oview(1)",
        ["/obj/item/brain_processor/verb/Toggle_Listening"] = "usr.loc",
        ["/obj/item/modular_computer/laptop/verb/open_computer"] = "view(1)",
        ["/obj/item/paper/verb/rename"] = "usr",
        ["/obj/item/reagent_containers/spray/verb/empty"] = "usr",
        ["/obj/item/photo/verb/rename"] = "usr",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private static readonly Lazy<List<TargetVerb>> s_all = new(Load);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, IReadOnlyList<TargetVerb>> s_byType = new();

    /// <summary>Every src verb of a thing (not a mob) with a C# body, with its <c>set src in</c> setting (null: no row, or a stub body: not listed).</summary>
    public static IReadOnlyList<TargetVerb> All => s_all.Value;

    /// <summary>The verbs of <paramref name="target"/> that <paramref name="user"/> could use on it where it is now, by name.</summary>
    public static IReadOnlyList<TargetVerb> For(mob user, atom target)
    {
        if (user == null || target == null || GlobalProcs.QDELETED(target) || GlobalProcs.QDELETED(user) || target is mob)
            return Array.Empty<TargetVerb>();
        IReadOnlyList<TargetVerb> declared = s_byType.GetOrAdd(target.GetType(), static t => s_all.Value
            .Where(v => v.Src != null && v.Owner.IsAssignableFrom(t)).OrderBy(v => v.Name, StringComparer.Ordinal).ToList());
        if (declared.Count == 0)
            return declared;
        return declared.Where(v => Admits(v.Src, user, target) && (target is not obj thing || thing.dm_has_verb(v.Path))).ToList();
    }

    private static bool Admits(string src, mob user, atom target)
    {
        bool near = target.loc is turf && Dm.num(Builtins.get_dist(user, target)) <= 1;
        return src switch
        {
            "usr" => target.loc == user,
            "usr.loc" => user.loc != null && target.loc == user.loc,
            "view(1)" => target.loc == user || near,
            "oview(1)" => near,
            _ => false,
        };
    }

    private static List<TargetVerb> Load()
    {
        var verbs = new List<TargetVerb>();
        foreach (Type type in typeof(datum_verb_metadata).Assembly.GetTypes())
        {
            if (!type.IsSubclassOf(typeof(datum_verb_metadata)) || type.IsAbstract)
                continue;
            string name = Dm.initial(type, (datum_verb_metadata m) => m.name) as string;
            string path = Dm.initial(type, (datum_verb_metadata m) => m.verb_path) as string;
            // GAME_VERB_SRC's verbs, and the plain GAME_VERBs of an obj that the table lists (GAME_VERB_HIDDEN's are no menu's)
            if (!Dm.truthy(Dm.initial(type, (datum_verb_metadata m) => m.src_based)) && (path == null || !SrcSettings.ContainsKey(path)))
                continue;
            string body = Dm.initial(type, (datum_verb_metadata m) => m.body_path) as string;
            int at = path?.IndexOf("/verb/", StringComparison.Ordinal) ?? -1;
            int bodyAt = body?.IndexOf("/proc/", StringComparison.Ordinal) ?? -1;
            if (string.IsNullOrEmpty(name) || at <= 0 || bodyAt <= 0)
                continue;
            Type owner = DmTypes.FromPath(path.Substring(0, at));
            if (owner == null || !typeof(atom).IsAssignableFrom(owner) || typeof(mob).IsAssignableFrom(owner))
                continue;
            // the body (/owner/proc/__gvb_x), which SSverbs.invoke_verb calls: a verb whose body is not translated is not listed
            if (owner.GetMember(body.Substring(bodyAt + "/proc/".Length), MemberTypes.Method, BindingFlags.Public | BindingFlags.Instance).Length == 0)
                continue;
            verbs.Add(new TargetVerb(name, path, owner, SrcSettings.TryGetValue(path, out string src) ? src : null));
        }
        return verbs;
    }
}

public static partial class ClientSeam
{
    /// <summary>
    /// Version 78: the player clicked the command verb <paramref name="path"/> in the stat panel: BYOND runs the verb with <c>usr</c> the
    /// client's mob, and the verb hands itself to SSverbs (INVOKE_ASYNC(SSverbs, invoke_verb, src, path, args, usr), __DEFINES/verb.dm:12).
    /// A verb the mob does not have (its type changed since, a stale click) is a click on nothing. A text that is no path is BYOND's
    /// command by name: the stat panel's verb tabs run a verb so (statbrowser.js make_verb_onclick, its name with dashes for spaces).
    /// </summary>
    public static void RunVerb(client player, string path)
    {
        if (path != null && !path.StartsWith('/'))
        {
            RunCommand(player, path);
            return;
        }
        ArgumentNullException.ThrowIfNull(player);
        if (!player.dm_connected || player.gc_destroyed != null || player.mob == null || string.IsNullOrEmpty(path) || GlobalProcs.SSverbs == null)
            return;
        mob holder = player.mob;
        if (string.Equals(path, UseHeldVerb, StringComparison.Ordinal))
        {
            UseHeld(player); // DV723: the SS14-style use in hand, a port verb the stat panel does not list
            return;
        }
        if (string.Equals(path, AltUseHeldVerb, StringComparison.Ordinal))
        {
            AltUseHeld(player); // DV723: the SS14-style alt use in hand (a smokable on the mouth), likewise
            return;
        }
        if (!CommandVerbs.For(holder).Any(v => string.Equals(v.Path, path, StringComparison.Ordinal)))
            return;
        World world = World.Current;
        object caller_usr = world.usr;
        try
        {
            world.usr = holder;
            Waiting.Detach(GlobalProcs.SSverbs.invoke_verb(holder, path, Dm.list(), holder));
        }
        finally
        {
            world.usr = caller_usr;
        }
    }

    /// <summary>
    /// BYOND's command <paramref name="command"/>: the client's verb of that name (case aside, dashes for spaces), among the client's, its
    /// mob's and the mob's things' verbs (tg's init_verbs lists them in the stat panel), hidden ones too. A GAME_VERB's proc hands itself
    /// to SSverbs (INVOKE_ASYNC(SSverbs, invoke_verb, src, path, args, usr), __DEFINES/verb.dm:27), an admin verb's to SSadmin_verbs
    /// (dynamic_invoke_verb(usr, type), __DEFINES/admin_verb.dm:36). No verb of that name, or one the port cannot run, is a click on nothing.
    /// </summary>
    public static void RunCommand(client player, string command)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!player.dm_connected || player.gc_destroyed != null || player.mob == null || string.IsNullOrEmpty(command) || GlobalProcs.SSverbs == null)
            return;
        string wanted = CommandName(command);
        foreach ((datum holder, string path) in VerbPaths.OfClient(player))
        {
            VerbPaths.Info verb = VerbPaths.Of(path);
            if (verb == null || CommandName(verb.Name) != wanted)
                continue;
            if (!verb.Runnable)
                return;
            World world = World.Current;
            object caller_usr = world.usr;
            try
            {
                world.usr = player.mob;
                Waiting.Detach(verb.Admin ? GlobalProcs.SSadmin_verbs.dynamic_invoke_verb(player.mob, verb.Owner)
                    : GlobalProcs.SSverbs.invoke_verb(holder, path, Dm.list(), player.mob));
            }
            finally
            {
                world.usr = caller_usr;
            }
            return;
        }
    }

    private static string CommandName(string name) => string.Join('-', name.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    /// <summary>
    /// Version 78 (DV387): the player closed the popup window <paramref name="name"/>: tg's on-close command, the client's native verb
    /// <c>handle_popup_close</c> (map_popups.dm:131), which clears the window's map. A window the client does not have open is ignored.
    /// </summary>
    public static void ClosePopup(client player, string name)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!player.dm_connected || player.gc_destroyed != null || string.IsNullOrEmpty(name) || !Dm.truthy(player.dm_popups[name]))
            return;
        World world = World.Current;
        object caller_usr = world.usr;
        try
        {
            world.usr = player.mob;
            // winshow(0) is the player's own closing: the window leaves the client's list, then BYOND runs the on-close command
            Dm.remove(ref player.dm_popups, name);
            player.dm_popups_serial++;
            player.handle_popup_close(name);
        }
        finally
        {
            world.usr = caller_usr;
        }
    }
}
