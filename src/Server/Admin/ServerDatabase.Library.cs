using Microsoft.Data.Sqlite;
using Anomaly.Core.Tg;

namespace Anomaly.Server.Admin;

// The library's archive (D76): tg's library and library_action tables and the queries of library/lib_machines.dm, admin_only.dm and
// random_books.dm with tg's columns, conditions and order (rules 13: the host runs them in place of SSdbcore's). A query that fails,
// as an upload of a category outside tg's enum, answers as tg's failed Execute.
public sealed partial class ServerDatabase : ILibraryArchive
{
    private const string BookColumns = "id, author, title, content, category, ckey, datetime, deleted, round_id_created";

    /// <inheritdoc/>
    public List<LibraryBookRow> RandomBooks(string category, int limit)
        => Books($"SELECT {BookColumns} FROM library WHERE deleted IS NULL AND ($category IS NULL OR category = $category) ORDER BY random() LIMIT $limit",
            ("$category", category), ("$limit", limit));

    /// <inheritdoc/>
    public long? Count(LibrarySearch search)
    {
        (string where, (string, object)[] args) = SearchWhere(search);
        try
        {
            return (long)Scalar("SELECT COUNT(id) FROM library " + where, args);
        }
        catch (SqliteException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public List<LibraryBookRow> Search(LibrarySearch search, int skip, int take)
    {
        (string where, (string, object)[] args) = SearchWhere(search);
        return Books($"SELECT {BookColumns} FROM library {where} ORDER BY id DESC LIMIT $take OFFSET $skip",
            [.. args, ("$skip", skip), ("$take", take)]);
    }

    // lib_machines.dm:203-208 and admin_only.dm:29-34: the visible books (all of them for the admins' show_deleted), the author and the
    // title anywhere, the category unless Any, the id's digits when a book id is given, and the uploader for the admins' console.
    private static (string, (string, object)[]) SearchWhere(LibrarySearch s)
    {
        string where = (s.ShowDeleted ? "WHERE" : "WHERE deleted IS NULL AND")
            + " author LIKE '%' || $author || '%' AND title LIKE '%' || $title || '%' AND ($category = 'Any' OR category = $category)";
        if (!string.IsNullOrEmpty(s.BookId))
            where += " AND id LIKE '%' || $book_id || '%'";
        if (s.Ckey != null)
            where += " AND ckey LIKE '%' || $ckey || '%'";
        return (where, [("$author", s.Author ?? ""), ("$title", s.Title ?? ""), ("$category", s.Category ?? ""), ("$book_id", s.BookId), ("$ckey", s.Ckey)]);
    }

    /// <inheritdoc/>
    public bool Upload(string author, string title, string content, string category, string ckey, string roundId)
        => TryExecute("INSERT INTO library (author, title, content, category, ckey, datetime, round_id_created) VALUES ($author, $title, $content, $category, $ckey, $now, $round)",
            ("$author", author), ("$title", title), ("$content", content), ("$category", category), ("$ckey", ckey), ("$now", Now()),
            ("$round", long.TryParse(roundId, out long round) ? round : null));

    /// <inheritdoc/>
    public List<LibraryBookRow> Find(string id, bool withDeleted)
        => Books($"SELECT {BookColumns} FROM library WHERE id = $id" + (withDeleted ? "" : " AND deleted IS NULL"), ("$id", id));

    /// <inheritdoc/>
    public List<LibraryActionRow> History(string id)
    {
        try
        {
            var rows = new List<LibraryActionRow>();
            using SqliteCommand c = Command("SELECT id, book, reason, ckey, datetime, action, ip_addr FROM library_action WHERE book = $id", ("$id", id));
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new LibraryActionRow(r.GetInt64(0), r.GetInt64(1), r.IsDBNull(2) ? null : r.GetString(2), r.GetString(3), r.GetString(4),
                    r.GetString(5), r.IsDBNull(6) ? null : r.GetString(6)));
            return rows;
        }
        catch (SqliteException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public bool SetDeleted(string id, bool deleted)
        => TryExecute("UPDATE library SET deleted = $deleted WHERE id = $id", ("$deleted", deleted ? 1 : null), ("$id", id));

    /// <inheritdoc/>
    public bool LogAction(string book, string reason, string ckey, string action, string ipAddress)
        => TryExecute("INSERT INTO library_action (book, reason, ckey, datetime, action, ip_addr) VALUES ($book, $reason, $ckey, $now, $action, $ip)",
            ("$book", book), ("$reason", reason), ("$ckey", ckey ?? ""), ("$now", Now()), ("$action", action ?? ""), ("$ip", ipAddress));

    private List<LibraryBookRow> Books(string sql, params (string, object)[] args)
    {
        try
        {
            var rows = new List<LibraryBookRow>();
            using SqliteCommand c = Command(sql, args);
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new LibraryBookRow(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6),
                    r.IsDBNull(7) ? null : r.GetInt64(7), r.IsDBNull(8) ? null : r.GetInt64(8)));
            return rows;
        }
        catch (SqliteException)
        {
            return null;
        }
    }

    private bool TryExecute(string sql, params (string, object)[] args)
    {
        try
        {
            Execute(sql, args);
            return true;
        }
        catch (SqliteException)
        {
            return false;
        }
    }
}
