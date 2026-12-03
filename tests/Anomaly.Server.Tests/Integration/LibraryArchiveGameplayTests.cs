using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Admin;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The library's archive through the real server: the database holds tg's library table, so a book a player uploads from the book
/// management console is still in the archive after the round's reboot, where a random bookcase's books and the next round's
/// consoles find it; the database file keeps it across a restart of the server; the archive's answers go into the replay log.
/// </summary>
public class LibraryArchiveGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void A_book_uploaded_in_one_round_is_found_in_the_next()
    {
        var config = new ServerConfig { Seed = 17711, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, DevCommands = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17711, TimeoutSteps = 4000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var me = (mob_living_carbon_human)w.MobOf(alice);
        ReplicaWorld replica = alice.Session.Replica;
        var heard = new List<string>();
        alice.Client.ServerTextReceived += t => heard.Add(t.Html ?? "");
        w.Run(Second);

        // the scanner with her book in its cache and the console beside her
        var free = In(w, () => new[] { EAST, WEST, NORTH, SOUTH }.Select(d => get_step(me, d) as turf)
            .Where(t => t is turf_open && !Dm.truthy(t.density) && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density))).ToList());
        Assert.True(free.Count >= 2, "two free tiles around her");
        var console = In(w, () =>
        {
            var scanner = Dm.@new<obj_machinery_libraryscanner>(free[0]);
            scanner.cache = Dm.@new<datum_book_info>("The Long Shift", "Alice", "It never ended.");
            return Dm.@new<obj_machinery_computer_libraryconsole_bookmanagement>(free[1]);
        });
        w.Run(Second);

        // her console's upload screen: the book goes into the archive as fiction
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, In(w, () => console.dm_id), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second / 2);
        UiWindowState window = Assert.Single(replica.UiWindows.Tgui());
        Assert.Equal("LibraryConsole", window.Interface);
        Assert.True(alice.Session.UiAct(window.Window, "set_screen", UiValue.ObjectOf(("screen_index", UiValue.Of(4)))));
        w.Run(4);
        Assert.True(alice.Session.UiAct(window.Window, "upload", UiValue.ObjectOf(("category", UiValue.Of("Fiction")))));
        w.Run(Second);
        Assert.Contains(heard, h => h.Contains("Upload Complete.", StringComparison.Ordinal));
        LibraryBookRow row = Assert.Single(w.Host.Database.Search(new LibrarySearch("", "", "Any", null), 0, 18));
        Assert.Equal(("The Long Shift", "Alice", "Fiction", "alice"), (row.Title, row.Author, row.Category, row.Ckey));
        Assert.NotNull(row.RoundIdCreated);
        Assert.Contains(w.Host.Log.ArchiveAnswers, a => a == "true"); // the upload's answer, for a replay

        // the next round: the archive still holds it, the random shelves and a console's page find it
        alice.Session.DevCommand("reboot now");
        w.Run(8);
        Assert.Equal(1, w.Host.Restarts);
        string named = In(w, () =>
        {
            turf spot = locate(5, 5, 1) as turf;
            Waiting.NoSleep(create_random_books(1, spot, category: BOOK_CATEGORY_FICTION));
            return Dm.each<obj_item_book>(spot.contents).Select(b => b.name).SingleOrDefault();
        });
        Assert.Equal("Book: The Long Shift", named);
        // a visitor console searches the archive as it initializes (lib_machines.dm:58)
        var visitor = In(w, () => Dm.@new<obj_machinery_computer_libraryconsole>(locate(6, 5, 1)));
        w.Run(Second);
        List<string> listed = In(w, () => Dm.each<DmList>(visitor.page_content).Select(p => Dm.str(p["title"])).ToList());
        Assert.Equal(new[] { "The Long Shift" }, listed);
    }

    [Fact]
    public void The_database_file_keeps_the_archive_and_hides_a_book_with_its_logged_reason()
    {
        string folder = Path.Combine(Path.GetTempPath(), "anomaly-library-" + Path.GetRandomFileName());
        string path = Path.Combine(folder, "anomaly.sqlite");
        try
        {
            using (var db = new ServerDatabase(path))
            {
                Assert.True(db.Upload("Bob", "Pipes and You", "Wrench.", "Reference", "bob", "3"));
                Assert.True(db.Upload("Eve", "Spam", "Buy now.", "Adult", "eve", null));
                Assert.False(db.Upload("Eve", "Odd", "?", "Nonsense", "eve", null)); // tg's enum refuses another category
            }
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            using (var db = new ServerDatabase(path))
            {
                Assert.Equal(2, db.Count(new LibrarySearch("", "", "Any", null)));
                Assert.Equal(new[] { "Spam", "Pipes and You" }, db.Search(new LibrarySearch("", "", "Any", null), 0, 18).Select(b => b.Title));
                Assert.Equal(new[] { "Pipes and You" }, db.Search(new LibrarySearch("", "PIPES", "Reference", "1"), 0, 18).Select(b => b.Title));
                LibraryBookRow spam = db.Find("2", withDeleted: false).Single();
                Assert.Null(spam.RoundIdCreated);
                Assert.Equal(3, db.Find("1", withDeleted: false).Single().RoundIdCreated);

                Assert.True(db.SetDeleted("2", true));
                Assert.True(db.LogAction("2", "spam", "admin", "deleted", "10.0.0.1"));
                Assert.Empty(db.Find("2", withDeleted: false));
                Assert.Single(db.Find("2", withDeleted: true));
                Assert.Equal(1, db.Count(new LibrarySearch("", "", "Any", null)));
                Assert.Equal(2, db.Count(new LibrarySearch("", "", "Any", null, Ckey: "", ShowDeleted: true)));
                Assert.Equal(new[] { "Spam" }, db.Search(new LibrarySearch("", "", "Any", null, Ckey: "ev", ShowDeleted: true), 0, 18).Select(b => b.Title));
                LibraryActionRow action = Assert.Single(db.History("2"));
                Assert.Equal(("spam", "admin", "deleted", "10.0.0.1"), (action.Reason, action.Ckey, action.Action, action.IpAddr));
                Assert.Equal(new[] { "Pipes and You" }, db.RandomBooks("Reference", 5).Select(b => b.Title));
                Assert.Empty(db.RandomBooks("Adult", 5));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_replay_log_reads_back_the_archives_answers()
    {
        var log = new CommandLog();
        log.AddArchiveAnswer("[{\"Id\":1,\"Author\":\"A\\\\B\",\"Title\":\"Two\\nlines\"}]");
        log.AddArchiveAnswer("true");
        log.Finish(10, 0xABCDEF);
        CommandLog back = CommandLog.Parse(log.ToText(), out string error);
        Assert.Null(error);
        Assert.Equal(log.ArchiveAnswers, back.ArchiveAnswers);
    }
}
