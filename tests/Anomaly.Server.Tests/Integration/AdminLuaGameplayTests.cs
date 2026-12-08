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
/// tg's Lua editor (code/modules/admin/verbs/lua, on Luau) as admins use it on a real server: the verb and its window's acts, a script that
/// reads and writes vars and calls procs, tg's SS13 library (signals, timers, waiting), what a script may not reach, the time limit and the
/// errors of a script, and a state closed with its datum.
/// </summary>
public sealed class AdminLuaGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminlua-" + Guid.NewGuid().ToString("N"));

    public AdminLuaGameplayTests()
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

    // a state made by the debugger's mob (as the window's New State does)
    private static datum_lua_state NewState(RealHeadlessWorld w, RealHeadlessWorld.Player p, string name = "test")
        => In(w, () =>
        {
            usr = w.MobOf(p);
            var state = Dm.@new<datum_lua_state>(name);
            Assert.False(QDELETED(state), "the state is made");
            SSlua.states.Add(state);
            return state;
        });

    // runs a script in the state as the player's mob
    private static DmList Script(RealHeadlessWorld w, RealHeadlessWorld.Player p, datum_lua_state state, string code)
        => In(w, () =>
        {
            usr = w.MobOf(p);
            DmList result = state.load_script(code);
            state.log_result(result);
            return result;
        });

    private static string Status(DmList result) => In0(() => Dm.str(result["status"]));

    private static T In0<T>(Func<T> f) => f();

    private static string Message(RealHeadlessWorld w, DmList result) => In(w, () => Dm.str(result["message"]));

    // the log keeps datums as weakrefs: resolved here
    private static object First(RealHeadlessWorld w, DmList result) => In(w, () => (result["return_values"] as DmList)[1] is datum_weakref weak ? weak.resolve() : (result["return_values"] as DmList)[1]);

    [Fact]
    public void A_script_runs_and_returns_its_values()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            DmList result = Script(w, dbg, state, "return 1 + 2, 'text', nil");
            Assert.True(Status(result) == "finished", Message(w, result) + "\n" + w.Err);
            Assert.Equal(3f, First(w, result));
            Assert.Equal(0, Runtimes(w));
        }
    }

    private static obj_item_crowbar Crowbar(RealHeadlessWorld w, RealHeadlessWorld.Player near, string name)
        => In(w, () =>
        {
            var bar = Dm.@new<obj_item_crowbar>(w.MobOf(near).loc);
            bar.name = name;
            return bar;
        });

    private static string RefOf(RealHeadlessWorld w, datum d) => In(w, () => Dm.@ref(d));

    // the Lua text that finds the datum again
    private static string Locate(RealHeadlessWorld w, datum d) => "dm.global_procs._locate('" + RefOf(w, d) + "')";

    private static void Ok(RealHeadlessWorld w, DmList result)
        => Assert.True(Status(result) == "finished", Status(result) + ": " + In(w, () => Dm.str(result["message"])) + "\n" + w.Err);

    [Fact]
    public void The_editor_is_for_debuggers_and_a_deadmin_ends_its_acts()
    {
        var (w, boss, dbg, mod, pleb) = Start();
        using (w)
        {
            foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
            {
                Verb(w, p, "lua_editor");
                Assert.Null(Window(p, "LuaEditor"));
            }
            Verb(w, dbg, "lua_editor");
            UiWindowState editor = Window(dbg, "LuaEditor");
            Assert.NotNull(editor);
            Assert.True(editor.Merged.Get("noStateYet").Kind != UiValueKind.Null, "the window says it has no state yet");
            Act(w, dbg, editor, "newState", ("name", UiValue.Of("first")));
            Assert.Equal(1, In(w, () => (int)SSlua.states.len));
            Assert.Equal(1, OpenStatesOf(w));

            // the debugger deadmins: the open window's acts do nothing
            Verb(w, dbg, "deadmin");
            Act(w, dbg, editor, "runCode", ("code", UiValue.Of("error('must not run')")));
            Act(w, dbg, editor, "newState", ("name", UiValue.Of("second")));
            Assert.Equal(1, In(w, () => (int)SSlua.states.len));
            Assert.Equal(0, In(w, () => (int)((datum_lua_state)SSlua.states[1f]).log.len));
            Assert.Equal(0, Runtimes(w));
        }
    }

    private static int OpenStatesOf(RealHeadlessWorld w) => In(w, () => DreamLuau.OpenStates);

    [Fact]
    public void A_script_reads_and_sets_vars_and_calls_allowed_procs()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            obj_item_crowbar bar = Crowbar(w, dbg, "lua one");
            Do(w, () => bar.force = 5);
            DmList result = Script(w, dbg, state, "local c = " + Locate(w, bar) + "; local before = c.name; c.name = 'lua two'; c.force = c.force + 1; return before, c.name, c.force");
            Ok(w, result);
            Assert.Equal("lua one", First(w, result));
            Assert.Equal("lua two", In(w, () => bar.name));
            Assert.Equal(6f, In(w, () => bar.force));
            Assert.True(Dm.truthy(In(w, () => Dm.bitand(bar.datum_flags, DF_VAR_EDITED))), "the write goes through vv_edit_var");

            // a global proc and a proc of the datum, with their return values
            result = Script(w, dbg, state, "local c = " + Locate(w, bar) + "; return dm.global_procs._abs(-3), c:is_open_container(), dm.world.name");
            Ok(w, result);
            Assert.Equal(3f, First(w, result));

            // dm.new makes a datum through the new wrapper (flagged as var edited like SDQL's), a list is a userdata the script reads, writes and counts
            result = Script(w, dbg, state, "local c = dm.new('/obj/item/crowbar'); local l = list.from_table({'a', 'b', 'c'}); list.add(l, 'd'); l[1] = 'z'; return c, #l, l[1], l[4]");
            Ok(w, result);
            Assert.True(In(w, () => First(w, result) is obj_item_crowbar));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void Tgs_SS13_library_registers_a_signal_a_timer_and_waits_across_ticks()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            obj_item_crowbar signalled = Crowbar(w, dbg, "lua signal");
            obj_item_crowbar timed = Crowbar(w, dbg, "lua timer");
            obj_item_crowbar waited = Crowbar(w, dbg, "lua wait");
            string code = "local SS13 = require('SS13')\n"
                + "local s = " + Locate(w, signalled) + "\n"
                + "SS13.register_signal(s, 'atom_examine', function(source, user, list) source.name = 'lua signal handled' end)\n"
                + "local t = " + Locate(w, timed) + "\n"
                + "SS13.set_timeout(1, function() t.name = 'lua timer fired' end)\n"
                + "local x = " + Locate(w, waited) + "\n"
                + "SS13.wait(1)\n"
                + "x.name = 'lua wait resumed'\n";
            DmList result = Script(w, dbg, state, code);
            Assert.True(Status(result) == "yield", Status(result) + ": " + Message(w, result) + "\n" + w.Err);
            // nothing has happened yet but the registration: the wait is in the yield table, the timers are pending
            Assert.Equal("lua wait", In(w, () => waited.name));
            Assert.Equal("lua timer", In(w, () => timed.name));
            Assert.Equal("lua signal", In(w, () => signalled.name));

            // a real signal reaches the Lua handler
            Do(w, () => { usr = w.MobOf(dbg); Waiting.NoSleep(signalled.examine(w.MobOf(dbg))); });
            Assert.Equal("lua signal handled", In(w, () => signalled.name));

            w.Run(3 * Second);
            Assert.Equal("lua timer fired", In(w, () => timed.name));
            Assert.Equal("lua wait resumed", In(w, () => waited.name));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_script_cannot_call_what_tg_does_not_define_or_write_files()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            string file = "lua-pwned.txt";
            foreach (string code in new[]
            {
                "dm.global_procs.rustg_file_write('pwned', '" + file + "')",
                "dm.global_procs.WRITE_LOG('" + file + "', 'pwned')",
                "dm.global_procs['/proc/rustg_file_write']('pwned', '" + file + "')",
                "dm.global_procs['x/rustg_file_write']('pwned', '" + file + "')",
                "return dm.usr:GetType()",
                "return dm.usr:MemberwiseClone()",
                "return dm.usr['dm_init_vars']",
                "dm.usr.dm_owner = 1",
                "dm.usr:Del()",
                "return dm.global_vars.GLOB.__proto",
            })
            {
                DmList result = Script(w, dbg, state, code);
                Assert.True(Status(result) == "error", code + " -> " + Status(result) + "\n" + w.Err);
            }
            Assert.False(In(w, () => DmWorldState.Of(w.World).Files.Exists(file)), "nothing was written");
            Assert.False(In(w, () => QDELETED(w.MobOf(dbg))), "the admin's mob is still there");
            Assert.True(Runtimes(w) == 0, w.Err.ToString());

            // the same names through a datum callback and the promise of SS13.await are refused as well
            DmList awaited = Script(w, dbg, state, "local SS13 = require('SS13'); local r, e = SS13.await(SS13.global_proc, 'rustg_file_write', 'pwned', '" + file + "'); return e");
            Assert.False(In(w, () => DmWorldState.Of(w.World).Files.Exists(file)), "nothing was written by a promise");
            Assert.Contains("rustg_file_write", w.Err.ToString()); // the callback's call is refused as an undefined proc and reported
        }
    }

    [Fact]
    public void A_protected_var_cannot_be_read_or_written_by_a_script()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            int before = In(w, () => (int)GLOB.admin_datums.len);
            Assert.True(before > 0);
            DmList result = Script(w, dbg, state, "local g = dm.global_vars.GLOB; local before = g.admin_datums; g.admin_datums = nil; return before, g.admin_datums");
            Assert.True(In(w, () => First(w, result) is DmList), "tg lets a script read a global var (only the writes are protected)");
            Assert.Equal(before, In(w, () => (int)GLOB.admin_datums.len));
            // nor the lua_usr or the state stack
            result = Script(w, dbg, state, "local g = dm.global_vars.GLOB; g.lua_state_stack = nil; g.lua_usr = nil");
            Assert.NotNull(In(w, () => GLOB.lua_state_stack));
        }
    }

    [Fact]
    public void An_infinite_loop_is_stopped_by_the_time_limit_and_the_world_keeps_ticking()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            Do(w, () => DreamLuau.set_execution_limit_millis(250));
            long tick = w.World.Tick;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (string loop in new[] { "while true do end", "pcall(function() while true do end end) while true do end", "local t = setmetatable({}, {__index = function() while true do end end}); return t.x" })
            {
                DmList result = Script(w, dbg, state, loop);
                Assert.Equal("error", Status(result));
                Assert.Contains("limit", Message(w, result), StringComparison.OrdinalIgnoreCase);
            }
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), "the loops ended: " + clock.Elapsed);
            w.Run(2 * Second);
            Assert.True(w.World.Tick >= tick + 2 * Second, "the world kept ticking");
            // the state still works
            Ok(w, Script(w, dbg, state, "return 1"));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_script_error_is_shown_to_the_admin_and_the_server_goes_on()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            Verb(w, dbg, "lua_editor");
            UiWindowState editor = Window(dbg, "LuaEditor");
            Assert.NotNull(editor);
            Act(w, dbg, editor, "newState", ("name", UiValue.Of("errors")));
            Act(w, dbg, editor, "runCode", ("code", UiValue.Of("local x = nil; return x.y")));
            editor = Window(dbg, "LuaEditor");
            Assert.Contains("attempt to index nil", editor.Merged.Get("lastError").Text);
            Act(w, dbg, editor, "runCode", ("code", UiValue.Of("this is not lua")));
            Assert.NotEqual(UiValueKind.Null, Window(dbg, "LuaEditor").Merged.Get("lastError").Kind);
            // a bad script and a good one after it
            Act(w, dbg, Window(dbg, "LuaEditor"), "runCode", ("code", UiValue.Of("return 7")));
            Assert.True(w.World.Tick > 0);
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void Deleting_a_state_closes_it()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state first = NewState(w, dbg, "first");
            datum_lua_state second = NewState(w, dbg, "second");
            Ok(w, Script(w, dbg, first, "x = {1, 2, 3} return #x"));
            Assert.Equal(2, OpenStatesOf(w));
            Do(w, () => qdel(first));
            w.Run(Second);
            Assert.Equal(1, OpenStatesOf(w));
            Assert.False(In(w, () => SSlua.states.Find(first) > 0));
            // the other state is untouched
            Ok(w, Script(w, dbg, second, "return 1"));
        }
    }

    [Fact]
    public void The_windows_acts_make_a_state_run_code_call_a_function_resume_and_kill_a_task()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            obj_item_crowbar bar = Crowbar(w, dbg, "lua act");
            Verb(w, dbg, "lua_editor");
            UiWindowState editor = Window(dbg, "LuaEditor");
            Act(w, dbg, editor, "newState", ("name", UiValue.Of("acts")));
            string locate = Locate(w, bar);
            string code = "local c = " + locate + "\nfunction hello() c.name = 'lua called' end\nsleep()\nc.name = 'lua woke'\ncoroutine.yield()\nc.name = 'lua resumed'";
            Act(w, dbg, Window(dbg, "LuaEditor"), "runCode", ("code", UiValue.Of(code)));
            // a sleeping task wakes at the next fire of the subsystem; the yield after it waits for the editor
            w.Run(Second);
            editor = Window(dbg, "LuaEditor");
            Assert.Equal("lua woke", In(w, () => bar.name));
            Assert.True(editor.Merged.Get("tasks").Get("yields").Items.Count == 1, w.Err.ToString());

            // the global table lists the function: call it by its position
            Act(w, dbg, editor, "toggleShowGlobalTable");
            editor = Window(dbg, "LuaEditor");
            UiValue values = editor.Merged.Get("globals").Get("values");
            int index = values.Items.Select((item, i) => (item, i)).First(pair => pair.item.Get("key").Text == "hello").i + 1;
            Act(w, dbg, editor, "callFunction", ("indices", UiValue.ListOf(new[] { UiValue.Of(index) })));
            Assert.Equal("lua called", In(w, () => bar.name));

            // resuming the yielded task finishes the script
            UiValue yielded = Window(dbg, "LuaEditor").Merged.Get("tasks").Get("yields").Items[0];
            Act(w, dbg, Window(dbg, "LuaEditor"), "resumeTask", ("index", yielded.Get("index")));
            w.Run(Second);
            Assert.Equal("lua resumed", In(w, () => bar.name));
            Assert.Empty(Window(dbg, "LuaEditor").Merged.Get("tasks").Get("yields").Items);

            // killing a yielded task: it never resumes
            Act(w, dbg, Window(dbg, "LuaEditor"), "runCode", ("code", UiValue.Of("local c = " + locate + "\ncoroutine.yield()\nc.name = 'lua must not run'")));
            yielded = Window(dbg, "LuaEditor").Merged.Get("tasks").Get("yields").Items[0];
            Act(w, dbg, Window(dbg, "LuaEditor"), "killTask", ("is_sleep", UiValue.Of(0)), ("index", yielded.Get("index")));
            Assert.Empty(Window(dbg, "LuaEditor").Merged.Get("tasks").Get("yields").Items);
            w.Run(2 * Second);
            Assert.Equal("lua resumed", In(w, () => bar.name));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_script_that_deletes_its_own_state_ends_and_the_state_closes_after_it()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            Assert.Equal(1, OpenStatesOf(w));
            DmList result = Script(w, dbg, state, "local SS13 = require('SS13'); SS13.qdel(SS13.state); return 5");
            Assert.Equal("error", Status(result));
            Assert.Contains("deleted", Message(w, result));
            w.Run(Second);
            Assert.Equal(0, OpenStatesOf(w));
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
        }
    }

    [Fact]
    public void Scripts_that_run_scripts_that_run_scripts_are_cut_at_a_depth()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            DmList result = Script(w, dbg, state, "local SS13 = require('SS13'); depth = 0; function recurse() depth += 1; SS13.state:load_script('recurse()') end; recurse(); return depth");
            Assert.True(Status(result) == "finished", Status(result) + ": " + Message(w, result) + "\n" + w.Err);
            float depth = (float)In(w, () => ((result["return_values"] as DmList)[1]));
            Assert.InRange(depth, 2f, 40f);
            // the state still runs after the chain
            Ok(w, Script(w, dbg, state, "return 1"));
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
        }
    }

    [Fact]
    public void A_dm_runtime_in_a_called_proc_is_a_lua_error_the_script_can_catch()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            DmList result = Script(w, dbg, state, "local ok, message = pcall(function() return dm.global_procs._abs() end); local ok2, message2 = pcall(function() return dm.global_procs.no_such_proc_anywhere() end); return ok, ok2, message2");
            Ok(w, result);
            Assert.Equal(1f, First(w, result)); // _abs() of nothing is 0, not an error
            Assert.Equal(0f, In(w, () => (float)(result["return_values"] as DmList)[2]));
            Assert.Contains("no_such_proc_anywhere", In(w, () => Dm.str((result["return_values"] as DmList)[3])));
        }
    }

    [Fact]
    public void A_datum_deleted_while_a_script_holds_it_is_no_longer_a_valid_reference()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            obj_item_crowbar bar = Crowbar(w, dbg, "lua doomed");
            Ok(w, Script(w, dbg, state, "held = " + Locate(w, bar) + "; before = dm.is_valid_ref(held)"));
            Do(w, () => qdel(bar));
            w.Run(Second);
            DmList result = Script(w, dbg, state, "return before, dm.is_valid_ref(held), pcall(function() return held.name end)");
            Ok(w, result);
            Assert.Equal(1f, First(w, result));
            Assert.Equal(0f, In(w, () => (float)(result["return_values"] as DmList)[2]));
            Assert.Equal(0f, In(w, () => (float)(result["return_values"] as DmList)[3]));
        }
    }

    [Fact]
    public void Forged_window_params_change_nothing()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            Verb(w, dbg, "lua_editor");
            UiWindowState editor = Window(dbg, "LuaEditor");
            Act(w, dbg, editor, "newState", ("name", UiValue.Of("forged")));
            Act(w, dbg, Window(dbg, "LuaEditor"), "runCode", ("code", UiValue.Of("return 1")));
            // an index, a path or a type that points nowhere is ignored, never a runtime
            foreach ((string action, (string, UiValue)[] pairs) in new (string, (string, UiValue)[])[]
            {
                ("switchState", new[] { ("index", UiValue.Of(99)) }),
                ("switchState", new[] { ("index", UiValue.Of("one")) }),
                ("newState", new[] { ("name", UiValue.Of(7)) }),
                ("runCode", new[] { ("code", UiValue.ListOf(new[] { UiValue.Of(1) })) }),
                ("moveArgUp", new[] { ("path", UiValue.ListOf(new[] { UiValue.ObjectOf(("index", UiValue.Of(5)), ("type", UiValue.Of("entry"))) })) }),
                ("removeArg", new[] { ("path", UiValue.Of("x")) }),
                ("addArg", new[] { ("path", UiValue.ListOf(new[] { UiValue.ObjectOf(("index", UiValue.Of(-1)), ("type", UiValue.Of("key"))) })) }),
                ("callFunction", new[] { ("indices", UiValue.ListOf(new[] { UiValue.Of(99), UiValue.Of("a") })) }),
                ("callFunction", new[] { ("indices", UiValue.Of(1)) }),
                ("resumeTask", new[] { ("index", UiValue.Of("x")) }),
                ("resumeTask", new[] { ("index", UiValue.Of(40)) }),
                ("killTask", new[] { ("is_sleep", UiValue.Of(1)), ("index", UiValue.Of(500)) }),
                ("vvReturnValue", new[] { ("entryIndex", UiValue.Of(99)), ("indices", UiValue.ListOf(new UiValue[0])) }),
                ("vvReturnValue", new[] { ("entryIndex", UiValue.Of(1)), ("indices", UiValue.ListOf(new[] { UiValue.ObjectOf(("index", UiValue.Of(9)), ("type", UiValue.Of("bogus"))) })) }),
                ("vvGlobal", new[] { ("indices", UiValue.ListOf(new[] { UiValue.ObjectOf(("index", UiValue.Of(1)), ("type", UiValue.Of("value"))) })) }),
                ("nextPage", new (string, UiValue)[0]),
                ("previousPage", new (string, UiValue)[0]),
                ("bogusAction", new (string, UiValue)[0]),
            })
            {
                Act(w, dbg, Window(dbg, "LuaEditor"), action, pairs);
            }
            Assert.Equal(1, In(w, () => (int)SSlua.states.len));
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
            // a name is bounded
            Act(w, dbg, Window(dbg, "LuaEditor"), "newState", ("name", UiValue.Of(new string('x', 500))));
            Assert.True(In(w, () => ((datum_lua_state)SSlua.states[2f]).display_name.ToString().Length <= datum_lua_editor.MAX_STATE_NAME_LENGTH));
        }
    }

    [Fact]
    public void A_script_that_allocates_too_much_fails_alone()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            DmList result = Script(w, dbg, state, "local s = string.rep('x', 512 * 1024 * 1024); return #s");
            Assert.Equal("error", Status(result));
            Assert.Contains("memory", Message(w, result), StringComparison.OrdinalIgnoreCase);
            Ok(w, Script(w, dbg, state, "return #string.rep('x', 1000)"));
            // a table that grows until the state's limit does too
            result = Script(w, dbg, state, "local t = {} for i = 1, 100000000 do t[i] = {i} end");
            Assert.Equal("error", Status(result));
            Ok(w, Script(w, dbg, state, "return 1"));
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
        }
    }

    [Fact]
    public void The_list_module_print_loadstring_and_require_work_and_require_reads_only_the_library()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            DmList result = Script(w, dbg, state, "local l = list.from_table({'a', 'b', 'c', 'd'}); list.remove(l, 'b'); list.insert(l, 1, 'z'); local c = list.copy(l, 2, 4); return list.join(l, ','), #c, list.find(l, 'd'), list.to_table(l)[1]");
            Ok(w, result);
            Assert.Equal("z,a,c,d", First(w, result));
            Assert.Equal(2f, In(w, () => (float)(result["return_values"] as DmList)[2]));
            Assert.Equal(4f, In(w, () => (float)(result["return_values"] as DmList)[3]));

            // an assoc list: pairs come back as table fields
            result = Script(w, dbg, state, "local l = list.from_table({apple = 1, pear = 2}); local t = list.to_table(l); return t.apple, t.pear, #l");
            Ok(w, result);
            Assert.Equal(1f, First(w, result));

            // print goes to the log, loadstring compiles and reports a syntax error as nil and a message
            result = Script(w, dbg, state, "print('hello', 42); local f = loadstring('return 6 * 7'); local g, e = loadstring('return +'); return f(), g, type(e)");
            Ok(w, result);
            Assert.Equal(42f, First(w, result));
            Assert.True(In(w, () => Dm.each_cast<DmList>(state.log).Any(e => Dm.eq(e["status"], "print") && Dm.str(e["message"]) == "hello\t42")), "the print is in the log");

            // require reads the library's modules only: no path, no file of the disk or of the world
            foreach (string module in new[] { "../../config/admins", "config/admins", "C:/Windows/win", "nonexistent", "SS13/../state", "" })
            {
                result = Script(w, dbg, state, "return require('" + module + "')");
                Assert.Equal("error", Status(result));
            }
            Ok(w, Script(w, dbg, state, "return require('timer') ~= nil"));
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
        }
    }

    [Fact]
    public void Forged_typepaths_and_names_given_to_dm_new_and_the_proc_tables_are_refused()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            int mobs = In(w, () => (int)GLOB.mob_list.len);
            foreach (string code in new[]
            {
                "return dm.new('/client')",
                "return dm.new('/world')",
                "return dm.new('/list')",
                "return dm.new('/datum/../../x')",
                "return dm.new('not a path')",
                "return dm.new(5)",
                "return dm.new('/mob/proccall_handler/../../..')",
                "return dm.global_procs.qdel(dm.world)",
                "return dm.global_procs[1]()",
                "return dm.usr[5]",
                "return dm.usr.vars",
            })
            {
                DmList result = Script(w, dbg, state, code);
                Assert.True(Status(result) == "error" || First(w, result) == null, code + " -> " + Status(result));
            }
            Assert.Equal(mobs, In(w, () => (int)GLOB.mob_list.len));
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
        }
    }

    [Fact]
    public void A_flood_of_prints_is_kept_within_a_budget_and_the_world_goes_on()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            Do(w, () => DreamLuau.set_execution_limit_millis(400));
            DmList result = Script(w, dbg, state, "for i = 1, 5000 do print('flood ' .. i) end");
            w.Run(2 * Second);
            Assert.True(In(w, () => state.log.len) <= datum_lua_state.MAX_LOG_ENTRIES);
            Assert.True(In(w, () => Dm.each_cast<DmList>(state.log).Count(e => Dm.eq(e["status"], "print"))) <= datum_lua_state.MAX_PRINTS_PER_TICK * 3, "the prints of a tick are limited");
            Ok(w, Script(w, dbg, state, "return 1"));
        }
    }

    [Fact]
    public void A_script_that_times_out_inside_a_nested_script_leaves_the_process_and_the_state_alive()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            Do(w, () => DreamLuau.set_execution_limit_millis(250));
            // the inner script never ends inside a metamethod, so only an error raised inside the VM stops it; its result comes back to the
            // outer script as values the host pushes (the collector runs while it does)
            foreach (string code in new[]
            {
                "local SS13 = require('SS13'); local r = SS13.state:load_script(\"setmetatable({}, {__index=function() while true do local t = {} end end}).a\"); return r",
                "local SS13 = require('SS13'); local r = SS13.state:load_script(\"setmetatable({}, {__index=function() while true do local t = {} end end}).a\"); local s = {} for i = 1, 200 do s[i] = tostring(r) .. i end return s",
            })
            {
                DmList result = Script(w, dbg, state, code);
                // the outer script may end before its next safepoint (finished) or be cut at it (error): either way the call returned
                Assert.True(Status(result) is "finished" or "error", Status(result) + ": " + w.Err);
                Do(w, () => DreamLuau.set_execution_limit_millis(0));
                Ok(w, Script(w, dbg, state, "return 1"));
                Do(w, () => DreamLuau.set_execution_limit_millis(250));
            }
            Assert.Equal(1, OpenStatesOf(w));
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
        }
    }

    [Fact]
    public void A_task_a_script_resumed_itself_is_not_reset_or_resumed_by_the_host()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            // task 1 yields, a second script resumes its thread by hand, and the thread kills its own (running) task meanwhile
            Assert.Equal("yield", Status(Script(w, dbg, state, "local SS13 = require('SS13'); co = coroutine.running(); coroutine.yield(); dm.global_vars.SSlua:kill_task(SS13.state, 0, 1); survived = 'yes'")));
            Ok(w, Script(w, dbg, state, "return coroutine.resume(co)"));
            DmList result = Script(w, dbg, state, "return survived");
            Ok(w, result);
            Assert.Equal("yes", In(w, () => (result["return_values"] as DmList)[1] as string));

            // a task the script finished by hand is not waiting any more: resuming it is an error, not a crash
            Assert.Equal("yield", Status(Script(w, dbg, state, "co2 = coroutine.running(); coroutine.yield()")));
            Ok(w, Script(w, dbg, state, "return coroutine.resume(co2)"));
            Do(w, () => state.resume(1));
            Do(w, () => state.kill_task(0, 1));
            Ok(w, Script(w, dbg, state, "return 1"));
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
        }
    }

    [Fact]
    public void What_the_host_pushes_counts_against_the_memory_limit()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            DmList result = Script(w, dbg, state, "local t = {} for i = 1, 5000 do t[i] = i end local l = list.from_table(t) local keep = {} for i = 1, 100000 do keep[i] = list.to_table(l) end return #keep");
            Assert.Equal("error", Status(result));
            Assert.Contains("memory", Message(w, result), StringComparison.OrdinalIgnoreCase);
            // the same for the strings a proc hands back
            result = Script(w, dbg, state, "local keep = {} for i = 1, 100000 do keep[i] = list.join(list.from_table({string.rep('x', 100000), 'y'}), ',') end return #keep");
            Assert.Equal("error", Status(result));
            Ok(w, Script(w, dbg, state, "return 1"));
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
        }
    }

    [Fact]
    public void Only_the_Lua_types_open_their_port_procs_to_a_call_by_name()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            datum_lua_state state = NewState(w, dbg);
            Assert.True(In(w, () => AdminProcs.Exists(state, "load_script")));
            Assert.True(In(w, () => AdminProcs.Exists(SSlua, "kill_task")));
            Assert.False(In(w, () => AdminProcs.Exists(state, "dm_init_vars")));
            Assert.False(In(w, () => AdminProcs.Exists(state, "GetType")));
            // a port type that is no Lua type: its [DmCallable] method is no proc an admin can name
            object pile = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(obj_effect_decal_cleanable_powder_pile));
            Assert.False(In(w, () => AdminProcs.Exists(pile, "update_pile")));
            Assert.False(In(w, () => AdminProcs.HasCall(pile, "update_pile")));
        }
    }

    [Fact]
    public void The_editor_log_page_stays_on_the_first_page_when_the_log_is_empty()
    {
        var (w, boss, dbg, _, _) = Start();
        using (w)
        {
            Verb(w, dbg, "lua_editor");
            UiWindowState editor = Window(dbg, "LuaEditor");
            Act(w, dbg, editor, "newState", ("name", UiValue.Of("pages")));
            Act(w, dbg, Window(dbg, "LuaEditor"), "nukeLog");
            Act(w, dbg, Window(dbg, "LuaEditor"), "nextPage");
            Assert.Equal(0, Window(dbg, "LuaEditor").Merged.Get("page").Number);
            Assert.True(Runtimes(w) == 0, w.Err.ToString());
        }
    }
}
