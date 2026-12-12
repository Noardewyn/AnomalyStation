using System.IO;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Admin;
using Microsoft.Data.Sqlite;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The admin panels that tg backs with its SQL database, as admins use them on a real server with its SQLite file: the notes, memos, watchlist
/// and messages of sql_message_system.dm (create, edit, delete, secrecy, expiry, severity, the login-time notices), the known alts panel,
/// the player ticket history with the admin help's ticket log, and the playtime tracking with its job gates. Rights are refused without
/// the flag tg checks, also after the admin is deadmined during a prompt; what is typed is stored escaped; the database survives a restart of
/// the server and upgrades from the previous schema.
/// </summary>
public sealed class AdminSqlPanelsGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminsql-" + Guid.NewGuid().ToString("N"));

    public AdminSqlPanelsGameplayTests()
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

    private string DatabasePath => Path.Combine(_folder, "data", "anomaly.sqlite");

    private ServerConfig Config(bool lobby = false, bool dev = false) => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = dev, ConfigFile = Path.Combine(_folder, "server.txt"), DatabasePath = DatabasePath, Lobby = lobby,
    };

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a) => In(w, () => { a(); return 0; });

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == @interface);

    private static string Page(UiWindowState window) => string.Concat(window.Merged.Get("html").Items.Select(i => i.Text));

    // a browse() page by its title: tg's datum/browser writes the title into the page's body
    private static UiWindowState Browse(RealHeadlessWorld.Player p, string title) => p.Session.Replica.UiWindows.Values
        .FirstOrDefault(v => v.Interface == Limits.BrowseUiInterface && Page(v).Contains(title, StringComparison.Ordinal));

    private static string Open(RealHeadlessWorld.Player p) => string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface));

    private static string Href(string html, string part)
    {
        Match m = Regex.Match(html, "href='(byond://[^']*" + Regex.Escape(part) + "[^']*)'");
        return m.Success ? m.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal) : null;
    }

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, UiValue.ObjectOf(pairs)), action);
        w.Run(Second / 2);
    }

    // answers the player's open prompt window (TextInputModal, ListInputWindow) with its entry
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

    private static bool Heard(IEnumerable<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.OrdinalIgnoreCase));

    private static bool Heard(IEnumerable<string> chat, string text) => chat.Any(t => t != null && t.Contains(text, StringComparison.OrdinalIgnoreCase));

    private static void Verb(RealHeadlessWorld w, RealHeadlessWorld.Player p, string command)
    {
        p.Session.DevCommand("admin-verb " + command);
        w.Run(Second);
    }

    // The server answers only the links it showed a player (ChatLinks), so a page's links are clicked, and a link nothing showed is forged
    // into the world's Topic as BYOND would take it from any client.
    private static string FindHref(RealHeadlessWorld.Player p, string part)
    {
        foreach (UiWindowState window in p.Session.Replica.UiWindows.Values.Where(v => v.Interface == Limits.BrowseUiInterface).Reverse())
            if (Href(Page(window), part) is string href)
                return href;
        return null;
    }

    private static void Click(RealHeadlessWorld w, RealHeadlessWorld.Player p, string part)
    {
        string href = FindHref(p, part);
        Assert.True(href != null, "no link " + part + " (" + Open(p) + ")");
        Assert.True(p.Session.Topic(href), part);
        w.Run(Second / 2);
    }

    private static void Forge(RealHeadlessWorld w, string ckey, string href)
    {
        Do(w, () => ClientSeam.Topic((client)GLOB.directory[ckey], href));
        w.Run(Second / 2);
    }

    // a link of tg's admin pages as a forged holder's Topic with the global token
    private static void ForgeHolder(RealHeadlessWorld w, string ckey, string keys)
        => Forge(w, ckey, "byond://?_src_=holder;admin_token=" + In(w, () => Dm.str(GLOB.href_token)) + ";" + keys);

    // Investigate's notes, memos and watchlist entry: the notes page
    private static UiWindowState OpenNotes(RealHeadlessWorld w, RealHeadlessWorld.Player p)
    {
        Verb(w, p, "investigate_show");
        Submit(w, p, "ListInputWindow", UiValue.Of("notes, memos, watchlist"));
        UiWindowState page = Browse(p, "Manage player notes");
        Assert.True(page != null, Open(p) + "\n" + w.Err);
        return page;
    }

    // the key's page, by the index
    private static string KeyPage(RealHeadlessWorld w, RealHeadlessWorld.Player p, string ckey)
    {
        if (FindHref(p, "nonalpha=1") == null)
            OpenNotes(w, p);
        Click(w, p, "nonalpha=1");
        Click(w, p, "showmessageckey=" + ckey);
        return Page(Browse(p, "Manage player notes"));
    }

    private static GameClient NewClient(RealHeadlessWorld w, string name, string address = null, SessionToken token = default)
    {
        LoopbackClientTransport transport = w.Network.CreateClient();
        transport.Address = address;
        return new GameClient(transport, "127.0.0.1", w.Server.Port, name, token);
    }

    // a player who joins with its chat recorded from the first line
    private static (RealHeadlessWorld.Player Player, List<string> Texts) JoinListening(RealHeadlessWorld w, string name, SessionToken token = default)
    {
        GameClient client = NewClient(w, name, token: token);
        var texts = new List<string>();
        client.ServerTextReceived += t => texts.Add(t.Html);
        Assert.Equal(FeedPhase.Playing, w.Connect(client));
        return (w.Adopt(name, client), texts);
    }

    private static ServerDatabase Db(RealHeadlessWorld w) => w.Host.Database;

    private static long Note(RealHeadlessWorld w, string target, string text, string expiry = null, bool secret = false, string timestamp = null, string type = "note", string severity = "minor")
        => Db(w).CreateMessage(new AdminMessageNew(type, target, "boss", text, timestamp, "Test", "1", secret, expiry, severity)).Value;

    private static int Runtimes(RealHeadlessWorld w) => Regex.Matches(w.Err.ToString(), "runtime at tick").Count;

    private (RealHeadlessWorld w, RealHeadlessWorld.Player boss, RealHeadlessWorld.Player dbg, RealHeadlessWorld.Player pleb) Start(bool lobby = false)
    {
        var w = new RealHeadlessWorld(config: Config(lobby), strict: false);
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player dbg = w.Join("Dbg");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        return (w, boss, dbg, pleb);
    }

    // ---- notes, memos, watchlist, messages ----

    [Fact]
    public void A_note_made_through_the_notes_page_is_listed_with_its_text_escaped_and_survives_a_restart()
    {
        const string text = "broke the <b>air</b> alarm'; DROP TABLE messages;-- [x]";
        var (w, boss, _, _) = Start();
        SessionToken bossToken = boss.Client.Token;
        using (w)
        {
            // Investigate's notes page, its Add note link, the key, the text, not secret, no expiry, a severity
            OpenNotes(w, boss);
            Click(w, boss, "addnoteempty=1");
            Submit(w, boss, "TextInputModal", UiValue.Of("Pleb"));
            Submit(w, boss, "TextInputModal", UiValue.Of(text));
            Choose(w, boss, "No");
            Choose(w, boss, "No");
            Submit(w, boss, "ListInputWindow", UiValue.Of("High"));
            Assert.False(Prompted(boss), Open(boss));

            // tg's create_message then opens the key's page
            string html = Page(Browse(boss, "Manage player notes"));
            Assert.Contains("&lt;b&gt;air&lt;/b&gt;", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<b>air</b>", html, StringComparison.Ordinal);
            Assert.Contains("[High]", html, StringComparison.Ordinal);
            Assert.Contains("DROP TABLE messages", html, StringComparison.Ordinal);

            // stored after the encoding, with tg's columns; the table is whole
            AdminMessageRow row = Assert.Single(Db(w).MessagesOfKey("pleb"));
            Assert.Equal("note", row.Type);
            Assert.Equal("boss", row.AdminKey.ToLowerInvariant());
            Assert.Equal("high", row.Severity);
            Assert.False(row.Secret);
            Assert.DoesNotContain("<", row.Text, StringComparison.Ordinal);
            Assert.Contains("DROP TABLE messages", row.Text, StringComparison.Ordinal);
            Assert.Equal(0, Runtimes(w));
        }

        // a new server on the same file
        using var second = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player boss2 = JoinListening(second, "Boss", bossToken).Player;
        second.Run(4 * Second);
        string again = KeyPage(second, boss2, "pleb");
        Assert.Contains("DROP TABLE messages", again, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;air&lt;/b&gt;", again, StringComparison.Ordinal);
        Assert.Single(Db(second).MessagesOfKey("pleb"));
    }

    [Fact]
    public void A_note_is_edited_made_secret_given_an_expiry_and_a_severity_and_deleted_as_tg_does()
    {
        var (w, boss, _, pleb) = Start();
        using (w)
        {
            long id = Note(w, "pleb", "first text");
            var chat = Listen(boss);
            KeyPage(w, boss, "pleb");

            // Edit: the text and an entry in the edit log
            Click(w, boss, "editmessage=" + id);
            Submit(w, boss, "TextInputModal", UiValue.Of("second <i>text</i>"));
            AdminMessageRow row = Db(w).FindAdminMessage(id);
            Assert.Equal("second &lt;i&gt;text&lt;/i&gt;", row.Text);
            Assert.Equal("boss", row.EditorKey.ToLowerInvariant());
            string edits = Db(w).MessageEdits(id);
            Assert.Contains("Edited by Boss", edits, StringComparison.Ordinal);
            Assert.Contains("first text", edits, StringComparison.Ordinal);
            Assert.Contains("second &lt;i&gt;text&lt;/i&gt;", edits, StringComparison.Ordinal);
            Assert.True(Heard(chat, "has edited a note"));

            // the edit log link opens a window of the log
            Click(w, boss, "messageedits=" + id);
            Assert.True(Browse(boss, "Edited by Boss") != null, Open(boss));

            // Secret flips on and off
            Click(w, boss, "secretmessage=" + id);
            Assert.True(Db(w).FindAdminMessage(id).Secret);
            Click(w, boss, "secretmessage=" + id);
            Assert.False(Db(w).FindAdminMessage(id).Secret);

            // the expiry: a time that is not later than now or not a time is refused, a later one is kept, -1 removes it
            Click(w, boss, "editmessageexpiry=" + id);
            Submit(w, boss, "TextInputModal", UiValue.Of("2000-01-01 00:00:00"));
            Assert.Null(Db(w).FindAdminMessage(id).ExpireTimestamp);
            Assert.True(Heard(chat, "improperly formatted or not later than current server time"));
            Click(w, boss, "editmessageexpiry=" + id);
            Submit(w, boss, "TextInputModal", UiValue.Of("not a time"));
            Assert.Null(Db(w).FindAdminMessage(id).ExpireTimestamp);
            Click(w, boss, "editmessageexpiry=" + id);
            Submit(w, boss, "TextInputModal", UiValue.Of("2999-1-02 03:04:05"));
            Assert.Equal("2999-01-02 03:04:05", Db(w).FindAdminMessage(id).ExpireTimestamp);
            Click(w, boss, "editmessageexpiry=" + id);
            Submit(w, boss, "TextInputModal", UiValue.Of("-1"));
            Assert.Null(Db(w).FindAdminMessage(id).ExpireTimestamp);

            // the severity
            Click(w, boss, "editmessageseverity=" + id);
            Submit(w, boss, "ListInputWindow", UiValue.Of("none"));
            Assert.Equal("none", Db(w).FindAdminMessage(id).Severity);

            // an expired message is hidden like a deleted one, its row kept
            long old = Note(w, "pleb", "expired remark", expiry: "2000-01-01 00:00:00");
            Assert.DoesNotContain(Db(w).MessagesOfKey("pleb"), m => m.Id == old);
            Assert.NotNull(Db(w).FindAdminMessage(old));

            // Delete asks first; a No keeps it, a Yes hides it and keeps the row
            Click(w, boss, "deletemessage=" + id);
            Choose(w, boss, "No");
            Assert.NotNull(Db(w).FindAdminMessage(id));
            Click(w, boss, "deletemessage=" + id);
            Choose(w, boss, "Yes");
            Assert.Null(Db(w).FindAdminMessage(id));
            Assert.DoesNotContain(Db(w).MessagesOfKey("pleb"), m => m.Id == id);
            Assert.True(Heard(chat, "has deleted a note"));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void The_notes_pages_list_memos_watchlist_entries_and_keys_by_search()
    {
        var (w, boss, _, _) = Start();
        using (w)
        {
            Note(w, "pleb", "pleb note");
            Note(w, "3dman", "digit note");
            Note(w, "pleb", "watch the bar", type: "watchlist entry", secret: true);
            Note(w, "boss", "meeting at nine", type: "memo");
            OpenNotes(w, boss);

            Click(w, boss, "showmemo=1");
            Assert.Contains("meeting at nine", Page(Browse(boss, "Admin memos")), StringComparison.Ordinal);

            // the watchlist: the filter shows the entries of the clients who are here
            Click(w, boss, "showwatch=1");
            string watch = Page(Browse(boss, "Watchlist entries"));
            Assert.Contains("watch the bar", watch, StringComparison.Ordinal);
            Assert.Contains("Living Playtime", watch, StringComparison.Ordinal);
            Note(w, "ghost", "gone player", type: "watchlist entry", secret: true);
            Click(w, boss, "showwatchfilter=1");
            watch = Page(Browse(boss, "Watchlist entries"));
            Assert.Contains("watch the bar", watch, StringComparison.Ordinal);
            Assert.DoesNotContain("gone player", watch, StringComparison.Ordinal);

            // the index: every key, the keys that begin with a non-letter, the keys that begin with a typed prefix
            Click(w, boss, "nonalpha=1");
            string all = Page(Browse(boss, "Add watchlist entry"));
            Assert.Contains("showmessageckey=pleb", all, StringComparison.Ordinal);
            Assert.Contains("showmessageckey=3dman", all, StringComparison.Ordinal);
            Click(w, boss, "nonalpha=2");
            string digits = Page(Browse(boss, "Add watchlist entry"));
            Assert.Contains("showmessageckey=3dman", digits, StringComparison.Ordinal);
            Assert.DoesNotContain("showmessageckey=pleb", digits, StringComparison.Ordinal);
            Click(w, boss, "showmessages=p");
            string p = Page(Browse(boss, "Add watchlist entry"));
            Assert.Contains("showmessageckey=pleb", p, StringComparison.Ordinal);
            Assert.DoesNotContain("showmessageckey=3dman", p, StringComparison.Ordinal);

            // the search link asks for the text, which is a prefix and never a pattern
            Click(w, boss, "searchmessagesprompt=1");
            Submit(w, boss, "TextInputModal", UiValue.Of("3d"));
            Assert.Contains("showmessageckey=3dman", Page(Browse(boss, "Add watchlist entry")), StringComparison.Ordinal);
            Click(w, boss, "searchmessagesprompt=1");
            Submit(w, boss, "TextInputModal", UiValue.Of(".*"));
            Assert.DoesNotContain("showmessageckey=", Page(Browse(boss, "Add watchlist entry")), StringComparison.Ordinal);

            // the key's page shows the entries by type, the secret one marked
            Click(w, boss, "nonalpha=1");
            Click(w, boss, "showmessageckey=pleb");
            string key = Page(Browse(boss, "Manage player notes"));
            Assert.Contains("pleb note", key, StringComparison.Ordinal);
            Assert.Contains("watch the bar", key, StringComparison.Ordinal);
            Assert.Contains("<i>- Secret</i>", key, StringComparison.Ordinal);
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_player_reads_the_notes_made_since_the_last_connection_but_not_the_secret_ones()
    {
        var (w, _, _, pleb) = Start();
        using (w)
        {
            SessionToken token = pleb.Client.Token;
            Note(w, "pleb", "an old remark", timestamp: "2000-01-01 00:00:00");
            Note(w, "pleb", "a fresh remark", timestamp: "2999-01-01 00:00:00");
            Note(w, "pleb", "a hidden remark", timestamp: "2999-01-01 00:00:00", secret: true);
            w.Leave(pleb);

            (RealHeadlessWorld.Player back, List<string> texts) = JoinListening(w, "Pleb", token);
            w.Run(Second);
            Assert.True(Heard(texts, "a fresh remark"), string.Join("\n", texts));
            Assert.False(Heard(texts, "an old remark"));
            Assert.False(Heard(texts, "a hidden remark"));

            // what the database answered goes into the replay log, for a replay that has no database
            Assert.Contains(w.Host.Log.ArchiveAnswers, a => a.Contains("a fresh remark", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void A_note_shown_at_a_login_is_not_shown_again_when_the_round_restarts()
    {
        var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7, TimeoutSteps = 4000 }, Config(lobby: true, dev: true), strict: false);
        using (w)
        {
            Note(w, "pleb", "a remark made before the first visit", timestamp: "2000-01-01 00:00:00");
            (RealHeadlessWorld.Player pleb, List<string> texts) = JoinListening(w, "Pleb");
            w.Run(Second);
            Assert.Equal(1, texts.Count(t => t.Contains("a remark made before the first visit", StringComparison.Ordinal)));

            pleb.Session.DevCommand("reboot now");
            for (int i = 0; i < 3000 && !(w.Host.Restarts == 1 && pleb.Client.Phase == FeedPhase.Playing && !pleb.BetweenRounds); i++)
                w.Run(1);
            Assert.Equal(1, w.Host.Restarts);
            Assert.Equal(FeedPhase.Playing, pleb.Client.Phase);
            w.Run(Second * 2);
            Assert.Equal(1, texts.Count(t => t.Contains("a remark made before the first visit", StringComparison.Ordinal)));
        }
    }

    [Fact]
    public void An_admin_hears_of_a_watched_player_at_the_connection_and_reads_the_memos_at_the_login()
    {
        var w = new RealHeadlessWorld(config: Config(), strict: false);
        using (w)
        {
            w.Join("Pleb");
            w.Run(Second);
            Note(w, "late", "watch for theft", type: "watchlist entry", secret: true);
            Note(w, "boss", "the memo <b>text</b>", type: "memo");

            // the admin logs in: the memos (tg's display_admin_memos)
            (RealHeadlessWorld.Player boss, List<string> bossTexts) = JoinListening(w, "Boss");
            w.Run(Second);
            Assert.True(Heard(bossTexts, "Memo by"), string.Join("\n", bossTexts));
            Assert.True(Heard(bossTexts, "the memo "));

            // the watched key connects: the admins are told (tg's scream_about_watchlists)
            JoinListening(w, "Late");
            w.Run(Second);
            Assert.True(Heard(bossTexts, "has been on the watchlist since"), string.Join("\n", bossTexts));
            Assert.True(Heard(bossTexts, "watch for theft"));
        }
    }

    [Fact]
    public void A_message_for_a_player_is_shown_at_the_login_and_the_player_reading_it_marks_it_sent()
    {
        var w = new RealHeadlessWorld(config: Config(), strict: false);
        using (w)
        {
            RealHeadlessWorld.Player pleb = w.Join("Pleb");
            RealHeadlessWorld.Player other = w.Join("Other");
            w.Run(Second);
            SessionToken token = pleb.Client.Token;
            long id = Note(w, "pleb", "please read the rules", type: "message");
            w.Leave(pleb);

            (RealHeadlessWorld.Player back, List<string> texts) = JoinListening(w, "Pleb", token);
            w.Run(Second);
            Assert.True(Heard(texts, "Admin message left by"), string.Join("\n", texts));
            Assert.True(Heard(texts, "please read the rules"));

            // another player cannot mark it read; its owner's click does
            Forge(w, "other", "byond://?messageread=" + id);
            Assert.Equal("message", Db(w).FindAdminMessage(id).Type);
            string link = texts.Select(t => Href(t, "messageread=")).First(h => h != null);
            Assert.True(back.Session.Topic(link));
            w.Run(Second / 2);
            Assert.Equal("message sent", Db(w).FindAdminMessage(id).Type);
        }
    }

    [Fact]
    public void The_notes_are_refused_without_the_admin_right_and_after_a_deadmin_during_a_prompt()
    {
        var (w, boss, dbg, pleb) = Start();
        using (w)
        {
            long id = Note(w, "pleb", "kept remark");
            int count = Db(w).MessagesOfKey("pleb").Count;

            // a rank without R_ADMIN is given no page by Investigate; a link forged by it or by a player changes nothing and opens nothing
            Verb(w, dbg, "investigate_show");
            Submit(w, dbg, "ListInputWindow", UiValue.Of("notes, memos, watchlist"));
            Assert.Null(Browse(dbg, "Manage player notes"));
            foreach (string who in new[] { "dbg", "pleb" })
            {
                foreach (string keys in new[] { "addnote=Pleb", "addnoteempty=1", "deletemessage=" + id, "secretmessage=" + id, "editmessage=" + id, "editmessageexpiry=" + id, "showmessageckey=pleb", "showmemo=1", "messageedits=" + id })
                    ForgeHolder(w, who, keys);
                w.Run(Second);
            }
            Assert.False(Prompted(dbg), Open(dbg));
            Assert.False(Prompted(pleb), Open(pleb));
            Assert.Null(Browse(dbg, "Manage player notes"));
            Assert.Null(Browse(pleb, "Manage player notes"));
            Assert.Equal(count, Db(w).MessagesOfKey("pleb").Count);
            Assert.False(Db(w).FindAdminMessage(id).Secret);

            // an admin deadmined while a prompt is open writes nothing: a new note, an edit, a delete
            OpenNotes(w, boss);
            Click(w, boss, "addnoteempty=1");
            Submit(w, boss, "TextInputModal", UiValue.Of("pleb"));
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            Submit(w, boss, "TextInputModal", UiValue.Of("typed after the deadmin"));
            Choose(w, boss, "No");
            Choose(w, boss, "No");
            Submit(w, boss, "ListInputWindow", UiValue.Of("High"));
            Assert.Equal(count, Db(w).MessagesOfKey("pleb").Count);
            Assert.DoesNotContain(Db(w).MessagesOfKey("pleb"), m => m.Text.Contains("deadmin", StringComparison.Ordinal));

            // readmin, then the prompts of an edit and of a delete are cut by a deadmin as well
            Do(w, () => ((datum_admins)GLOB.deadmins["boss"]).activate()); // tg's readmin
            KeyPage(w, boss, "pleb");
            Click(w, boss, "editmessage=" + id);
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            Submit(w, boss, "TextInputModal", UiValue.Of("edited after the deadmin"));
            Assert.Equal("kept remark", Db(w).FindAdminMessage(id).Text);
            Do(w, () => ((datum_admins)GLOB.deadmins["boss"]).activate()); // tg's readmin
            Click(w, boss, "deletemessage=" + id);
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            Choose(w, boss, "Yes");
            Assert.NotNull(Db(w).FindAdminMessage(id));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_player_reads_the_notes_about_them_without_links_or_secrets_when_the_server_allows_it()
    {
        var (w, _, _, pleb) = Start();
        using (w)
        {
            Note(w, "pleb", "a visible remark");
            Note(w, "pleb", "a secret remark", secret: true);
            var chat = Listen(pleb);
            Assert.True(pleb.Session.UiAct(Limits.EscapeMenuUiWindow, "opened", null));
            w.Run(Second);

            // off, as tg's default config has it
            Assert.True(pleb.Session.UiAct(Limits.EscapeMenuUiWindow, "see_notes", null));
            w.Run(Second);
            Assert.Null(Browse(pleb, "Manage player notes"));
            Assert.True(Heard(chat, "Seeing notes has been disabled on this server."));

            Do(w, () => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_see_own_notes), 1f)));
            Assert.True(pleb.Session.UiAct(Limits.EscapeMenuUiWindow, "see_notes", null));
            w.Run(Second);
            string page = Page(Browse(pleb, "Manage player notes"));
            Assert.Contains("a visible remark", page, StringComparison.Ordinal);
            Assert.DoesNotContain("a secret remark", page, StringComparison.Ordinal);
            Assert.DoesNotContain("editmessage", page, StringComparison.Ordinal);
            Assert.DoesNotContain("nonalpha", page, StringComparison.Ordinal);
            Assert.Equal(0, Runtimes(w));
        }
    }

    // ---- known alts ----

    [Fact]
    public void Known_alts_are_added_listed_and_deleted_by_an_admin_and_refused_to_the_rest()
    {
        var (w, boss, dbg, pleb) = Start();
        using (w)
        {
            // refused: a rank without R_ADMIN opens nothing
            Verb(w, dbg, "known_alts_panel");
            Assert.Null(Browse(dbg, "Known Alts"));
            Verb(w, boss, "known_alts_panel");
            UiWindowState panel = Browse(boss, "Known Alts");
            Assert.True(panel != null, Open(boss) + "\n" + w.Err);
            string html = Page(panel);
            Assert.Contains("All Known Alts", html, StringComparison.Ordinal);

            // Add: the main key, the alt, and the question of a ban (No)
            string add = Href(html, "action=add");
            Assert.NotNull(add);
            Forge(w, "dbg", add);
            Assert.False(Prompted(dbg), Open(dbg));
            Assert.True(boss.Session.Topic(add));
            w.Run(Second / 2);
            Submit(w, boss, "TextInputModal", UiValue.Of("Main Key"));
            Submit(w, boss, "TextInputModal", UiValue.Of("The Alt!"));
            Choose(w, boss, "No");
            Assert.Single(Db(w).KnownAlts());
            KnownAltRow alt = Db(w).KnownAlts()[0];
            Assert.Equal(("mainkey", "thealt", "boss"), (alt.Ckey1, alt.Ckey2, alt.AdminCkey.ToLowerInvariant()));
            html = Page(Browse(boss, "Known Alts"));
            Assert.Contains("mainkey", html, StringComparison.Ordinal);
            Assert.Contains("is an alt of", html, StringComparison.Ordinal);

            // the same pair, either way round, is refused
            Assert.True(boss.Session.Topic(add));
            w.Run(Second / 2);
            Submit(w, boss, "TextInputModal", UiValue.Of("thealt"));
            Submit(w, boss, "TextInputModal", UiValue.Of("mainkey"));
            Choose(w, boss, "Ok");
            Assert.Single(Db(w).KnownAlts());

            // a deadmin between the two prompts adds nothing
            Assert.True(boss.Session.Topic(add));
            w.Run(Second / 2);
            Submit(w, boss, "TextInputModal", UiValue.Of("one"));
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            Submit(w, boss, "TextInputModal", UiValue.Of("two"));
            Assert.Single(Db(w).KnownAlts());
            Do(w, () => ((datum_admins)GLOB.deadmins["boss"]).activate()); // tg's readmin

            // Delete asks, and a refused rank cannot reach it
            string delete = Href(html, "action=delete");
            Assert.NotNull(delete);
            Forge(w, "dbg", delete);
            Assert.False(Prompted(dbg), Open(dbg));
            Assert.True(boss.Session.Topic(delete));
            w.Run(Second / 2);
            Choose(w, boss, "No");
            Assert.Single(Db(w).KnownAlts());
            Assert.True(boss.Session.Topic(delete));
            w.Run(Second / 2);
            Choose(w, boss, "Yes");
            Assert.True(Db(w).KnownAlts().Count == 0, Open(boss) + " ERR " + w.Err + " OUT " + w.Out);
            Assert.Equal(0, Runtimes(w));
        }
    }

    // ---- tickets ----

    [Fact]
    public void An_admin_help_is_logged_and_shown_in_the_player_ticket_history_of_a_later_round()
    {
        SessionToken bossToken;
        using (var w = new RealHeadlessWorld(config: Config(), strict: false))
        {
            RealHeadlessWorld.Player boss = w.Join("Boss");
            bossToken = boss.Client.Token;
            RealHeadlessWorld.Player pleb = w.Join("Pleb");
            w.Run(4 * Second);

            Assert.True(pleb.Session.UiAct(Limits.EscapeMenuUiWindow, "create_ticket", null));
            w.Run(Second);
            UiWindowState box = Window(pleb, "Adminhelp");
            Assert.NotNull(box);
            Assert.True(pleb.Session.UiAct(box.Window, "ahelp", UiValue.ObjectOf(("message", UiValue.Of("The <b>clown</b> stole my shoes")), ("urgent", UiValue.Of(false)))));
            w.Run(Second);
            // the admin answers from the ticket's links (tg's history lists a ticket whose latest row involves the key, so it is left open)
            string reference = In(w, () => Dm.str(REF(GLOB.ahelp_tickets.CKey2ActiveTicket("pleb"))));
            ForgeHolder(w, "boss", "ahelp=" + reference + ";ahelp_action=reply");
            Submit(w, boss, "TextInputModal", UiValue.Of("On our way"));

            // the log of the table: the opening and the reply, by the key
            string dump;
            using (var raw = new SqliteConnection("Data Source=" + DatabasePath + ";Pooling=False"))
            {
                raw.Open();
                using SqliteCommand all = raw.CreateCommand();
                all.CommandText = "SELECT round_id, ticket, action, sender, recipient FROM ticket";
                using SqliteDataReader rd = all.ExecuteReader();
                var lines = new List<string>();
                while (rd.Read())
                    lines.Add(rd.GetValue(0) + "/" + rd.GetValue(1) + "/" + rd.GetValue(2) + "/" + rd.GetValue(3) + "/" + rd.GetValue(4));
                dump = string.Join("; ", lines);
            }
            List<TicketLogRow> log = Db(w).TicketLog("1", 1);
            Assert.True(log.Count > 0, "ticket rows: " + dump + " " + w.Err);
            Assert.Contains(log, e => e.Action == "Ticket Opened" && e.Sender == "pleb" && e.Message.Contains("clown", StringComparison.Ordinal));
            Assert.Contains(log, e => e.Action == "Reply" && e.Sender == "boss" && e.Recipient == "pleb" && e.Message.Contains("On our way", StringComparison.Ordinal));
        }

        // the next round: the history of the key is the earlier rounds' tickets
        using var second = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player boss2 = JoinListening(second, "Boss", bossToken).Player;
        RealHeadlessWorld.Player dbg = second.Join("Dbg");
        second.Run(4 * Second);
        Verb(second, dbg, "player_ticket_history");
        Assert.Null(Window(dbg, "PlayerTicketHistory"));
        Verb(second, boss2, "player_ticket_history");
        UiWindowState window = Window(boss2, "PlayerTicketHistory");
        Assert.True(window != null, Open(boss2) + "\n" + second.Err);
        Assert.True(window.Merged.Get("db_connected").Truthy);
        Act(second, boss2, window, "cache-user", ("target", UiValue.Of("Pleb")), ("amount", UiValue.Of(5)));
        window = Window(boss2, "PlayerTicketHistory");
        Assert.Contains(window.Merged.Get("cached_ckeys").Items, k => k.Text == "pleb");
        Act(second, boss2, window, "select-user", ("target", UiValue.Of("pleb")));
        second.Run(2 * Second);
        window = Window(boss2, "PlayerTicketHistory");
        Assert.True(window.Merged.Get("ticket_cache") != null, window.Merged.ToJson() + " ERR " + second.Err + " sel " + In(second, () => GLOB.player_ticket_history.user_selections.Count));
        UiValue ticket = Assert.Single(window.Merged.Get("ticket_cache").Items);
        Assert.Equal(1, ticket.Num("round_id"));
        Assert.Equal(1, ticket.Num("ticket_number"));
        Assert.Contains(ticket.Get("ticket_log").Items, e => e.Str("action") == "Ticket Opened" && e.Str("message").Contains("clown", StringComparison.Ordinal));
        Assert.Contains(ticket.Get("ticket_log").Items, e => e.Str("action") == "Reply" && e.Str("origin_ckey") == "boss" && e.Str("target_ckey") == "pleb");

        // a key that is not a ckey is looked up as its ckey, and nothing is found for a stranger
        Act(second, boss2, window, "cache-user", ("target", UiValue.Of("Nobody At All")), ("amount", UiValue.Of(5)));
        window = Window(boss2, "PlayerTicketHistory");
        Assert.DoesNotContain(window.Merged.Get("cached_ckeys").Items, k => k.Text == "nobodyatall");
        // a selection of a key that is not cached, and a request for none or too many tickets, change nothing
        Act(second, boss2, window, "select-user", ("target", UiValue.Of("stranger")));
        Act(second, boss2, window, "cache-user", ("target", UiValue.Of("pleb")), ("amount", UiValue.Of(0)));
        Assert.Equal(0, Runtimes(second));
    }

    [Fact]
    public void The_ticket_history_window_acts_only_for_an_admin()
    {
        var (w, boss, _, pleb) = Start();
        using (w)
        {
            Verb(w, boss, "player_ticket_history");
            UiWindowState window = Window(boss, "PlayerTicketHistory");
            Assert.NotNull(window);
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            // an act after the deadmin: refused even before the window closes itself
            datum_tgui ui = In(w, () => SStgui.get_open_ui(w.MobOf(boss), GLOB.player_ticket_history) as datum_tgui);
            if (ui != null)
            {
                ui.status = UI_INTERACTIVE;
                bool acted = In(w, () => Dm.truthy(Waiting.NoSleep(GLOB.player_ticket_history.ui_act("cache-user", Dm.list(Dm.kv("target", "pleb"), Dm.kv("amount", 5)), ui, null))));
                Assert.False(acted);
                Assert.Equal(0, In(w, () => GLOB.player_ticket_history.ticket_histories.Count));
            }
            Assert.Equal(0, Runtimes(w));
        }
    }

    // ---- playtime ----

    private static void TrackingOn(RealHeadlessWorld w)
        => Do(w, () =>
        {
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_tracking), 1f));
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_restrictions_other), 1f));
        });

    // the client's tally for a minutes tick, written at once as the timer of update_exp_list would
    private static void AddMinutes(RealHeadlessWorld w, string ckey, float minutes)
        => Do(w, () =>
        {
            ((client)GLOB.directory[ckey]).update_exp_list(minutes);
            SSblackbox.update_exp_db();
        });

    private static string JobOf(RealHeadlessWorld w, string ckey) => In(w, () => ((client)GLOB.directory[ckey]).mob.mind?.assigned_role?.title);

    // a job that needs `required` minutes of the type of the job `title`
    private static float Remaining(RealHeadlessWorld w, string ckey, string title, float required)
        => In(w, () =>
        {
            datum_job job = (datum_job)SSjob.get_job("Janitor");
            job.exp_requirements = required;
            job.exp_required_type = ((datum_job)SSjob.get_job(title)).exp_granted_type;
            return Dm.num(job.required_playtime_remaining((client)GLOB.directory[ckey]));
        });

    [Fact]
    public void Playtime_accrues_for_the_job_played_and_is_kept_in_the_database()
    {
        var (w, _, _, _) = Start();
        using (w)
        {
            TrackingOn(w);
            // the living crew member of the test world has a job: its minutes are tallied under Living and under the job
            string title = JobOf(w, "pleb");
            Assert.False(string.IsNullOrEmpty(title), "the player has no job");
            AddMinutes(w, "pleb", 10);
            AddMinutes(w, "pleb", 5);
            Dictionary<string, long> stored = Db(w).RoleTimes("pleb");
            Assert.Equal(15, stored["Living"]);
            Assert.Equal(15, stored[title]);
            Assert.Equal(15f, In(w, () => Dm.num(((client)GLOB.directory["pleb"]).get_exp_living(1f))));
            Assert.Equal("15m", In(w, () => Dm.str(((client)GLOB.directory["pleb"]).get_exp_living())));

            // an admin with the ban right is tallied as an admin too; the log keeps each change as tg's triggers do
            AddMinutes(w, "boss", 10);
            Assert.Equal(10, Db(w).RoleTimes("boss")["Admin"]);
            (long entries, long delta) = (0, 0);
            using (var connection = new SqliteConnection("Data Source=" + DatabasePath + ";Pooling=False"))
            {
                connection.Open();
                using SqliteCommand log = connection.CreateCommand();
                log.CommandText = "SELECT COUNT(*), SUM(delta) FROM role_time_log WHERE ckey = 'pleb' AND job = 'Living'";
                using SqliteDataReader r = log.ExecuteReader();
                Assert.True(r.Read());
                (entries, delta) = (r.GetInt64(0), r.GetInt64(1));
            }
            Assert.Equal((2L, 15L), (entries, delta));

            // the blackbox's own fire (after the first five minutes) tallies ten minutes for each client that is here, and its timer writes them
            Do(w, () =>
            {
                SSblackbox.triggertime = Dm.world.time - 4000;
                Waiting.NoSleep(SSblackbox.fire());
            });
            w.Run(3 * Second);
            Assert.Equal(25, Db(w).RoleTimes("pleb")["Living"]);
            Assert.Equal(20, Db(w).RoleTimes("boss")["Admin"]);

            // an away client accrues nothing, nor tracking that is off
            Do(w, () => ((client)GLOB.directory["pleb"]).inactivity = 100000f);
            Do(w, () => SSblackbox.update_exp(10));
            w.Run(3 * Second);
            Assert.Equal(25, Db(w).RoleTimes("pleb")["Living"]);
            Do(w, () => ((client)GLOB.directory["pleb"]).inactivity = 0f);
            Do(w, () => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_tracking), 0f)));
            AddMinutes(w, "pleb", 10);
            Assert.Equal(25, Db(w).RoleTimes("pleb")["Living"]);
        }
    }

    [Fact]
    public void A_job_that_asks_for_playtime_is_refused_until_it_is_reached_when_the_config_enables_it()
    {
        var (w, boss, _, _) = Start();
        using (w)
        {
            TrackingOn(w);
            string title = JobOf(w, "pleb");
            AddMinutes(w, "pleb", 15);

            Assert.Equal(5f, Remaining(w, "pleb", title, 20));
            AddMinutes(w, "pleb", 5);
            Assert.Equal(0f, Remaining(w, "pleb", title, 20));
            Assert.Equal(25f, Remaining(w, "pleb", title, 45));

            // the gates that stand apart: no config, an admin's bypass, the exempt flag
            Do(w, () => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_restrictions_other), 0f)));
            Assert.Equal(0f, Remaining(w, "pleb", title, 45));
            Do(w, () => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_restrictions_other), 1f)));
            Assert.Equal(45f, Remaining(w, "boss", title, 45));
            Do(w, () => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_restrictions_admin_bypass), 1f)));
            Assert.Equal(0f, Remaining(w, "boss", title, 45));
            Assert.Equal(25f, Remaining(w, "pleb", title, 45));
            Do(w, () => ((client)GLOB.directory["pleb"]).update_flag_db(DB_FLAG_EXEMPT, Dm.TRUE));
            Assert.Equal(0f, Remaining(w, "pleb", title, 45));
            Assert.Equal(1, Db(w).PlayerFlags("pleb").Flags);
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void A_drone_shell_asks_for_the_silicon_playtime_when_the_config_enables_it()
    {
        var (w, boss, _, pleb) = Start();
        using (w)
        {
            TrackingOn(w);
            var chat = Listen(pleb);
            bool Allowed(string ckey, bool silent = false) => In(w, () =>
            {
                var client = (client)GLOB.directory[ckey];
                var shell = Dm.@new<obj_effect_mob_spawn_ghost_role_drone>(get_turf(client.mob));
                return Dm.truthy(shell.allow_spawn(client.mob, silent ? 1f : 0f));
            });

            // no time as a silicon: refused, with the missing time said
            Assert.False(Allowed("pleb"));
            w.Run(Second / 2);
            Assert.True(Heard(chat, "to spawn as a Maintenance Drone!"), "no refusal");
            Assert.True(Heard(chat, "Silicon"));
            int lines = chat.Count;
            Assert.False(Allowed("pleb", silent: true));
            w.Run(Second / 2);
            Assert.Equal(lines, chat.Count);

            // the playtime of the job of a silicon, the admin's bypass and the exempt flag
            Do(w, () => ((client)GLOB.directory["pleb"]).prefs.exp["Cyborg"] = 900f);
            Assert.True(Allowed("pleb"));
            Do(w, () => ((client)GLOB.directory["pleb"]).prefs.exp["Cyborg"] = 0f);
            Assert.False(Allowed("boss", silent: true));
            Do(w, () => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_restrictions_admin_bypass), 1f)));
            Assert.True(Allowed("boss"));
            Do(w, () => ((client)GLOB.directory["pleb"]).prefs.db_flags = DB_FLAG_EXEMPT);
            Assert.True(Allowed("pleb"));
            // with the restriction off, as tg's default config has it
            Do(w, () => ((client)GLOB.directory["pleb"]).prefs.db_flags = 0);
            Do(w, () => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_restrictions_other), 0f)));
            Assert.True(Allowed("pleb"));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void The_playtime_is_loaded_at_the_login_and_refuses_the_late_join_of_a_gated_job()
    {
        var w = new RealHeadlessWorld(config: Config(lobby: true), strict: false);
        using (w)
        {
            RealHeadlessWorld.Player boss = w.Join("Boss");
            w.Run(Second);
            TrackingOn(w);
            Db(w).AddRoleTimes(new List<(string, string, long)> { ("pleb", "Assistant", 15), ("pleb", "Living", 15) });
            RealHeadlessWorld.Player pleb = w.Join("Pleb");
            w.Run(Second);

            // new_player/Login: set_exp_from_db
            (float living, float exempt) = In(w, () => (Dm.num(((client)GLOB.directory["pleb"]).get_exp_living(1f)), Dm.num(((client)GLOB.directory["pleb"]).prefs.db_flags)));
            Assert.Equal(15f, living);
            Assert.Equal(0f, exempt);

            // the lobby is not tallied; a gated job is unavailable for its missing minutes and open once they are reached
            AddMinutes(w, "pleb", 10);
            Assert.Equal(15, Db(w).RoleTimes("pleb")["Living"]);
            object eligible(float required) => In(w, () =>
            {
                var c = (client)GLOB.directory["pleb"];
                datum_job job = (datum_job)SSjob.get_job("Janitor");
                job.exp_requirements = required;
                job.exp_required_type = ((datum_job)SSjob.get_job("Assistant")).exp_granted_type;
                var lobby = c.mob as mob_dead_new_player;
                lobby.mind ??= Dm.@new<datum_mind>(lobby.key);
                return SSjob.check_job_eligibility(lobby, job);
            });
            Assert.True(Dm.eq(eligible(40), JOB_UNAVAILABLE_PLAYTIME));
            Assert.False(Dm.eq(eligible(10), JOB_UNAVAILABLE_PLAYTIME));
            Assert.Equal(0, Runtimes(w));
        }
    }

    [Fact]
    public void The_tracked_playtime_window_shows_the_tally_and_only_an_admin_toggles_the_exempt_flag()
    {
        var (w, boss, dbg, pleb) = Start();
        using (w)
        {
            TrackingOn(w);
            AddMinutes(w, "pleb", 90);
            string title = JobOf(w, "pleb");

            // a player's own window: the totals and the jobs, with no right to the checkbox
            Do(w, () =>
            {
                var c = (client)GLOB.directory["pleb"];
                World.Current.usr = c.mob; // the verb runs with the player's mob as usr
                c.self_playtime();
                World.Current.usr = null;
            });
            w.Run(Second);
            UiWindowState own = Window(pleb, "TrackedPlaytime");
            Assert.True(own != null, Open(pleb) + "\n" + w.Err);
            Assert.Equal(90, own.Merged.Num("livingTime"));
            Assert.Equal(90, own.Merged.Get("jobPlaytimes").Num(title));
            Assert.False(own.Merged.Get("isAdmin").Truthy);
            var bossChat = Listen(boss);
            Act(w, pleb, own, "toggle_exempt");
            Assert.Equal(0, Db(w).PlayerFlags("pleb").Flags);
            Assert.True(Heard(bossChat, "attempted to toggle job playtime exempt status without admin rights"));

            // an admin opens a player's window from the player panel's link and toggles the flag, on and off
            string reference = In(w, () => Dm.str(REF(((client)GLOB.directory["pleb"]).mob)));
            ForgeHolder(w, "boss", "getplaytimewindow=" + reference); // the player panel's link
            UiWindowState view = Window(boss, "TrackedPlaytime");
            Assert.True(view != null, Open(boss) + "\n" + w.Err);
            Assert.True(view.Merged.Get("isAdmin").Truthy);
            Act(w, boss, view, "toggle_exempt");
            Assert.Equal(1, Db(w).PlayerFlags("pleb").Flags);
            Assert.True(In(w, () => Dm.truthy(Dm.bitand(((client)GLOB.directory["pleb"]).prefs.db_flags, DB_FLAG_EXEMPT))));
            Act(w, boss, Window(boss, "TrackedPlaytime"), "toggle_exempt");
            Assert.Equal(0, Db(w).PlayerFlags("pleb").Flags);

            // a rank without R_ADMIN opens none and the admin deadmined since the window opened toggles nothing
            ForgeHolder(w, "dbg", "getplaytimewindow=" + reference);
            Assert.Null(Window(dbg, "TrackedPlaytime"));
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            Act(w, boss, Window(boss, "TrackedPlaytime"), "toggle_exempt");
            Assert.Equal(0, Db(w).PlayerFlags("pleb").Flags);
            Do(w, () => ((datum_admins)GLOB.deadmins["boss"]).activate()); // tg's readmin

            // the Player Playtime list
            Verb(w, boss, "cmd_admin_check_player_exp");
            UiWindowState list = Browse(boss, "Playtime Report");
            Assert.True(list != null, Open(boss));
            Assert.Contains("Pleb", Page(list), StringComparison.Ordinal);
            Assert.Contains("1h", Page(list), StringComparison.Ordinal);
            Assert.Equal(0, Runtimes(w));
        }
    }

    // ---- the database ----

    [Fact]
    public void A_database_of_the_previous_schema_upgrades_and_keeps_its_notes()
    {
        string path = Path.Combine(_folder, "old.sqlite");
        using (var created = new ServerDatabase(path))
        {
            Assert.Equal(ServerDatabase.LatestVersion, created.SchemaVersion);
            created.CreateMessage(new AdminMessageNew("note", "oldkey", "boss", "from the old days", null, "Old", "1", false, null, "none"));
            created.CreateMessage(new AdminMessageNew("note", "oldkey", "boss", "<b>raw</b> & 'quoted'", null, "Old", "1", false, null, "none"));
        }

        // as version 2 left it: none of the admin panels' tables or columns
        using (var raw = new SqliteConnection("Data Source=" + path + ";Pooling=False"))
        {
            raw.Open();
            using SqliteCommand downgrade = raw.CreateCommand();
            downgrade.CommandText = """
                DROP TABLE poll_question; DROP TABLE poll_option; DROP TABLE poll_textreply; DROP TABLE poll_vote;
                DROP TABLE stickyban; DROP TABLE stickyban_matched_ckey; DROP TABLE stickyban_matched_ip; DROP TABLE stickyban_matched_cid;
                DROP TABLE ipintel; DROP TABLE ipintel_whitelist; DROP TABLE achievements; DROP TABLE achievement_metadata;
                DROP TABLE fish_progress; DROP TABLE pda_themes_progress; DROP TABLE tutorial_completions;
                DROP TRIGGER role_timeTlogupdate; DROP TRIGGER role_timeTloginsert; DROP TRIGGER role_timeTlogdelete;
                DROP TABLE role_time_log; DROP TABLE role_time; DROP TABLE ticket; DROP TABLE known_alts;
                DROP INDEX idx_msg_ckey_time;
                ALTER TABLE messages DROP COLUMN server; ALTER TABLE messages DROP COLUMN server_ip; ALTER TABLE messages DROP COLUMN server_port;
                ALTER TABLE messages DROP COLUMN playtime; ALTER TABLE messages DROP COLUMN lasteditor; ALTER TABLE messages DROP COLUMN edits;
                ALTER TABLE player DROP COLUMN flags;
                PRAGMA user_version = 2;
                """;
            downgrade.ExecuteNonQuery();
        }

        using var upgraded = new ServerDatabase(path);
        Assert.Equal(ServerDatabase.LatestVersion, upgraded.SchemaVersion);
        List<AdminMessageRow> oldRows = upgraded.MessagesOfKey("oldkey");
        Assert.Equal(2, oldRows.Count);
        AdminMessageRow old = oldRows.Single(r => r.Text == "from the old days");
        // a row written before the upgrade held raw text; the pages show stored text unescaped, so the upgrade encodes it once
        Assert.Contains(oldRows, r => r.Text == Dm.html_encode("<b>raw</b> & 'quoted'") && !r.Text.Contains('<', StringComparison.Ordinal));
        Assert.Null(old.Server);
        Assert.True(upgraded.EditMessageText(old.Id, "edited", "boss", "Edited<hr>"));
        Assert.Equal("Edited<hr>", upgraded.MessageEdits(old.Id));
        Assert.True(upgraded.AddKnownAlt("a", "b", "boss"));
        Assert.True(upgraded.AddRoleTimes(new List<(string, string, long)> { ("a", "Living", 5), ("a", "Living", 7) }));
        Assert.Equal(12, upgraded.RoleTimes("a")["Living"]);
        Assert.True(upgraded.LogTicket(1, "Ticket Opened", "help", null, "a", "1", false));
        Assert.Equal(0, upgraded.PlayerFlags("nobody").Flags ?? 0);
    }

    [Fact]
    public void Every_value_reaches_the_database_as_a_parameter()
    {
        using var db = new ServerDatabase(null);
        const string nasty = "x'); DROP TABLE messages;--";
        long id = db.CreateMessage(new AdminMessageNew("note", nasty.Substring(0, 20), "boss", nasty, null, nasty, null, false, null, "none")).Value;
        Assert.Equal(nasty, db.FindAdminMessage(id).Text);
        Assert.Equal(nasty, db.FindAdminMessage(id).Server);
        // a type or a severity outside tg's enums and a text past the column are refused as a failed query
        Assert.Null(db.CreateMessage(new AdminMessageNew("not a type", "a", "b", "t", null, null, null, false, null, null)));
        Assert.Null(db.CreateMessage(new AdminMessageNew("note", "a", "b", "t", null, null, null, false, null, "dire")));
        Assert.Null(db.CreateMessage(new AdminMessageNew("note", "a", "b", new string('x', ServerDatabase.MessageTextLimit + 1), null, null, null, false, null, null)));
        Assert.False(db.EditMessageSeverity(id, nasty, "boss", "e"));
        // the index's prefix is a literal one
        db.CreateMessage(new AdminMessageNew("note", "abc_d", "b", "t", null, null, null, false, null, null));
        db.CreateMessage(new AdminMessageNew("note", "abcxd", "b", "t", null, null, null, false, null, null));
        Assert.Equal(new[] { "abc_d" }, db.MessageKeys(MessageKeySearch.Prefix, "abc_").Select(k => k.Ckey).ToArray());
        Assert.Empty(db.MessageKeys(MessageKeySearch.Prefix, ".*"));
        Assert.Equal(3, db.MessageKeys(MessageKeySearch.All, "").Count);
        Assert.NotNull(db.MessagesOfKey("abcxd"));
        Assert.Single(db.MessagesOfKey("abc_d"));

        // the other write paths take the same text as a value
        Assert.True(db.EditMessageText(id, nasty, "boss", nasty));
        Assert.True(db.EditMessageExpiry(id, nasty, "boss", nasty));
        Assert.True(db.ToggleMessageSecret(id, "boss", nasty));
        Assert.True(db.AddKnownAlt("a'; DROP TABLE known_alts;--", "b", nasty));
        Assert.Equal(nasty, db.KnownAlts().Single().AdminCkey);
        Assert.True(db.AddRoleTimes(new List<(string, string, long)> { ("k'; DROP TABLE role_time;--", nasty, 3) }));
        Assert.Equal(3, db.RoleTimes("k'; DROP TABLE role_time;--")[nasty]);
        Assert.True(db.LogTicket(1, nasty.Substring(0, 20), nasty, nasty, nasty, "1", false));
        Assert.Equal(nasty, Assert.Single(db.TicketLog("1", 1)).Message);
        Assert.Equal(nasty, db.FindAdminMessage(id).Text);
        Assert.NotNull(db.MessagesOfType("note"));

        // a key as long as a name may be (Limits.MaxNameChars) is kept whole
        string longKey = new string('k', Limits.MaxNameChars);
        Assert.NotNull(db.CreateMessage(new AdminMessageNew("note", longKey, longKey, "t", null, null, null, false, null, null)));
        Assert.True(db.AddKnownAlt(longKey, "b2", longKey));
        Assert.True(db.AddRoleTimes(new List<(string, string, long)> { (longKey, "Living", 1) }));
        Assert.Equal(1, db.LivingMinutes(longKey));
    }

    [Fact]
    public void The_admin_panels_adapter_gives_the_logged_answers_back_in_order_in_a_replay()
    {
        // the answers of a run with a database, the library's and the panels' in the one log
        using var db = new ServerDatabase(null);
        long id = db.CreateMessage(new AdminMessageNew("note", "pleb", "boss", "a <b>remark</b> \"quoted\"\nover two lines", null, "Server", "3", true, "2999-01-01 00:00:00", "high")).Value;
        db.AddRoleTimes(new List<(string, string, long)> { ("pleb", "Living", 5) });
        var log = new CommandLog();
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(new List<PollQuestionRow>())); // the polls the world loads at its start
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize<long?>(id));
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(new List<LibraryBookRow>()));
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(db.MessagesOfKey("pleb")));
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(db.RoleTimes("pleb")));
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(db.PlayerFlags("pleb")));
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(db.MessageKeys(MessageKeySearch.All, "")));
        log.Finish(10, 0xABCDEF);
        CommandLog back = CommandLog.Parse(log.ToText(), out string error);
        Assert.Null(error);

        // a replay has no database: the host's adapter answers from the log, whichever seam asks, one answer after the other
        using var replay = new ServerHost(back.ReplayConfig(), replay: back, strictNotTranslated: true);
        using (replay.World.Enter())
        {
            IAdminSql sql = AdminSqlSeam.Current;
            Assert.Equal(id, sql.CreateMessage(new AdminMessageNew("note", "pleb", "boss", "ignored", null, null, null, false, null, null)));
            Assert.Empty(LibraryArchiveSeam.Current.RandomBooks("Fiction", 1));
            Assert.Equal(db.MessagesOfKey("pleb"), sql.MessagesOfKey("pleb"));
            Assert.Equal(5, sql.RoleTimes("pleb")["Living"]);
            Assert.Null(sql.PlayerFlags("pleb").Flags);
            Assert.Equal("pleb", sql.MessageKeys(MessageKeySearch.All, "")[0].Ckey);
            Assert.Null(sql.MessagesOfKey("pleb")); // the log is used up
        }
    }
}
