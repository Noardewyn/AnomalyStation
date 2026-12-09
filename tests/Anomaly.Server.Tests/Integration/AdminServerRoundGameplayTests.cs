using System.IO;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's server and round admin tools (the Game Panel, the server verbs, Manage Job Slots, the Lag Switches, Ghost Pool Protection, the panic
/// bunker, the sound verbs and Show Manifest) as admins run them on a real server through the console's admin-verb command, their windows'
/// acts and the links of their pages. Nothing here may stop or reboot the test process: Reboot World is only given a long delay, and the
/// round end is delayed before a round is ended.
/// </summary>
public sealed class AdminServerRoundGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminround-" + Guid.NewGuid().ToString("N"));

    public AdminServerRoundGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Funner
            Include = FUN
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nFun = Funner\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config(bool lobby = false) => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = lobby,
    };

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.LastOrDefault(v => v.Interface == @interface);

    private static IEnumerable<UiWindowState> Opened(RealHeadlessWorld.Player p) => p.Session.Replica.UiWindows.Values.Where(v => v.Interface != "EscapeMenu");

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static UiValue Text(string text) => UiValue.Of(text);

    private static UiValue Params(params (string Key, UiValue Value)[] pairs) => UiValue.ObjectOf(pairs);

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, Params(pairs)), action);
        w.Run(Second / 2);
    }

    // answers the player's open prompt window with its entry
    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.NotNull(window);
        Act(w, p, window, "submit", ("entry", entry));
    }

    private static void Choose(RealHeadlessWorld w, RealHeadlessWorld.Player p, string choice)
    {
        UiWindowState window = Window(p, "AlertModal");
        Assert.NotNull(window);
        Act(w, p, window, "choose", ("choice", Text(choice)));
    }

    private static void Verb(RealHeadlessWorld w, RealHeadlessWorld.Player p, string line)
    {
        p.Session.DevCommand("admin-verb " + line);
        w.Run(Second / 2);
    }

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    private static int HeardCount(List<ServerText> chat, string text) => chat.Count(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    // the HTML of the player's last browse() page
    private static string Page(RealHeadlessWorld.Player p)
    {
        UiWindowState window = Window(p, Limits.BrowseUiInterface);
        Assert.NotNull(window);
        return string.Concat(window.Merged.Get("html").Items.Select(i => i.Text));
    }

    // the href of a page link whose query has the given part, as the client sends it back
    private static string Href(string html, string part)
    {
        Match m = Regex.Match(html, "href='(byond://[^']*" + Regex.Escape(part) + "[^']*)'", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal) : null;
    }

    private static void Click(RealHeadlessWorld w, RealHeadlessWorld.Player p, string part)
    {
        string href = Href(Page(p), part);
        Assert.NotNull(href);
        Assert.True(p.Session.Topic(href));
        w.Run(Second / 2);
    }

    private static object Entry(RealHeadlessWorld w, Type entry) => In(w, () => config.Get(entry));

    private static bool Flag(RealHeadlessWorld w, Type entry) => Dm.truthy(Entry(w, entry));

    private static bool GhostCanMove(RealHeadlessWorld w, long ghostId) =>
        In(w, () => LocomotionSeam.TryGetState(w.World, ghostId, out _, out MotionParams parameters) ? parameters.CanMove : throw new InvalidOperationException("the ghost is no capsule"));

    private static datum_job Job(RealHeadlessWorld w, string title) => In(w, () => Dm.each_cast<datum_job>(SSjob.joinable_occupations).First(j => j.title == title));

    [Fact]
    public void Each_verb_is_refused_without_its_right_and_the_moderator_keeps_the_ones_of_her_rank()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player fun = w.Join("Fun");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> modChat = Listen(mod);
        List<ServerText> funChat = Listen(fun);
        w.Run(4 * Second);

        // R_SERVER and R_SOUND verbs against a moderator (R_ADMIN)
        string[] refusedToMod =
        {
            "restart", "cancel_reboot", "end_round", "start_now", "delay_round_end", "delay", "toggle_enter", "toggle_ai", "toggle_respawn",
            "toggle_random_events", "toggle_guests", "panic_bunker", "toggle_interviews", "play_sound", "play_local_sound", "play_direct_mob_sound",
        };
        // R_ADMIN verbs against a fun admin (R_FUN) and a player
        string[] refusedToFun =
        {
            "game_panel", "manage_job_slots", "lag_switch_panel", "ghost_pool_protection", "show_manifest", "toggle_ooc", "toggle_ooc_dead", "toggle_vote_dead",
        };
        bool ai = Flag(w, typeof(datum_config_entry_flag_allow_ai));
        bool guests = Flag(w, typeof(datum_config_entry_flag_guest_ban));
        bool events = Flag(w, typeof(datum_config_entry_flag_allow_random_events));
        object respawn = Entry(w, typeof(datum_config_entry_flag_allow_respawn));
        bool ooc = In(w, () => Dm.truthy(GLOB.ooc_allowed));
        float ghostRoles = In(w, () => GLOB.ghost_role_flags);

        foreach (string verb in refusedToMod)
            Verb(w, mod, verb);
        foreach (string verb in refusedToFun.Concat(refusedToMod))
            Verb(w, fun, verb);
        foreach (string verb in refusedToFun.Concat(refusedToMod))
            Verb(w, pleb, verb);
        w.Run(Second);

        Assert.Equal(refusedToMod.Length, HeardCount(modChat, "You lack the permissions"));
        Assert.Equal(refusedToFun.Length + refusedToMod.Length, HeardCount(funChat, "You lack the permissions")); // a fun admin (R_FUN) has none of them
        Assert.Empty(Opened(mod));
        Assert.Empty(Opened(pleb));
        Assert.Equal(ai, Flag(w, typeof(datum_config_entry_flag_allow_ai)));
        Assert.Equal(guests, Flag(w, typeof(datum_config_entry_flag_guest_ban)));
        Assert.Equal(events, Flag(w, typeof(datum_config_entry_flag_allow_random_events)));
        Assert.Equal(respawn, Entry(w, typeof(datum_config_entry_flag_allow_respawn)));
        Assert.Equal(ghostRoles, In(w, () => GLOB.ghost_role_flags));
        Assert.Equal(ooc, In(w, () => Dm.truthy(GLOB.ooc_allowed)));

        // the moderator's own: Toggle OOC (R_ADMIN) works for her
        Verb(w, mod, "toggle_ooc");
        Assert.Equal(!ooc, In(w, () => Dm.truthy(GLOB.ooc_allowed)));
        Verb(w, mod, "toggle_ooc");
        Assert.Equal(ooc, In(w, () => Dm.truthy(GLOB.ooc_allowed)));
    }

    [Fact]
    public void The_game_panel_opens_and_its_links_open_the_spawn_panel_and_duplicate_the_marked_datum_for_those_with_the_right()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        w.Run(4 * Second);

        Verb(w, boss, "game_panel");
        string page = Page(boss);
        Assert.Contains("Dynamic Panel", page);
        Assert.Contains("Spawn Panel", page);
        Assert.DoesNotContain("Duplicate Marked Datum", page);

        // an atom marked by the admin adds the link
        turf here = In(w, () => get_turf(w.MobOf(boss)));
        var horn = In(w, () => Dm.@new<obj_item_bikehorn>(here));
        Do(w, () => ((client)GLOB.directory["boss"]).holder.marked_datum = horn);
        Verb(w, boss, "game_panel");
        Assert.Contains("Duplicate Marked Datum", Page(boss));

        Click(w, boss, "spawn_panel=1");
        Assert.NotNull(Window(boss, "SpawnPanel"));
        Click(w, boss, "gamemode_panel=1");
        Assert.NotNull(Window(boss, "DynamicAdmin"));
        int horns = In(w, () => Dm.each<obj_item_bikehorn>(here.contents).Count());
        Click(w, boss, "dupe_marked_datum=1");
        Assert.Equal(horns + 1, In(w, () => Dm.each<obj_item_bikehorn>(here.contents).Count()));

        // a moderator (R_ADMIN, no R_SPAWN) sees the panel and its Dynamic Panel, but neither the Spawn Panel nor the copy
        Do(w, () => ((client)GLOB.directory["mod"]).holder.marked_datum = horn);
        Verb(w, mod, "game_panel");
        Assert.Contains("Spawn Panel", Page(mod));
        Click(w, mod, "spawn_panel=1");
        Assert.Null(Window(mod, "SpawnPanel"));
        Click(w, mod, "dupe_marked_datum=1");
        Assert.Equal(horns + 1, In(w, () => Dm.each<obj_item_bikehorn>(here.contents).Count()));
        Click(w, mod, "gamemode_panel=1");
        Assert.NotNull(Window(mod, "DynamicAdmin"));

        // after the admin deadmins her page's links do nothing
        string spawnLink = Href(Page(boss), "spawn_panel=1");
        Verb(w, boss, "deadmin");
        w.Run(Second);
        foreach (var window in Opened(boss).Where(v => v.Interface == "SpawnPanel").ToList())
            boss.Session.UiClose(window.Window);
        w.Run(Second);
        boss.Session.Topic(spawnLink);
        w.Run(Second);
        Assert.Null(Window(boss, "SpawnPanel"));
    }

    [Fact]
    public void The_toggles_flip_their_configs_and_the_effects_show()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> bossChat = Listen(boss);
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);

        // random events, AI and guests flip the flags
        bool events = Flag(w, typeof(datum_config_entry_flag_allow_random_events));
        Verb(w, boss, "toggle_random_events");
        Assert.Equal(!events, Flag(w, typeof(datum_config_entry_flag_allow_random_events)));
        Assert.True(Heard(bossChat, events ? "disabled random events" : "enabled random events"));
        Verb(w, boss, "toggle_random_events");
        Assert.Equal(events, Flag(w, typeof(datum_config_entry_flag_allow_random_events)));

        bool ai = Flag(w, typeof(datum_config_entry_flag_allow_ai));
        Verb(w, boss, "toggle_ai");
        Assert.Equal(!ai, Flag(w, typeof(datum_config_entry_flag_allow_ai)));
        Assert.True(Heard(plebChat, ai ? "The AI job is no longer chooseable." : "The AI job is chooseable now."));
        Verb(w, boss, "toggle_ai");
        Assert.Equal(ai, Flag(w, typeof(datum_config_entry_flag_allow_ai)));

        bool guests = Flag(w, typeof(datum_config_entry_flag_guest_ban));
        Verb(w, boss, "toggle_guests");
        Assert.Equal(!guests, Flag(w, typeof(datum_config_entry_flag_guest_ban)));
        Assert.True(Heard(plebChat, guests ? "Guests may now enter the game." : "Guests may no longer enter the game."));
        Verb(w, boss, "toggle_guests");

        // respawn goes through its three states and back
        Do(w, () => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_allow_respawn), RESPAWN_FLAG_DISABLED)));
        string[] heard = { "You may now respawn.", "You may now respawn as a different character.", "You may no longer respawn." };
        float[] states = { RESPAWN_FLAG_FREE, RESPAWN_FLAG_NEW_CHARACTER, RESPAWN_FLAG_DISABLED };
        for (int i = 0; i < 3; i++)
        {
            Verb(w, boss, "toggle_respawn");
            Assert.Equal(states[i], Dm.num(Entry(w, typeof(datum_config_entry_flag_allow_respawn))));
            Assert.True(Heard(plebChat, heard[i]), heard[i]);
        }

        // OOC: with it off a player cannot talk OOC, the admin can; back on it reaches the others
        Assert.True(In(w, () => Dm.truthy(GLOB.ooc_allowed)));
        Verb(w, mod, "toggle_ooc");
        Assert.False(In(w, () => Dm.truthy(GLOB.ooc_allowed)));
        Assert.True(Heard(plebChat, "The OOC channel has been globally disabled."));
        pleb.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Ooc, "anyone out there", false));
        w.Run(Second);
        Assert.True(Heard(plebChat, "OOC is globally muted."));
        Assert.False(Heard(bossChat, "anyone out there"));
        boss.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Ooc, "admin speaking", false));
        w.Run(Second);
        Assert.True(Heard(plebChat, "admin speaking"));
        Verb(w, mod, "toggle_ooc");
        Assert.True(In(w, () => Dm.truthy(GLOB.ooc_allowed)));
        pleb.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Ooc, "now I can", false));
        w.Run(Second);
        Assert.True(Heard(bossChat, "now I can"));

        // dead OOC
        Assert.True(In(w, () => Dm.truthy(GLOB.dooc_allowed)));
        Verb(w, mod, "toggle_ooc_dead");
        Assert.False(In(w, () => Dm.truthy(GLOB.dooc_allowed)));
        Verb(w, mod, "toggle_ooc_dead");
        Assert.True(In(w, () => Dm.truthy(GLOB.dooc_allowed)));

        // dead vote
        bool noDeadVote = Flag(w, typeof(datum_config_entry_flag_no_dead_vote));
        Verb(w, mod, "toggle_vote_dead");
        Assert.Equal(!noDeadVote, Flag(w, typeof(datum_config_entry_flag_no_dead_vote)));
    }

    [Fact]
    public void Delay_Pre_Game_and_Start_Now_change_the_ticker_in_the_lobby()
    {
        using var w = new RealHeadlessWorld(config: Config(lobby: true), strict: false);
        for (int i = 0; i < 10 * Second && In(w, () => SSticker.current_state) < GAME_STATE_PREGAME; i++)
            w.Run(1);
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> plebChat = Listen(pleb);
        var plebSounds = new List<SoundEvent>();
        pleb.Session.Replica.SoundsReceived += e => plebSounds.AddRange(e);
        w.Run(2 * Second);
        Assert.Equal((float)GAME_STATE_PREGAME, In(w, () => SSticker.current_state));
        Assert.False(In(w, () => Dm.truthy(SSticker.start_immediately)));

        Verb(w, boss, "delay");
        Submit(w, boss, "NumberInputModal", UiValue.Of(90));
        Assert.InRange(In(w, () => Dm.num(SSticker.GetTimeLeft())), 800f, 900f); // the ticker counts it down
        Assert.True(Heard(plebChat, "The game will start in"));
        Assert.Contains(plebSounds, e => e.File == "sound/announcer/default/attention.ogg");
        Verb(w, boss, "delay");
        Submit(w, boss, "NumberInputModal", UiValue.Of(-1));
        Assert.True(In(w, () => Dm.num(SSticker.GetTimeLeft())) < 0);
        Assert.True(Heard(plebChat, "The game start has been delayed."));

        // Start Now (it asks unless the admin is on the host's own machine) starts the round at the ticker's next fire; asked again before
        // then it cancels, with three minutes on the clock
        Do(w, () => SSticker.start_immediately = 1f);
        Verb(w, boss, "start_now");
        Assert.False(In(w, () => Dm.truthy(SSticker.start_immediately)));
        Assert.InRange(In(w, () => Dm.num(SSticker.GetTimeLeft())), 1700f, 1800f);
        Assert.True(Heard(plebChat, "The game will start in 3 minutes."));
    }

    [Fact]
    public void The_round_end_verbs_delay_the_end_and_cancel_the_reboot()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> bossChat = Listen(boss);
        w.Run(4 * Second);

        // Start Now refuses once the game has started, leaving the start flag as it was
        bool startImmediately = In(w, () => Dm.truthy(SSticker.start_immediately));
        Verb(w, boss, "start_now");
        Assert.Null(Window(boss, "AlertModal"));
        Assert.True(Heard(bossChat, "The game has already started!"));
        Assert.Equal(startImmediately, In(w, () => Dm.truthy(SSticker.start_immediately)));

        // Delay Round End asks for a reason; a second delay is refused with it
        Verb(w, boss, "delay_round_end");
        Submit(w, boss, "TextInputModal", Text("Waiting for the clown"));
        Assert.True(In(w, () => Dm.truthy(SSticker.delay_end) && SSticker.admin_delay_notice == "Waiting for the clown"));
        Verb(w, boss, "delay_round_end");
        Assert.Contains("Waiting for the clown", Window(boss, "AlertModal").Merged.Get("message").Text);
        Choose(w, boss, "Ok");

        // Reboot World with a long delay sets the reboot timer and Cancel Reboot takes it away; it never reaches the host's reboot
        Verb(w, boss, "restart");
        Choose(w, boss, "Yes"); // an admin delayed the round end: "Are you sure?"
        Submit(w, boss, "ListInputWindow", Text("Regular Restart (with delay)"));
        Submit(w, boss, "NumberInputModal", UiValue.Of(600));
        if (Window(boss, "AlertModal") is { } live)
            Act(w, boss, live, "choose", ("choice", Text("Restart")));
        w.Run(Second);
        Assert.NotNull(In(w, () => SSticker.reboot_timer));
        Assert.True(In(w, () => !Dm.truthy(DmWorldState.Of(w.World).RebootRequested)));
        Verb(w, boss, "cancel_reboot");
        Assert.Null(In(w, () => SSticker.reboot_timer));

        // End Round: cancelled it changes nothing; confirmed it forces the end (the round end is delayed, so it does not reboot)
        Verb(w, boss, "end_round");
        Choose(w, boss, "Cancel");
        Assert.Equal(0f, In(w, () => SSticker.force_ending));
        Verb(w, boss, "end_round");
        Choose(w, boss, "Yes");
        Assert.Equal((float)FORCE_END_ROUND, In(w, () => SSticker.force_ending));
        Assert.False(In(w, () => Dm.truthy(DmWorldState.Of(w.World).RebootRequested)));
        Do(w, () => SSticker.force_ending = 0);
    }

    [Fact]
    public void Manage_Job_Slots_changes_a_jobs_slots_and_a_forged_link_or_a_deadmin_changes_nothing()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        w.Run(4 * Second);
        datum_job clown = Job(w, JOB_CLOWN);

        Verb(w, boss, "manage_job_slots");
        string page = Page(boss);
        Assert.Contains("Clown", page);
        float total = In(w, () => clown.total_positions);
        Assert.True(total >= 0, "a limited job");

        Click(w, boss, "addjobslot=Clown");
        Assert.Equal(total + 1, In(w, () => clown.total_positions));
        Click(w, boss, "removejobslot=Clown");
        Assert.Equal(total, In(w, () => clown.total_positions));
        Click(w, boss, "customjobslot=Clown");
        Submit(w, boss, "NumberInputModal", UiValue.Of(7));
        Assert.Equal(7f, In(w, () => clown.total_positions));
        Click(w, boss, "unlimitjobslot=Clown");
        Assert.Equal(-1f, In(w, () => clown.total_positions));
        Assert.Contains("(unlimited)", Page(boss));
        Click(w, boss, "limitjobslot=Clown");
        Assert.Equal(In(w, () => clown.current_positions), In(w, () => clown.total_positions));
        // Remove is only offered when a slot is free, and refused when none is
        Assert.DoesNotContain("removejobslot=Clown", Page(boss));

        // a moderator (R_ADMIN) may; a link for a job that is not there changes nothing
        Verb(w, mod, "manage_job_slots");
        Click(w, mod, "addjobslot=Clown");
        Assert.Equal(In(w, () => clown.current_positions) + 1, In(w, () => clown.total_positions));
        float[] slots = In(w, () => Dm.each_cast<datum_job>(SSjob.joinable_occupations).Select(j => j.total_positions).ToArray());
        string forged = Href(Page(mod), "addjobslot=Clown").Replace("addjobslot=Clown", "addjobslot=No%20Such%20Job", StringComparison.Ordinal);
        mod.Session.Topic(forged);
        w.Run(Second);
        Assert.Equal(slots, In(w, () => Dm.each_cast<datum_job>(SSjob.joinable_occupations).Select(j => j.total_positions).ToArray()));

        // the lag switch's lock on entering shows on the page
        Do(w, () => SSlag_switch.set_measure(DISABLE_NON_OBSJOBS, Dm.TRUE));
        Verb(w, boss, "manage_job_slots");
        Assert.Contains("Only Observers may join!", Page(boss));
        Do(w, () => SSlag_switch.set_measure(DISABLE_NON_OBSJOBS, Dm.FALSE));

        // after a deadmin the page's links do nothing
        string add = Href(Page(boss), "addjobslot=Clown");
        float before = In(w, () => clown.total_positions);
        Verb(w, boss, "deadmin");
        w.Run(Second);
        boss.Session.Topic(add);
        w.Run(Second);
        Assert.Equal(before, In(w, () => clown.total_positions));
    }

    [Fact]
    public void The_lag_switches_change_what_players_can_do_and_their_links_need_the_right()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        RealHeadlessWorld.Player fun = w.Join("Fun");
        List<ServerText> plebChat = Listen(pleb);
        List<ServerText> bossChat = Listen(boss);
        w.Run(4 * Second);
        Assert.True(In(w, () => SSlag_switch != null && Dm.truthy(SSlag_switch.initialized)));

        Verb(w, boss, "lag_switch_panel");
        Assert.Contains("Lag (Reduction) Switches", Page(boss));

        // Toggle Entering (R_SERVER) flips the late joining lock; the late join window's data and its text on the page show it
        Assert.False(In(w, () => lag_switch_measure(DISABLE_NON_OBSJOBS)));
        Verb(w, boss, "toggle_enter");
        Assert.True(In(w, () => lag_switch_measure(DISABLE_NON_OBSJOBS)));
        Assert.True(Heard(bossChat, "new player game entering OFF"));
        Assert.True(In(w, () =>
        {
            var newPlayer = Dm.@new<mob_dead_new_player>();
            var data = (DmList)Waiting.NoSleep(GLOB.latejoin_menu.ui_data(newPlayer));
            return Dm.truthy(data["disable_jobs_for_non_observers"]);
        }));
        Verb(w, boss, "toggle_enter");
        Assert.False(In(w, () => lag_switch_measure(DISABLE_NON_OBSJOBS)));

        // the page's links: one measure, then all of them
        Verb(w, boss, "lag_switch_panel");
        Click(w, boss, "change_lag_switch=" + SLOWMODE_SAY);
        Assert.True(In(w, () => lag_switch_measure(SLOWMODE_SAY)));
        Assert.Contains("Slowmode for IC/dead chat has been enabled", string.Join("", plebChat.Select(t => t.Html)));
        Assert.Contains("change_lag_switch=" + SLOWMODE_SAY, Page(boss)); // the panel is shown again
        Click(w, boss, "change_lag_switch=ALL_ON");
        Assert.True(In(w, () => Enumerable.Range(1, MEASURES_AMOUNT).All(i => lag_switch_measure(i))));
        Click(w, boss, "change_lag_switch=ALL_OFF");
        Assert.True(In(w, () => Enumerable.Range(1, MEASURES_AMOUNT).All(i => !lag_switch_measure(i))));

        // slowmode: the second line said within the cooldown is not sent
        Click(w, boss, "change_lag_switch=" + SLOWMODE_SAY);
        pleb.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, "first words", false));
        w.Run(Second / 2);
        pleb.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, "second words", false));
        w.Run(Second);
        Assert.True(Heard(plebChat, "First words</span>"));
        Assert.False(Heard(plebChat, "Second words</span>"));
        Assert.True(Heard(plebChat, "Message not sent due to slowmode"));
        Click(w, boss, "change_lag_switch=" + SLOWMODE_SAY);

        // the options: the cooldown asks for a number
        Click(w, boss, "change_lag_switch_option=SLOWCOOL");
        Submit(w, boss, "NumberInputModal", UiValue.Of(12));
        Assert.Equal(120f, In(w, () => SSlag_switch.slowmode_cooldown));
        Click(w, boss, "change_lag_switch_option=NUM");
        Submit(w, boss, "NumberInputModal", UiValue.Of(55));
        Assert.Equal(55f, In(w, () => SSlag_switch.trigger_pop));
        bool auto = In(w, () => Dm.truthy(SSlag_switch.auto_switch));
        Click(w, boss, "change_lag_switch_option=TOGGLE_AUTO");
        Assert.Equal(!auto, In(w, () => Dm.truthy(SSlag_switch.auto_switch)));

        // the dead keyloop measure stops a player's ghost flying, and lifting it lets the ghost fly again
        mob_living plebBody = w.MobOf(pleb);
        long ghostId = In(w, () => (plebBody.ghostize(Dm.TRUE) as mob).dm_id);
        w.Run(Second / 2);
        Click(w, boss, "change_lag_switch=" + DISABLE_DEAD_KEYLOOP);
        Assert.True(In(w, () => lag_switch_measure(DISABLE_DEAD_KEYLOOP)));
        w.Run(Second / 2);
        Assert.False(GhostCanMove(w, ghostId), "the ghost flies with freelook off");
        Click(w, boss, "change_lag_switch=" + DISABLE_DEAD_KEYLOOP);
        w.Run(Second / 2);
        Assert.True(GhostCanMove(w, ghostId), "the ghost stays still with freelook back on");

        // a moderator (R_ADMIN) uses the page; a fun admin or a deadminned admin does not
        Verb(w, mod, "lag_switch_panel");
        Click(w, mod, "change_lag_switch=" + DISABLE_FOOTSTEPS);
        Assert.True(In(w, () => lag_switch_measure(DISABLE_FOOTSTEPS)));
        string footsteps = Href(Page(boss), "change_lag_switch=" + DISABLE_FOOTSTEPS);
        fun.Session.Topic(footsteps);
        w.Run(Second);
        Assert.True(In(w, () => lag_switch_measure(DISABLE_FOOTSTEPS)), "the fun admin's click changed nothing");
        Verb(w, boss, "deadmin");
        w.Run(Second);
        boss.Session.Topic(footsteps);
        w.Run(Second);
        Assert.True(In(w, () => lag_switch_measure(DISABLE_FOOTSTEPS)), "the deadminned admin's click changed nothing");
    }

    [Fact]
    public void Ghost_pool_protection_changes_the_ghost_role_flags_and_a_deadminned_admins_window_does_nothing()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player mod = w.Join("Mod");
        List<ServerText> modChat = Listen(mod);
        w.Run(4 * Second);
        Assert.Equal((float)ALL, In(w, () => GLOB.ghost_role_flags));

        Verb(w, mod, "ghost_pool_protection");
        UiWindowState window = Window(mod, "GhostPoolProtection");
        Assert.NotNull(window);
        Assert.True(window.Merged.Get("spawners").Truthy);
        Act(w, mod, window, "toggle_spawners");
        Act(w, mod, window, "toggle_silicons");
        Assert.False(Window(mod, "GhostPoolProtection").Merged.Get("spawners").Truthy);
        Assert.Equal((float)ALL, In(w, () => GLOB.ghost_role_flags)); // nothing applies until Apply Changes
        Act(w, mod, window, "apply_settings");
        Assert.Equal((float)(ALL & ~GHOSTROLE_SPAWNER & ~GHOSTROLE_SILICONS), In(w, () => GLOB.ghost_role_flags));
        Assert.True(Heard(modChat, "Settings Applied!"));
        Act(w, mod, window, "no_roles");
        Act(w, mod, window, "apply_settings");
        Assert.Equal(0f, In(w, () => GLOB.ghost_role_flags));
        Act(w, mod, window, "all_roles");
        Act(w, mod, window, "apply_settings");
        Assert.Equal((float)ALL, In(w, () => GLOB.ghost_role_flags));
        Act(w, mod, window, "toggle_minigames");
        Act(w, mod, window, "toggle_station_sentience");
        Act(w, mod, window, "toggle_events_or_midrounds");

        // after the moderator is no admin the window's acts do nothing
        Verb(w, mod, "deadmin");
        w.Run(Second);
        mod.Session.UiAct(window.Window, "no_roles", Params());
        mod.Session.UiAct(window.Window, "apply_settings", Params());
        w.Run(Second);
        Assert.Equal((float)ALL, In(w, () => GLOB.ghost_role_flags));
    }

    [Fact]
    public void The_panic_bunker_verb_works_with_the_hosts_database_and_the_interview_toggle_flips_its_flag()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);

        // the host has a database: the verb asks for the living minutes, the message and the interview system, then turns the bunker on
        Verb(w, boss, "panic_bunker");
        Assert.False(Heard(chat, "The Database is not enabled!"));
        Submit(w, boss, "NumberInputModal", UiValue.Of(30));
        Submit(w, boss, "TextInputModal", Text("Come back when you have played %minutes% minutes"));
        Choose(w, boss, "Disable");
        Assert.True(Flag(w, typeof(datum_config_entry_flag_panic_bunker)));
        Assert.False(Flag(w, typeof(datum_config_entry_flag_panic_bunker_interview)));
        Assert.False(Heard(chat, "The Database is not connected!"));
        Verb(w, boss, "panic_bunker");
        Assert.False(Flag(w, typeof(datum_config_entry_flag_panic_bunker)));

        bool interviews = Flag(w, typeof(datum_config_entry_flag_panic_bunker_interview));
        Verb(w, boss, "toggle_interviews");
        Assert.Equal(!interviews, Flag(w, typeof(datum_config_entry_flag_panic_bunker_interview)));
        Assert.True(Heard(chat, "The panic bunker is not enabled"));
        Verb(w, boss, "toggle_interviews");
        Assert.Equal(interviews, Flag(w, typeof(datum_config_entry_flag_panic_bunker_interview)));
    }

    [Fact]
    public void A_global_sound_reaches_the_players_and_the_picker_takes_only_the_games_own_sounds()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> plebChat = Listen(pleb);
        var plebSounds = new List<SoundEvent>();
        var bossSounds = new List<SoundEvent>();
        pleb.Session.Replica.SoundsReceived += e => plebSounds.AddRange(e);
        boss.Session.Replica.SoundsReceived += e => bossSounds.AddRange(e);
        w.Run(4 * Second);
        const string file = "sound/machines/cryo/cryo_1.ogg";
        Assert.True(In(w, () => is_game_sound(file)), "sounds known: " + In(w, () => Dm.length(SSsounds.all_sounds)));
        Assert.False(In(w, () => is_game_sound("sound/../../etc/passwd")));
        Assert.False(In(w, () => is_game_sound("not a sound")));

        // a path that is no sound: no match, the verb asks for nothing more
        Verb(w, boss, "play_sound");
        Submit(w, boss, "TextInputModal", Text("zzzz-no-such-sound"));
        Assert.Contains("No sound has", Window(boss, "AlertModal").Merged.Get("message").Text);
        Choose(w, boss, "Ok");
        Assert.Null(Window(boss, "NumberInputModal"));

        // a part of a path that matches several sounds offers them in a list
        Verb(w, boss, "play_sound");
        Submit(w, boss, "TextInputModal", Text("machines/cryo/"));
        UiWindowState list = Window(boss, "ListInputWindow");
        Assert.NotNull(list);
        Assert.Contains(list.Merged.Get("items").Items, i => i.Text == file);
        Submit(w, boss, "ListInputWindow", Text(file));
        Submit(w, boss, "NumberInputModal", UiValue.Of(60));
        Choose(w, boss, "Yes");
        Assert.Contains(plebSounds, e => e.File == file);
        Assert.Contains(bossSounds, e => e.File == file);
        Assert.True(Heard(plebChat, "An admin played: " + file));

        // a sound sent only to a mob (the Player Panel's link): the others do not hear it
        plebSounds.Clear();
        bossSounds.Clear();
        string plebRef = In(w, () => Dm.str(REF(w.MobOf(pleb))));
        Do(w, () =>
        {
            client admin = (client)GLOB.directory["boss"];
            DmList href = Dm.params2list($"_src_=holder;{HrefToken(forceGlobal: Dm.TRUE)};playsoundto={plebRef}");
            World.Current.usr = admin.mob;
            Waiting.NoSleep(admin.holder.Topic("?playsoundto", href));
        });
        w.Run(Second);
        Submit(w, boss, "TextInputModal", Text(file));
        Submit(w, boss, "NumberInputModal", UiValue.Of(30));
        Assert.Contains(plebSounds, e => e.File == file);
        Assert.DoesNotContain(bossSounds, e => e.File == file);

        // a sound only the admin hears at her place
        plebSounds.Clear();
        Verb(w, boss, "play_local_sound");
        Submit(w, boss, "TextInputModal", Text(file));
        Submit(w, boss, "NumberInputModal", UiValue.Of(40));
        Assert.Contains(bossSounds, e => e.File == file);
    }

    [Fact]
    public void Show_Manifest_opens_the_crew_manifest_for_an_admin_once_the_round_has_started()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        w.Run(4 * Second);
        bool started = In(w, () => Dm.truthy(SSticker.HasRoundStarted()));
        Verb(w, boss, "show_manifest");
        if (started)
            Assert.NotNull(Window(boss, "CrewManifest"));
        else
            Assert.NotNull(Window(boss, "AlertModal"));
        Verb(w, mod, "show_manifest");
        Assert.True(started ? Window(mod, "CrewManifest") != null : Window(mod, "AlertModal") != null);
    }
}
