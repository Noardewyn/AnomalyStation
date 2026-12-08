using System.IO;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's SDQL2 (code/modules/admin/verbs/SDQL2) as admins use it on a real server: the verb's prompts, SELECT, UPDATE, CALL and DELETE over
/// the world's datums, what a query may call and write, parse errors, a query over many datums that runs across ticks, halting it, and the
/// userless entry (circuits, TGS).
/// </summary>
public sealed class AdminSdqlGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminsdql-" + Guid.NewGuid().ToString("N"));

    public AdminSdqlGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Debugger
            Include = DEBUG
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nDbg = Debugger\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config() => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = false,
    };

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a) => In(w, () => { a(); return 0; });

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == @interface);

    private static string Open(RealHeadlessWorld.Player p) => string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface));

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, UiValue.ObjectOf(pairs)), action);
        w.Run(Second / 2);
    }

    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.True(window != null, "no " + @interface + " window (" + Open(p) + ")\n" + w.Err);
        Act(w, p, window, "submit", ("entry", entry));
    }

    private static void Choose(RealHeadlessWorld w, RealHeadlessWorld.Player p, string choice)
    {
        UiWindowState window = Window(p, "AlertModal");
        Assert.True(window != null, "no AlertModal window (" + Open(p) + ")\n" + w.Err);
        Act(w, p, window, "choose", ("choice", UiValue.Of(choice)));
    }

    private static readonly string[] Prompts = { "AlertModal", "TextInputModal", "NumberInputModal", "ListInputWindow" };

    private static bool Prompted(RealHeadlessWorld.Player p) => Prompts.Any(i => Window(p, i) != null);

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.OrdinalIgnoreCase));

    private static string Chat(List<ServerText> chat) => string.Join("\n", chat.Select(t => t.Html));

    private static void Verb(RealHeadlessWorld w, RealHeadlessWorld.Player p, string command)
    {
        p.Session.DevCommand("admin-verb " + command);
        w.Run(Second / 2);
    }

    private static int Runtimes(RealHeadlessWorld w) => Regex.Matches(w.Err.ToString(), "runtime at tick").Count;

    private (RealHeadlessWorld w, RealHeadlessWorld.Player boss, RealHeadlessWorld.Player dbg, RealHeadlessWorld.Player mod, RealHeadlessWorld.Player pleb) Start()
    {
        var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player dbg = w.Join("Dbg");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        return (w, boss, dbg, mod, pleb);
    }

    // the verb, its text prompt and its confirmation; the world runs a second after it
    private static void Sdql(RealHeadlessWorld w, RealHeadlessWorld.Player p, string query, int seconds = 1)
    {
        Verb(w, p, "sdql2_query");
        Submit(w, p, "TextInputModal", UiValue.Of(query));
        Choose(w, p, "Yes");
        w.Run(seconds * Second);
    }

    private static obj_item_crowbar Crowbar(RealHeadlessWorld w, RealHeadlessWorld.Player near, string name)
        => In(w, () =>
        {
            var bar = Dm.@new<obj_item_crowbar>(w.MobOf(near).loc);
            bar.name = name;
            return bar;
        });

    private static List<datum_sdql2_query> Queries(RealHeadlessWorld w) => In(w, () => Dm.each_cast<datum_sdql2_query>(GLOB.sdql2_queries).ToList());

    // the html of every result page the player has open
    private static string ResultPage(RealHeadlessWorld.Player p)
    {
        UiWindowState[] windows = p.Session.Replica.UiWindows.Values.Where(v => v.Interface == Limits.BrowseUiInterface).ToArray();
        Assert.NotEmpty(windows);
        return string.Join(" | ", windows.Select(window => string.Concat(window.Merged.Get("html").Items.Select(i => i.Text))));
    }

    private static string RefOf(RealHeadlessWorld w, datum d) => In(w, () => Dm.@ref(d));

    // the href of the chat link of the query's line that has the part
    private static string Link(List<ServerText> chat, string part)
    {
        foreach (ServerText t in chat.AsEnumerable().Reverse())
        {
            Match m = Regex.Match(t.Html ?? "", "href='(byond://[^']*" + Regex.Escape(part) + ")'");
            if (m.Success)
                return m.Groups[1].Value;
        }
        return null;
    }

    [Fact]
    public void The_query_verb_is_for_debuggers_and_a_deadmin_at_its_confirmation_ends_it()
    {
        var (w, boss, dbg, mod, pleb) = Start();
        using (w)
        {
            var bossChat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss, "sdql-target");
            Do(w, () => bar.force = 5);
            foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
            {
                p.Session.DevCommand("admin-verb sdql2_query");
                w.Run(Second);
                Assert.False(Prompted(p), Open(p));
            }
            Assert.Empty(Queries(w));

            // the debugger deadmins himself at the confirmation: nothing runs
            var dbgChat = Listen(dbg);
            Verb(w, dbg, "sdql2_query");
            Submit(w, dbg, "TextInputModal", UiValue.Of("UPDATE /obj/item/crowbar WHERE name == 'sdql-target' SET force = 99"));
            Assert.NotNull(Window(dbg, "AlertModal"));
            Verb(w, dbg, "deadmin");
            UiWindowState alert = Window(dbg, "AlertModal");
            Assert.NotNull(alert); // the prompt outlives the deadmin: the verb itself must stop
            Act(w, dbg, alert, "choose", ("choice", UiValue.Of("Yes")));
            w.Run(Second);
            Assert.Empty(Queries(w));
            Assert.Equal(5f, In(w, () => bar.force));
            Assert.False(Heard(dbgChat, "Starting query"), Chat(dbgChat));
            Assert.False(Heard(bossChat, "executed SDQL"), Chat(bossChat));

            // the host's own query goes through and is announced to the other admins
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql-target' SET force = 99");
            Assert.Equal(99f, In(w, () => bar.force));
            Assert.True(Heard(bossChat, "executed SDQL query(s)"), Chat(bossChat));
        }
    }

    [Fact]
    public void Select_lists_the_datums_that_match_a_where_and_the_result_window_shows_them_to_the_admin()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar wanted = Crowbar(w, boss, "sdql one");
            obj_item_crowbar other = Crowbar(w, boss, "sdql two");
            obj_item_crowbar second = Crowbar(w, boss, "sdql one");
            string wantedRef = RefOf(w, wanted), otherRef = RefOf(w, other), secondRef = RefOf(w, second);
            Sdql(w, boss, "SELECT /obj/item/crowbar WHERE name == 'sdql one'");
            Assert.True(Heard(chat, "objects selected by path, and 2 objects executed on after WHERE"), Chat(chat) + "\n" + w.Err);
            string page = ResultPage(boss);
            Assert.Contains(wantedRef, page);
            Assert.Contains(secondRef, page);
            Assert.DoesNotContain(otherRef, page);
            Assert.Contains("sdql one", page);
            // the result is the query's own: the first line shows the query and the verb said nothing more (a select returns the refs)
            Assert.True(Heard(chat, "SDQL query results: "), Chat(chat));

            // MAP and a comparison with <: the names of the crowbars, listed as a list
            chat.Clear();
            Sdql(w, boss, "SELECT /obj/item/crowbar WHERE name == 'sdql two' AND force < 500 MAP name");
            Assert.True(Heard(chat, "1 objects executed on after WHERE"), Chat(chat) + "\n" + w.Err);
            Assert.Contains("sdql two", ResultPage(boss));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void Update_sets_a_var_on_the_matching_datums_only()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar a = Crowbar(w, boss, "sdql update a");
            obj_item_crowbar b = Crowbar(w, boss, "sdql update b");
            Do(w, () => { a.force = 1; b.force = 1; });
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql update a' SET force = 41 + 1");
            Assert.Equal(42f, In(w, () => a.force));
            Assert.Equal(1f, In(w, () => b.force));
            Assert.True(Dm.truthy(In(w, () => Dm.bitand(a.datum_flags, DF_VAR_EDITED))), "the edit goes through vv_edit_var");
            Assert.True(Heard(chat, "1 objects executed on after WHERE"), Chat(chat) + "\n" + w.Err);
            // a var of a var: the held item's name through the crowbar's loc is not reachable, a datum var is (a.reagents is null: the walk stops)
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql update b' SET name = 'sdql renamed', desc = 'x y'");
            Assert.Equal("sdql renamed", In(w, () => b.name));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void Call_runs_an_allowed_proc_on_each_match_and_delete_removes_them()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar a = Crowbar(w, boss, "sdql call a");
            obj_item_crowbar b = Crowbar(w, boss, "sdql call b");
            obj_item_crowbar c = Crowbar(w, boss, "sdql call a");
            Do(w, () => { a.density = Dm.FALSE; b.density = Dm.FALSE; c.density = Dm.FALSE; });
            Sdql(w, boss, "CALL set_density(1) ON /obj/item/crowbar WHERE name == 'sdql call a'");
            Assert.Equal(1f, In(w, () => a.density));
            Assert.Equal(0f, In(w, () => b.density));
            Assert.Equal(1f, In(w, () => c.density));
            Assert.True(Heard(chat, "2 objects executed on after WHERE"), Chat(chat) + "\n" + w.Err);
            Assert.Null(In(w, () => GLOB.AdminProcCaller));
            Assert.Equal(0f, In(w, () => GLOB.AdminProcCallCount));

            // a global proc by global., its value used in an update
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql call b' SET name = global.capitalize('sdql shout')");
            Assert.Equal("Sdql shout", In(w, () => b.name));

            Sdql(w, boss, "DELETE /obj/item/crowbar WHERE name == 'sdql call a'");
            Assert.True(In(w, () => QDELETED(a)));
            Assert.True(In(w, () => QDELETED(c)));
            Assert.False(In(w, () => QDELETED(b)));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_call_reaches_only_the_procs_tg_defines_and_never_a_net_method_or_a_macro()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss, "sdql guarded");
            string target = Path.Combine(_folder, "written.txt");
            string admins = Path.Combine(_folder, "admins.txt");
            string adminsBefore = File.ReadAllText(admins);

            // .NET members of a datum: no proc of tg's, refused with the call's own message, and the server goes on
            foreach (string name in new[] { "GetType", "ToString", "MemberwiseClone", "Equals", "GetHashCode" })
            {
                chat.Clear();
                Sdql(w, boss, $"CALL {name}() ON /obj/item/crowbar WHERE name == 'sdql guarded'");
                Assert.True(Heard(chat, "invalid proc name is disallowed"), name + "\n" + Chat(chat) + "\n" + w.Err);
            }
            // a public method of a DM class that tg does not define as a proc (a macro's expansion) is no more reachable than a .NET member
            foreach (string name in new[] { "SEND_SIGNAL", "AddComponent", "add_mob_blood" })
            {
                chat.Clear();
                Sdql(w, boss, $"CALL {name}() ON /obj/item/crowbar WHERE name == 'sdql guarded'");
                Assert.True(Heard(chat, "invalid proc name is disallowed"), name + "\n" + Chat(chat) + "\n" + w.Err);
            }
            // a name that is tg's macro, a rust-g wrapper or a path: no global proc, the query ends in an error and nothing is written
            foreach (string call in new[]
            {
                $"global.rustg_file_append('pwned', '{target.Replace('\\', '/')}')",
                $"global.rustg_file_write('pwned', '{target.Replace('\\', '/')}')",
                $"global.WRITE_LOG('{target.Replace('\\', '/')}', 'x')",
                $"global.rustg_file_append('root = Host', '{admins.Replace('\\', '/')}')",
            })
            {
                chat.Clear();
                Sdql(w, boss, $"CALL {call} ON /obj/item/crowbar WHERE name == 'sdql guarded'");
                Assert.True(Heard(chat, "errored") || Heard(chat, "does not exist"), call + "\n" + Chat(chat) + "\n" + w.Err);
                Assert.False(File.Exists(target), call);
                Assert.Equal(adminsBefore, File.ReadAllText(admins));
            }
            // a path-form name is its last segment: Del is refused as in a proc call
            chat.Clear();
            Sdql(w, boss, "CALL global.x/Del() ON /obj/item/crowbar WHERE name == 'sdql guarded'");
            Assert.True(Heard(chat, "Calling Del() is not allowed"), Chat(chat) + "\n" + w.Err);
            Assert.False(In(w, () => QDELETED(bar)));
            // the wrappers are tg's procs
            Do(w, () => bar.density = Dm.FALSE);
            Sdql(w, boss, "CALL set_density(global._abs(-1)) ON /obj/item/crowbar WHERE name == 'sdql guarded'");
            Assert.Equal(1f, In(w, () => bar.density));
            // a variable of the world is not readable (use global)
            chat.Clear();
            Sdql(w, boss, "SELECT * IN (world.maxx)");
            Assert.True(Heard(chat, "World variables are not allowed"), Chat(chat));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));
            Assert.Equal(0f, In(w, () => GLOB.AdminProcCallCount));
        }
    }

    [Fact]
    public void A_proc_name_stored_through_a_query_is_no_way_round_the_guard()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss, "sdql stored");
            string target = Path.Combine(_folder, "signalled.txt").Replace('\\', '/');
            string admins = Path.Combine(_folder, "admins.txt").Replace('\\', '/');
            string adminsBefore = File.ReadAllText(admins);
            int runtimes = Runtimes(w);
            // a tg macro as the stored name of a signal: the listener's proc is looked up like any name, and no macro is a proc
            Sdql(w, boss, "CALL RegisterSignal(src, 'sdql_stored_sig', '/proc/rustg_file_write') ON /obj/item/crowbar WHERE name == 'sdql stored'");
            Sdql(w, boss, $"CALL _SendSignal('sdql_stored_sig', ['pwned', '{target}']) ON /obj/item/crowbar WHERE name == 'sdql stored'");
            Sdql(w, boss, "CALL RegisterSignal(src, 'sdql_stored_sig2', '/proc/rustg_file_write') ON /obj/item/crowbar WHERE name == 'sdql stored'");
            Sdql(w, boss, $"CALL _SendSignal('sdql_stored_sig2', ['root = Host', '{admins}']) ON /obj/item/crowbar WHERE name == 'sdql stored'");
            Assert.False(File.Exists(target.Replace('/', Path.DirectorySeparatorChar)));
            Assert.Equal(adminsBefore, File.ReadAllText(admins.Replace('/', Path.DirectorySeparatorChar)));
            // a public helper of a tg type that tg does not define as a proc (the expansion of SEND_SIGNAL) as the stored name of a signal: it would
            // pass the signal on to set_density, which is tg's proc
            Do(w, () => bar.density = Dm.FALSE);
            Sdql(w, boss, "CALL RegisterSignal(src, 'sdql_stored_outer', 'SEND_SIGNAL') ON /obj/item/crowbar WHERE name == 'sdql stored'");
            Sdql(w, boss, "CALL RegisterSignal(src, 'sdql_stored_inner', 'set_density') ON /obj/item/crowbar WHERE name == 'sdql stored'");
            Sdql(w, boss, "CALL _SendSignal('sdql_stored_outer', ['sdql_stored_inner', [1]]) ON /obj/item/crowbar WHERE name == 'sdql stored'");
            Assert.Equal(0f, In(w, () => bar.density));
            Assert.Contains("undefined proc: rustg_file_write", w.Err.ToString());
            Assert.True(Runtimes(w) >= runtimes + 2, Chat(chat) + "\n" + w.Err);
        }
    }

    [Fact]
    public void A_protected_var_and_a_var_the_object_refuses_are_not_written()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss, "sdql protected");
            // a GLOB protected var: vv_edit_var of the globals refuses it
            Sdql(w, boss, "UPDATE * IN global SET AdminProcCaller = 'forged'");
            Assert.Null(In(w, () => GLOB.AdminProcCaller));
            Sdql(w, boss, "UPDATE * IN global SET AdminProcCallCount = 40");
            Assert.Equal(0f, In(w, () => GLOB.AdminProcCallCount));
            Sdql(w, boss, "UPDATE * IN global SET LastAdminCalledProc = 'forged'");
            Assert.Null(In(w, () => GLOB.LastAdminCalledProc));

            // the query's own protected vars: its superuser, its tree and its interact flag
            Sdql(w, boss, "SELECT /obj/item/crowbar WHERE name == 'sdql protected'", 1);
            datum_sdql2_query query = Queries(w).Last();
            Assert.Equal(0f, In(w, () => query.superuser));
            Sdql(w, boss, "UPDATE * IN global.sdql2_queries SET superuser = 1");
            Sdql(w, boss, "UPDATE * IN global.sdql2_queries SET allow_admin_interact = 0");
            Assert.All(Queries(w), q => Assert.Equal(0f, In(w, () => q.superuser)));
            Assert.All(Queries(w), q => Assert.Equal(1f, In(w, () => q.allow_admin_interact)));
            // vars is never written, and a name of the port's own members is no variable
            var id = In(w, () => bar.dm_id);
            chat.Clear();
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql protected' SET dm_id = 5");
            Assert.True(Heard(chat, "is no variable name"), Chat(chat));
            Assert.Equal(id, In(w, () => bar.dm_id));
            chat.Clear();
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql protected' SET vars = 5");
            // vv_edit_var refuses vars: the query ran to its end, changed nothing and raised no runtime
            datum_sdql2_query varsQuery = Queries(w).Last();
            Assert.True(Dm.truthy(In(w, () => varsQuery.finished)), Chat(chat) + "\n" + w.Err);
            Assert.Equal(1f, In(w, () => varsQuery.obj_count_finished as float? ?? 0f));
            Assert.Equal("sdql protected", In(w, () => bar.name));
            Assert.Equal(0, Runtimes(w));
            // the value of a var the datum keeps secret reads as SECRET
            chat.Clear();
            Sdql(w, boss, "SELECT /obj/item/crowbar WHERE name == 'sdql protected' MAP vars");
            Assert.Contains("SECRET", ResultPage(boss));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_parse_error_is_reported_and_runs_nothing()
    {
        var (w, boss, _, mod, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            var modChat = Listen(mod);
            obj_item_crowbar bar = Crowbar(w, boss, "sdql parse");
            Do(w, () => bar.force = 3);
            int runtimes = Runtimes(w);
            foreach ((string query, string expected) in new[]
            {
                ("SELEKT /obj", "Parsing error on"),
                ("SELECT", "SDQL2 Parsing Error"),
                ("SELECT /nonexistent/type_path", "Nonexistent type path"),
                ("SELECT /obj/../../etc", "Nonexistent type path"),
                ("UPDATE /obj/item/crowbar SET", "Assignment expected"),
                ("UPDATE /obj/item/crowbar WHERE name == 'x' force = 3", "UPDATE has misplaced SET"),
                ("CALL set_density(1)", "You need to specify what to call ON"),
                ("SELECT /obj/item/crowbar WHERE name == 'unterminated", "unmatched '"),
                ("USING bogus = true SELECT /obj", "Invalid option type"),
                ("SELECT /nonexistent_zzz; UPDATE /obj/item/crowbar WHERE name == 'sdql parse' SET force = 99", "Nothing was executed"),
            })
            {
                chat.Clear();
                Sdql(w, boss, query);
                Assert.True(Heard(chat, expected), query + "\n" + Chat(chat) + "\n" + w.Err);
                Assert.False(Prompted(boss), query + ": " + Open(boss));
            }
            Assert.Equal(3f, In(w, () => bar.force)); // an error in the first query of a batch stops them all
            Assert.Empty(Queries(w));
            // a query nested deeper than the stack allows, and one longer than the limit: told, not thrown, not run
            chat.Clear();
            Sdql(w, boss, "SELECT * IN " + new string('[', 12000));
            Assert.True(Heard(chat, "nested too deeply") || Heard(chat, "Parsing error"), "deep\n" + Chat(chat).Substring(0, Math.Min(2000, Chat(chat).Length)));
            chat.Clear();
            Do(w, () =>
            {
                usr = w.MobOf(boss);
                Assert.Null(Waiting.NoSleep(Dm.world.SDQL2_query("SELECT * IN [" + new string('1', 17000) + "]", "Boss", "boss")));
            });
            w.Run(Second);
            Assert.True(Heard(chat, "is longer than"), Chat(chat).Substring(0, Math.Min(2000, Chat(chat).Length)));
            Assert.False(Heard(modChat, "11111111"), "the long text was announced to the admins"); // the limit is checked before the text is announced or logged
            Assert.Empty(Queries(w));
            Assert.Equal(runtimes, Runtimes(w));
            // the server is up: the next query runs
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql parse' SET force = 4");
            Assert.Equal(4f, In(w, () => bar.force));
        }
    }

    [Fact]
    public void A_runtime_in_a_query_leaves_it_in_the_error_state_and_the_server_goes_on()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss, "sdql runtime");
            // a division by zero in the where and a var that does not exist in the set
            Sdql(w, boss, "SELECT /obj/item/crowbar WHERE 1 / 0");
            Assert.True(Heard(chat, "errored"), Chat(chat) + "\n" + w.Err);
            chat.Clear();
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql runtime' SET nonesuch_var = 1");
            Assert.True(Heard(chat, "errored"), Chat(chat) + "\n" + w.Err);
            Assert.All(Queries(w), q => Assert.Equal(datum_sdql2_query.SDQL2_STATE_ERROR, In(w, () => q.state ?? -1f)));
            // _new makes only datums
            chat.Clear();
            Sdql(w, boss, "CALL global._new(/list) ON /obj/item/crowbar WHERE name == 'sdql runtime'");
            Assert.True(Heard(chat, "errored"), Chat(chat) + "\n" + w.Err);
            // and the next one runs
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql runtime' SET force = 6");
            Assert.Equal(6f, In(w, () => bar.force));
        }
    }

    [Fact]
    public void A_query_over_many_datums_runs_across_ticks_while_the_world_goes_on_and_can_be_halted()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            const int Count = 1500;
            var bars = new List<obj_item_crowbar>();
            Do(w, () =>
            {
                for (int i = 0; i < Count; i++)
                {
                    var bar = Dm.@new<obj_item_crowbar>(w.MobOf(boss).loc);
                    bar.name = "sdql bulk";
                    bar.density = Dm.FALSE;
                    bars.Add(bar);
                }
            });
            int Done() => In(w, () => bars.Count(b => b.density == 1f));

            // the run is split over ticks: one tick later it has done some of the work and is still running
            long tick = w.Host.Tick;
            Verb(w, boss, "sdql2_query");
            Submit(w, boss, "TextInputModal", UiValue.Of("CALL set_density(1) ON /obj/item/crowbar WHERE name == 'sdql bulk'"));
            Choose(w, boss, "Yes");
            datum_sdql2_query query = Queries(w).Single();
            float state = In(w, () => query.state ?? 0);
            Assert.Contains(state, new[] { datum_sdql2_query.SDQL2_STATE_SEARCHING, datum_sdql2_query.SDQL2_STATE_EXECUTING });
            Assert.True(Done() < Count);
            Assert.True(w.Host.Tick > tick, "the world kept ticking");
            long running = w.Host.Tick;
            w.Run(3);
            Assert.True(w.Host.Tick >= running + 3);
            Assert.False(Dm.truthy(In(w, () => query.finished)));

            // it finishes with every match done and every datum counted
            w.Run(60 * Second);
            Assert.True(Dm.truthy(In(w, () => query.finished)), Chat(chat) + "\n" + w.Err);
            Assert.Equal(Count, Done());
            Assert.True(Heard(chat, "objects executed on after WHERE"), Chat(chat));

            // the same query halted from its chat link stops where it is
            Do(w, () => { foreach (var b in bars) b.density = Dm.FALSE; });
            chat.Clear();
            Verb(w, boss, "sdql2_query");
            Submit(w, boss, "TextInputModal", UiValue.Of("CALL set_density(1) ON /obj/item/crowbar WHERE name == 'sdql bulk'"));
            Choose(w, boss, "Yes");
            w.Run(Second);
            string halt = Link(chat, "sdql2=halt");
            Assert.NotNull(halt);
            int before = Done();
            Assert.InRange(before, 0, Count - 1);
            Assert.True(boss.Session.Topic(halt));
            w.Run(Second);
            int after = Done();
            Assert.True(Heard(chat, "was halted"), Chat(chat) + "\n" + w.Err);
            w.Run(5 * Second);
            Assert.Equal(after, Done());
            Assert.True(after < Count, "the halt came after the whole query");
            Datum_halted(w);

            // the halted query is deleted from its link
            string delete = Link(chat, "sdql2=delete");
            Assert.NotNull(delete);
            int kept = Queries(w).Count;
            Assert.True(boss.Session.Topic(delete));
            w.Run(Second);
            Assert.Equal(kept - 1, Queries(w).Count);
            // the list of all the queries opens in View Variables
            string all = Link(chat, "sdql2=vv");
            Assert.NotNull(all);
            Assert.True(boss.Session.Topic(all));
            w.Run(Second);
            Assert.NotNull(Window(boss, "ViewVariables"));
            Assert.Equal(0, Runtimes(w));
        }
    }

    // the last query of the world is idle and unfinished (halted)
    private static void Datum_halted(RealHeadlessWorld w)
    {
        datum_sdql2_query q = Queries(w).Last();
        Assert.Equal(datum_sdql2_query.SDQL2_STATE_IDLE, In(w, () => q.state ?? -1f));
        Assert.False(Dm.truthy(In(w, () => q.finished)));
    }

    [Fact]
    public void A_query_stops_when_its_admin_loses_the_debug_right()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            const int Count = 1500;
            var bars = new List<obj_item_crowbar>();
            Do(w, () =>
            {
                for (int i = 0; i < Count; i++)
                {
                    var bar = Dm.@new<obj_item_crowbar>(w.MobOf(dbg).loc);
                    bar.name = "sdql leaver";
                    bar.density = Dm.FALSE;
                    bars.Add(bar);
                }
            });
            var chat = Listen(boss);
            Verb(w, dbg, "sdql2_query");
            Submit(w, dbg, "TextInputModal", UiValue.Of("CALL set_density(1) ON /obj/item/crowbar WHERE name == 'sdql leaver'"));
            Choose(w, dbg, "Yes");
            Verb(w, dbg, "deadmin");
            w.Run(10 * Second);
            Assert.True(Heard(chat, "has left or lost the debug right"), Chat(chat) + "\n" + w.Err);
            int done = In(w, () => bars.Count(b => b.density == 1f));
            Assert.True(done < Count);
            w.Run(5 * Second);
            Assert.Equal(done, In(w, () => bars.Count(b => b.density == 1f)));
        }
    }

    [Fact]
    public void The_userless_entry_runs_nothing_as_in_tg_and_cannot_be_reached_by_an_admin()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss, "sdql userless");
            Do(w, () => bar.force = 2);
            // circuits and TGS call it directly: usr is the proc call handler, for which IsAdminAdvancedProcCall is true, so the query refuses to be made
            // (tg's HandleUserlessSDQL runs nothing) and the call answers a result with no object in it
            DmList result = In(w, () => Waiting.NoSleep(HandleUserlessSDQL("a circuit", "UPDATE * IN global.player_list SET name = 'sdql player'")) as DmList);
            Assert.NotNull(result);
            Assert.Contains("SDQL query completed: 0 objects selected by path", Dm.str(In(w, () => result[2f])));
            Assert.All(w.Players, p => Assert.NotEqual("sdql player", In(w, () => w.MobOf(p).name)));
            Assert.Empty(Queries(w));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));
            Assert.Equal(0, In(w, () => (int)Dm.length(GLOB.AdminProcCallHandler.callers)));
            result = In(w, () => Waiting.NoSleep(HandleUserlessSDQL("a circuit", "UPDATE /obj/item/crowbar WHERE name == 'sdql userless' SET force = 9")) as DmList);
            Assert.NotNull(result);
            Assert.Equal(2f, In(w, () => bar.force));
            w.Run(Second);
            Assert.False(Heard(chat, "Starting query"), Chat(chat));
            // a query of a call made through Advanced ProcCall is refused (the proc returns nothing) and an edited callback is the same call
            AdminProcResult called = In(w, () =>
            {
                usr = ((client)GLOB.directory["boss"]).mob;
                return Waiting.NoSleep(((client)GLOB.directory["boss"]).run_admin_proc(GLOBAL_PROC, "HandleUserlessSDQL", Dm.list("x", "UPDATE * IN global.player_list SET name = 'forged'")));
            });
            Assert.True(called.Ok);
            Assert.Null(called.Value);
            Do(w, () =>
            {
                datum_callback cb = Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/HandleUserlessSDQL", "a callback", "UPDATE * IN global.player_list SET name = 'forged'");
                cb.datum_flags = Dm.num(Dm.bitor(cb.datum_flags, DF_VAR_EDITED));
                Assert.Null(Waiting.NoSleep(cb.Invoke()));
            });
            Assert.All(w.Players, p => Assert.NotEqual("sdql player", In(w, () => w.MobOf(p).name)));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));
            // and a new query cannot be made by an advanced proc call either
            int queries = Queries(w).Count;
            AdminProcResult made = In(w, () =>
            {
                usr = ((client)GLOB.directory["boss"]).mob;
                return Waiting.NoSleep(((client)GLOB.directory["boss"]).run_admin_proc(GLOBAL_PROC, "_new", Dm.list(typeof(datum_sdql2_query), Dm.list(Dm.list(Dm.list("select"))))));
            });
            Assert.True(made.Ok);
            Assert.Equal(queries, Queries(w).Count);
        }
    }

    [Fact]
    public void Options_explain_and_a_sequential_batch_are_tgs()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss, "sdql options");
            Do(w, () => bar.force = 0);
            // select nulls are skipped unless the query asks for them
            Sdql(w, boss, "SELECT /obj/item/crowbar WHERE name == 'sdql options' MAP null");
            Assert.DoesNotContain(boss.Session.Replica.UiWindows.Values, v => v.Interface == Limits.BrowseUiInterface); // nothing to show
            Sdql(w, boss, "USING SELECT = FORCE_NULLS, PRIORITY = HIGH, AUTOGC = KEEP_ALIVE SELECT /obj/item/crowbar WHERE name == 'sdql options' MAP null");
            Assert.Contains("NULL<br>", ResultPage(boss));
            Assert.All(Queries(w), q => Assert.Equal(0f, In(w, () => q.state == datum_sdql2_query.SDQL2_STATE_ERROR ? 1f : 0f)));
            // the kept query is still there after its time
            w.Run(10 * Second);
            Assert.Contains(Queries(w), q => Dm.truthy(In(w, () => Dm.bitand(q.options, datum_sdql2_query.SDQL2_OPTION_DO_NOT_AUTOGC))));
            // EXPLAIN prints the tree and runs nothing
            chat.Clear();
            Sdql(w, boss, "EXPLAIN UPDATE /obj/item/crowbar WHERE name == 'sdql options' SET force = 77");
            Assert.True(Heard(chat, "update"), Chat(chat));
            Assert.Equal(0f, In(w, () => bar.force));
            // a sequential batch runs its queries one after the other, in order
            Sdql(w, boss, "USING SEQUENTIAL = TRUE UPDATE /obj/item/crowbar WHERE name == 'sdql options' SET force = 1; UPDATE /obj/item/crowbar WHERE name == 'sdql options' SET force = force + 10", 2);
            Assert.Equal(11f, In(w, () => bar.force));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void Global_wrappers_work_in_expressions_and_new_makes_datums_flagged_as_edited()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            // SELECT from a single object (not a list): the crowbar _new made, flagged as edited, listed in the result window
            int before = In(w, () => Dm.each<obj_item_crowbar>(Dm.world).Count());
            Sdql(w, boss, "SELECT * IN global._new(/obj/item/crowbar)");
            Assert.Equal(before + 1, In(w, () => Dm.each<obj_item_crowbar>(Dm.world).Count()));
            Assert.True(Heard(chat, "SDQL query completed: 1 objects"), Chat(chat) + "\n" + w.Err);
            obj_item_crowbar made = In(w, () => Dm.each<obj_item_crowbar>(Dm.world).Last());
            Assert.True(Dm.truthy(In(w, () => Dm.bitand(made.datum_flags, DF_VAR_EDITED))));
            // list literals, a list index, math and text, all through tg's wrappers, mapped from a crowbar into one list
            chat.Clear();
            Do(w, () => made.name = "sdql wrap");
            Sdql(w, boss, "SELECT /obj/item/crowbar WHERE name == 'sdql wrap' MAP [1, 2, global._max(3, 9, 4), global._uppertext('abc'), 7 % 4, -5, !0, global._length(global.player_list)]");
            string page = ResultPage(boss);
            Assert.True(page.Contains("[1<br>, 2<br>, 9<br>, ABC<br>, 3<br>, -5<br>, 1<br>, 4<br>]<br>"), page + " | " + Chat(chat));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_pointer_and_a_parenthesis_go_on_to_their_dot()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar a = Crowbar(w, boss, "sdql ptr a");
            obj_item_crowbar b = Crowbar(w, boss, "sdql ptr b");
            Do(w, () => { a.force = 1; b.force = 30; });
            string ptr = RefOf(w, b).Trim('[', ']');
            string aRef = RefOf(w, a);
            // {0x...}.name reads the var of the datum the pointer names, as (expression).name does of the one it gives
            Sdql(w, boss, "SELECT /obj/item/crowbar WHERE name == 'sdql ptr a' MAP {" + ptr + "}.name");
            string page = ResultPage(boss);
            Assert.Contains("sdql ptr b", page);
            Assert.True(Heard(chat, "1 objects executed on after WHERE"), Chat(chat) + "\n" + w.Err);
            chat.Clear();
            Sdql(w, boss, "SELECT /obj/item/crowbar WHERE name == 'sdql ptr a' MAP (src).name");
            page = ResultPage(boss);
            Assert.DoesNotContain(aRef, page); // the name, not the crowbar
            Assert.Contains("sdql ptr a", page);
            // in an update
            Sdql(w, boss, "UPDATE /obj/item/crowbar WHERE name == 'sdql ptr a' SET force = {" + ptr + "}.force + 1");
            Assert.Equal(31f, In(w, () => a.force));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_query_goes_on_when_its_admin_aghosts_and_a_client_is_no_datum_to_it()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            const int Count = 1500;
            var bars = new List<obj_item_crowbar>();
            Do(w, () =>
            {
                for (int i = 0; i < Count; i++)
                {
                    var bar = Dm.@new<obj_item_crowbar>(w.MobOf(boss).loc);
                    bar.name = "sdql ghost";
                    bar.density = Dm.FALSE;
                    bars.Add(bar);
                }
            });
            Verb(w, boss, "sdql2_query");
            Submit(w, boss, "TextInputModal", UiValue.Of("UPDATE /obj/item/crowbar WHERE name == 'sdql ghost' SET density = 1"));
            Choose(w, boss, "Yes");
            // the admin's mob changes under the running query: the admin is still the same and still has the right
            Verb(w, boss, "admin_ghost");
            Assert.True(In(w, () => ((client)GLOB.directory["boss"]).mob is mob_dead_observer), "no ghost");
            w.Run(60 * Second);
            Assert.False(Heard(chat, "has left or lost the debug right"), Chat(chat));
            Assert.True(Count == In(w, () => bars.Count(b => b.density == 1f)), Chat(chat) + "\n" + w.Err);
            // a client is a datum in the port and none in tg: a query neither selects nor deletes one, and cannot make one
            chat.Clear();
            Sdql(w, boss, "DELETE * IN global.clients");
            Assert.True(In(w, () => GLOB.directory["boss"] is client c && !QDELETED(c)), Chat(chat) + "\n" + w.Err);
            Assert.All(w.Players, p => Assert.True(In(w, () => GLOB.directory[p.Name.ToLowerInvariant()] is client c && !QDELETED(c))));
            Sdql(w, boss, "SELECT * IN global.clients");
            Assert.True(Heard(chat, "0 objects selected by path"), Chat(chat));
            chat.Clear();
            Sdql(w, boss, "SELECT * IN global._new('/client')");
            Assert.True(Heard(chat, "errored"), Chat(chat));
            Assert.Equal(w.Players.Count(), In(w, () => (int)Dm.length(GLOB.clients)));
        }
    }

    [Fact]
    public void A_text_with_more_queries_than_the_cap_makes_none_and_a_huge_result_is_cut()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss, "sdql cap");
            Do(w, () => bar.force = 0);
            string one = "UPDATE /obj/item/crowbar WHERE name == 'sdql cap' SET force = force + 1";
            Sdql(w, boss, string.Join("; ", Enumerable.Repeat(one, 150)));
            Assert.True(Heard(chat, "too many queries"), Chat(chat));
            Assert.Empty(Queries(w));
            Assert.Equal(0f, In(w, () => bar.force));
            // the output of a query, nested lists and values included, is cut at the budget
            Sdql(w, boss, one);
            datum_sdql2_query query = Queries(w).Single();
            string text = In(w, () =>
            {
                string row = new string('x', 40);
                DmList inner = Dm.list();
                for (int i = 0; i < 1000; i++)
                    Dm.append(inner, row + i);
                DmList outer = Dm.list();
                for (int i = 0; i < 1000; i++)
                    Dm.append(outer, Dm.list(inner));
                DmList printed = Dm.list();
                query.SDQL_print(outer, printed, 1f);
                return printed.Join("");
            });
            Assert.True(text.Length < datum_sdql2_query.MAX_OUTPUT_CHARS + 10000, text.Length.ToString());
            Assert.EndsWith("output truncated<br>", text);
        }
    }
}
