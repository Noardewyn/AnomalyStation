using System.IO;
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
/// tg's Advanced ProcCall (code/modules/admin/callproc/callproc.dm) as admins use it on a real server: the verb's prompts, the Atom ProcCall
/// verb, View Variables' Call Proc, build mode's proccall mode, and what the call may reach and does to the server.
/// </summary>
public sealed class AdminProcCallGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminproccall-" + Guid.NewGuid().ToString("N"));

    public AdminProcCallGameplayTests()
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

            Name = Builder
            Include = BUILD
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nDbg = Debugger\nBob = Builder\n");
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

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, UiValue.ObjectOf(pairs)), action);
        w.Run(Second / 2);
    }

    private static string Open(RealHeadlessWorld.Player p) => string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface));

    // answers the player's open prompt window (TextInputModal, NumberInputModal, ListInputWindow) with its entry
    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.True(window != null, "no " + @interface + " window (" + Open(p) + ")\n" + w.Err);
        Act(w, p, window, "submit", ("entry", entry));
    }

    // the same, without running the world after it: two admins answering in one tick
    private static void SubmitNow(RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.True(window != null, "no " + @interface + " window (" + Open(p) + ")");
        Assert.True(p.Session.UiAct(window.Window, "submit", UiValue.ObjectOf(("entry", entry))));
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

    private static void Verb(RealHeadlessWorld w, RealHeadlessWorld.Player p, string command)
    {
        p.Session.DevCommand("admin-verb " + command);
        w.Run(Second);
    }

    private static int Runtimes(RealHeadlessWorld w) => System.Text.RegularExpressions.Regex.Matches(w.Err.ToString(), "runtime at tick").Count;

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

    // the VV class prompt picks "Custom Reference Locate" and the text is the ref: any datum can be the target
    private static void PickTarget(RealHeadlessWorld w, RealHeadlessWorld.Player p, string refText)
    {
        Submit(w, p, "ListInputWindow", UiValue.Of(VV_TEXT_LOCATE));
        Submit(w, p, "TextInputModal", UiValue.Of(refText));
    }

    // one argument of get_callproc_args: the name (blank for a positional one), its class and its value
    private static void Arg(RealHeadlessWorld w, RealHeadlessWorld.Player p, string name, string @class, UiValue value)
    {
        Submit(w, p, "TextInputModal", UiValue.Of(name));
        Submit(w, p, "ListInputWindow", UiValue.Of(@class));
        Submit(w, p, @class == VV_NUM ? "NumberInputModal" : "TextInputModal", value);
    }

    // Advanced ProcCall with no owner: its path prompt, then the argument count; the arguments are the caller's
    private static void StartGlobalCall(RealHeadlessWorld w, RealHeadlessWorld.Player p, string path, int arguments)
    {
        Verb(w, p, "advanced_proc_call");
        Choose(w, p, "No");
        Submit(w, p, "TextInputModal", UiValue.Of(path));
        Submit(w, p, "NumberInputModal", UiValue.Of(arguments));
    }

    private static string RefOf(RealHeadlessWorld w, datum d) => In(w, () => Dm.@ref(d));

    private static obj_item_crowbar Crowbar(RealHeadlessWorld w, RealHeadlessWorld.Player near)
        => In(w, () => Dm.@new<obj_item_crowbar>(w.MobOf(near).loc));

    [Fact]
    public void Advanced_proccall_is_for_debuggers_and_a_deadmin_during_its_prompts_ends_it()
    {
        var (w, boss, dbg, mod, pleb) = Start();
        using (w)
        {
            var bossChat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss);
            // a player and a moderator (R_ADMIN) have no prompts from either verb
            foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
            {
                p.Session.DevCommand("admin-verb advanced_proc_call");
                p.Session.DevCommand("admin-verb call_proc_datum #" + In(w, () => bar.dm_id));
                w.Run(Second);
                Assert.False(Prompted(p), Open(p));
            }
            Assert.False(Heard(bossChat, "called"));
            // the VV link of a moderator is refused too: the verb's right is R_DEBUG
            mod.Session.DevCommand("admin-verb debug_variables #" + In(w, () => bar.dm_id));
            w.Run(Second);
            UiWindowState modVv = mod.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == "ViewVariables");
            if (modVv != null)
                mod.Session.UiAct(modVv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of("proc_call"))));
            w.Run(Second);
            Assert.False(Prompted(mod), Open(mod));

            // the debugger deadmins himself while the verb waits for the path: nothing more is asked and nothing is called
            Verb(w, dbg, "advanced_proc_call");
            Choose(w, dbg, "No");
            Assert.NotNull(Window(dbg, "TextInputModal"));
            Verb(w, dbg, "deadmin");
            UiWindowState path = Window(dbg, "TextInputModal");
            Assert.NotNull(path); // the prompt outlives the deadmin: the verb itself must stop
            Act(w, dbg, path, "submit", ("entry", UiValue.Of("message_admins")));
            w.Run(Second);
            Assert.False(Window(dbg, "NumberInputModal") != null, Open(dbg));
            Assert.False(Heard(bossChat, "called message_admins"));

            // and the same at the last prompt, for a host who deadmins after typing the arguments
            StartGlobalCall(w, boss, "/proc/message_admins", 1);
            Submit(w, boss, "TextInputModal", UiValue.Of("")); // positional
            Submit(w, boss, "ListInputWindow", UiValue.Of(VV_TEXT));
            Verb(w, boss, "deadmin");
            UiWindowState value = Window(boss, "TextInputModal");
            Assert.NotNull(value);
            Act(w, boss, value, "submit", ("entry", UiValue.Of("forged-after-deadmin")));
            w.Run(Second);
            Assert.False(Heard(bossChat, "forged-after-deadmin"));
            Assert.False(Heard(bossChat, "called message_admins"));
            Assert.Equal(0f, In(w, () => GLOB.AdminProcCallCount));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));
        }
    }

    [Fact]
    public void A_global_proc_is_called_with_typed_and_named_arguments_and_its_value_comes_back()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            // capitalize("hello") by position
            StartGlobalCall(w, boss, "/proc/capitalize", 1);
            Arg(w, boss, "", VV_TEXT, UiValue.Of("hello"));
            Assert.True(Heard(chat, "capitalize returned: Hello"), "no value\n" + w.Err);
            Assert.True(Heard(chat, "called capitalize() with the arguments"), "no log line");
            Assert.False(Prompted(boss), Open(boss));

            // the same by name (the parameter is called t), and a number argument: cmp_numeric_asc(9, 4) is 5
            StartGlobalCall(w, boss, "capitalize", 1);
            Arg(w, boss, "t", VV_TEXT, UiValue.Of("named"));
            Assert.True(Heard(chat, "capitalize returned: Named"), "no named value");
            StartGlobalCall(w, boss, "/proc/cmp_numeric_asc", 2);
            Arg(w, boss, "", VV_NUM, UiValue.Of(9));
            Arg(w, boss, "", VV_NUM, UiValue.Of(4));
            Assert.True(Heard(chat, "cmp_numeric_asc returned: 5"), "no number value");

            // an unknown argument name is the callee's runtime error, told to the admin, and the verb ends
            StartGlobalCall(w, boss, "capitalize", 1);
            Arg(w, boss, "nonesuch", VV_TEXT, UiValue.Of("x"));
            Assert.True(Heard(chat, "Runtime in capitalize"), "no runtime report\n" + w.Err);

            // the call sets the admin as the one calling while it runs: IsAdminAdvancedProcCall reads true inside, and the state is clean after
            StartGlobalCall(w, boss, "IsAdminAdvancedProcCall", 0);
            Assert.True(Heard(chat, "IsAdminAdvancedProcCall returned: 1"), "not marked as an admin call");
            Assert.Equal(0f, In(w, () => GLOB.AdminProcCallCount));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));
            Assert.Equal("IsAdminAdvancedProcCall", In(w, () => GLOB.LastAdminCalledProc as string));
            Assert.False(Prompted(boss), Open(boss));
        }
    }

    [Fact]
    public void A_proc_of_a_picked_datum_changes_it_from_each_entry_point()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss);
            string barRef = RefOf(w, bar);
            Do(w, () => bar.density = Dm.FALSE);

            // Advanced ProcCall, "owned by something": the target by its ref, the proc, one number argument
            Verb(w, boss, "advanced_proc_call");
            Choose(w, boss, "Yes");
            PickTarget(w, boss, barRef);
            Submit(w, boss, "TextInputModal", UiValue.Of("set_density"));
            Submit(w, boss, "NumberInputModal", UiValue.Of(1));
            Arg(w, boss, "", VV_NUM, UiValue.Of(1));
            Assert.Equal(1f, In(w, () => bar.density));
            Assert.True(Heard(chat, "set_density returned"), w.Err.ToString());
            Assert.True(Heard(chat, "'s set_density() with the arguments"), "no log line");

            // the Atom ProcCall verb (the context menu's): reset the density
            boss.Session.DevCommand("admin-verb call_proc_datum #" + In(w, () => bar.dm_id));
            w.Run(Second);
            Submit(w, boss, "TextInputModal", UiValue.Of("set_density"));
            Submit(w, boss, "NumberInputModal", UiValue.Of(1));
            Arg(w, boss, "", VV_NUM, UiValue.Of(0));
            Assert.Equal(0f, In(w, () => bar.density));

            // View Variables' Call Proc option runs the same verb
            boss.Session.DevCommand("admin-verb debug_variables #" + In(w, () => bar.dm_id));
            w.Run(Second);
            UiWindowState vv = boss.Session.Replica.UiWindows.Values.First(v => v.Interface == "ViewVariables" && v.Merged.Get("ref").Text == barRef);
            Assert.Contains(vv.Merged.Get("dropdown").Items, o => o.Items[1].Text == "Call Proc");
            Act(w, boss, vv, "option", ("key", UiValue.Of("proc_call")));
            Submit(w, boss, "TextInputModal", UiValue.Of("set_density"));
            Submit(w, boss, "NumberInputModal", UiValue.Of(1));
            Arg(w, boss, "", VV_NUM, UiValue.Of(1));
            Assert.Equal(1f, In(w, () => bar.density));

            // a proc that returns a list shows it
            Verb(w, boss, "call_proc_datum #" + In(w, () => bar.dm_id));
            Submit(w, boss, "TextInputModal", UiValue.Of("get_all_contents"));
            Submit(w, boss, "NumberInputModal", UiValue.Of(0));
            Assert.True(Heard(chat, "get_all_contents returned"), "no return\n" + w.Err);
            Assert.False(Prompted(boss), Open(boss));
        }
    }

    [Fact]
    public void An_async_proc_is_awaited_and_one_that_throws_is_reported_without_stopping_the_server()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            // stoplag sleeps: the value arrives after the sleep
            StartGlobalCall(w, boss, "/proc/stoplag", 0);
            Assert.True(Heard(chat, "stoplag returned"), "the awaited value did not arrive\n" + w.Err);
            Assert.Equal(0f, In(w, () => GLOB.AdminProcCallCount));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));

            // get_dist_euclidean with no atoms dereferences null: the admin is told, the call is released, and the next call works
            long tick = w.Host.Tick;
            StartGlobalCall(w, boss, "get_dist_euclidean", 0);
            Assert.True(Heard(chat, "Runtime in get_dist_euclidean"), "no runtime report\n" + w.Err);
            Assert.Equal(0f, In(w, () => GLOB.AdminProcCallCount));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));
            Assert.False(Prompted(boss), Open(boss));
            StartGlobalCall(w, boss, "capitalize", 1);
            Arg(w, boss, "", VV_TEXT, UiValue.Of("still works"));
            Assert.True(Heard(chat, "capitalize returned: Still works"), "the server did not go on\n" + w.Err);
            Assert.True(w.Host.Tick > tick);
        }
    }

    [Fact]
    public void A_name_that_is_not_a_dm_proc_is_refused_with_no_further_prompt()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss);
            string barRef = RefOf(w, bar);
            foreach (string name in new[] { "GetType", "ToString", "MemberwiseClone", "Equals", "GetHashCode", "dm_assign_id", "dm_pre_new", "HashState", "Finalize", "set_density__d0", "no such proc", "../../x" })
            {
                chat.Clear();
                Verb(w, boss, "advanced_proc_call");
                Choose(w, boss, "Yes");
                PickTarget(w, boss, barRef);
                Submit(w, boss, "TextInputModal", UiValue.Of(name));
                Assert.True(Heard(chat, "has no") || Heard(chat, "is not a proc name"), name + ": no refusal\n" + w.Err);
                Assert.False(Prompted(boss), name + ": " + Open(boss));
            }
            // a global call by such a name: no such proc either
            foreach (string name in new[] { "GetType", "Dispose", "world", "dm_assign_id" })
            {
                chat.Clear();
                Verb(w, boss, "advanced_proc_call");
                Choose(w, boss, "No");
                Submit(w, boss, "TextInputModal", UiValue.Of("/proc/" + name));
                Assert.True(Heard(chat, "does not exist") || Heard(chat, "is not a proc name"), name + ": no refusal\n" + w.Err);
                Assert.False(Prompted(boss), name + ": " + Open(boss));
            }
            // the same through Atom ProcCall
            chat.Clear();
            Verb(w, boss, "call_proc_datum #" + In(w, () => bar.dm_id));
            Submit(w, boss, "TextInputModal", UiValue.Of("GetType"));
            Assert.True(Heard(chat, "has no proc named"), w.Err.ToString());
            Assert.False(Prompted(boss), Open(boss));

            // what the guard says of a name, on the objects themselves
            Assert.True(In(w, () => AdminProcs.Exists(bar, "set_density")));
            Assert.True(In(w, () => AdminProcs.Exists(null, "capitalize")));
            foreach (string name in new[] { "GetType", "ToString", "MemberwiseClone", "Equals", "GetHashCode", "dm_assign_id", "HashState" })
                Assert.False(In(w, () => AdminProcs.Exists(bar, name)), name);
            // a method declared outside the translated tg code is no proc, though the binder can call it
            Assert.True(In(w, () => Dm.hascall(new ProbeDatum(), nameof(ProbeDatum.probe))));
            Assert.False(In(w, () => AdminProcs.Exists(new ProbeDatum(), nameof(ProbeDatum.probe))));
            Assert.False(In(w, () => AdminProcs.HasCall(new ProbeDatum(), nameof(ProbeDatum.probe))));
        }
    }

    private sealed class ProbeDatum : datum
    {
        public object probe() => 1;
    }

    [Fact]
    public void A_target_that_refuses_proc_calls_is_refused()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            // held here: refs are weak, so an armour datum nothing holds could be collected before its ref is typed
            datum_armor armor = In(w, () => Dm.@new<datum_armor>());
            // the proccall handler, the admin verbs' subsystem, the verb datum and an armour datum answer CanProcCall Dm.FALSE
            string[] targets =
            {
                In(w, () => Dm.@ref(GLOB.AdminProcCallHandler ??= Dm.@new<mob_proccall_handler>())), // made on the first userless call
                In(w, () => Dm.@ref(SSadmin_verbs)),
                In(w, () => Dm.@ref(SSadmin_verbs.admin_verbs_by_type[typeof(datum_admin_verb_advanced_proc_call)] as datum)),
                In(w, () => Dm.@ref(armor)),
            };
            foreach (string target in targets)
            {
                chat.Clear();
                Verb(w, boss, "advanced_proc_call");
                Choose(w, boss, "Yes");
                PickTarget(w, boss, target);
                Assert.True(Window(boss, "TextInputModal") != null, target + ": " + Open(boss) + "\n" + string.Join("\n", chat.Select(t => t.Html)));
                Submit(w, boss, "TextInputModal", UiValue.Of("Destroy"));
                Submit(w, boss, "NumberInputModal", UiValue.Of(0));
                Assert.True(Heard(chat, "is disallowed!"), target + ": not refused\n" + w.Err);
            }
            GC.KeepAlive(armor);
            Assert.NotNull(In(w, () => GLOB.AdminProcCallHandler));
            Assert.Equal("ProcCall Handler", In(w, () => GLOB.AdminProcCallHandler.name));

            Assert.Equal(Dm.FALSE, In(w, () => SSadmin_verbs.CanProcCall("anything")));
            Assert.Equal(Dm.FALSE, In(w, () => ((client)GLOB.directory["boss"]).CanProcCall("__avd_do_verb")));
            Assert.Equal(Dm.TRUE, In(w, () => ((client)GLOB.directory["boss"]).CanProcCall("verbs")));
            // Del is refused by name, whatever the target
            Do(w, () =>
            {
                usr = ((client)GLOB.directory["boss"]).mob;
                Assert.Null(Waiting.NoSleep(WrapAdminProcCall(((client)GLOB.directory["boss"]).mob, "Del", Dm.list())));
            });
        }
    }

    [Fact]
    public void An_admin_cannot_change_admin_permissions_through_a_proc_call()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            string holderRef = In(w, () => Dm.@ref(((client)GLOB.directory["dbg"]).holder));
            // deactivate (deadmin) on another admin's datum through a proc call: tg tells the admins and does nothing
            Verb(w, boss, "advanced_proc_call");
            Choose(w, boss, "Yes");
            PickTarget(w, boss, holderRef);
            Submit(w, boss, "TextInputModal", UiValue.Of("deactivate"));
            Submit(w, boss, "NumberInputModal", UiValue.Of(0));
            Assert.True(Heard(chat, "has tried to elevate permissions!"), "no alert: " + w.Err);
            Assert.NotNull(In(w, () => ((client)GLOB.directory["dbg"]).holder));
            Assert.False(Dm.truthy(In(w, () => ((client)GLOB.directory["dbg"]).holder.deadmined)));
            Assert.Equal(0f, In(w, () => GLOB.AdminProcCallCount));
        }
    }

    [Fact]
    public void Calls_of_two_admins_do_not_overlap_and_the_userless_handler_runs_as_tg()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            // a first admin's call is running (it sleeps in stoplag) when a second admin's call arrives: the second is told to wait
            var bossChat = Listen(boss);
            var dbgChat = Listen(dbg);
            foreach (RealHeadlessWorld.Player p in new[] { boss, dbg })
            {
                p.Session.DevCommand("admin-verb advanced_proc_call");
                w.Run(Second / 2);
                Choose(w, p, "No");
                Submit(w, p, "TextInputModal", UiValue.Of("/proc/stoplag"));
            }
            // both answer the argument count in one tick: the first command's call starts and sleeps, the second finds it running
            SubmitNow(boss, "NumberInputModal", UiValue.Of(0));
            SubmitNow(dbg, "NumberInputModal", UiValue.Of(0));
            w.Run(Second);
            bool bossBlocked = Heard(bossChat, "Another set of admin called procs are still running");
            bool dbgBlocked = Heard(dbgChat, "Another set of admin called procs are still running");
            Assert.True(bossBlocked ^ dbgBlocked, "exactly one of the two calls waits\n" + w.Err);
            Assert.Equal(0f, In(w, () => GLOB.AdminProcCallCount));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));

            // the userless handler (circuits, timers): it runs as the handler, names its caller while it runs and is not the re-entry guard's caller
            object value = In(w, () => Waiting.NoSleep(HandleUserlessProcCall("a circuit", GLOBAL_PROC, "IsAdminAdvancedProcCall", Dm.list())));
            Assert.Equal(1f, Dm.num(value));
            Assert.Equal("ProcCall Handler ()", In(w, () => GLOB.AdminProcCallHandler.name)); // tg leaves the empty brackets
            Assert.Equal(0, In(w, () => (int)Dm.length(GLOB.AdminProcCallHandler.callers)));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));
            Assert.Equal("Abc", In(w, () => Waiting.NoSleep(HandleUserlessProcCall("a circuit", GLOBAL_PROC, "capitalize", Dm.list("abc"))) as string));

            // a callback of a varedited datum goes through the handler when a timer fires it (no user)
            obj_item_crowbar bar = Crowbar(w, boss);
            Do(w, () => bar.density = Dm.FALSE);
            Do(w, () =>
            {
                datum_callback cb = Dm.@new<datum_callback>(bar, "set_density", 1);
                cb.datum_flags = Dm.num(Dm.bitor(cb.datum_flags, DF_VAR_EDITED));
                Waiting.NoSleep(cb.Invoke());
            });
            Assert.Equal(1f, In(w, () => bar.density));
            Assert.Null(In(w, () => GLOB.AdminProcCaller));

            // the handler cannot be deleted, edited or called on
            Do(w, () => qdel(GLOB.AdminProcCallHandler));
            w.Run(Second);
            Assert.NotNull(In(w, () => GLOB.AdminProcCallHandler));
            Assert.False(In(w, () => QDELETED(GLOB.AdminProcCallHandler)));
            Assert.Equal(Dm.FALSE, In(w, () => Waiting.NoSleep(GLOB.AdminProcCallHandler.vv_edit_var("name", "x"))));
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.AdminProcCallHandler.CanProcCall("add_caller")));
        }
    }

    [Fact]
    public void Build_modes_proccall_mode_calls_a_proc_on_a_clicked_thing_for_a_debugger_only()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            boss.Session.DevCommand("admin-verb build_mode_self");
            w.Run(Second);
            datum_buildmode bm = In(w, () => (GLOB.directory["boss"] as client)?.click_intercept as datum_buildmode);
            Assert.NotNull(bm);

            void Click(atom screen, ClickButton button = ClickButton.Left)
            {
                Assert.True(boss.Session.Click(new ClickTarget(TargetKind.Screen, In(w, () => screen.dm_id), 0, 0, 0, 16, 16), button, ClickModifiers.None));
                w.Run(Second / 2);
            }

            // the mode button, then the proccall mode in the grid
            Click(In(w, () => bm.modebutton));
            atom_movable_screen_buildmode_modeswitch button = In(w, () => Dm.each_cast<atom_movable_screen_buildmode_modeswitch>(bm.modeswitch_buttons).First(b => b.modetype == typeof(datum_buildmode_mode_proccall)));
            Click(button);
            Assert.True(In(w, () => bm.mode is datum_buildmode_mode_proccall));

            // a click before the settings: tg says it is undefined
            obj_item_crowbar bar = Crowbar(w, boss);
            Do(w, () => bar.density = Dm.FALSE);
            (int x, int y) = In(w, () => ((int)w.MobOf(boss).x, (int)w.MobOf(boss).y));
            Do(w, () => Waiting.NoSleep(bar.forceMove(locate(x + 2, y, 1))));
            w.Run(Second / 4);
            void ClickBar() => Assert.True(boss.Session.Click(new ClickTarget(TargetKind.Entity, In(w, () => bar.dm_id), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
            ClickBar();
            w.Run(Second / 2);
            Assert.NotNull(Window(boss, "AlertModal"));
            Choose(w, boss, "Ok");

            // the settings by a right click on the mode button: the proc, one number argument
            Click(In(w, () => bm.modebutton), ClickButton.Right);
            Submit(w, boss, "TextInputModal", UiValue.Of("set_density"));
            Submit(w, boss, "NumberInputModal", UiValue.Of(1));
            Arg(w, boss, "", VV_NUM, UiValue.Of(1));
            Assert.Equal("set_density", In(w, () => ((datum_buildmode_mode_proccall)bm.mode).proc_name as string));

            ClickBar();
            w.Run(Second);
            Assert.Equal(1f, In(w, () => bar.density));
            Assert.True(Heard(chat, "set_density returned"), w.Err.ToString());

            // a name that is no proc is refused at the click
            Do(w, () => ((datum_buildmode_mode_proccall)bm.mode).proc_name = "GetType");
            chat.Clear();
            ClickBar();
            w.Run(Second);
            Assert.True(Heard(chat, "has no proc named"), w.Err.ToString());

            // after a deadmin a click calls nothing
            Do(w, () => ((datum_buildmode_mode_proccall)bm.mode).proc_name = "set_density");
            Do(w, () => bar.density = Dm.FALSE);
            Verb(w, boss, "deadmin");
            ClickBar();
            w.Run(Second);
            Assert.Equal(0f, In(w, () => bar.density));
        }
    }

    [Fact]
    public void A_builder_with_the_settings_already_chosen_calls_nothing_without_the_debug_right()
    {
        var w = new RealHeadlessWorld(config: Config());
        using (w)
        {
            RealHeadlessWorld.Player bob = w.Join("Bob");
            w.Run(4 * Second);
            var chat = Listen(bob);
            bob.Session.DevCommand("admin-verb build_mode_self");
            w.Run(Second);
            datum_buildmode bm = In(w, () => (GLOB.directory["bob"] as client)?.click_intercept as datum_buildmode);
            Assert.NotNull(bm);
            Do(w, () => bm.change_mode(typeof(datum_buildmode_mode_proccall)));
            // the settings are those a debugger left in the mode
            Do(w, () =>
            {
                var mode = (datum_buildmode_mode_proccall)bm.mode;
                mode.proc_name = "set_density";
                mode.proc_args = Dm.list(1);
            });
            obj_item_crowbar bar = Crowbar(w, bob);
            Do(w, () => bar.density = Dm.FALSE);
            (int x, int y) = In(w, () => ((int)w.MobOf(bob).x, (int)w.MobOf(bob).y));
            Do(w, () => Waiting.NoSleep(bar.forceMove(locate(x + 2, y, 1))));
            w.Run(Second / 4);
            Assert.True(bob.Session.Click(new ClickTarget(TargetKind.Entity, In(w, () => bar.dm_id), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            Assert.Equal(0f, In(w, () => bar.density));
            Assert.False(Heard(chat, "called"));
            Assert.False(Prompted(bob), Open(bob));
        }
    }

    [Fact]
    public void Only_the_procs_tg_defines_can_be_called_not_its_macros_or_helpers()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            string target = Path.Combine(_folder, "written.txt");
            obj_item_crowbar bar = Crowbar(w, boss);
            // tg's function-like macros are public static methods here, but call() cannot reach a macro
            foreach (string name in new[] { "rustg_file_write", "rustg_file_append", "rustg_log_write", "rustg_dmi_create_png", "WRITE_LOG", "WRITE_LOG_NO_FORMAT" })
            {
                Assert.False(In(w, () => AdminProcs.Exists(null, name)), name);
                Assert.False(In(w, () => AdminProcs.Exists(null, "/proc/" + name)), name);
                Assert.False(In(w, () => AdminProcs.Exists(bar, "/proc/" + name)), name);
                Assert.False(In(w, () => AdminProcs.Exists(bar, name)), name);
            }
            // the same through the verb: refused before any argument is asked, and nothing is written
            foreach (string name in new[] { "rustg_file_write", "rustg_file_append", "WRITE_LOG" })
            {
                chat.Clear();
                Verb(w, boss, "advanced_proc_call");
                Choose(w, boss, "No");
                Submit(w, boss, "TextInputModal", UiValue.Of("/proc/" + name));
                Assert.True(Heard(chat, "does not exist"), name + "\n" + w.Err);
                Assert.False(Prompted(boss), name + ": " + Open(boss));
            }
            // and through the call itself
            Do(w, () => usr = ((client)GLOB.directory["boss"]).mob);
            foreach (string name in new[] { "rustg_file_write", "rustg_file_append" })
            {
                AdminProcResult result = In(w, () => Waiting.NoSleep(((client)GLOB.directory["boss"]).run_admin_proc(GLOBAL_PROC, "/proc/" + name, Dm.list("pwned", target))));
                Assert.False(result.Ok, name);
            }
            Assert.False(File.Exists(target));
            // a public helper of a tg type that tg does not define as a proc is no proc either, though it is declared in the Tg namespace
            Assert.False(In(w, () => AdminProcs.Exists(GLOB.directory["boss"], nameof(client.run_admin_proc))));
            Assert.False(In(w, () => AdminProcs.HasCall(GLOB.directory["boss"], nameof(client.run_admin_proc))));
            // a proc tg defines on another type is not on this one
            Assert.False(In(w, () => AdminProcs.Exists(bar, "callproc_blocking")));
            Assert.True(In(w, () => AdminProcs.Exists(GLOB.directory["boss"], "callproc_blocking")));
            Assert.True(In(w, () => AdminProcs.Exists(bar, "set_density")));
            Assert.True(In(w, () => AdminProcs.Exists(null, "capitalize")));
        }
    }

    [Fact]
    public void A_proc_name_stored_by_a_tg_proc_is_no_way_round_the_guard()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            string target = Path.Combine(_folder, "signalled.txt");
            string admins = Path.Combine(_folder, "admins.txt");
            string adminsBefore = File.ReadAllText(admins);
            obj_item_crowbar bar = Crowbar(w, boss);
            mob boss_mob = ((client)In(w, () => GLOB.directory["boss"])).mob;
            int runtimes = Runtimes(w);
            Do(w, () => usr = boss_mob);
            // RegisterSignal and _SendSignal are tg's procs, so the call may run them; the name they keep is resolved by the binder as a stored name
            // is everywhere (signals, timers, callbacks), and a macro of tg is none: nothing is written
            Do(w, () => Waiting.NoSleep(WrapAdminProcCall(bar, "RegisterSignal", Dm.list(bar, "proc_guard_sig", "/proc/rustg_file_write"))));
            Do(w, () => Waiting.NoSleep(WrapAdminProcCall(bar, "_SendSignal", Dm.list("proc_guard_sig", Dm.list("pwned", target)))));
            Do(w, () => Waiting.NoSleep(WrapAdminProcCall(bar, "RegisterSignal", Dm.list(bar, "proc_guard_sig2", "/proc/rustg_file_write"))));
            Do(w, () => Waiting.NoSleep(WrapAdminProcCall(bar, "_SendSignal", Dm.list("proc_guard_sig2", Dm.list("root = Host", admins)))));
            Assert.False(File.Exists(target));
            Assert.Equal(adminsBefore, File.ReadAllText(admins));
            // a public helper of a tg type that tg does not define as a proc (the expansion of SEND_SIGNAL) is refused the same way: through it the
            // signal would reach set_density, which is tg's proc
            Do(w, () => bar.density = Dm.FALSE);
            Do(w, () => Waiting.NoSleep(WrapAdminProcCall(bar, "RegisterSignal", Dm.list(bar, "proc_guard_outer", "SEND_SIGNAL"))));
            Do(w, () => Waiting.NoSleep(WrapAdminProcCall(bar, "RegisterSignal", Dm.list(bar, "proc_guard_inner", "set_density"))));
            Do(w, () => Waiting.NoSleep(WrapAdminProcCall(bar, "_SendSignal", Dm.list("proc_guard_outer", Dm.list("proc_guard_inner", Dm.list(1))))));
            Assert.Equal(0f, In(w, () => bar.density));
            Assert.True(Runtimes(w) >= runtimes + 2, "the refused calls are runtimes of the signal");
            Assert.Contains("undefined proc: rustg_file_write", w.Err.ToString());
            // and the binder says the same of the names
            Assert.Null(In(w, () => Dm.proc_owner(null, "/proc/rustg_file_write")));
            Assert.Null(In(w, () => Dm.proc_owner(bar, "SEND_SIGNAL")));
            Assert.NotNull(In(w, () => Dm.proc_owner(bar, "set_density")));
        }
    }

    [Fact]
    public void A_proc_name_is_the_plain_name_everywhere_it_is_checked_and_echoed()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            obj_item_crowbar bar = Crowbar(w, boss);
            string barRef = RefOf(w, bar);
            mob boss_mob = ((client)In(w, () => GLOB.directory["boss"])).mob;
            // Del by a path or a prefixed name is still Del
            foreach (string name in new[] { "/client/proc/Del", "x/Del", "/proc/Del", "Del" })
            {
                chat.Clear();
                Do(w, () =>
                {
                    usr = boss_mob;
                    Assert.Null(Waiting.NoSleep(WrapAdminProcCall(bar, name, Dm.list())));
                });
                w.Run(Second / 2);
                Assert.True(Heard(chat, "Calling Del() is not allowed"), name);
            }
            Assert.False(In(w, () => QDELETED(bar)));
            // a markup name is refused and never echoed
            chat.Clear();
            Do(w, () =>
            {
                usr = boss_mob;
                Assert.Null(Waiting.NoSleep(WrapAdminProcCall(bar, "<b>pwn</b>", Dm.list())));
            });
            w.Run(Second / 2);
            Assert.True(Heard(chat, "invalid proc name"));
            Assert.False(Heard(chat, "<b>pwn"));
            // the admin-typed names of the verbs
            foreach (string name in new[] { "/client/proc/Del", "x/Del", "<b>pwn</b>" })
            {
                chat.Clear();
                Verb(w, boss, "call_proc_datum #" + In(w, () => bar.dm_id));
                Submit(w, boss, "TextInputModal", UiValue.Of(name));
                Assert.True(Heard(chat, "has no proc named"), name + "\n" + w.Err);
                Assert.False(Prompted(boss), name + ": " + Open(boss));
                Assert.False(Heard(chat, "<b>pwn"));
            }
            // a plain name is called as typed
            Do(w, () => bar.density = Dm.FALSE);
            Do(w, () =>
            {
                usr = boss_mob;
                Waiting.NoSleep(WrapAdminProcCall(bar, "/datum/proc/set_density", Dm.list(1)));
            });
            Assert.Equal(1f, In(w, () => bar.density));
            Assert.Equal("set_density", In(w, () => GLOB.LastAdminCalledProc as string));
            // the binder does not cache the names an admin typed: asking about refused names grows nothing
            var cache = typeof(Dm).Assembly.GetType("Anomaly.Core.DmShim.DmBinder").GetField("s_targets", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            Func<int> size = () => (int)cache.GetType().GetProperty("Count").GetValue(cache);
            int before = size();
            for (int i = 0; i < 50; i++)
            {
                string typed = "not_a_proc_" + i;
                Assert.False(In(w, () => AdminProcs.Exists(bar, typed)));
                Assert.False(In(w, () => AdminProcs.Exists(null, "/proc/" + typed)));
                Assert.False(In(w, () => AdminProcs.HasCall(bar, typed)));
            }
            // the cache is process-wide: the running worlds may add a few entries of their own meanwhile, but not one per typed name
            Assert.True(size() - before < 50, $"the binder cache grew by {size() - before}");
        }
    }

    [Fact]
    public void Build_modes_proccall_settings_are_refused_to_a_builder_without_the_debug_right()
    {
        var w = new RealHeadlessWorld(config: Config());
        using (w)
        {
            RealHeadlessWorld.Player bob = w.Join("Bob");
            w.Run(4 * Second);
            bob.Session.DevCommand("admin-verb build_mode_self");
            w.Run(Second);
            datum_buildmode bm = In(w, () => (GLOB.directory["bob"] as client)?.click_intercept as datum_buildmode);
            Assert.NotNull(bm);
            // a builder can pick the mode (tg offers it to any build admin) but its settings and clicks need R_DEBUG
            Do(w, () => bm.change_mode(typeof(datum_buildmode_mode_proccall)));
            Assert.True(In(w, () => bm.mode is datum_buildmode_mode_proccall));
            Do(w, () => Waiting.NoSleep(bm.mode.change_settings((client)GLOB.directory["bob"])));
            w.Run(Second);
            Assert.False(Prompted(bob), Open(bob));
            Assert.Null(In(w, () => ((datum_buildmode_mode_proccall)bm.mode).proc_name));
        }
    }
}
