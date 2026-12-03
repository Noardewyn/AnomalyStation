using Anomaly.Core.Kernel;

namespace Anomaly.Core.Tg;

// A host seam, not tg code: tg keeps the library's archive in its database's `library` and `library_action` tables
// (SQL/tgstation_schema.sql) and reads them through SSdbcore's queries, which are not translated (rules 13). The server's SQLite
// database holds the two tables and answers each of tg's queries through this seam, with tg's columns and conditions, so the
// uploaded books and the random shelves last across rounds (D76). A world without an archive (the Core tests) is tg without a
// database: the consoles cannot connect and the random books stay empty.

/// <summary>A row of tg's <c>library</c> table (<c>SELECT *</c> order: id, author, title, content, category, ckey, datetime, deleted, round_id_created).</summary>
public sealed record LibraryBookRow(long Id, string Author, string Title, string Content, string Category, string Ckey, string Datetime,
    long? Deleted, long? RoundIdCreated);

/// <summary>A row of tg's <c>library_action</c> table (the admins' hide and restore log; the address as text, tg's INET_NTOA).</summary>
public sealed record LibraryActionRow(long Id, long Book, string Reason, string Ckey, string Datetime, string Action, string IpAddr);

/// <summary>
/// The search of the library consoles' archive pages (lib_machines.dm:200, admin_only.dm:31): the author, title and ckey match
/// anywhere (tg's <c>LIKE CONCAT('%',x,'%')</c>), the category exactly unless it is <c>Any</c>, the id anywhere in its digits when a
/// book id is given; a null <paramref name="Ckey"/> leaves the uploader unfiltered (the visitor and book management consoles), and
/// <paramref name="ShowDeleted"/> (the admins' console) lists the hidden books too.
/// </summary>
public sealed record LibrarySearch(string Author, string Title, string Category, string BookId, string Ckey = null, bool ShowDeleted = false);

/// <summary>tg's library tables in a host's database. A query that fails returns null (tg's failed <c>Execute</c>).</summary>
public interface ILibraryArchive
{
    /// <summary>random_books.dm:71: up to <paramref name="limit"/> visible books in a random order, of <paramref name="category"/> (null: any).</summary>
    List<LibraryBookRow> RandomBooks(string category, int limit);

    /// <summary>The count queries (lib_machines.dm:229, admin_only.dm:64).</summary>
    long? Count(LibrarySearch search);

    /// <summary>The page queries (lib_machines.dm:200, admin_only.dm:31): newest first, <paramref name="take"/> rows after <paramref name="skip"/>.</summary>
    List<LibraryBookRow> Search(LibrarySearch search, int skip, int take);

    /// <summary>lib_machines.dm:617: the upload's INSERT, stamped with the database's time; false when it fails.</summary>
    bool Upload(string author, string title, string content, string category, string ckey, string roundId);

    /// <summary>
    /// The book of <paramref name="id"/>: lib_machines.dm:663 (the print, <paramref name="withDeleted"/> false: a hidden book is not
    /// found) and admin_only.dm:156 (the admins' view, any book): no rows when there is none.
    /// </summary>
    List<LibraryBookRow> Find(string id, bool withDeleted);

    /// <summary>admin_only.dm:182: the library_action rows of a book.</summary>
    List<LibraryActionRow> History(string id);

    /// <summary>admin_only.dm:217, :252: the UPDATE that hides a book (<c>deleted = 1</c>) or restores it (<c>deleted = NULL</c>).</summary>
    bool SetDeleted(string id, bool deleted);

    /// <summary>admin_only.dm:228, :263: the library_action row of an admin's hide or restore, stamped with the database's time.</summary>
    bool LogAction(string book, string reason, string ckey, string action, string ipAddress);
}

/// <summary>The world's library archive (none by default).</summary>
public static class LibraryArchiveSeam
{
    /// <summary>Installs the world's archive (the host, before the boot; null removes it).</summary>
    public static void Install(World world, ILibraryArchive archive)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.GetExtension(static _ => new Holder()).Archive = archive;
    }

    /// <summary>The current world's archive, or null.</summary>
    public static ILibraryArchive Current => World.CurrentOrNull?.GetExtension(static _ => new Holder()).Archive;

    private sealed class Holder
    {
        internal ILibraryArchive Archive;
    }
}
