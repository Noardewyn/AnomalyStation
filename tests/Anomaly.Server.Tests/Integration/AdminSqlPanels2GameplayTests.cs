using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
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
/// The second half of the admin panels that tg backs with its SQL database, as admins and players use them on a real server with its SQLite file:
/// the polls (the management panels, the lobby's poll list and the five poll types' voting), the sticky bans (the panel and the login check
/// that stands for BYOND's engine), the VPN lookup with its whitelist (the HTTP faked, no test reaches the network) and the achievements
/// admin panel. Rights are refused without the flag tg checks, also after the admin is deadmined during a prompt; what is typed is stored
/// escaped; the database survives a restart of the server and upgrades from the previous schema.
/// </summary>
public sealed class AdminSqlPanels2GameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminsql2-" + Guid.NewGuid().ToString("N"));

    public AdminSqlPanels2GameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Pollster
            Include = POLL
            Exclude =
            Edit =

            Name = Banner
            Include = BAN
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
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nPollster = Pollster\nBanner = Banner\nDbg = Debugger\nExtra = Moderator\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private string DatabasePath => Path.Combine(_folder, "data", "anomaly.sqlite");

    private ServerConfig Config(bool lobby = false) => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        ConfigFile = Path.Combine(_folder, "server.txt"), DatabasePath = DatabasePath, Lobby = lobby,
    };

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a) => In(w, () => { a(); return 0; });

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == @interface);

    private static string Page(UiWindowState window) => string.Concat(window.Merged.Get("html").Items.Select(i => i.Text));

    // a browse() page by its title (the page's own title or tg's datum/browser's)
    private static UiWindowState Browse(RealHeadlessWorld.Player p, string title) => p.Session.Replica.UiWindows.Values
        .FirstOrDefault(v => v.Interface == Limits.BrowseUiInterface && Page(v).Contains(title, StringComparison.Ordinal));

    private static string Open(RealHeadlessWorld.Player p) => string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface + (v.Interface == Limits.BrowseUiInterface ? "(" + Regex.Match(Page(v), "<title>(.*?)</title>").Groups[1].Value + ")" : "")));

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

    private static void Verb(RealHeadlessWorld w, RealHeadlessWorld.Player p, string command)
    {
        p.Session.DevCommand("admin-verb " + command);
        w.Run(Second);
    }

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

    private static void ForgeHolder(RealHeadlessWorld w, string ckey, string keys)
        => Forge(w, ckey, "byond://?_src_=holder;admin_token=" + In(w, () => Dm.str(GLOB.href_token)) + ";" + keys);

    private static GameClient NewClient(RealHeadlessWorld w, string name, string address = null, SessionToken token = default)
    {
        LoopbackClientTransport transport = w.Network.CreateClient();
        transport.Address = address;
        return new GameClient(transport, "127.0.0.1", w.Server.Port, name, token);
    }

    // a player who joins from an address with its chat recorded from the first line
    private static (RealHeadlessWorld.Player Player, List<string> Texts) JoinFrom(RealHeadlessWorld w, string name, string address, SessionToken token = default)
    {
        GameClient client = NewClient(w, name, address, token);
        var texts = new List<string>();
        client.ServerTextReceived += t => texts.Add(t.Html);
        Assert.Equal(FeedPhase.Playing, w.Connect(client));
        return (w.Adopt(name, client), texts);
    }

    private static ServerDatabase Db(RealHeadlessWorld w) => w.Host.Database;

    private static int Runtimes(RealHeadlessWorld w) => Regex.Matches(w.Err.ToString(), "runtime at tick").Count;

    private static void NoRuntimes(RealHeadlessWorld w)
    {
        string err = w.Err.ToString();
        int at = err.IndexOf("runtime at tick", StringComparison.Ordinal);
        Assert.True(at < 0, at < 0 ? "" : err.Substring(at, Math.Min(1500, err.Length - at)));
    }

    private (RealHeadlessWorld w, Dictionary<string, RealHeadlessWorld.Player> p) Start(bool lobby = true)
    {
        var w = new RealHeadlessWorld(config: Config(lobby), strict: false);
        var players = new Dictionary<string, RealHeadlessWorld.Player>();
        // each from an address of its own: a client without one is the localhost, and tg's !localhost! rank would make it an admin
        int octet = 10;
        foreach (string name in new[] { "Boss", "Pollster", "Banner", "Mod", "Dbg", "Pleb" })
            players[name] = JoinFrom(w, name, "10.0.1." + (octet++).ToString(System.Globalization.CultureInfo.InvariantCulture)).Player;
        w.Run(4 * Second);
        return (w, players);
    }

    private static string Ref(RealHeadlessWorld w, Func<object> thing) => In(w, () => Dm.str(REF(thing())));

    // ---- polls ----

    // a poll and its options written to the database as tg's panels write them, then loaded by the admins' Reload Polls link
    private static long NewPoll(RealHeadlessWorld w, string type, string question, bool revoting = false, bool adminOnly = false, long? allowed = null, string start = null, string duration = "7", params string[] options)
    {
        long id = Db(w).SavePoll(new PollSave(null, type, start, duration, duration.Contains('-', StringComparison.Ordinal) ? null : "DAY", question, null, adminOnly, allowed, "boss", "10.0.0.1", false, revoting)).Value;
        foreach (string option in options)
            Assert.NotNull(Db(w).SavePollOption(new PollOptionSave(null, id, option, true, type == "NUMVAL", type == "NUMVAL" ? 1 : null, type == "NUMVAL" ? 5 : null,
                type == "NUMVAL" ? "worst" : null, type == "NUMVAL" ? "fine" : null, type == "NUMVAL" ? "best" : null)));
        return id;
    }

    private static void ReloadPolls(RealHeadlessWorld w)
    {
        ForgeHolder(w, "boss", "reloadpolls=1");
        w.Run(Second / 2);
    }

    private static datum_poll_question PollOf(RealHeadlessWorld w, string question) => In(w, () => Dm.each_cast<datum_poll_question>(GLOB.polls).First(p => Dm.str(p.question) == question));

    private static void OpenPolls(RealHeadlessWorld w, RealHeadlessWorld.Player p)
    {
        UiWindowState lobby = Window(p, Limits.LobbyUiInterface);
        Assert.True(lobby != null, "no lobby window (" + Open(p) + ")");
        Assert.True(p.Session.UiAct(lobby.Window, "poll", UiValue.ObjectOf()));
        w.Run(Second / 2);
    }

    private static void ViewPoll(RealHeadlessWorld w, RealHeadlessWorld.Player p, string question)
    {
        OpenPolls(w, p);
        string page = Page(Browse(p, "<B>Player polls</B>"));
        Assert.Contains(question, page, StringComparison.Ordinal);
        Click(w, p, "viewpoll=" + RefOfPoll(w, question));
    }

    private static string RefOfPoll(RealHeadlessWorld w, string question) => In(w, () => Dm.str(REF(Dm.each_cast<datum_poll_question>(GLOB.polls).First(p => Dm.str(p.question) == question))));

    private static string RefOfOption(RealHeadlessWorld w, string question, string text)
        => In(w, () => Dm.str(REF(Dm.each_cast<datum_poll_option>(Dm.each_cast<datum_poll_question>(GLOB.polls).First(p => Dm.str(p.question) == question).options).First(o => Dm.str(o.text) == text))));

    [Fact]
    public void An_admin_makes_a_poll_through_the_panels_and_a_player_sees_it_in_the_lobby_and_votes_on_it()
    {
        const string question = "Is <b>this</b> fine'; DROP TABLE poll_question;--?";
        var (w, p) = Start();
        using (w)
        {
            RealHeadlessWorld.Player boss = p["Boss"], pleb = p["Pleb"];
            Assert.False(Window(pleb, Limits.LobbyUiInterface).Merged.Truthy("hasNewPoll"));
            Assert.True(Window(pleb, Limits.LobbyUiInterface).Merged.Truthy("canPoll"));

            // the list, the new poll panel: the question, the end, an option poll's default type
            Verb(w, boss, "poll_panel");
            Assert.NotNull(Browse(boss, "Poll list Panel"));
            Click(w, boss, "newpoll=1");
            Assert.NotNull(Browse(boss, "Poll Management Panel"));
            // no duration yet: tg's own error
            var chat = Listen(boss);
            Click(w, boss, "pollsubmit=new");
            Assert.True(Heard(chat, "No duration was provided."), Open(boss));
            Assert.True(Heard(chat, "No question was provided."));
            Click(w, boss, "pollfield=question;");
            Submit(w, boss, "TextInputModal", UiValue.Of(question));
            Click(w, boss, "pollfield=enddatetimetext;");
            Submit(w, boss, "TextInputModal", UiValue.Of("2999-01-02 03:04:05"));
            Assert.Contains("&lt;b&gt;this&lt;/b&gt;", Page(Browse(boss, "Poll Management Panel")), StringComparison.Ordinal);
            Click(w, boss, "pollfield=allowrevoting;");
            Click(w, boss, "pollsubmit=new");
            // initialized, not yet saved: the poll is not offered to anyone
            Assert.Empty(Db(w).LoadPolls());
            string page = Page(Browse(boss, "Poll Management Panel"));
            Assert.Contains("Submit poll", page, StringComparison.Ordinal);
            Assert.Contains("Add Option", page, StringComparison.Ordinal);

            // an option: the text, then saved with the poll
            foreach (string text in new[] { "Yes <i>indeed</i>", "No'; --" })
            {
                Click(w, boss, "addpolloption=");
                Assert.NotNull(Browse(boss, "Poll Option Panel"));
                Click(w, boss, "polloptionfield=optiontext;");
                Submit(w, boss, "TextInputModal", UiValue.Of(text));
                Click(w, boss, "polloptionsubmit=");
                Assert.NotNull(Browse(boss, "Poll Management Panel"));
            }
            Click(w, boss, "pollsubmit=");
            PollQuestionRow saved = Assert.Single(Db(w).LoadPolls());
            Assert.Equal("OPTION", saved.Type);
            Assert.True(saved.AllowRevoting);
            Assert.False(saved.AdminOnly);
            Assert.DoesNotContain("<", saved.Question, StringComparison.Ordinal);
            Assert.Contains("DROP TABLE poll_question", saved.Question, StringComparison.Ordinal);
            Assert.Equal(2, Db(w).LoadPollOptions(new[] { saved.Id }).Count);
            Assert.DoesNotContain(Db(w).LoadPollOptions(new[] { saved.Id }), o => o.Text.Contains('<', StringComparison.Ordinal));
            Assert.Equal("boss", saved.CreatorKey.ToLowerInvariant());

            // the list shows it, escaped, with its votes
            Verb(w, boss, "poll_panel");
            string list = Page(Browse(boss, "Poll list Panel"));
            Assert.Contains("&lt;b&gt;this&lt;/b&gt;", list, StringComparison.Ordinal);
            Assert.Contains("0 players have voted", list, StringComparison.Ordinal);

            // the lobby: the badge asks for a refresh when the lobby is opened again; the player's list and page
            Forge(w, "pleb", "byond://?src=" + Ref(w, () => ((client)GLOB.directory["pleb"]).mob) + ";viewpoll=" + RefOfPoll(w, saved.Question));
            Assert.NotNull(Browse(pleb, "<B>Player poll</B>"));
            ViewPoll(w, pleb, saved.Question);
            string option = Page(Browse(pleb, "<B>Player poll</B>"));
            Assert.Contains("Revoting is enabled.", option, StringComparison.Ordinal);
            Assert.Contains("Yes &lt;i&gt;indeed&lt;/i&gt;", option, StringComparison.Ordinal);
            Assert.DoesNotContain("<i>indeed", option, StringComparison.Ordinal);
            Click(w, pleb, "voteoptionref=" + RefOfOption(w, saved.Question, "Yes &lt;i&gt;indeed&lt;/i&gt;"));

            PollVoteRow vote = Assert.Single(Db(w).PollVotes(saved.Id, "pleb"));
            Assert.Equal(Db(w).LoadPollOptions(new[] { saved.Id }).First(o => o.Text.StartsWith("Yes", StringComparison.Ordinal)).Id, vote.OptionId);
            Assert.Equal(1, Db(w).LoadPolls().Single().Votes);

            // the panel counts the vote after a reload
            Verb(w, boss, "poll_panel");
            Click(w, boss, "reloadpolls=1");
            Assert.Contains("1 players have voted", Page(Browse(boss, "Poll list Panel")), StringComparison.Ordinal);
            NoRuntimes(w);
        }
    }

    [Fact]
    public void The_lobby_marks_a_poll_the_player_has_not_answered_and_hides_an_admin_only_poll_from_players()
    {
        var (w, p) = Start();
        using (w)
        {
            NewPoll(w, "OPTION", "Open to all?", options: new[] { "a", "b" });
            NewPoll(w, "OPTION", "Only for admins?", adminOnly: true, options: new[] { "a", "b" });
            NewPoll(w, "OPTION", "Not yet?", start: "2999-01-01 00:00:00", duration: "2999-02-01 00:00:00", options: new[] { "a" });
            ReloadPolls(w);
            Assert.True(Db(w).HasNewPoll("pleb", admin: false));
            Assert.True(Db(w).HasNewPoll("boss", admin: true));

            // the players' list: only what they may vote on; the admins' list adds the admin only poll; a future poll is for nobody
            OpenPolls(w, p["Pleb"]);
            string plebs = Page(Browse(p["Pleb"], "<B>Player polls</B>"));
            Assert.Contains("Open to all?", plebs, StringComparison.Ordinal);
            Assert.DoesNotContain("Only for admins?", plebs, StringComparison.Ordinal);
            Assert.DoesNotContain("Not yet?", plebs, StringComparison.Ordinal);
            OpenPolls(w, p["Boss"]);
            string bosses = Page(Browse(p["Boss"], "<B>Player polls</B>"));
            Assert.Contains("Only for admins?", bosses, StringComparison.Ordinal);
            Assert.DoesNotContain("Not yet?", bosses, StringComparison.Ordinal);

            // a player who forges the admin only poll's page or vote gets nothing and no row is written
            string plebMob = Ref(w, () => ((client)GLOB.directory["pleb"]).mob);
            Forge(w, "pleb", "byond://?src=" + plebMob + ";viewpoll=" + RefOfPoll(w, "Only for admins?"));
            Forge(w, "pleb", "byond://?src=" + plebMob + ";votepollref=" + RefOfPoll(w, "Only for admins?") + ";voteoptionref=" + RefOfOption(w, "Only for admins?", "a"));
            Assert.Empty(Db(w).PollVotes(In(w, () => (long)Dm.num(PollOf(w, "Only for admins?").poll_id)), "pleb"));
            Assert.True(Db(w).HasNewPoll("pleb", false));

            // answering all of them takes the mark away
            long open = (long)Dm.num(PollOf(w, "Open to all?").poll_id);
            Db(w).SavePollVotes(new[] { new PollVoteSave(null, open, Db(w).LoadPollOptions(new[] { open })[0].Id, "pleb", null, "Player", null) });
            Assert.False(Db(w).HasNewPoll("pleb", admin: false));
            NoRuntimes(w);
        }
    }

    [Fact]
    public void Each_poll_type_takes_a_vote_and_revoting_follows_the_polls_setting()
    {
        var (w, p) = Start();
        using (w)
        {
            RealHeadlessWorld.Player pleb = p["Pleb"];
            long single = NewPoll(w, "OPTION", "Single?", false, options: new[] { "one", "two" });
            long text = NewPoll(w, "TEXT", "Reply?", true);
            long rating = NewPoll(w, "NUMVAL", "Rate?", true, options: new[] { "food", "drink" });
            long multi = NewPoll(w, "MULTICHOICE", "Many?", true, allowed: 2, options: new[] { "m1", "m2", "m3" });
            long irv = NewPoll(w, "IRV", "Rank?", true, options: new[] { "r1", "r2", "r3" });
            ReloadPolls(w);
            var chat = Listen(pleb);

            // OPTION: one vote, no revote
            ViewPoll(w, pleb, "Single?");
            Click(w, pleb, "voteoptionref=" + RefOfOption(w, "Single?", "one"));
            long firstOption = Db(w).LoadPollOptions(new[] { single }).First(o => o.Text == "one").Id;
            Assert.Equal(firstOption, Assert.Single(Db(w).PollVotes(single, "pleb")).OptionId);
            Assert.True(Heard(chat, "Vote successful."));
            Assert.Equal(1, Db(w).LoadPolls().Single(q => q.Id == single).Votes);
            // the page no longer offers the vote; a forged one is refused with tg's text
            ViewPoll(w, pleb, "Single?");
            Assert.Null(Href(Page(Browse(pleb, "<B>Player poll</B>")), "voteoptionref="));
            string plebMob = Ref(w, () => ((client)GLOB.directory["pleb"]).mob);
            Forge(w, "pleb", "byond://?src=" + plebMob + ";votepollref=" + RefOfPoll(w, "Single?") + ";voteoptionref=" + RefOfOption(w, "Single?", "two"));
            Assert.True(Heard(chat, "Poll revoting is disabled and you've already replied to this poll."));
            Assert.Equal(firstOption, Assert.Single(Db(w).PollVotes(single, "pleb")).OptionId);

            // TEXT: the reply comes from a prompt, stored escaped; a revote replaces it
            ViewPoll(w, pleb, "Reply?");
            Click(w, pleb, "pollreply=");
            Submit(w, pleb, "TextInputModal", UiValue.Of("my <b>reply</b>'); DROP TABLE poll_textreply;--"));
            string reply = Db(w).PollTextReply(text, "pleb");
            Assert.Contains("&lt;b&gt;reply&lt;/b&gt;", reply, StringComparison.Ordinal);
            Assert.DoesNotContain("<", reply, StringComparison.Ordinal);
            Assert.Contains("DROP TABLE poll_textreply", reply, StringComparison.Ordinal);
            Assert.Contains("&lt;b&gt;reply&lt;/b&gt;", Page(Browse(pleb, "<B>Player poll</B>")), StringComparison.Ordinal);
            Click(w, pleb, "pollreply=");
            Submit(w, pleb, "TextInputModal", UiValue.Of("second reply"));
            Assert.Equal("second reply", Db(w).PollTextReply(text, "pleb"));
            // a forged vote sends the reply as it likes: it is encoded the same way, so what is stored and shown is never markup
            Forge(w, "pleb", "byond://?src=" + plebMob + ";votepollref=" + RefOfPoll(w, "Reply?") + ";replytext=<i>forged</i>");
            Assert.Equal("&lt;i&gt;forged&lt;/i&gt;", Db(w).PollTextReply(text, "pleb"));
            Assert.Equal(1, Db(w).LoadPolls().Single(q => q.Id == text).Votes);

            // NUMVAL: a rating per option from links, sent with Submit; choices out of range are not links
            ViewPoll(w, pleb, "Rate?");
            string ratePage = Page(Browse(pleb, "<B>Player poll</B>"));
            Assert.Contains("1 (worst)", ratePage, StringComparison.Ordinal);
            Assert.Contains("3 (fine)", ratePage, StringComparison.Ordinal);
            Assert.Contains("5 (best)", ratePage, StringComparison.Ordinal);
            Assert.Null(Href(ratePage, "rating=6"));
            Click(w, pleb, "rateopt=" + RefOfOption(w, "Rate?", "food") + ";rating=4");
            Click(w, pleb, "rateopt=" + RefOfOption(w, "Rate?", "drink") + ";rating=2");
            Click(w, pleb, "pollsubmit=" + RefOfPoll(w, "Rate?"));
            Dictionary<long, long?> ratings = Db(w).PollVotes(rating, "pleb").ToDictionary(v => v.OptionId, v => v.Rating);
            Assert.Equal(2, ratings.Count);
            Assert.Equal(new long?[] { 2, 4 }, ratings.Values.OrderBy(x => x).ToArray());
            // a forged rating out of the option's range is not recorded, an option of another poll is skipped
            Forge(w, "pleb", "byond://?src=" + plebMob + ";votepollref=" + RefOfPoll(w, "Rate?") + ";" + RefOfOption(w, "Rate?", "food") + "=99;" + RefOfOption(w, "Many?", "m1") + "=3");
            Assert.Equal(new long?[] { 2, 4 }, Db(w).PollVotes(rating, "pleb").Select(v => v.Rating).OrderBy(x => x).ToArray());

            // MULTICHOICE: ticks, at most the allowed number, a revote replaces all
            ViewPoll(w, pleb, "Many?");
            Click(w, pleb, "multiopt=" + RefOfOption(w, "Many?", "m1"));
            Click(w, pleb, "multiopt=" + RefOfOption(w, "Many?", "m2"));
            Click(w, pleb, "multiopt=" + RefOfOption(w, "Many?", "m3"));
            Click(w, pleb, "pollsubmit=" + RefOfPoll(w, "Many?"));
            Assert.Equal(2, Db(w).PollVotes(multi, "pleb").Count);
            Assert.True(Heard(chat, "Allowed option count exceeded, only the first 2 selected options have been saved."));
            ViewPoll(w, pleb, "Many?");
            Click(w, pleb, "multiopt=" + RefOfOption(w, "Many?", "m1")); // m1 off
            Click(w, pleb, "multiopt=" + RefOfOption(w, "Many?", "m3")); // m3 on
            Click(w, pleb, "pollsubmit=" + RefOfPoll(w, "Many?"));
            Dictionary<long, string> multiOptions = Db(w).LoadPollOptions(new[] { multi }).ToDictionary(o => o.Id, o => o.Text);
            Assert.Equal(new[] { "m2", "m3" }, Db(w).PollVotes(multi, "pleb").Select(v => multiOptions[v.OptionId]).OrderBy(x => x).ToArray());
            Assert.Equal(1, Db(w).LoadPolls().Single(q => q.Id == multi).Votes);

            // IRV: the order is the vote, the same option cannot be ranked twice, and the order survives a revote
            ViewPoll(w, pleb, "Rank?");
            string[] order = Regex.Matches(Page(Browse(pleb, "<B>Player poll</B>")), "<li optionref='[^']*'[^>]*> (r\\d)").Select(m => m.Groups[1].Value).ToArray();
            Assert.Equal(3, order.Length);
            string last = order[^1];
            Click(w, pleb, "irvopt=" + RefOfOption(w, "Rank?", last) + ";irvdir=up");
            Click(w, pleb, "pollsubmit=" + RefOfPoll(w, "Rank?"));
            Dictionary<long, string> irvOptions = Db(w).LoadPollOptions(new[] { irv }).ToDictionary(o => o.Id, o => o.Text);
            string[] voted = Db(w).PollVotes(irv, "pleb").Select(v => irvOptions[v.OptionId]).ToArray();
            Assert.Equal(new[] { order[0], last, order[1] }, voted);
            string refOne = RefOfOption(w, "Rank?", "r1");
            Forge(w, "pleb", "byond://?src=" + plebMob + ";votepollref=" + RefOfPoll(w, "Rank?") + ";IRVdata=" + refOne + "," + refOne + "," + refOne);
            Assert.Single(Db(w).PollVotes(irv, "pleb"));
            NoRuntimes(w);
        }
    }

    [Fact]
    public void A_ballot_that_names_what_the_poll_does_not_have_is_trimmed_and_a_huge_range_is_bounded()
    {
        var (w, p) = Start();
        using (w)
        {
            RealHeadlessWorld.Player pleb = p["Pleb"];
            long wide = Db(w).SavePoll(new PollSave(null, "NUMVAL", null, "7", "DAY", "Wide?", null, false, null, "boss", null, false, false)).Value;
            Db(w).SavePollOption(new PollOptionSave(null, wide, "scale", true, true, -2000000000, 2000000000, null, null, null));
            long other = NewPoll(w, "OPTION", "Other?", options: new[] { "x" });
            ReloadPolls(w);
            string plebMob = Ref(w, () => ((client)GLOB.directory["pleb"]).mob);

            // the page offers a hundred choices of the two billion, not a loop of four billion
            ViewPoll(w, pleb, "Wide?");
            string page = Page(Browse(pleb, "<B>Player poll</B>"));
            Assert.Equal(100, Regex.Matches(page, "rating=-?\\d+").Count);

            // forged: an option reference that is not an option, a datum that is not a poll, a poll the option does not belong to
            Forge(w, "pleb", "byond://?src=" + plebMob + ";votepollref=" + RefOfPoll(w, "Other?") + ";voteoptionref=" + RefOfOption(w, "Wide?", "scale"));
            Forge(w, "pleb", "byond://?src=" + plebMob + ";votepollref=" + plebMob + ";voteoptionref=" + plebMob);
            Forge(w, "pleb", "byond://?src=" + plebMob + ";votepollref=0x1;voteoptionref=0x2");
            Forge(w, "pleb", "byond://?src=" + plebMob + ";pollrate=" + RefOfPoll(w, "Wide?") + ";rateopt=" + RefOfOption(w, "Wide?", "scale") + ";rating=2100000000");
            Assert.Empty(Db(w).PollVotes(other, "pleb"));
            Assert.Empty(Db(w).PollVotes(wide, "pleb"));
            NoRuntimes(w);
        }
    }

    [Fact]
    public void The_polls_and_their_votes_survive_a_restart_of_the_server()
    {
        SessionToken bossToken;
        long id;
        {
            var (w, p) = Start();
            using (w)
            {
                bossToken = p["Boss"].Client.Token;
                id = NewPoll(w, "OPTION", "Persistent?", options: new[] { "yes", "no" });
                ReloadPolls(w);
                ViewPoll(w, p["Pleb"], "Persistent?");
                Click(w, p["Pleb"], "voteoptionref=" + RefOfOption(w, "Persistent?", "no"));
                Assert.Single(Db(w).PollVotes(id, "pleb"));
                // what the database answered at the boot and since goes into the replay log
                Assert.Contains(w.Host.Log.ArchiveAnswers, a => a.Contains("Persistent?", StringComparison.Ordinal));
            }
        }

        // a new server on the same file loads the poll at its start, with its options and its one vote
        using var second = new RealHeadlessWorld(config: Config(true), strict: false);
        Assert.Single(In(second, () => Dm.each_cast<datum_poll_question>(GLOB.polls).ToList()));
        datum_poll_question poll = PollOf(second, "Persistent?");
        Assert.Equal(2, In(second, () => Dm.num(Dm.length(poll.options))));
        Assert.Equal(1f, In(second, () => Dm.num(poll.poll_votes)));
        Assert.Equal((float)id, In(second, () => Dm.num(poll.poll_id)));
        RealHeadlessWorld.Player boss = JoinFrom(second, "Boss", "10.0.1.10", bossToken).Player;
        second.Run(4 * Second);
        Verb(second, boss, "poll_panel");
        Assert.Contains("1 players have voted", Page(Browse(boss, "Poll list Panel")), StringComparison.Ordinal);
        NoRuntimes(second);
    }

    [Fact]
    public void An_option_nobody_voted_for_is_deleted_for_good_and_a_deleted_poll_is_gone_after_a_reload()
    {
        var (w, p) = Start();
        using (w)
        {
            RealHeadlessWorld.Player boss = p["Boss"];
            long id = NewPoll(w, "OPTION", "Doomed?", options: new[] { "stays", "goes" });
            ReloadPolls(w);
            Verb(w, boss, "poll_panel");
            Click(w, boss, "editpoll=" + RefOfPoll(w, "Doomed?"));
            Click(w, boss, "deletepolloption=" + RefOfOption(w, "Doomed?", "goes"));
            Assert.Equal(new[] { "stays" }, Db(w).LoadPollOptions(new[] { id }).Select(o => o.Text).ToArray());
            ReloadPolls(w);
            Assert.Equal(1, In(w, () => Dm.num(Dm.length(PollOf(w, "Doomed?").options))));

            Verb(w, boss, "poll_panel");
            Click(w, boss, "deletepoll=" + RefOfPoll(w, "Doomed?"));
            Assert.Empty(Db(w).LoadPolls());
            Assert.Empty(In(w, () => Dm.each_cast<datum_poll_question>(GLOB.polls).ToList()));
            NoRuntimes(w);
        }
    }

    [Fact]
    public void The_poll_panels_are_refused_without_R_POLL_and_after_a_deadmin_during_a_prompt()
    {
        var (w, p) = Start();
        using (w)
        {
            long id = NewPoll(w, "OPTION", "Guarded?", options: new[] { "a", "b" });
            ReloadPolls(w);
            string poll = RefOfPoll(w, "Guarded?");
            string option = RefOfOption(w, "Guarded?", "a");

            // Moderator has R_ADMIN and not R_POLL: the verb is refused and every link forged by it or a player changes nothing
            Verb(w, p["Mod"], "poll_panel");
            Assert.Null(Browse(p["Mod"], "Poll list Panel"));
            foreach (string who in new[] { "mod", "dbg", "pleb" })
            {
                foreach (string keys in new[] { "newpoll=1", "reloadpolls=1", "editpoll=" + poll, "deletepoll=" + poll, "clearpollvotes=" + poll, "addpolloption=" + poll, "deletepolloption=" + option,
                    "pollfield=question;pollref=new", "pollsubmit=new", "pollsubmit=" + poll, "polloptionsubmit=" + poll + ";optkey=new:" + poll, "initializepoll=1;polltype=TEXT;question=x;radioduration=runfor;duration=1;durationtype=DAY" })
                    ForgeHolder(w, who, keys);
                w.Run(Second);
            }
            Assert.False(Prompted(p["Mod"]) || Prompted(p["Dbg"]) || Prompted(p["Pleb"]));
            Assert.Null(Browse(p["Mod"], "Poll Management Panel"));
            Assert.Single(Db(w).LoadPolls());
            Assert.Single(In(w, () => Dm.each_cast<datum_poll_question>(GLOB.polls).ToList()));
            Assert.Equal(2, Db(w).LoadPollOptions(new[] { id }).Count);

            // the Pollster edits the question; a deadmin while the prompt is open writes nothing
            RealHeadlessWorld.Player pollster = p["Pollster"];
            Verb(w, pollster, "poll_panel");
            Assert.NotNull(Browse(pollster, "Poll list Panel"));
            Click(w, pollster, "editpoll=" + poll);
            Click(w, pollster, "pollfield=question;");
            Do(w, () => ((client)GLOB.directory["pollster"]).holder.deactivate());
            Submit(w, pollster, "TextInputModal", UiValue.Of("Typed after the deadmin?"));
            Do(w, () => ((datum_admins)GLOB.deadmins["pollster"]).activate());
            Click(w, pollster, "pollsubmit=" + poll);
            Assert.Equal("Guarded?", Db(w).LoadPolls().Single().Question);
            Assert.Equal("Guarded?", In(w, () => Dm.str(PollOf(w, "Guarded?").question)));

            // and an option's prompt as well
            Click(w, pollster, "addpolloption=" + poll);
            Click(w, pollster, "polloptionfield=optiontext;");
            Do(w, () => ((client)GLOB.directory["pollster"]).holder.deactivate());
            Submit(w, pollster, "TextInputModal", UiValue.Of("late option"));
            Do(w, () => ((datum_admins)GLOB.deadmins["pollster"]).activate());
            Assert.Equal(2, Db(w).LoadPollOptions(new[] { id }).Count);
            NoRuntimes(w);
        }
    }

    [Fact]
    public void A_poll_that_ran_for_a_time_is_saved_with_its_end_and_the_panel_refuses_what_tg_refuses()
    {
        var (w, p) = Start();
        using (w)
        {
            RealHeadlessWorld.Player boss = p["Boss"];
            var chat = Listen(boss);
            Verb(w, boss, "poll_panel");
            Click(w, boss, "newpoll=1");
            Click(w, boss, "pollfield=polltype;");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Multiple Choice"));
            Click(w, boss, "pollfield=question;");
            Submit(w, boss, "TextInputModal", UiValue.Of("How many?"));
            Click(w, boss, "pollfield=radioduration;pollref=new;pollvalue=runfor");
            Click(w, boss, "pollfield=duration;");
            Submit(w, boss, "TextInputModal", UiValue.Of("2"));
            Click(w, boss, "pollfield=durationtype;");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Hours"));
            // a multiple choice poll needs its number of options, more than one
            Click(w, boss, "pollsubmit=new");
            Assert.True(Heard(chat, "Multiple choice poll was selected but no number of allowed options was provided."));
            Click(w, boss, "pollfield=optionsallowed;");
            Submit(w, boss, "TextInputModal", UiValue.Of("1"));
            Click(w, boss, "pollsubmit=new");
            Assert.True(Heard(chat, "Multiple choice polls require more than one option allowed"));
            Click(w, boss, "pollfield=optionsallowed;");
            Submit(w, boss, "TextInputModal", UiValue.Of("2"));
            Click(w, boss, "pollsubmit=new");
            Click(w, boss, "pollfield=allowrevoting;"); // draft kept after the initialize: the poll panel
            // no options yet
            Click(w, boss, "pollsubmit=");
            Assert.True(Heard(chat, "This poll type requires at least one option."));
            Assert.Empty(Db(w).LoadPolls());
            foreach (string text in new[] { "o1", "o2" })
            {
                Click(w, boss, "addpolloption=");
                Click(w, boss, "polloptionfield=optiontext;");
                Submit(w, boss, "TextInputModal", UiValue.Of(text));
                Click(w, boss, "polloptionsubmit=");
            }
            Click(w, boss, "pollsubmit=");
            PollQuestionRow saved = Assert.Single(Db(w).LoadPolls());
            Assert.Equal("MULTICHOICE", saved.Type);
            Assert.Equal(2, saved.OptionsAllowed);
            DateTime end = DateTime.ParseExact(saved.End, "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
            Assert.InRange((end - DateTime.Now).TotalMinutes, 110, 130);
            Assert.True(saved.AllowRevoting);
            NoRuntimes(w);
        }
    }

    // ---- sticky bans ----

    private static string StickyPage(RealHeadlessWorld.Player p) => Page(Browse(p, "Sticky Bans"));

    private static void AddSticky(RealHeadlessWorld w, RealHeadlessWorld.Player banner, string ckey, string reason)
    {
        Verb(w, banner, "panel_sticky_ban");
        Assert.NotNull(Browse(banner, "Sticky Bans"));
        Click(w, banner, "stickyban=add");
        Submit(w, banner, "TextInputModal", UiValue.Of(ckey));
        Submit(w, banner, "TextInputModal", UiValue.Of(reason));
    }

    private static GameClient Attempt(RealHeadlessWorld w, string name, string address, SessionToken token = default)
    {
        GameClient c = NewClient(w, name, address, token);
        FeedPhase phase = w.Connect(c);
        Assert.Equal(FeedPhase.Closed, phase);
        return c;
    }

    [Fact]
    public void A_sticky_ban_refuses_the_key_and_the_alts_of_its_address_and_records_what_it_caught()
    {
        const string reason = "evading <i>again</i>'; DROP TABLE stickyban;--";
        var (w, p) = Start(lobby: false);
        using (w)
        {
            RealHeadlessWorld.Player banner = p["Banner"];
            (RealHeadlessWorld.Player bob, _) = JoinFrom(w, "Bob", "10.1.1.1");
            SessionToken bobToken = bob.Client.Token;
            w.Leave(bob);

            AddSticky(w, banner, "Bob", reason);
            StickyBanRow row = Assert.Single(Db(w).LoadStickyBans().Bans);
            Assert.Equal("bob", row.Ckey);
            Assert.Equal("banner", row.Admin);
            Assert.DoesNotContain("<", row.Reason, StringComparison.Ordinal);
            Assert.Contains("DROP TABLE stickyban", row.Reason, StringComparison.Ordinal);
            Verb(w, banner, "panel_sticky_ban"); // the Add does not redraw the page
            string page = StickyPage(banner);
            Assert.Contains("&lt;i&gt;again&lt;/i&gt;", page, StringComparison.Ordinal);
            Assert.DoesNotContain("<i>again", page, StringComparison.Ordinal);

            // the banned key is refused with tg's text and its own address is learned; an alt of the address is refused and recorded as caught
            GameClient again = Attempt(w, "Bob", "10.1.1.1", bobToken);
            Assert.Equal(DisconnectReason.Banned, again.CloseCode);
            Assert.Contains("(StickyBan) You, or another user of this computer or connection (bob) is banned from playing here.", again.CloseReason, StringComparison.Ordinal);
            Assert.Contains("evading <i>again</i>'; DROP TABLE stickyban;--", again.CloseReason, StringComparison.Ordinal);
            Assert.Contains("This ban was applied by banner", again.CloseReason, StringComparison.Ordinal);
            StickyBanTables tables = Db(w).LoadStickyBans();
            Assert.Contains(tables.Ips, i => i.Ban == "bob" && i.Value == "10.1.1.1");
            GameClient alt = Attempt(w, "Bobby", "10.1.1.1");
            Assert.Equal(DisconnectReason.Banned, alt.CloseCode);
            tables = Db(w).LoadStickyBans();
            Assert.Contains(tables.Ckeys, c => c.Ban == "bob" && c.Ckey == "bobby" && !c.Exempt);

            // an alt of another address is not matched, a caught key is refused from any address
            JoinFrom(w, "Stranger", "10.9.9.9");
            Assert.Equal(DisconnectReason.Banned, Attempt(w, "Bobby", "10.9.9.9").CloseCode);

            // the panel lists the caught key with its exempt link; Exempt asks first and lets the key in
            Verb(w, banner, "panel_sticky_ban");
            Assert.Contains("bobby", StickyPage(banner), StringComparison.Ordinal);
            Click(w, banner, "stickyban=exempt&ckey=bob&alt=bobby");
            Choose(w, banner, "No");
            Assert.Contains(Db(w).LoadStickyBans().Ckeys, c => c.Ckey == "bobby" && !c.Exempt);
            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=exempt&ckey=bob&alt=bobby");
            Choose(w, banner, "Yes");
            Assert.Contains(Db(w).LoadStickyBans().Ckeys, c => c.Ckey == "bobby" && c.Exempt);
            (RealHeadlessWorld.Player bobby, _) = JoinFrom(w, "Bobby", "10.1.1.1");
            SessionToken bobbyToken = bobby.Client.Token;
            w.Leave(bobby);
            // Unexempt puts it back
            Verb(w, banner, "panel_sticky_ban");
            Assert.Contains("stickyban=unexempt", StickyPage(banner), StringComparison.Ordinal);
            Click(w, banner, "stickyban=unexempt&ckey=bob&alt=bobby");
            Choose(w, banner, "Yes");
            Assert.Equal(DisconnectReason.Banned, Attempt(w, "Bobby", "10.1.1.1", bobbyToken).CloseCode);

            // an admin from the banned address walks in, and is not recorded as caught
            JoinFrom(w, "Extra", "10.1.1.1");
            Assert.DoesNotContain(Db(w).LoadStickyBans().Ckeys, c => c.Ckey == "extra");
            NoRuntimes(w);
        }
    }

    [Fact]
    public void A_sticky_ban_lets_an_admin_key_through_and_is_lifted_by_removing_it()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            RealHeadlessWorld.Player banner = p["Banner"];
            (RealHeadlessWorld.Player bob, _) = JoinFrom(w, "Bob", "10.2.2.2");
            SessionToken token = bob.Client.Token;
            w.Leave(bob);
            AddSticky(w, banner, "bob", "Ban Evasion");
            Assert.Equal(DisconnectReason.Banned, Attempt(w, "Bob", "10.2.2.2", token).CloseCode);
            Assert.Equal(DisconnectReason.Banned, Attempt(w, "Bobby", "10.2.2.2").CloseCode);

            // a key the admins file names is not matched, from the banned address
            JoinFrom(w, "Extra", "10.2.2.2");

            // a sticky ban of an existing one is refused, a removal asks, and the ban and what it caught go from the tables
            var chat = Listen(banner);
            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=add");
            Submit(w, banner, "TextInputModal", UiValue.Of("bob"));
            Assert.True(Heard(chat, "Can not add a stickyban: User already has a current sticky ban"));
            Assert.Single(Db(w).LoadStickyBans().Bans);
            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=remove&ckey=bob");
            Choose(w, banner, "No");
            Assert.Single(Db(w).LoadStickyBans().Bans);
            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=remove&ckey=bob");
            Choose(w, banner, "Yes");
            StickyBanTables tables = Db(w).LoadStickyBans();
            Assert.Empty(tables.Bans);
            Assert.Empty(tables.Ckeys);
            Assert.Empty(tables.Ips);
            JoinFrom(w, "Bobby", "10.2.2.2");
            (RealHeadlessWorld.Player back, _) = JoinFrom(w, "Bob", "10.2.2.2", token);
            Assert.NotNull(back);
            NoRuntimes(w);
        }
    }

    [Fact]
    public void A_sticky_ban_edits_its_reason_goes_on_timeout_and_a_rogue_one_is_put_there_by_the_check()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            RealHeadlessWorld.Player banner = p["Banner"];
            (RealHeadlessWorld.Player bob, _) = JoinFrom(w, "Bob", "10.3.3.3");
            SessionToken bobToken = bob.Client.Token;
            w.Leave(bob);
            AddSticky(w, banner, "bob", "first");
            Assert.Equal(DisconnectReason.Banned, Attempt(w, "Bob", "10.3.3.3", bobToken).CloseCode);

            // Edit: a new reason, stored escaped; the same reason changes nothing
            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=edit&ckey=bob");
            Submit(w, banner, "TextInputModal", UiValue.Of("second <b>reason</b>"));
            Assert.Equal("second &lt;b&gt;reason&lt;/b&gt;", Db(w).LoadStickyBans().Bans.Single().Reason);

            // Timeout: the ban stops matching for the round; Untimeout brings it back
            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=timeout&ckey=bob");
            Choose(w, banner, "Yes");
            JoinFrom(w, "Bobby", "10.3.3.3");
            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=untimeout&ckey=bob");
            Choose(w, banner, "Yes");
            Assert.Equal(DisconnectReason.Banned, Attempt(w, "Bob", "10.3.3.3", bobToken).CloseCode);

            // a ban that catches too many new keys in a round is rogue: the check puts it on timeout and tells the admins
            var chat = Listen(banner);
            bool rogue = false;
            for (int i = 0; i < 12 && !rogue; i++)
                rogue = w.Connect(NewClient(w, "Alt" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), "10.3.3.3")) == FeedPhase.Playing;
            Assert.True(rogue, "the ban never went rogue");
            Assert.True(Heard(chat, "Stickyban on bob detected as rogue"), "no rogue notice");
            JoinFrom(w, "Late", "10.3.3.3");
            NoRuntimes(w);
        }
    }

    [Fact]
    public void The_sticky_ban_panel_is_refused_without_R_BAN_and_after_a_deadmin_during_a_prompt_and_forged_names_are_refused()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            AddSticky(w, p["Banner"], "victim", "kept");
            Verb(w, p["Mod"], "panel_sticky_ban");
            Assert.Null(Browse(p["Mod"], "Sticky Bans"));
            foreach (string who in new[] { "mod", "dbg", "pleb" })
            {
                foreach (string keys in new[] { "stickyban=show", "stickyban=add&ckey=evil&reason=x", "stickyban=remove&ckey=victim", "stickyban=remove_alt&ckey=victim&alt=a", "stickyban=edit&ckey=victim", "stickyban=exempt&ckey=victim&alt=a",
                    "stickyban=unexempt&ckey=victim&alt=a", "stickyban=timeout&ckey=victim", "stickyban=untimeout&ckey=victim", "stickyban=revert&ckey=victim" })
                    ForgeHolder(w, who, keys);
                w.Run(Second);
            }
            Assert.False(Prompted(p["Mod"]) || Prompted(p["Dbg"]) || Prompted(p["Pleb"]));
            Assert.Equal("victim", Db(w).LoadStickyBans().Bans.Single().Ckey);

            // the panel's Add: a deadmin while the reason prompt is open adds nothing; a ckey is a ckey, not markup
            RealHeadlessWorld.Player banner = p["Banner"];
            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=add");
            Submit(w, banner, "TextInputModal", UiValue.Of("late"));
            Do(w, () => ((client)GLOB.directory["banner"]).holder.deactivate());
            Submit(w, banner, "TextInputModal", UiValue.Of("typed after the deadmin"));
            Assert.Single(Db(w).LoadStickyBans().Bans);
            Do(w, () => ((datum_admins)GLOB.deadmins["banner"]).activate());
            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=remove&ckey=victim");
            Do(w, () => ((client)GLOB.directory["banner"]).holder.deactivate());
            Choose(w, banner, "Yes");
            Assert.Single(Db(w).LoadStickyBans().Bans);
            Do(w, () => ((datum_admins)GLOB.deadmins["banner"]).activate());
            ForgeHolder(w, "banner", "stickyban=add&ckey=<b>x&reason=a<b>b'DROP TABLE stickyban--");
            Assert.Contains(Db(w).LoadStickyBans().Bans, b => b.Ckey == "bx" && !b.Reason.Contains('<', StringComparison.Ordinal));
            Assert.Equal(2, Db(w).LoadStickyBans().Bans.Count);
            NoRuntimes(w);
        }
    }

    [Fact]
    public void Sticky_bans_and_what_they_caught_survive_a_restart_and_an_exempt_key_stays_exempt()
    {
        SessionToken token;
        {
            var (w, p) = Start(lobby: false);
            using (w)
            {
                (RealHeadlessWorld.Player bob, _) = JoinFrom(w, "Bob", "10.4.4.4");
                token = bob.Client.Token;
                w.Leave(bob);
                AddSticky(w, p["Banner"], "bob", "restarting");
                Attempt(w, "Bob", "10.4.4.4", token);
                Attempt(w, "Bobby", "10.4.4.4");
                Assert.True(Db(w).SetStickyExempt("bob", "bobby", true));
            }
        }
        using var second = new RealHeadlessWorld(config: Config(false), strict: false);
        Assert.Equal(DisconnectReason.Banned, Attempt(second, "Bob", "10.4.4.4", token).CloseCode);
        JoinFrom(second, "Bobby", "10.4.4.4");
        Assert.Equal(DisconnectReason.Banned, Attempt(second, "Carl", "10.4.4.4").CloseCode);
        Assert.Contains(Db(second).LoadStickyBans().Ckeys, c => c.Ckey == "carl");
    }

    [Fact]
    public void A_hello_that_fails_the_keys_checks_never_records_or_counts_for_a_sticky_ban()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            RealHeadlessWorld.Player banner = p["Banner"];
            (RealHeadlessWorld.Player bob, _) = JoinFrom(w, "Bob", "10.7.7.7");
            SessionToken bobToken = bob.Client.Token;
            w.Leave(bob);
            // keys the server knows, away from the banned address
            var victims = new List<string>();
            for (int i = 0; i < 10; i++)
            {
                string name = "Known" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                victims.Add(name);
                (RealHeadlessWorld.Player known, _) = JoinFrom(w, name, "10.7.8." + (10 + i).ToString(System.Globalization.CultureInfo.InvariantCulture));
                w.Leave(known);
            }
            AddSticky(w, banner, "bob", "evading");
            Assert.Equal(DisconnectReason.Banned, Attempt(w, "Bob", "10.7.7.7", bobToken).CloseCode); // the ban learns the address from the key's own connection

            // Hellos from the banned address with the names of known keys and no token: refused by the key's checks, before the ban sees them
            var chat = Listen(banner);
            foreach (string name in victims)
                Assert.Equal(DisconnectReason.NameInUse, Attempt(w, name, "10.7.7.7").CloseCode);
            StickyBanTables tables = Db(w).LoadStickyBans();
            Assert.DoesNotContain(tables.Ckeys, c => victims.Contains(c.Ckey, StringComparer.OrdinalIgnoreCase));
            Assert.False(Heard(chat, "detected as rogue"));
            // the ban is not rogue: an alt that is let through the key's checks is still refused by it
            Assert.Equal(DisconnectReason.Banned, Attempt(w, "Bobby", "10.7.7.7").CloseCode);
            NoRuntimes(w);
        }
    }

    [Fact]
    public void A_ban_on_timeout_leaves_the_next_sticky_ban_that_matches_to_refuse()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            RealHeadlessWorld.Player banner = p["Banner"];
            AddSticky(w, banner, "bob", "first");
            AddSticky(w, banner, "carl", "second");
            Db(w).RecordStickyMatch("bob", "dave", "10.9.1.1");
            Db(w).RecordStickyMatch("carl", "dave", "10.9.1.1");
            Assert.Contains("(bob)", Attempt(w, "Dave", "10.9.1.1").CloseReason, StringComparison.Ordinal);

            Verb(w, banner, "panel_sticky_ban");
            Click(w, banner, "stickyban=timeout&ckey=bob");
            Choose(w, banner, "Yes");
            Assert.Contains("(carl)", Attempt(w, "Dave", "10.9.1.1").CloseReason, StringComparison.Ordinal);
            NoRuntimes(w);
        }
    }

    [Fact]
    public void The_sticky_ban_panel_reads_the_tables_once_for_all_its_bans()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            RealHeadlessWorld.Player banner = p["Banner"];
            foreach (string who in new[] { "ann", "bea", "cyd", "dov" })
                AddSticky(w, banner, who, "r");
            int before = w.Host.Log.ArchiveAnswers.Count;
            Verb(w, banner, "panel_sticky_ban");
            Assert.Equal(1, w.Host.Log.ArchiveAnswers.Count - before);
            Assert.Contains("dov", StickyPage(banner), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task A_blocking_request_is_bounded_in_time_body_included()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        string url = "http://127.0.0.1:" + ((System.Net.IPEndPoint)listener.LocalEndpoint).Port.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/";
        using var stop = new CancellationTokenSource();
        // the first request is answered whole, the second sends its headers and stalls in the body
        Task server = Task.Run(async () =>
        {
            for (int i = 0; i < 2; i++)
            {
                using System.Net.Sockets.TcpClient client = await listener.AcceptTcpClientAsync(stop.Token);
                var stream = client.GetStream();
                var buffer = new byte[4096];
                await stream.ReadAtLeastAsync(buffer, 1, cancellationToken: stop.Token);
                string head = i == 0 ? "HTTP/1.1 200 OK\r\nContent-Length: 5\r\nConnection: close\r\n\r\nhello" : "HTTP/1.1 200 OK\r\nContent-Length: 100000\r\n\r\nabc";
                await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(head), stop.Token);
                if (i == 1)
                    await Task.Delay(Timeout.Infinite, stop.Token).ContinueWith(_ => { });
            }
        });
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(1) };
            Assert.Contains("hello", await ServerHost.BoundedRequestAsync(http, "get", url, "", TimeSpan.FromSeconds(3)), StringComparison.Ordinal);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ServerHost.BoundedRequestAsync(http, "get", url, "", TimeSpan.FromSeconds(1)));
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(8), "the stalled body was waited for: " + watch.Elapsed);
        }
        finally
        {
            stop.Cancel();
            await server.ContinueWith(_ => { });
        }
    }

    // ---- the VPN whitelist and the login check ----

    private sealed class FakeHttp : IHttpRequests
    {
        public readonly List<string> Urls = new();
        public Func<string, string> Answer = _ => "Proc error: nothing to answer";

        public void FireAndForget(string method, string url, string body, string headers) { }

        public string RequestBlocking(string method, string url, string body, string headers, string options)
        {
            Urls.Add(url);
            return Answer(url);
        }
    }

    private static string Intel(string result) => System.Text.Json.JsonSerializer.Serialize(new { status_code = 200, headers = new { }, body = "{\"status\":\"success\",\"result\":\"" + result + "\"}" });

    private static void VpnOn(RealHeadlessWorld w, bool rejectBad = true, bool rejectUnknown = false)
        => Do(w, () =>
        {
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_string_ipintel_email), "ops@example.test"));
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_number_ipintel_rating_bad), 0.9f));
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_ipintel_reject_bad), rejectBad ? 1f : 0f));
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_ipintel_reject_unknown), rejectUnknown ? 1f : 0f));
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_number_ipintel_exempt_playtime_living), 0f));
        });

    [Fact]
    public void With_the_config_on_a_vpn_address_is_refused_a_whitelisted_key_gets_in_and_revoking_works()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            var http = new FakeHttp { Answer = url => url.Contains("ip=10.6.6.6", StringComparison.Ordinal) ? Intel("0.99") : Intel("0.01") };
            w.Host.HttpRequests = http;
            VpnOn(w);

            // an ordinary address passes, and is cached; the query names the config's address and email
            JoinFrom(w, "Clean", "10.5.5.5");
            string url = Assert.Single(http.Urls);
            Assert.StartsWith("https://check.getipintel.net/check.php?ip=10.5.5.5&contact=ops@example.test&flags=b&format=json", url, StringComparison.Ordinal);
            Assert.Equal(0.01, Db(w).IpIntelCached("10.5.5.5", 7).Result, 4);

            // a VPN address is refused at the login: client/New deletes the client
            var vpn = NewClient(w, "Vpn1", "10.6.6.6");
            Assert.NotEqual(FeedPhase.Playing, w.Connect(vpn));
            Assert.Equal(DisconnectReason.Refused, vpn.CloseCode); // client/New refused the connection
            Assert.Equal(0.99, Db(w).IpIntelCached("10.6.6.6", 7).Result, 4);
            // the same address again asks nothing: the answer is cached
            int asked = http.Urls.Count;
            Assert.NotEqual(FeedPhase.Playing, w.Connect(NewClient(w, "Vpn1b", "10.6.6.6")));
            Assert.Equal(asked, http.Urls.Count);

            // a whitelisted key passes, and Revoke takes it away again
            RealHeadlessWorld.Player banner = p["Banner"];
            Verb(w, banner, "ipintel_allow");
            Submit(w, banner, "TextInputModal", UiValue.Of("Vpn2"));
            Assert.True(Db(w).IpIntelWhitelisted("vpn2"));
            // a second Whitelist of the same key only says so
            var chat = Listen(banner);
            Verb(w, banner, "ipintel_allow");
            Submit(w, banner, "TextInputModal", UiValue.Of("Vpn2"));
            Assert.True(Heard(chat, "Player is already whitelisted."));
            (RealHeadlessWorld.Player allowed, _) = JoinFrom(w, "Vpn2", "10.6.6.6");
            w.Leave(allowed);
            Verb(w, banner, "ipintel_revoke");
            Submit(w, banner, "TextInputModal", UiValue.Of("Vpn2"));
            Assert.False(Db(w).IpIntelWhitelisted("vpn2"));
            Assert.NotEqual(FeedPhase.Playing, w.Connect(NewClient(w, "Vpn2", "10.6.6.6")));

            // a key with enough living playtime is exempt when the config asks for it
            Do(w, () =>
            {
                Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_tracking), 1f));
                Waiting.NoSleep(config.Set(typeof(datum_config_entry_number_ipintel_exempt_playtime_living), 5f));
            });
            Db(w).AddRoleTimes(new List<(string, string, long)> { ("veteran", "Living", 30) });
            JoinFrom(w, "Veteran", "10.6.6.6");
            Assert.NotEqual(FeedPhase.Playing, w.Connect(NewClient(w, "Rookie", "10.6.6.6")));
            NoRuntimes(w);
        }
    }

    [Fact]
    public void The_vpn_lookup_asks_nothing_while_the_config_is_off_and_an_admin_is_never_asked_about()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            var http = new FakeHttp { Answer = _ => Intel("0.99") };
            w.Host.HttpRequests = http;

            // off by default: no email in the config
            JoinFrom(w, "Quiet", "10.7.7.7");
            Assert.Empty(http.Urls);

            // on, but not rejecting: the admins are told, the player stays
            VpnOn(w, rejectBad: false);
            var chat = Listen(p["Boss"]);
            JoinFrom(w, "Loud", "10.7.7.8");
            w.Run(Second);
            Assert.Single(http.Urls);
            Assert.True(Heard(chat, "has been flagged as a VPN with 99% likelihood"), "no notice");

            // an admin (any rank) is exempt, so the address is not asked about for it
            http.Urls.Clear();
            JoinFrom(w, "Extra", "10.7.7.9");
            Assert.Empty(http.Urls);

            // a lookup that fails is a query error: refused only when the config says so
            http.Answer = _ => "Proc error: unreachable";
            JoinFrom(w, "Unknown1", "10.7.7.10");
            VpnOn(w, rejectBad: false, rejectUnknown: true);
            Assert.NotEqual(FeedPhase.Playing, w.Connect(NewClient(w, "Unknown2", "10.7.7.11")));
            NoRuntimes(w);
        }
    }

    [Fact]
    public void The_vpn_whitelist_verbs_are_refused_without_R_BAN_and_the_answer_of_the_lookup_is_in_the_replay_log()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            Verb(w, p["Mod"], "ipintel_allow");
            Assert.False(Prompted(p["Mod"]), Open(p["Mod"]));
            Assert.False(Db(w).IpIntelWhitelisted("somebody"));
            Assert.True(Db(w).IpIntelWhitelist("x'); DROP TABLE a;--", "banner"));
            Assert.False(Db(w).IpIntelWhitelist("x'); DROP TABLE a;--", "banner"));
            Verb(w, p["Mod"], "ipintel_revoke");
            Assert.False(Prompted(p["Mod"]), Open(p["Mod"]));

            var http = new FakeHttp { Answer = _ => Intel("0.42") };
            w.Host.HttpRequests = http;
            VpnOn(w);
            JoinFrom(w, "Walker", "10.8.8.8");
            Assert.Contains(w.Host.Log.ArchiveAnswers, a => a.Contains("0.42", StringComparison.Ordinal));
        }
    }

    // ---- the achievements admin panel ----

    [Fact]
    public void The_achievements_panel_opens_lists_orphaned_metadata_and_its_acts_change_the_rows()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            RealHeadlessWorld.Player boss = p["Boss"];
            Assert.True(Db(w).SaveAchievementMetadata(new List<AchievementMetadataRow> { new("Old Cheevo", 1, "achievement", "Old", "gone"), new("Older Cheevo", 1, "score", "Older", "gone too") }));
            using (var raw = new SqliteConnection("Data Source=" + DatabasePath + ";Pooling=False"))
            {
                raw.Open();
                using SqliteCommand insert = raw.CreateCommand();
                insert.CommandText = "INSERT INTO achievements (ckey, achievement_key, value) VALUES ('pleb', 'Old Cheevo', 1)";
                insert.ExecuteNonQuery();
            }

            Verb(w, boss, "achievements_cleanup");
            UiWindowState panel = Window(boss, "AchievementsAdminPanel");
            Assert.NotNull(panel);
            Assert.Contains("Old Cheevo", panel.Merged.Arr("orphaned_keys").Select(k => k.Text));
            Assert.Contains("Older Cheevo", panel.Merged.Arr("orphaned_keys").Select(k => k.Text));
            Assert.Empty(panel.Merged.Arr("archived_keys"));
            // the metadata of the awards the code has is brought up to date when the panel opens, and is not orphaned
            Dictionary<string, long> versions = Db(w).AchievementVersions();
            Assert.True(versions.ContainsKey("Tendril Exterminator"), string.Join(", ", versions.Keys));
            Assert.DoesNotContain("Tendril Exterminator", panel.Merged.Arr("orphaned_keys").Select(k => k.Text));

            // Archive keeps the row with tg's archived version, Cleanup deletes the row and what players earned of it
            Act(w, boss, panel, "archive", ("key", UiValue.Of("Old Cheevo")));
            panel = Window(boss, "AchievementsAdminPanel");
            Assert.Equal(ACHIEVEMENT_ARCHIVED_VERSION, Db(w).AchievementVersions()["Old Cheevo"]);
            Assert.Contains("Old Cheevo", panel.Merged.Arr("archived_keys").Select(k => k.Text));
            Assert.DoesNotContain("Old Cheevo", panel.Merged.Arr("orphaned_keys").Select(k => k.Text));
            Act(w, boss, panel, "cleanup_orphan", ("key", UiValue.Of("Old Cheevo")));
            panel = Window(boss, "AchievementsAdminPanel");
            Assert.False(Db(w).AchievementVersions().ContainsKey("Old Cheevo"));
            Assert.Empty(panel.Merged.Arr("archived_keys"));
            using (var raw = new SqliteConnection("Data Source=" + DatabasePath + ";Pooling=False"))
            {
                raw.Open();
                using SqliteCommand count = raw.CreateCommand();
                count.CommandText = "SELECT COUNT(*) FROM achievements";
                Assert.Equal(0L, count.ExecuteScalar());
            }

            // a key that is not orphaned (an award of the code) or not text is not touched
            Act(w, boss, panel, "cleanup_orphan", ("key", UiValue.Of("Tendril Exterminator")));
            Assert.True(Db(w).AchievementVersions().ContainsKey("Tendril Exterminator"));
            Act(w, boss, panel, "archive", ("key", UiValue.Of("Tendril Exterminator")));
            Assert.NotEqual(ACHIEVEMENT_ARCHIVED_VERSION, Db(w).AchievementVersions()["Tendril Exterminator"]);
            NoRuntimes(w);
        }
    }

    [Fact]
    public void The_achievements_panel_is_refused_without_R_ADMIN_and_after_a_deadmin()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            Assert.True(Db(w).SaveAchievementMetadata(new List<AchievementMetadataRow> { new("Old Cheevo", 1, "achievement", "Old", "gone") }));
            Verb(w, p["Dbg"], "achievements_cleanup");
            Assert.Null(Window(p["Dbg"], "AchievementsAdminPanel"));

            RealHeadlessWorld.Player boss = p["Boss"];
            Verb(w, boss, "achievements_cleanup");
            UiWindowState panel = Window(boss, "AchievementsAdminPanel");
            Assert.NotNull(panel);
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            Assert.True(boss.Session.UiAct(panel.Window, "cleanup_orphan", UiValue.ObjectOf(("key", UiValue.Of("Old Cheevo")))));
            w.Run(Second / 2);
            Assert.True(Db(w).AchievementVersions().ContainsKey("Old Cheevo"));
            NoRuntimes(w);
        }
    }

    // ---- the database ----

    [Fact]
    public void A_database_of_the_previous_schema_upgrades_and_keeps_what_it_held()
    {
        string path = Path.Combine(_folder, "v3.sqlite");
        using (var created = new ServerDatabase(path))
        {
            Assert.Equal(ServerDatabase.LatestVersion, created.SchemaVersion);
            created.CreateMessage(new AdminMessageNew("note", "oldkey", "boss", "from the old days", null, "Old", "1", false, null, "none"));
            Assert.True(created.AddKnownAlt("a", "b", "boss"));
        }
        // as version 3 left it: none of the second half's tables, nor the progress scores'
        using (var raw = new SqliteConnection("Data Source=" + path + ";Pooling=False"))
        {
            raw.Open();
            using SqliteCommand downgrade = raw.CreateCommand();
            downgrade.CommandText = """
                DROP TABLE poll_question; DROP TABLE poll_option; DROP TABLE poll_textreply; DROP TABLE poll_vote;
                DROP TABLE stickyban; DROP TABLE stickyban_matched_ckey; DROP TABLE stickyban_matched_ip; DROP TABLE stickyban_matched_cid;
                DROP TABLE ipintel; DROP TABLE ipintel_whitelist; DROP TABLE achievements; DROP TABLE achievement_metadata;
                DROP TABLE fish_progress; DROP TABLE pda_themes_progress; DROP TABLE tutorial_completions;
                PRAGMA user_version = 3;
                """;
            downgrade.ExecuteNonQuery();
        }

        using var upgraded = new ServerDatabase(path);
        Assert.Equal(ServerDatabase.LatestVersion, upgraded.SchemaVersion);
        Assert.True(ServerDatabase.LatestVersion >= 5);
        Assert.Single(upgraded.MessagesOfKey("oldkey"));
        Assert.Single(upgraded.KnownAlts());
        long poll = upgraded.SavePoll(new PollSave(null, "OPTION", null, "1", "DAY", "Upgraded?", null, false, null, "boss", "10.0.0.1", false, false)).Value;
        Assert.NotNull(upgraded.SavePollOption(new PollOptionSave(null, poll, "yes", true, false, null, null, null, null, null)));
        Assert.Single(upgraded.LoadPolls());
        Assert.True(upgraded.AddStickyBan("bob", "reason", "boss"));
        Assert.True(upgraded.IpIntelWhitelist("bob", "boss"));
        Assert.True(upgraded.SaveAchievementMetadata(new List<AchievementMetadataRow> { new("Key", 2, "award", "Name", "Desc") }));
    }

    [Fact]
    public void Every_value_of_the_second_half_reaches_the_database_as_a_parameter()
    {
        var now = new DateTime(2026, 12, 8, 12, 0, 0);
        using var db = new ServerDatabase(null, now: () => now);
        const string nasty = "x'); DROP TABLE poll_question;--";
        string tooLong = new('x', ServerDatabase.PollTextLimit + 1);

        // polls: a text, a time, a unit and an address are values; what the columns refuse is a failed query
        long poll = db.SavePoll(new PollSave(null, "OPTION", null, "2999-01-02 03:04:05", null, nasty, nasty, false, null, nasty.Substring(0, 20), "10.1.2.3", false, false)).Value;
        Assert.Null(db.SavePoll(new PollSave(null, "NOT A TYPE", null, "1", "DAY", "q", null, false, null, "boss", null, false, false)));
        Assert.Null(db.SavePoll(new PollSave(null, "OPTION", null, "1", "DAY", tooLong, null, false, null, "boss", null, false, false)));
        Assert.Null(db.SavePoll(new PollSave(null, "OPTION", null, "1", "FORTNIGHT", "q", null, false, null, "boss", null, false, false)));
        Assert.Null(db.SavePoll(new PollSave(null, "OPTION", null, nasty, "DAY", "q", null, false, null, "boss", null, false, false)));
        Assert.Null(db.SavePoll(new PollSave(null, "OPTION", nasty, "1", "DAY", "q", null, false, null, "boss", null, false, false)));
        Assert.Null(db.SavePoll(new PollSave(null, "OPTION", null, "1e300", "YEAR", "q", null, false, null, "boss", null, false, false)));
        Assert.Null(db.SavePoll(new PollSave(null, "OPTION", null, "NaN", "DAY", "q", null, false, null, "boss", null, false, false)));
        Assert.Null(db.SavePoll(new PollSave(null, "MULTICHOICE", null, "1", "DAY", "q", null, false, 5000000000, "boss", null, false, false)));
        PollQuestionRow row = Assert.Single(db.LoadPolls());
        Assert.Equal(nasty, row.Question);
        Assert.Equal("2999-01-02 03:04:05", row.End);
        // an update changes the poll's fields; a poll that is not there is not made by an update
        Assert.Equal(poll, db.SavePoll(new PollSave(poll, "OPTION", null, "3", "HOUR", "new", null, true, null, "boss", null, false, true)));
        Assert.Equal("2026-12-08 15:00:00", db.LoadPolls().Single().End);
        Assert.Null(db.SavePoll(new PollSave(9999, "OPTION", null, "3", "HOUR", "new", null, true, null, "boss", null, false, true)));

        // options: the ids of a list are parameters, a list of none loads none
        long option = db.SavePollOption(new PollOptionSave(null, poll, nasty, true, false, null, null, null, null, null)).Value;
        Assert.Null(db.SavePollOption(new PollOptionSave(null, poll, tooLong, true, false, null, null, null, null, null)));
        Assert.Null(db.SavePollOption(new PollOptionSave(null, poll, "r", true, true, 1, 3, new string('d', 33), null, null)));
        Assert.Single(db.LoadPollOptions(new long[] { poll, 5, 6 }));
        Assert.Empty(db.LoadPollOptions(Array.Empty<long>()));

        // votes and replies
        Assert.True(db.SavePollVotes(new[] { new PollVoteSave(null, poll, option, nasty.Substring(0, 20), "not an address", "Player", null) }));
        Assert.False(db.SavePollVotes(new[] { new PollVoteSave(null, poll, option, new string('k', Limits.MaxNameChars + 1), "10.0.0.1", "Player", null) })); // a ckey past the name
        Assert.True(db.SavePollReply(null, poll, "pleb", "10.0.0.1", nasty, nasty.Substring(0, 20)));
        Assert.Equal(nasty, db.PollTextReply(poll, "pleb"));
        Assert.False(db.SavePollReply(null, poll, "pleb", "10.0.0.1", new string('x', ServerDatabase.PollReplyLimit + 1), "Player"));
        Assert.Single(db.PollVotes(poll, nasty.Substring(0, 20)));
        Assert.True(db.ValidatePollVote(poll, nasty, false).Open);
        Assert.False(db.ValidatePollVote(12345, "pleb", true).Open);

        // sticky bans, VPN checks, achievements
        Assert.True(db.AddStickyBan(nasty.Substring(0, 20), nasty, nasty.Substring(0, 20)));
        Assert.False(db.AddStickyBan(nasty.Substring(0, 20), nasty, "boss")); // the ckey is the key
        Assert.True(db.SetStickyExempt(nasty.Substring(0, 20), nasty, true));
        Assert.True(db.EditStickyReason(nasty.Substring(0, 20), nasty));
        Assert.Equal(nasty, db.LoadStickyBans().Bans.Single().Reason);
        Assert.Null(db.StickyBanMatching("somebody", nasty));
        Assert.True(db.IpIntelWhitelist("a'; DROP TABLE ipintel_whitelist;--", "boss"));
        Assert.True(db.AddIpIntel("10.1.2.3", 0.5));
        Assert.True(db.AddIpIntel("10.1.2.3", 0.7));
        Assert.Equal(0.7, db.IpIntelCached("10.1.2.3", 7).Result, 4);
        Assert.False(db.AddIpIntel(nasty, 0.5));
        Assert.Null(db.IpIntelCached(nasty, 7));
        Assert.True(db.SaveAchievementMetadata(new List<AchievementMetadataRow> { new(nasty.Substring(0, 20), 1, "award", nasty, nasty) }));
        Assert.True(db.DeleteAchievement(nasty.Substring(0, 20)));
        Assert.Empty(db.AchievementVersions());
        Assert.Equal("new", db.LoadPolls().Single().Question);
        Assert.Equal(nasty, db.LoadPollOptions(new[] { poll }).Single().Text);
        Assert.Equal(nasty.Substring(0, 20), db.LoadStickyBans().Bans.Single().Ckey);
    }

    [Fact]
    public void The_addresses_of_the_second_half_are_text_and_the_sticky_engine_matches_as_documented()
    {
        Assert.Equal("10.1.2.3", ServerDatabase.NormalizeAddress("10.1.2.3"));
        Assert.Equal("10.1.2.3", ServerDatabase.NormalizeAddress("::ffff:10.1.2.3"));
        Assert.Equal("2001:db8::1", ServerDatabase.NormalizeAddress("2001:DB8:0:0:0:0:0:1"));
        Assert.Null(ServerDatabase.NormalizeAddress("1"));
        Assert.Null(ServerDatabase.NormalizeAddress("not an address"));
        Assert.Null(ServerDatabase.NormalizeAddress(null));

        using var db = new ServerDatabase(null);
        Assert.True(db.AddStickyBan("bob", "r", "boss"));
        Assert.Equal("bob", db.StickyBanMatching("bob", null).Ckey);
        Assert.Null(db.StickyBanMatching("carl", "10.0.0.1"));
        db.RecordStickyMatch("bob", "bob", "10.0.0.1");
        Assert.Equal("bob", db.StickyBanMatching("carl", "10.0.0.1").Ckey);
        Assert.Null(db.StickyBanMatching("carl", "10.0.0.2"));
        db.RecordStickyMatch("bob", "carl", "10.0.0.2");
        Assert.Equal("bob", db.StickyBanMatching("carl", null).Ckey);
        Assert.Equal("bob", db.StickyBanMatching("dave", "10.0.0.2").Ckey);
        // exempt: whatever the address, the key is not matched; and it stays exempt when it is seen again
        Assert.True(db.SetStickyExempt("bob", "carl", true));
        Assert.Null(db.StickyBanMatching("carl", "10.0.0.2"));
        db.RecordStickyMatch("bob", "carl", "10.0.0.2");
        Assert.True(db.LoadStickyBans().Ckeys.Single(c => c.Ckey == "carl").Exempt);
        Assert.Contains(db.LoadStickyBans().Ips, i => i.Value == "10.0.0.2");

        // an IPv6 address is matched and cached like an IPv4 one
        db.RecordStickyMatch("bob", "bob", "2001:db8::1");
        Assert.Equal("bob", db.StickyBanMatching("erin", "2001:DB8:0::1").Ckey);
        Assert.Null(db.StickyBanMatching("erin", "2001:db8::2"));
        Assert.True(db.AddIpIntel("2001:db8::7", 0.25));
        Assert.Equal(0.25, db.IpIntelCached("2001:db8::7", 7).Result, 4);

        // a ban on timeout does not hide the next ban that matches (the skipped keys are parameters)
        Assert.True(db.AddStickyBan("carl", "r2", "boss"));
        db.RecordStickyMatch("carl", "carl", "10.0.0.9");
        db.RecordStickyMatch("bob", "frank", "10.0.0.9");
        Assert.Equal("bob", db.StickyBanMatching("frank", "10.0.0.9").Ckey);
        Assert.Equal("carl", db.StickyBanMatching("frank", "10.0.0.9", new[] { "bob" }).Ckey);
        Assert.Null(db.StickyBanMatching("frank", "10.0.0.9", new[] { "bob", "carl" }));
        Assert.Null(db.StickyBanMatching("frank", null, new[] { "bob", "x'; DROP TABLE stickyban;--" }));
    }

    [Fact]
    public void The_vpn_lookup_runs_off_the_world_and_the_join_waits_for_it_while_the_world_goes_on()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            using var gate = new ManualResetEventSlim();
            long tick0 = w.World.Tick;
            bool worldWent = false;
            // the lookup is held until the world has ticked well past the connection: a world that waited for it would never get there
            var http = new FakeHttp
            {
                Answer = _ =>
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    while (watch.Elapsed < TimeSpan.FromSeconds(20) && !(worldWent = w.World.Tick >= tick0 + 40))
                        Thread.Sleep(5);
                    return Intel("0.01");
                },
            };
            w.Host.HttpRequests = http;
            VpnOn(w);
            GameClient slow = NewClient(w, "Slow", "10.5.9.9");
            Assert.Equal(FeedPhase.Playing, w.Connect(slow));
            Assert.True(worldWent, "the world did not tick while the lookup was pending");
            Assert.Single(http.Urls);
            NoRuntimes(w);
        }
    }

    [Fact]
    public void A_failed_vpn_lookup_is_not_asked_again_by_a_reconnect_within_the_minute()
    {
        var (w, p) = Start(lobby: false);
        using (w)
        {
            var http = new FakeHttp { Answer = _ => "Proc error: timed out" };
            w.Host.HttpRequests = http;
            VpnOn(w, rejectBad: true, rejectUnknown: false);
            (RealHeadlessWorld.Player first, _) = JoinFrom(w, "Flaky", "10.5.9.10");
            w.Leave(first);
            JoinFrom(w, "Flaky2", "10.5.9.10");
            JoinFrom(w, "Flaky3", "10.5.9.10");
            Assert.Single(http.Urls);
            NoRuntimes(w);
        }
    }

    [Fact]
    public void A_replay_loads_the_polls_from_the_logged_answers_and_takes_the_logged_lookup_of_a_vpn()
    {
        using var db = new ServerDatabase(null);
        long id = db.SavePoll(new PollSave(null, "OPTION", null, "7", "DAY", "Replayed?", null, false, null, "boss", "10.0.0.1", false, true)).Value;
        db.SavePollOption(new PollOptionSave(null, id, "yes", true, false, null, null, null, null, null));
        var log = new CommandLog();
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(db.LoadPolls()));
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(db.LoadPollOptions(new[] { id })));
        log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(Intel("0.97")));
        log.Finish(10, 0xABCDEF);
        CommandLog back = CommandLog.Parse(log.ToText(), out string error);
        Assert.Null(error);

        // the world's boot asks for the polls and gets the logged ones; the lookup of a VPN, asked later, gets the logged answer too
        using var replay = new ServerHost(back.ReplayConfig(), replay: back, strictNotTranslated: true);
        using (replay.World.Enter())
        {
            datum_poll_question poll = Assert.Single(Dm.each_cast<datum_poll_question>(GLOB.polls));
            Assert.Equal("Replayed?", Dm.str(poll.question));
            Assert.Equal(1f, Dm.num(Dm.length(poll.options)));
            Assert.Equal(1f, Dm.num(poll.allow_revoting));
            Assert.Contains("0.97", HttpSeam.Current.RequestBlocking("get", "https://x.test/", "", "", "{}"), StringComparison.Ordinal);
        }
    }
}
