using System.Text.Json;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The library's archive (lib_machines.dm, admin_only.dm, random_books.dm) with a host archive installed (LibraryArchiveSeam): the
/// book management console uploads the scanner's book with its category and the uploader's ckey, finds it on the archive's page and
/// prints it; the random books come from the archive by category; the admins' console hides a book with a logged reason, which
/// takes it off the visitors' pages and out of the printer's reach. The archive here is a list with tg's query conditions (the
/// server's SQLite one has its own tests).
/// </summary>
public class LibraryArchiveTests
{
    // tg's library table as a list, answering the seam's queries with tg's conditions.
    private sealed class ListArchive : ILibraryArchive
    {
        public readonly List<LibraryBookRow> Books = new();
        public readonly List<LibraryActionRow> Actions = new();

        public LibraryBookRow Add(string title, string author, string content, string category, string ckey = "someone")
        {
            var row = new LibraryBookRow(Books.Count + 1, author, title, content, category, ckey, "2000-01-01 00:00:00", null, null);
            Books.Add(row);
            return row;
        }

        private static bool Has(string text, string part) => (text ?? "").Contains(part ?? "", StringComparison.OrdinalIgnoreCase);

        private IEnumerable<LibraryBookRow> Matching(LibrarySearch s) => Books.Where(b => (s.ShowDeleted || b.Deleted == null)
            && Has(b.Author, s.Author) && Has(b.Title, s.Title) && (s.Category == "Any" || b.Category == s.Category)
            && (string.IsNullOrEmpty(s.BookId) || Has(b.Id.ToString(), s.BookId)) && (s.Ckey == null || Has(b.Ckey, s.Ckey)));

        public List<LibraryBookRow> RandomBooks(string category, int limit)
            => Books.Where(b => b.Deleted == null && (category == null || b.Category == category)).Take(limit).ToList();

        public long? Count(LibrarySearch search) => Matching(search).Count();

        public List<LibraryBookRow> Search(LibrarySearch search, int skip, int take)
            => Matching(search).OrderByDescending(b => b.Id).Skip(skip).Take(take).ToList();

        public bool Upload(string author, string title, string content, string category, string ckey, string roundId)
        {
            Add(title, author, content, category, ckey);
            return true;
        }

        public List<LibraryBookRow> Find(string id, bool withDeleted)
            => Books.Where(b => b.Id.ToString() == id && (withDeleted || b.Deleted == null)).ToList();

        public List<LibraryActionRow> History(string id) => Actions.Where(a => a.Book.ToString() == id).ToList();

        public bool SetDeleted(string id, bool deleted)
        {
            int i = Books.FindIndex(b => b.Id.ToString() == id);
            if (i >= 0)
                Books[i] = Books[i] with { Deleted = deleted ? 1 : null };
            return true;
        }

        public bool LogAction(string book, string reason, string ckey, string action, string ipAddress)
        {
            Actions.Add(new LibraryActionRow(Actions.Count + 1, long.Parse(book), reason, ckey, "2000-01-01 00:00:00", action, ipAddress));
            return true;
        }
    }

    private sealed class Library
    {
        public AudioRoom R;
        public Feed Feed;
        public ListArchive Archive = new();
        public mob_living_carbon_human Bob;
        public obj_machinery_computer_libraryconsole_bookmanagement Console;
        public obj_machinery_libraryscanner Scanner;
    }

    private static Library Room(ulong seed)
    {
        var lib = new Library();
        lib.R = new AudioRoom(13, 11, seed: seed, mapExtras: w =>
        {
            lib.Console = Dm.@new<obj_machinery_computer_libraryconsole_bookmanagement>(locate(3, 5, 1));
            lib.Scanner = Dm.@new<obj_machinery_libraryscanner>(locate(5, 6, 1));
        });
        LibraryArchiveSeam.Install(lib.R.World, lib.Archive);
        lib.Feed = Listen(lib.R);
        lib.Bob = lib.R.Join(4, 5, "Bob");
        lib.R.Step(Second);
        return lib;
    }

    private static JsonElement Open(Library lib, atom machine, out string windowId)
    {
        lib.R.In(() =>
        {
            foreach (obj_item held in Dm.each<obj_item>(lib.Bob.held_items).ToList())
                Waiting.NoSleep(lib.Bob.dropItemToGround(held));
        });
        lib.R.Step(2);
        Take(lib.Bob);
        Click(lib.R, lib.Bob, machine);
        lib.R.Step(4);
        return LastFullUpdate(Take(lib.Bob), out windowId);
    }

    private static List<string> Titles(JsonElement data)
        => data.GetProperty("pages").EnumerateArray().Select(p => p.GetProperty("title").GetString()).ToList();

    [Fact]
    public void AnUploadedBookIsFoundOnTheArchivesPageAndPrinted()
    {
        var lib = Room(17701);
        lib.Archive.Add("Older Tales", "Ann", "Once.", "Fiction");
        Assert.True(Dm.truthy(lib.R.In(() => library_archive_connect())));
        Open(lib, lib.Console, out string window);

        // the upload screen with the scanner's cached book
        lib.R.In(() => lib.Scanner.cache = Dm.@new<datum_book_info>("Robust Repairs", "Bob", "Wrench, then weld."));
        lib.R.Step(Second);
        Act(lib.R, lib.Bob, window, "set_screen", ("screen_index", 4));
        Act(lib.R, lib.Bob, window, "upload", ("category", "Non-Fiction"));
        lib.R.Step(2);
        Assert.True(lib.Feed.Any("Upload Complete. Uploaded title will be available for printing in a moment"));
        LibraryBookRow uploaded = lib.Archive.Books.Last();
        Assert.Equal(("Robust Repairs", "Bob", "Wrench, then weld.", "Non-Fiction"), (uploaded.Title, uploaded.Author, uploaded.Content, uploaded.Category));
        Assert.Equal(lib.R.In(() => Dm.str(lib.Bob.ckey)), uploaded.Ckey);

        // the archive's page: the newest first, both books; a title search finds the upload alone
        lib.R.Step(2 * Second);
        Act(lib.R, lib.Bob, window, "set_screen", ("screen_index", 3));
        Act(lib.R, lib.Bob, window, "search");
        lib.R.Step(2);
        JsonElement data = Data(lib.R, lib.Bob, out _);
        Assert.Equal(1, data.GetProperty("can_connect").GetInt32());
        Assert.Equal(new[] { "Robust Repairs", "Older Tales" }, Titles(data));
        lib.R.Step(2 * Second);
        Act(lib.R, lib.Bob, window, "set_search_title", ("title", "robust"));
        Act(lib.R, lib.Bob, window, "search");
        lib.R.Step(2);
        Assert.Equal(new[] { "Robust Repairs" }, Titles(Data(lib.R, lib.Bob, out _)));

        // the print: after the printer's run, a bound book with the archive's text on the console's turf
        Act(lib.R, lib.Bob, window, "print_book", ("book_id", uploaded.Id.ToString()));
        lib.R.Step(5 * Second);
        obj_item_book printed = lib.R.In(() => Dm.each<obj_item_book>(lib.Console.loc.contents).SingleOrDefault());
        Assert.NotNull(printed);
        Assert.Equal("Book: Robust Repairs", lib.R.In(() => printed.name));
        Assert.Equal(("Robust Repairs", "Bob", "Wrench, then weld."),
            lib.R.In(() => (Dm.str(printed.book_data.title), Dm.str(printed.book_data.author), Dm.str(printed.book_data.content))));
        Assert.True(lib.Feed.Any("printer hums as it produces a completely bound book"));
        lib.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheRandomBooksComeFromTheArchiveByCategory()
    {
        var lib = Room(17702);
        lib.Archive.Add("Space Romance", "Cleo", "Stars.", "Fiction");
        lib.Archive.Add("Pirate Hearts", "Dan", "Arr.", "Fiction");
        lib.Archive.Add("Engine Manual", "Eve", "Pipes.", "Reference");

        // new books at a turf, of the shelf's category
        lib.R.In(() => Waiting.NoSleep(create_random_books(2, locate(6, 6, 1), category: BOOK_CATEGORY_FICTION)));
        List<string> names = lib.R.In(() => Dm.each<obj_item_book>(locate(6, 6, 1).contents).Select(b => b.name).OrderBy(n => n).ToList());
        Assert.Equal(new[] { "Book: Pirate Hearts", "Book: Space Romance" }, names);

        // a random book given its data: any category
        obj_item_book existing = lib.R.In(() => Dm.@new<obj_item_book>(locate(7, 6, 1)));
        lib.R.In(() => Waiting.NoSleep(create_random_books(1, null, fail_loud: TRUE, existing_book: existing)));
        Assert.Equal("Book: Space Romance", lib.R.In(() => existing.name));
        Assert.Equal("Stars.", lib.R.In(() => Dm.str(existing.book_data.content)));

        // a connected archive with nothing to give writes no apology
        lib.Archive.Books.Clear();
        obj_item_book blank = lib.R.In(() => Dm.@new<obj_item_book>(locate(7, 6, 1)));
        string before = lib.R.In(() => Dm.str(blank.book_data.title));
        lib.R.In(() => Waiting.NoSleep(create_random_books(1, null, fail_loud: TRUE, existing_book: blank)));
        Assert.Equal(before, lib.R.In(() => Dm.str(blank.book_data.title)));
        lib.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheAdminsHideABookWithALoggedReasonAndRestoreIt()
    {
        var lib = Room(17703);
        LibraryBookRow rude = lib.Archive.Add("Rude Words", "Mallory", "...", "Adult", ckey: "mallory");
        lib.Archive.Add("Kind Words", "Alice", "Thanks.", "Fiction", ckey: "alice");
        lib.R.In(() => Dm.@new<datum_admins>(Dm.list(Dm.@new<datum_admin_rank>("!localhost!", RANK_SOURCE_LOCAL, R_EVERYTHING, R_DBRANKS, R_EVERYTHING)), lib.Bob.ckey, 1, 1));
        var admin = lib.R.In(() => Dm.@new<obj_machinery_computer_libraryconsole_admin_only_do_not_map_in_you_fucker>(locate(5, 4, 1)));
        lib.R.Step(Second);
        JsonElement payload = Open(lib, admin, out string window);
        Assert.Equal("LibraryAdmin", InterfaceOf(payload));

        // the uploader's ckey narrows the admins' page
        Act(lib.R, lib.Bob, window, "set_search_ckey", ("ckey", "mall"));
        lib.R.Step(2);
        JsonElement data = Data(lib.R, lib.Bob, out _);
        Assert.Equal(new[] { "Rude Words" }, Titles(data));
        Assert.Equal("mallory", data.GetProperty("pages")[0].GetProperty("author_ckey").GetString());

        Act(lib.R, lib.Bob, window, "hide_book", ("book_id", rude.Id.ToString()), ("delete_reason", "spam"));
        lib.R.Step(2);
        Assert.Equal(1L, lib.Archive.Books[0].Deleted);
        LibraryActionRow logged = Assert.Single(lib.Archive.Actions);
        Assert.Equal(("spam", "deleted", rude.Id), (logged.Reason, logged.Action, logged.Book));

        // the hidden book is off the visitors' search and the printer's reach
        var visitor = lib.R.In(() => Dm.@new<obj_machinery_computer_libraryconsole>(locate(4, 6, 1)));
        lib.R.In(() => Waiting.NoSleep(visitor.update_db_info()));
        Assert.Equal(new[] { "Kind Words" }, lib.R.In(() => Dm.each<DmList>(visitor.page_content).Select(p => Dm.str(p["title"])).ToList()));
        Assert.Empty(lib.R.In(() => LibraryArchiveSeam.Current.Find(rude.Id.ToString(), withDeleted: false)));

        // its history in the admins' window, then its restore
        Act(lib.R, lib.Bob, window, "get_history", ("book_id", rude.Id.ToString()));
        data = Data(lib.R, lib.Bob, out _);
        Assert.Equal("spam", data.GetProperty("history").GetProperty(rude.Id.ToString())[0].GetProperty("reason").GetString());
        Act(lib.R, lib.Bob, window, "unhide_book", ("book_id", rude.Id.ToString()), ("free_reason", "fine"));
        lib.R.Step(2);
        Assert.Null(lib.Archive.Books[0].Deleted);
        Assert.Equal("undeleted", lib.Archive.Actions.Last().Action);
        lib.R.AssertNoRuntimes();
    }
}
