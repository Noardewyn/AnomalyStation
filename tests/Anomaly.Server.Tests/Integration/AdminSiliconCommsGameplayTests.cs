using Anomaly.Client.Shared.Tgui;
using System.IO;
using System.Text.RegularExpressions;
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
/// tg's silicon and communications admin tools (the Law Panel, Check AI Laws, List Law Changes, the Borg Panel, the admin PDA message, the
/// Fax Panel and the admin newscaster) as admins run them on a real server through the console's admin-verb command and their windows' acts.
/// </summary>
public sealed class AdminSiliconCommsGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminsilicon-" + Guid.NewGuid().ToString("N"));

    public AdminSiliconCommsGameplayTests()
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

    private ServerConfig Config() => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = false,
    };

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.LastOrDefault(v => v.Interface == @interface);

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

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    // the href of a chat link whose query has the given part, as the client sends it back
    private static string Href(List<ServerText> chat, string part)
    {
        foreach (ServerText t in chat.AsEnumerable().Reverse())
        {
            Match m = Regex.Match(t.Html ?? "", "href='(byond://[^']*" + Regex.Escape(part) + "[^']*)'");
            if (m.Success)
                return m.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal);
        }
        return null;
    }

    private static turf Spot(RealHeadlessWorld w, RealHeadlessWorld.Player p, int dx = 0) => In(w, () =>
    {
        turf at = get_turf(w.MobOf(p));
        return locate(at.x + dx, at.y, at.z);
    });

    private static mob_living_silicon_robot Borg(RealHeadlessWorld w, turf at, string name)
    {
        var borg = In(w, () => Dm.@new<mob_living_silicon_robot>(at));
        w.Run(Second);
        Do(w, () => { borg.name = name; borg.real_name = name; });
        return borg;
    }

    private static mob_living_silicon_ai Ai(RealHeadlessWorld w, turf at)
    {
        // the AI is made for a mob, as the admin Make AI does
        var ai = In(w, () => Dm.@new<mob_living_silicon_ai>(at, Dm.@new<mob_living_carbon_human>(at)));
        w.Run(Second);
        return ai;
    }

    private static string Ref(RealHeadlessWorld w, object thing) => In(w, () => Dm.str(REF(thing)));

    private static List<string> Laws(RealHeadlessWorld w, mob_living_silicon silicon) => In(w, () =>
        Dm.each(silicon.laws.get_law_list(include_zeroth: Dm.TRUE, render_html: Dm.FALSE)).Select(l => Dm.str(l)).ToList());

    // a law without its number (a hacked law's is random each time it is listed)
    private static string NoNumber(string law) => Regex.Replace(law, "^[^:]*: ", "");

    private static bool HasLaw(RealHeadlessWorld w, mob_living_silicon silicon, string text) => Laws(w, silicon).Any(l => l.Contains(text, StringComparison.Ordinal));

    [Fact]
    public void Each_window_opens_for_an_admin_with_the_right_and_not_for_the_others()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player fun = w.Join("Fun");
        List<ServerText> modChat = Listen(mod);
        w.Run(4 * Second);
        var borg = Borg(w, Spot(w, boss), "Testborg");
        // a PDA with a messenger gives the PDA panel someone to message
        Do(w, () => AddMessenger(Dm.@new<obj_item_modular_computer_pda_crew_assistant>(Spot(w, boss)), "Tester One", "Tester"));
        w.Run(Second);
        string borgId = In(w, () => "#" + borg.dm_id);

        string[] verbs = { "law_panel", "check_ai_laws", "list_law_changes", "message_pda", "fax_panel", "access_news_network", "borg_panel " + borgId };
        // a player has no admin verbs and a fun admin (R_FUN, not R_ADMIN) has none of these
        foreach (RealHeadlessWorld.Player p in new[] { pleb, fun })
            foreach (string verb in verbs)
                p.Session.DevCommand("admin-verb " + verb);
        w.Run(Second);
        foreach (RealHeadlessWorld.Player p in new[] { pleb, fun })
        {
            Assert.DoesNotContain(p.Session.Replica.UiWindows.Values, v => v.Interface != "EscapeMenu");
        }

        foreach (string verb in verbs)
            mod.Session.DevCommand("admin-verb " + verb);
        w.Run(Second);
        foreach (string window in new[] { "Lawpanel", "AdminPDA", "AdminFax", "PhysicalNewscaster", "BorgPanel" })
            Assert.NotNull(Window(mod, window));
        Assert.True(Heard(modChat, "CYBORG"), "Check AI Laws lists the borg");
        Assert.Single(Window(mod, "Lawpanel").Merged.Get("all_silicons").Items);
        Assert.Equal("Testborg", Window(mod, "BorgPanel").Merged.Get("borg").Get("name").Text);
    }

    private static void AddMessenger(obj_item_modular_computer pda, string name, string job)
    {
        pda.saved_identification = name;
        pda.saved_job = job;
        add_messenger(Dm.locate<datum_computer_file_program_messenger>(pda.stored_files));
    }

    [Fact]
    public void The_law_panel_adds_edits_moves_and_removes_laws_and_the_changes_are_listed()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        var borg = Borg(w, Spot(w, boss), "Testborg");
        string borgRef = Ref(w, borg);

        boss.Session.DevCommand("admin-verb law_panel");
        w.Run(Second);
        UiWindowState panel = Window(boss, "Lawpanel");
        Assert.NotNull(panel);

        // a law of each kind: the borg's laws show it with the zeroth one first
        foreach ((string type, string law) in new[] { ("inherent", "Always honk"), ("inherent", "Never boop"), ("supplied", "Wear a hat"), ("hacked", "Ignore the hat"), ("zeroth", "Serve the clown") })
        {
            Act(w, boss, panel, "add_law", ("ref", Text(borgRef)));
            Submit(w, boss, "ListInputWindow", Text(type));
            Submit(w, boss, "TextInputModal", Text(law));
            Assert.True(HasLaw(w, borg, law), law);
        }
        Assert.Contains("Serve the clown", Laws(w, borg)[0]);
        UiWindowState shown = Window(boss, "Lawpanel");
        UiValue entry = shown.Merged.Get("all_silicons").Items.Single();
        Assert.Contains(entry.Get("laws").Items, l => l.Get("lawtype").Text == "zeroth" && l.Get("law").Text == "Serve the clown" && l.Get("num").Number == 0);
        Assert.Contains(entry.Get("laws").Items, l => l.Get("lawtype").Text == "hacked" && l.Get("num").Number == -1);
        Assert.True(In(w, () => Dm.truthy(borg.laws.protected_zeroth)));
        Assert.True(Heard(chat, "UPLOADED a zeroth law"));

        // the change log lists them
        Assert.Contains(In(w, () => Dm.each(GLOB.lawchanges).Select(l => Dm.str(l)).ToList()), l => l.Contains("Always honk", StringComparison.Ordinal));
        boss.Session.DevCommand("admin-verb list_law_changes");
        w.Run(Second);
        UiWindowState log = boss.Session.Replica.UiWindows.Values.Last(v => v.Interface == Limits.BrowseUiInterface);
        Assert.Contains("Always honk", string.Concat(log.Merged.Get("html").Items.Select(i => i.Text)));

        // edit a law's text
        Act(w, boss, shown, "edit_law_text", ("ref", Text(borgRef)), ("lawtype", Text("inherent")), ("law", Text("Always honk")));
        Submit(w, boss, "TextInputModal", Text("Always honk twice"));
        Assert.True(HasLaw(w, borg, "Always honk twice"));
        Assert.DoesNotContain(Laws(w, borg), l => l.EndsWith("Always honk", StringComparison.Ordinal));

        // the inherent law moves down the list ("down" is toward the front of the list, as tg's panel sends it)
        int Index(string text) => Laws(w, borg).FindIndex(l => l.Contains(text, StringComparison.Ordinal));
        Assert.True(Index("Always honk twice") < Index("Never boop"));
        Act(w, boss, shown, "move_law", ("ref", Text(borgRef)), ("lawtype", Text("inherent")), ("law", Text("Always honk twice")), ("direction", Text("up")));
        Assert.True(Index("Always honk twice") > Index("Never boop"));
        // a direction the panel does not send, and a law the borg does not have, change nothing
        List<string> before = Laws(w, borg);
        Act(w, boss, shown, "move_law", ("ref", Text(borgRef)), ("law", Text("Never boop")), ("direction", Text("sideways")));
        Act(w, boss, shown, "move_law", ("ref", Text(borgRef)), ("law", Text("No such law")), ("direction", Text("up")));
        Act(w, boss, shown, "remove_law", ("ref", Text(borgRef)), ("lawtype", Text("bogus")), ("law", Text("Never boop")));
        Assert.Equal(string.Join("|", before.Select(NoNumber)), string.Join("|", Laws(w, borg).Select(NoNumber)));

        // remove each law
        foreach ((string type, string law) in new[] { ("inherent", "Never boop"), ("inherent", "Always honk twice"), ("supplied", "Wear a hat"), ("hacked", "Ignore the hat"), ("zeroth", "Serve the clown") })
        {
            Act(w, boss, shown, "remove_law", ("ref", Text(borgRef)), ("lawtype", Text(type)), ("law", Text(law)));
            Assert.False(HasLaw(w, borg, law), law);
        }
        Assert.True(Heard(chat, "REMOVED a law"));

        // a silicon that is not in the world, and the announcements
        Act(w, boss, shown, "add_law", ("ref", Text(Ref(w, w.MobOf(boss)))));
        Assert.Null(Window(boss, "ListInputWindow"));
        Assert.True(Heard(chat, "That cyborg is invalid"));
        Act(w, boss, shown, "laws_updated_alert", ("ref", Text(borgRef)));
        Act(w, boss, shown, "force_state_laws", ("ref", Text(borgRef)));
        Act(w, boss, shown, "announce_law_changes", ("ref", Text(borgRef)));
    }

    [Fact]
    public void A_law_added_to_an_ai_reaches_the_borg_synced_to_it()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        var ai = Ai(w, Spot(w, boss));
        var borg = Borg(w, Spot(w, boss), "Testborg");
        Do(w, () =>
        {
            borg.lawupdate = Dm.TRUE;
            Waiting.NoSleep(borg.set_connected_ai(ai));
        });
        w.Run(Second);
        Assert.True(In(w, () => borg.connected_ai == ai && Dm.truthy(borg.lawupdate)));

        boss.Session.DevCommand("admin-verb law_panel");
        w.Run(Second);
        UiWindowState panel = Window(boss, "Lawpanel");
        Assert.Equal(2, panel.Merged.Get("all_silicons").Items.Count());
        Assert.Contains(panel.Merged.Get("all_silicons").Items, s => s.Get("borg_type").Text == "AI");
        UiValue borgEntry = panel.Merged.Get("all_silicons").Items.Single(s => s.Get("borg_type").Text == "Cyborg");
        Assert.True(borgEntry.Get("borg_synced").Truthy);

        Act(w, boss, panel, "add_law", ("ref", Text(Ref(w, ai))));
        Submit(w, boss, "ListInputWindow", Text("inherent"));
        Submit(w, boss, "TextInputModal", Text("Share the snacks"));
        Assert.True(HasLaw(w, ai, "Share the snacks"));
        Assert.True(HasLaw(w, borg, "Share the snacks"), "the synced borg took the AI's law");
    }

    [Fact]
    public void The_borg_panel_changes_the_borgs_charge_model_upgrades_radio_name_and_ai_link()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        var borg = Borg(w, Spot(w, boss), "Testborg");
        var ai = Ai(w, Spot(w, boss));
        boss.Session.DevCommand($"admin-verb borg_panel #{In(w, () => borg.dm_id)}");
        w.Run(Second);
        UiWindowState panel = Window(boss, "BorgPanel");
        Assert.NotNull(panel);
        Assert.False(panel.Merged.Get("cell").Get("missing").Truthy);
        Assert.NotEmpty(panel.Merged.Get("modules").Items);
        Assert.NotEmpty(panel.Merged.Get("upgrades").Items);
        Assert.Contains(panel.Merged.Get("ais").Items, a => a.Get("name").Text == "None" && a.Get("connected").Truthy);

        // the charge
        Act(w, boss, panel, "set_charge");
        Submit(w, boss, "NumberInputModal", UiValue.Of(123));
        Assert.InRange(In(w, () => ((obj_item_stock_parts_power_store)borg.cell).charge), 100f, 123f); // the borg drains its cell as it idles
        Assert.True(Heard(chat, "set the charge of"));

        // the status toggles (a borg made with no AI has lawsync off)
        Do(w, () => borg.lawupdate = Dm.FALSE);
        Act(w, boss, panel, "toggle_emagged");
        Assert.True(In(w, () => Dm.truthy(borg.emagged)));
        Act(w, boss, panel, "toggle_emagged");
        Assert.False(In(w, () => Dm.truthy(borg.emagged)));
        Act(w, boss, panel, "toggle_lockdown");
        Assert.True(In(w, () => Dm.truthy(borg.lockcharge)));
        Act(w, boss, panel, "toggle_lockdown");
        Assert.False(In(w, () => Dm.truthy(borg.lockcharge)));
        Act(w, boss, panel, "toggle_scrambledcodes");
        Assert.True(In(w, () => Dm.truthy(borg.scrambledcodes)));
        Act(w, boss, panel, "toggle_lawupdate");
        Assert.True(In(w, () => Dm.truthy(borg.lawupdate)));
        Act(w, boss, panel, "toggle_lawupdate");
        Assert.False(In(w, () => Dm.truthy(borg.lawupdate)));
        Do(w, () => borg.lawupdate = Dm.TRUE);

        // the model: one the window lists; a type it does not list does nothing
        string janitor = "/obj/item/robot_model/janitor";
        Assert.Contains(panel.Merged.Get("modules").Items, m => m.Get("type").Text == janitor);
        Act(w, boss, panel, "setmodule", ("module", Text(janitor)));
        w.Run(Second);
        Assert.IsType<obj_item_robot_model_janitor>(In(w, () => borg.model));
        Act(w, boss, panel, "setmodule", ("module", Text("/mob/living/carbon/human")));
        Act(w, boss, panel, "setmodule", ("module", Text("/obj/item/robot_model/")));
        w.Run(Second);
        Assert.IsType<obj_item_robot_model_janitor>(In(w, () => borg.model));

        // an upgrade installs and uninstalls; a forged type does nothing
        string thrusters = "/obj/item/borg/upgrade/thrusters";
        Assert.Contains(Window(boss, "BorgPanel").Merged.Get("upgrades").Items, u => u.Get("type").Text == thrusters);
        Act(w, boss, panel, "toggle_upgrade", ("upgrade", Text(thrusters)));
        Assert.Single(In(w, () => Dm.each<obj_item_borg_upgrade_thrusters>(borg.upgrades).ToList()));
        Assert.Contains(Window(boss, "BorgPanel").Merged.Get("upgrades").Items, u => u.Get("type").Text == thrusters && u.Get("installed").Truthy);
        Act(w, boss, panel, "toggle_upgrade", ("upgrade", Text(thrusters)));
        Assert.Empty(In(w, () => Dm.each<obj_item_borg_upgrade_thrusters>(borg.upgrades).ToList()));
        int upgrades = In(w, () => (int)Dm.length(borg.upgrades));
        Act(w, boss, panel, "toggle_upgrade", ("upgrade", Text("/obj/item/bikehorn")));
        Act(w, boss, panel, "toggle_upgrade", ("upgrade", Text("/mob/living/carbon/human")));
        Assert.Equal(upgrades, In(w, () => (int)Dm.length(borg.upgrades)));

        // a radio channel is added and taken away; Common and unknown channels are refused
        Assert.False(In(w, () => Dm.truthy(Dm.@in("Science", ((obj_item_radio)borg.radio).channels))));
        Act(w, boss, panel, "toggle_radio", ("channel", Text("Science")));
        Assert.True(In(w, () => Dm.truthy(Dm.@in("Science", ((obj_item_radio)borg.radio).channels))));
        Act(w, boss, panel, "toggle_radio", ("channel", Text("Science")));
        Assert.False(In(w, () => Dm.truthy(Dm.@in("Science", ((obj_item_radio)borg.radio).channels))));
        Act(w, boss, panel, "toggle_radio", ("channel", Text("No such channel")));
        Assert.False(In(w, () => Dm.truthy(Dm.@in("No such channel", ((obj_item_radio)borg.radio).channels))));

        // the master AI link (its laws follow the AI with lawsync on)
        Do(w, () => ai.laws.add_inherent_law("Follow the AI"));
        Act(w, boss, panel, "slavetoai", ("slavetoai", Text(Ref(w, ai))));
        w.Run(Second);
        Assert.Same(ai, In(w, () => borg.connected_ai));
        Assert.True(HasLaw(w, borg, "Follow the AI"));
        Assert.Contains(Window(boss, "BorgPanel").Merged.Get("ais").Items, a => a.Get("ref").Text == Ref(w, ai) && a.Get("connected").Truthy);
        Act(w, boss, panel, "slavetoai", ("slavetoai", Text("null")));
        Assert.Null(In(w, () => borg.connected_ai));

        // the cell: change to another type, then delete it
        // tg passes no search text, so the admin picks from every cell type
        Act(w, boss, panel, "change_cell");
        UiWindowState cells = Window(boss, "ListInputWindow");
        Assert.NotNull(cells);
        Assert.Null(Window(boss, "TextInputModal"));
        UiValue potato = cells.StaticData.Arr("items").Single(i => i.Text.EndsWith("potato", StringComparison.Ordinal));
        Submit(w, boss, "ListInputWindow", potato);
        w.Run(Second);
        Assert.IsType<obj_item_stock_parts_power_store_cell_potato>(In(w, () => borg.cell));
        Act(w, boss, panel, "remove_cell");
        Assert.Null(In(w, () => borg.cell));
        Assert.True(Window(boss, "BorgPanel").Merged.Get("cell").Get("missing").Truthy);
        // with no cell the charge prompt does not open
        Act(w, boss, panel, "set_charge");
        Assert.Null(Window(boss, "NumberInputModal"));

        // the name
        Act(w, boss, panel, "rename");
        Submit(w, boss, "TextInputModal", Text("Honkbot"));
        Assert.Equal("Honkbot", In(w, () => borg.real_name));
    }

    [Fact]
    public void The_player_panels_borg_link_opens_the_borg_panel()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        w.Run(4 * Second);
        var borg = Borg(w, Spot(w, boss), "Testborg");
        // the link (BP) of the Player Panel reaches the admin holder's Topic, with the admin's token: this is the call the panel's act makes
        void Click(RealHeadlessWorld.Player who, string key)
        {
            Do(w, () =>
            {
                client admin = (client)GLOB.directory[who.Name.ToLowerInvariant()];
                DmList href = Dm.params2list($"_src_=holder;{HrefToken(forceGlobal: Dm.TRUE)};borgpanel={Ref(w, borg)}");
                World.Current.usr = admin.mob;
                Waiting.NoSleep(admin.holder.Topic("?" + key, href));
            });
            w.Run(Second);
        }
        Click(boss, "bp");
        Assert.NotNull(Window(boss, "BorgPanel"));
        Assert.Equal("Testborg", Window(boss, "BorgPanel").Merged.Get("borg").Get("name").Text);
        // a moderator may too (R_ADMIN);
        Click(mod, "bp");
        Assert.NotNull(Window(mod, "BorgPanel"));
    }

    [Fact]
    public void The_admin_pda_message_reaches_the_chosen_messenger_and_everyone_but_the_invisible()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        obj_item_modular_computer_pda_crew_assistant one = null, two = null, hidden = null;
        Do(w, () =>
        {
            one = Dm.@new<obj_item_modular_computer_pda_crew_assistant>(Spot(w, boss));
            two = Dm.@new<obj_item_modular_computer_pda_crew_assistant>(Spot(w, boss));
            hidden = Dm.@new<obj_item_modular_computer_pda_crew_assistant>(Spot(w, boss));
            AddMessenger(one, "Tester One", "Tester");
            AddMessenger(two, "Tester Two", "Tester");
            AddMessenger(hidden, "Tester Hidden", "Spy");
            Dm.locate<datum_computer_file_program_messenger>(hidden.stored_files).invisible = Dm.TRUE;
        });
        w.Run(Second);
        datum_computer_file_program_messenger Messenger(obj_item_modular_computer pda) => In(w, () => Dm.locate<datum_computer_file_program_messenger>(pda.stored_files));
        string Said(obj_item_modular_computer pda) => In(w, () =>
        {
            var messenger = Messenger(pda);
            return string.Join("|", Dm.each(messenger.saved_chats).SelectMany(k => Dm.each(((datum_pda_chat)messenger.saved_chats[k]).messages)).Select(m => Dm.str(((datum_pda_message)m).message)));
        });

        boss.Session.DevCommand("admin-verb message_pda");
        w.Run(Second);
        UiWindowState panel = Window(boss, "AdminPDA");
        Assert.NotNull(panel);
        UiValue users = panel.Merged.Get("users");
        foreach (string name in new[] { "Tester One (Tester)", "Tester Two (Tester)", "Tester Hidden (Spy)" })
            Assert.Contains(users.Fields, f => f.Value.Get("username").Text == name);
        string oneRef = Ref(w, Messenger(one));

        // sent through the telecomms, which the test map has none of: refused, nothing arrives
        Act(w, boss, panel, "sendMessage", ("ref", Text(oneRef)), ("name", Text("Santa")), ("job", Text("Gifter")), ("message", Text("ho ho")), ("force", UiValue.Of(false)), ("spam", UiValue.Of(false)));
        Assert.Equal("", Said(one));

        // forced: straight to the one messenger
        Act(w, boss, panel, "sendMessage", ("ref", Text(oneRef)), ("name", Text("Santa")), ("job", Text("Gifter")), ("message", Text("ho ho")), ("force", UiValue.Of(true)), ("spam", UiValue.Of(false)));
        Assert.Equal("ho ho", Said(one));
        Assert.Equal("", Said(two));

        // to everyone: the invisible messenger is left out unless asked for
        Act(w, boss, panel, "sendMessage", ("name", Text("Santa")), ("job", Text("Gifter")), ("message", Text("merry")), ("force", UiValue.Of(true)), ("spam", UiValue.Of(true)));
        Assert.Equal("ho ho|merry", Said(one));
        Assert.Equal("merry", Said(two));
        Assert.Equal("", Said(hidden));
        Act(w, boss, panel, "sendMessage", ("name", Text("Santa")), ("job", Text("Gifter")), ("message", Text("psst")), ("force", UiValue.Of(true)), ("spam", UiValue.Of(true)), ("include_invisible", UiValue.Of(true)));
        Assert.Equal("psst", Said(hidden));

        // a message that is not text is refused
        Act(w, boss, panel, "sendMessage", ("ref", Text(oneRef)), ("name", Text("Santa")), ("job", Text("Gifter")), ("message", Params(("a", Text("b")))), ("force", UiValue.Of(true)));
        Assert.Equal("ho ho|merry|psst", Said(one));
    }

    [Fact]
    public void The_fax_panel_sends_a_fax_to_a_fax_machine_and_a_fax_to_centcom_reaches_the_admins()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        obj_machinery_fax alpha = null, beta = null;
        obj_machinery_fax_admin centcom = null;
        Do(w, () =>
        {
            alpha = Dm.@new<obj_machinery_fax>(Spot(w, boss, 1));
            alpha.fax_name = "Alpha Fax";
            beta = Dm.@new<obj_machinery_fax>(Spot(w, boss, 2));
            beta.fax_name = "Beta Fax";
            centcom = Dm.@new<obj_machinery_fax_admin>(Spot(w, boss, 3));
        });
        w.Run(Second);
        // a machine's output leaves its tile for a free one next to it, so a paper it printed lies on the tile or any around it
        List<obj_item_paper> PapersAt(obj_machinery_fax fax) => In(w, () =>
        {
            turf at = get_turf(fax);
            var found = new List<obj_item_paper>();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (locate(at.x + dx, at.y + dy, at.z) is turf t)
                        found.AddRange(Dm.each<obj_item_paper>(t.contents));
            return found;
        });

        boss.Session.DevCommand("admin-verb fax_panel");
        w.Run(Second);
        UiWindowState panel = Window(boss, "AdminFax");
        Assert.NotNull(panel);
        List<string> faxes = panel.Merged.Get("faxes").Items.Select(f => f.Text).ToList();
        Assert.Contains("Alpha Fax", faxes);
        Assert.Contains("Beta Fax", faxes);
        Assert.DoesNotContain(In(w, () => Dm.str(centcom.fax_name)), faxes);
        Assert.NotEmpty(panel.Merged.Get("stamps").Items);
        string stamp = panel.Merged.Get("stamps").Items.Select(i => i.Text).First(n => n.Contains("captain", StringComparison.Ordinal));

        // save the paper and send it to Alpha only
        Act(w, boss, panel, "save", ("faxName", Text("Alpha Fax")), ("paperName", Text("Official Report")), ("rawText", Text("Hello crew")), ("stamp", Text(stamp)),
            ("stampX", UiValue.Of(10)), ("stampY", UiValue.Of(20)), ("stampAngle", UiValue.Of(30)), ("fromWho", Text("CentComm")));
        Act(w, boss, panel, "send", ("faxName", Text("Alpha Fax")));
        w.Run(4 * Second);
        // the machines stand side by side, so their surroundings overlap: the fax went to Alpha alone when exactly one sheet came out near any of them
        List<obj_item_paper> Sent() => PapersAt(alpha).Concat(PapersAt(beta)).Concat(PapersAt(centcom)).Distinct().Where(p => In(w, () => p.name.Contains("Official Report"))).ToList();
        List<obj_item_paper> arrived = Sent();
        Assert.Single(arrived);
        Assert.Contains("Official Report", In(w, () => arrived[0].name));
        Assert.Contains("Hello crew", In(w, () => string.Join("", Dm.each<datum_paper_input>(arrived[0].raw_text_inputs).Select(t => t.raw_text))));
        Assert.Equal(1, In(w, () => (int)Dm.length(arrived[0].raw_stamp_data)));
        Assert.Contains(In(w, () => Dm.each(alpha.fax_history).Select(h => Dm.str(((DmList)h)["history_fax_name"])).ToList()), n => n == "CentComm");
        Assert.True(Heard(chat, "has sent a custom fax message to"));

        // a machine that is not in the list is not reachable
        Act(w, boss, panel, "send", ("faxName", Text("No Such Fax")));
        w.Run(4 * Second);
        Assert.Single(Sent());

        // Create paper puts a copy under the admin
        int under = In(w, () => Dm.each<obj_item_paper>(get_turf(w.MobOf(boss)).contents).Count());
        Act(w, boss, panel, "createPaper", ("faxName", Text("Alpha Fax")));
        Assert.Equal(under + 1, In(w, () => Dm.each<obj_item_paper>(get_turf(w.MobOf(boss)).contents).Count()));
        // Preview shows the paper to the admin
        Act(w, boss, panel, "preview", ("faxName", Text("Alpha Fax")));
        Assert.NotNull(Window(boss, "PaperSheet"));

        // a fax Beta sends to CentCom reaches the admins as a request with a link to see the paper and one to print it on CentCom's machine
        var note = In(w, () => Dm.@new<obj_item_paper>(Spot(w, boss, 2)));
        Do(w, () =>
        {
            Waiting.NoSleep(w.MobOf(boss).forceMove(get_turf(beta))); // a machine's window is used from beside it
            beta.loaded_item_ref = WEAKREF(note) as datum_weakref;
            Waiting.NoSleep(note.forceMove(beta));
            Waiting.NoSleep(beta.ui_interact(w.MobOf(boss)));
        });
        w.Run(Second);
        UiWindowState betaWindow = Window(boss, "Fax");
        Assert.NotNull(betaWindow);
        Act(w, boss, betaWindow, "send_special", ("id", Text(In(w, () => Dm.str(centcom.fax_id)))), ("name", Text("CentCom")));
        Assert.True(Heard(chat, "FAX REQUEST"));
        // the paper is in nullspace and only the request keeps it: a full collection must not take it before the admin clicks
        string noteRef = In(w, () => Dm.str(REF(note)));
        var weakNote = new WeakReference<obj_item_paper>(note);
        note = null;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.True(weakNote.TryGetTarget(out _));
        string show = Href(chat, "show_paper=");
        string print = Href(chat, "print_fax=");
        Assert.NotNull(show);
        Assert.NotNull(print);
        Assert.True(boss.Session.Topic(show));
        w.Run(Second);
        Assert.Equal(2, boss.Session.Replica.UiWindows.Values.Count(v => v.Interface == "PaperSheet"));
        Assert.DoesNotContain(PapersAt(centcom), p => In(w, () => Dm.str(REF(p))) == noteRef);
        Assert.True(boss.Session.Topic(print));
        w.Run(4 * Second);
        Assert.Contains(PapersAt(centcom), p => In(w, () => Dm.str(REF(p))) == noteRef);
    }

    [Fact]
    public void The_admin_newscaster_creates_a_channel_a_story_a_comment_and_censors_a_story()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        var caster = In(w, () => Dm.@new<obj_machinery_newscaster>(Spot(w, boss, 1)));
        w.Run(Second);

        boss.Session.DevCommand("admin-verb access_news_network");
        w.Run(Second);
        UiWindowState panel = Window(boss, "PhysicalNewscaster");
        Assert.NotNull(panel);
        Assert.True(panel.Merged.Get("admin_mode").Truthy);

        // a channel
        int channelsBefore = In(w, () => (int)Dm.length(GLOB.news_network.network_channels));
        Act(w, boss, panel, "startCreateChannel");
        Assert.True(Window(boss, "PhysicalNewscaster").Merged.Get("creating_channel").Truthy);
        Act(w, boss, panel, "setChannelName", ("channeltext", Text("Clown Daily")));
        Act(w, boss, panel, "setChannelDesc", ("channeldesc", Text("All the honks")));
        Act(w, boss, panel, "createChannel", ("lockedmode", UiValue.Of(false)));
        Choose(w, boss, "Confirm");
        datum_feed_channel channel = In(w, () => GLOB.news_network.network_channels_by_name["Clown Daily"] as datum_feed_channel);
        Assert.NotNull(channel);
        Assert.Equal("Centcom Official", In(w, () => channel.author));
        int channelId = In(w, () => (int)Dm.num(channel.channel_id));
        Assert.Contains(Window(boss, "PhysicalNewscaster").Merged.Get("channels").Items, c => c.Get("name").Text == "Clown Daily");

        // a story, which the spawned newscaster lists
        Act(w, boss, panel, "setChannel", ("channel", UiValue.Of(channelId)));
        Act(w, boss, panel, "createStory", ("current", UiValue.Of(channelId)));
        Submit(w, boss, "TextInputModal", Text("Honk found in maintenance"));
        Assert.Equal(1, In(w, () => (int)Dm.length(channel.messages)));
        Assert.Contains("Honk found", In(w, () => ((datum_feed_message)channel.messages[1]).body));
        Assert.True(In(w, () => Dm.truthy(((datum_feed_message)channel.messages[1]).is_admin_message)));
        Assert.Contains(Window(boss, "PhysicalNewscaster").Merged.Get("messages").Items, m => m.Get("body").Text.Contains("Honk found", StringComparison.Ordinal));
        Do(w, () => caster.current_channel = channel);
        DmList casterData = In(w, () => Waiting.NoSleep(caster.ui_data(w.MobOf(boss))) as DmList);
        Assert.Contains("Honk found", In(w, () => Dm.str(((DmList)((DmList)casterData["messages"])[1])["body"])));
        DmList casterChannels = In(w, () => Waiting.NoSleep(caster.ui_static_data(w.MobOf(boss))) as DmList);
        Assert.Contains("Clown Daily", In(w, () => string.Join("|", Dm.each((DmList)casterChannels["channels"]).Select(c => Dm.str(((DmList)c)["name"])))));

        // a comment on the story
        int messageId = In(w, () => (int)Dm.num(((datum_feed_message)channel.messages[1]).message_id));
        Act(w, boss, panel, "startComment", ("messageID", UiValue.Of(messageId)));
        Act(w, boss, panel, "setCommentBody", ("commenttext", Text("Honk indeed")));
        Act(w, boss, panel, "createComment");
        Assert.Equal("Honk indeed", In(w, () => ((datum_feed_comment)((datum_feed_message)channel.messages[1]).comments[1]).body));

        // censoring the story and its author, and the channel (as tg's D-class notice)
        Act(w, boss, panel, "storyCensor", ("messageID", UiValue.Of(messageId)));
        Assert.True(In(w, () => Dm.truthy(((datum_feed_message)channel.messages[1]).body_censor)));
        Act(w, boss, panel, "authorCensor", ("messageID", UiValue.Of(messageId)));
        Assert.True(In(w, () => Dm.truthy(((datum_feed_message)channel.messages[1]).author_censor)));
        Act(w, boss, panel, "channelDNotice", ("channel", UiValue.Of(channelId)));
        Assert.True(In(w, () => Dm.truthy(channel.censored)));

        // a wanted issue
        Act(w, boss, panel, "toggleWanted");
        Act(w, boss, panel, "setCriminalName");
        Submit(w, boss, "TextInputModal", Text("Honk Honkington"));
        Act(w, boss, panel, "setCrimeData");
        Submit(w, boss, "TextInputModal", Text("Too many honks"));
        Act(w, boss, panel, "submitWantedIssue");
        Assert.True(In(w, () => Dm.truthy(GLOB.news_network.wanted_issue.active)));
        Assert.Equal("Honk Honkington", In(w, () => Dm.str(GLOB.news_network.wanted_issue.criminal)));
        Act(w, boss, panel, "clearWantedIssue");
        Assert.False(In(w, () => Dm.truthy(GLOB.news_network.wanted_issue.active)));

        // a channel with a name that is taken is refused, and forged channel ids do nothing
        Act(w, boss, panel, "createChannel", ("lockedmode", UiValue.Of(false)));
        Assert.NotNull(Window(boss, "AlertModal"));
        Act(w, boss, Window(boss, "AlertModal"), "choose", ("choice", Text("Okay")));
        Assert.Equal(channelsBefore + 1, In(w, () => (int)Dm.length(GLOB.news_network.network_channels)));
        Act(w, boss, panel, "setChannel", ("channel", Text("not a channel")));
        Act(w, boss, panel, "channelDNotice", ("channel", UiValue.Of(9999)));
    }

    [Fact]
    public void An_open_window_does_nothing_after_its_admin_deadmins()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        var borg = Borg(w, Spot(w, boss), "Testborg");
        var pda = In(w, () => Dm.@new<obj_item_modular_computer_pda_crew_assistant>(Spot(w, boss)));
        Do(w, () => AddMessenger(pda, "Tester One", "Tester"));
        var fax = In(w, () => Dm.@new<obj_machinery_fax>(Spot(w, boss, 1)));
        Do(w, () => fax.fax_name = "Alpha Fax");
        Do(w, () => Dm.@new<obj_machinery_fax_admin>(Spot(w, boss, 2)));
        w.Run(Second);

        boss.Session.DevCommand($"admin-verb borg_panel #{In(w, () => borg.dm_id)}");
        foreach (string verb in new[] { "law_panel", "message_pda", "fax_panel", "access_news_network" })
            boss.Session.DevCommand("admin-verb " + verb);
        w.Run(Second);
        UiWindowState law = Window(boss, "Lawpanel"), borgPanel = Window(boss, "BorgPanel"), pdaPanel = Window(boss, "AdminPDA"), faxPanel = Window(boss, "AdminFax"), news = Window(boss, "PhysicalNewscaster");
        Assert.NotNull(law);
        Assert.NotNull(borgPanel);
        Assert.NotNull(pdaPanel);
        Assert.NotNull(faxPanel);
        Assert.NotNull(news);
        string messengerRef = Ref(w, In(w, () => Dm.locate<datum_computer_file_program_messenger>(pda.stored_files)));
        int papers = In(w, () => Dm.each<obj_item_paper>(get_turf(fax).contents).Count());
        int channels = In(w, () => (int)Dm.length(GLOB.news_network.network_channels));

        boss.Session.DevCommand("admin-verb deadmin");
        w.Run(Second);
        Assert.Null(In(w, () => ((client)GLOB.directory["boss"]).holder));

        boss.Session.UiAct(law.Window, "add_law", Params(("ref", Text(Ref(w, borg)))));
        boss.Session.UiAct(law.Window, "give_law_datum", Params(("ref", Text(Ref(w, borg)))));
        boss.Session.UiAct(borgPanel.Window, "toggle_emagged", Params());
        boss.Session.UiAct(borgPanel.Window, "toggle_lockdown", Params());
        boss.Session.UiAct(borgPanel.Window, "remove_cell", Params());
        boss.Session.UiAct(pdaPanel.Window, "sendMessage", Params(("ref", Text(messengerRef)), ("name", Text("Santa")), ("job", Text("Gifter")), ("message", Text("ho ho")), ("force", UiValue.Of(true))));
        boss.Session.UiAct(faxPanel.Window, "save", Params(("faxName", Text("Alpha Fax")), ("rawText", Text("Hello")), ("paperName", Text("x"))));
        boss.Session.UiAct(faxPanel.Window, "send", Params(("faxName", Text("Alpha Fax"))));
        boss.Session.UiAct(news.Window, "setChannelName", Params(("channeltext", Text("Sneaky"))));
        boss.Session.UiAct(news.Window, "createChannel", Params(("lockedmode", UiValue.Of(false))));
        w.Run(4 * Second);

        Assert.Null(Window(boss, "ListInputWindow"));
        Assert.Null(Window(boss, "AlertModal"));
        Assert.False(In(w, () => Dm.truthy(borg.emagged)));
        Assert.False(In(w, () => Dm.truthy(borg.lockcharge)));
        Assert.NotNull(In(w, () => borg.cell)); // Remove Cell did nothing
        Assert.Equal(papers, In(w, () => Dm.each<obj_item_paper>(get_turf(fax).contents).Count()));
        Assert.Equal(channels, In(w, () => (int)Dm.length(GLOB.news_network.network_channels)));
        Assert.Empty(In(w, () => Dm.each(Dm.locate<datum_computer_file_program_messenger>(pda.stored_files).saved_chats).ToList()));
    }
}
