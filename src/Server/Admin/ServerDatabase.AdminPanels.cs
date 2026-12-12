using System.Globalization;
using System.Linq;
using Microsoft.Data.Sqlite;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Admin;

// The admin panels' tables (D76): tg's messages (notes, memos, watchlist entries, messages), known_alts, ticket, role_time and the
// player's flags, with the queries of sql_message_system.dm, known_alts.dm, player_ticket_history.dm, blackbox.dm (LogAhelp) and job_exp.dm
// with tg's columns, conditions and order (rules 13: the host runs them in place of SSdbcore's). Every value reaches SQL as a parameter. A
// query that fails (a value the schema refuses, a closed file) answers as tg's failed warn_execute: null or false.
public sealed partial class ServerDatabase : IAdminSql
{
    private static readonly string[] MessageTypes = { "memo", "message", "message sent", "note", "watchlist entry" };
    private static readonly string[] Severities = { "high", "medium", "minor", "none" };

    /// <summary>The longest text of a message (tg's <c>varchar(2048)</c>).</summary>
    public const int MessageTextLimit = 2048;

    /// <summary>The most lines of one ticket's log the history window gets.</summary>
    public const int TicketLogLimit = 200;

    private const string MessageSelect = """
        SELECT id, type,
            IFNULL((SELECT byond_key FROM player WHERE ckey = targetckey), targetckey),
            targetckey,
            IFNULL((SELECT byond_key FROM player WHERE ckey = adminckey), adminckey),
            text, timestamp, server,
            IFNULL((SELECT byond_key FROM player WHERE ckey = lasteditor), lasteditor),
            expire_timestamp, severity, playtime, round_id, secret,
            CAST(julianday(date($now)) - julianday(date(timestamp)) AS INTEGER)
        FROM messages
        """;

    // tg's `(expire_timestamp > NOW() OR expire_timestamp IS NULL)`
    private const string NotExpired = "(expire_timestamp > $now OR expire_timestamp IS NULL)";

    private static T Failed<T>(Func<T> query, T failure = default)
    {
        try
        {
            return query();
        }
        catch (SqliteException)
        {
            return failure;
        }
    }

    // ---- sql_message_system.dm ----

    /// <inheritdoc/>
    public bool? PlayerKnown(string ckey)
        => Failed<bool?>(() => Scalar("SELECT ckey FROM player WHERE ckey = $ckey", ("$ckey", ckey)) != null);

    private static readonly string[] ExpiryFormats = { "yyyy-M-d H:mm:ss", "yyyy-M-d" };

    /// <inheritdoc/>
    public string LaterTime(string text)
    {
        if (text == null || text.Length > 32 || !DateTime.TryParseExact(text.Trim(), ExpiryFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time))
            return null;
        return time > _now() ? Time(time) : null;
    }

    /// <inheritdoc/>
    public long? CreateMessage(AdminMessageNew m)
    {
        if (Array.IndexOf(MessageTypes, m.Type) < 0 || string.IsNullOrEmpty(m.Text) || m.Text.Length > MessageTextLimit
            || m.TargetCkey is not { Length: > 0 and <= Limits.MaxNameChars } || m.AdminCkey is not { Length: > 0 and <= Limits.MaxNameChars }
            || m.Severity != null && Array.IndexOf(Severities, m.Severity.ToLowerInvariant()) < 0)
            return null;
        return Failed<long?>(() => (long)Scalar("""
            INSERT INTO messages (type, targetckey, adminckey, text, timestamp, server, server_ip, server_port, round_id, secret, expire_timestamp, severity, playtime)
            VALUES ($type, $target, $admin, $text, IFNULL($timestamp, $now), $server, 0, $port, $round, $secret, $expiry, $severity,
                (SELECT minutes FROM role_time WHERE ckey = $target AND job = 'Living'));
            SELECT last_insert_rowid();
            """, ("$type", m.Type), ("$target", m.TargetCkey), ("$admin", m.AdminCkey), ("$text", m.Text), ("$timestamp", m.Timestamp), ("$now", Now()),
            ("$server", m.Server), ("$port", Port), ("$round", m.RoundId), ("$secret", m.Secret ? 1 : 0), ("$expiry", m.Expiry),
            ("$severity", m.Severity?.ToLowerInvariant())));
    }

    /// <inheritdoc/>
    public AdminMessageRow FindAdminMessage(long id) => AdminMessages("WHERE id = $id AND deleted = 0", ("$id", id))?.FirstOrDefault();

    /// <inheritdoc/>
    public bool EditMessageText(long id, string text, string editorCkey, string editText)
        => !string.IsNullOrEmpty(text) && text.Length <= MessageTextLimit
            && Failed(() => Execute("UPDATE messages SET text = $text, lasteditor = $editor, edits = IFNULL(edits, '') || $edit WHERE id = $id AND deleted = 0",
                ("$text", text), ("$editor", editorCkey), ("$edit", editText), ("$id", id)) == 1);

    /// <inheritdoc/>
    public bool EditMessageExpiry(long id, string expiry, string editorCkey, string editText)
        => Failed(() => Execute("UPDATE messages SET expire_timestamp = $expiry, lasteditor = $editor, edits = IFNULL(edits, '') || $edit WHERE id = $id AND deleted = 0",
            ("$expiry", expiry), ("$editor", editorCkey), ("$edit", editText), ("$id", id)) == 1);

    /// <inheritdoc/>
    public bool EditMessageSeverity(long id, string severity, string editorCkey, string editText)
        => severity != null && Array.IndexOf(Severities, severity.ToLowerInvariant()) >= 0
            && Failed(() => Execute("UPDATE messages SET severity = $severity, lasteditor = $editor, edits = IFNULL(edits, '') || $edit WHERE id = $id AND deleted = 0",
                ("$severity", severity.ToLowerInvariant()), ("$editor", editorCkey), ("$edit", editText), ("$id", id)) == 1);

    /// <inheritdoc/>
    public bool ToggleMessageSecret(long id, string editorCkey, string editText)
        => Failed(() => Execute("UPDATE messages SET secret = NOT secret, lasteditor = $editor, edits = IFNULL(edits, '') || $edit WHERE id = $id",
            ("$editor", editorCkey), ("$edit", editText), ("$id", id)) == 1);

    /// <inheritdoc/>
    public string MessageEdits(long id)
        => Failed<string>(() =>
        {
            using SqliteCommand c = Command("SELECT IFNULL(edits, '') FROM messages WHERE id = $id", ("$id", id));
            return c.ExecuteScalar() as string;
        });

    /// <inheritdoc/>
    public List<AdminMessageRow> MessagesOfType(string type)
        => AdminMessages($"WHERE type = $type AND deleted = 0 AND {NotExpired} ORDER BY id", ("$type", type));

    /// <inheritdoc/>
    public List<AdminMessageRow> MessagesOfKey(string ckey)
        => AdminMessages($"WHERE type <> 'memo' AND targetckey = $target AND deleted = 0 AND {NotExpired} ORDER BY timestamp DESC, id DESC", ("$target", ckey));

    /// <inheritdoc/>
    public string PlayerKey(string ckey)
        => Failed<string>(() => Scalar("SELECT byond_key FROM player WHERE ckey = $ckey", ("$ckey", ckey)) as string);

    /// <inheritdoc/>
    public List<MessageKeyRow> MessageKeys(MessageKeySearch search, string text)
    {
        // tg matches the key against a regex (REGEXP '^.', '^[^[:alpha:]]' or '^' plus the admin's own text): the third form is a literal
        // prefix here, so the admin's text is never a pattern
        string match = search switch
        {
            MessageKeySearch.All => "targetckey <> ''",
            MessageKeySearch.NonAlpha => "targetckey <> '' AND NOT (substr(targetckey, 1, 1) GLOB '[A-Za-z]')",
            _ => "targetckey LIKE $prefix ESCAPE '\\'",
        };
        string prefix = (text ?? "").Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
        return Failed(() =>
        {
            var rows = new List<MessageKeyRow>();
            using SqliteCommand c = Command($"""
                SELECT DISTINCT targetckey, (SELECT byond_key FROM player WHERE ckey = targetckey)
                FROM messages
                WHERE type <> 'memo' AND {match} AND deleted = 0 AND {NotExpired}
                ORDER BY targetckey
                """, ("$prefix", prefix), ("$now", Now()));
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new MessageKeyRow(r.GetString(0), r.IsDBNull(1) ? null : r.GetString(1)));
            return rows;
        });
    }

    /// <inheritdoc/>
    public List<AdminMessageRow> MessageOutput(string type, string targetCkey, bool showSecret, string afterTimestamp)
        => AdminMessages($"""
            WHERE type = $type AND deleted = 0 AND {NotExpired} AND (type = 'memo' OR targetckey = $target)
            AND ($after IS NULL OR timestamp > $after) AND ($secret = 1 OR secret = 0)
            ORDER BY timestamp, id
            """, ("$type", type), ("$target", targetCkey), ("$after", afterTimestamp), ("$secret", showSecret ? 1 : 0));

    /// <inheritdoc/>
    public bool MarkMessageRead(long id, string targetCkey)
        => Failed(() => { Execute("UPDATE messages SET type = 'message sent' WHERE targetckey = $target AND id = $id AND type = 'message'", ("$target", targetCkey), ("$id", id)); return true; });

    /// <inheritdoc/>
    public string LastSeen(string ckey) => FindPlayer(ckey)?.LastSeen;

    private List<AdminMessageRow> AdminMessages(string where, params (string, object)[] args)
        => Failed(() =>
        {
            var rows = new List<AdminMessageRow>();
            using SqliteCommand c = Command(MessageSelect + "\n" + where, [.. args, ("$now", Now())]);
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
            {
                rows.Add(new AdminMessageRow(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6),
                    r.IsDBNull(7) ? null : r.GetString(7), r.IsDBNull(8) ? null : r.GetString(8), r.IsDBNull(9) ? null : r.GetString(9),
                    r.IsDBNull(10) ? null : r.GetString(10), r.IsDBNull(11) ? null : r.GetInt64(11),
                    r.IsDBNull(12) ? null : r.GetInt64(12).ToString(CultureInfo.InvariantCulture), r.GetInt64(13) != 0, r.IsDBNull(14) ? 0 : r.GetInt64(14)));
            }
            return rows;
        });

    // ---- known_alts.dm ----

    /// <inheritdoc/>
    public List<KnownAltRow> KnownAlts()
        => Failed(() =>
        {
            var rows = new List<KnownAltRow>();
            using SqliteCommand c = Command("SELECT id, ckey1, ckey2, admin_ckey FROM known_alts ORDER BY id DESC");
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new KnownAltRow(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3)));
            return rows;
        });

    /// <inheritdoc/>
    public bool? KnownAltExists(string ckey1, string ckey2)
        => Failed<bool?>(() => Scalar("SELECT id FROM known_alts WHERE (ckey1 = $a AND ckey2 = $b) OR (ckey1 = $b AND ckey2 = $a)", ("$a", ckey1), ("$b", ckey2)) != null);

    /// <inheritdoc/>
    public bool AddKnownAlt(string ckey1, string ckey2, string adminCkey)
        => ckey1 is { Length: > 0 and <= Limits.MaxNameChars } && ckey2 is { Length: > 0 and <= Limits.MaxNameChars } && adminCkey is { Length: > 0 and <= Limits.MaxNameChars }
            && Failed(() => Execute("INSERT INTO known_alts (ckey1, ckey2, admin_ckey) VALUES ($a, $b, $admin)", ("$a", ckey1), ("$b", ckey2), ("$admin", adminCkey)) == 1);

    /// <inheritdoc/>
    public KnownAltRow FindKnownAlt(long id)
        => Failed<KnownAltRow>(() =>
        {
            using SqliteCommand c = Command("SELECT id, ckey1, ckey2, admin_ckey FROM known_alts WHERE id = $id", ("$id", id));
            using SqliteDataReader r = c.ExecuteReader();
            return r.Read() ? new KnownAltRow(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3)) : null;
        });

    /// <inheritdoc/>
    public bool DeleteKnownAlt(long id) => Failed(() => { Execute("DELETE FROM known_alts WHERE id = $id", ("$id", id)); return true; });

    /// <inheritdoc/>
    public bool? IsServerBanned(string ckey) => Failed<bool?>(() => ActiveBans(ckey, null, "Server").Count > 0);

    // ---- the role bans (sql_ban_system.dm, ban_cache.dm) ----

    /// <inheritdoc/>
    public List<(string Ckey, string Role, bool AppliesToAdmins)> ActiveRoleBans(IReadOnlyList<string> ckeys)
        => Failed(() =>
        {
            var rows = new List<(string Ckey, string Role, bool AppliesToAdmins)>();
            if (ckeys == null || ckeys.Count == 0)
                return rows;
            var parameters = new (string, object)[ckeys.Count + 1];
            for (int i = 0; i < ckeys.Count; i++)
                parameters[i] = ("$key" + i.ToString(CultureInfo.InvariantCulture), ckeys[i]);
            string options = string.Join(", ", parameters.Take(ckeys.Count).Select(p => p.Item1));
            parameters[ckeys.Count] = ("$now", Now());
            using SqliteCommand c = Command($"""
                SELECT ckey, role, applies_to_admins FROM ban WHERE ckey IN ({options}) AND unbanned_datetime IS NULL
                AND (expiration_time IS NULL OR expiration_time > $now)
                """, parameters);
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add((r.GetString(0), r.GetString(1), r.GetInt64(2) != 0));
            return rows;
        });

    /// <inheritdoc/>
    public bool? IsBannedFrom(string ckey, IReadOnlyList<string> roles, bool mustApplyToAdmins)
        => Failed<bool?>(() =>
        {
            if (roles == null || roles.Count == 0)
                return false;
            var parameters = new (string, object)[roles.Count + 3];
            for (int i = 0; i < roles.Count; i++)
                parameters[i] = ("$role" + i.ToString(CultureInfo.InvariantCulture), roles[i]);
            string options = string.Join(", ", parameters.Take(roles.Count).Select(p => p.Item1));
            parameters[roles.Count] = ("$ckey", ckey);
            parameters[roles.Count + 1] = ("$admins", mustApplyToAdmins ? 1 : 0);
            parameters[roles.Count + 2] = ("$now", Now());
            using SqliteCommand c = Command($"""
                SELECT 1 FROM ban WHERE ckey = $ckey AND role IN ({options}) AND unbanned_datetime IS NULL
                AND (expiration_time IS NULL OR expiration_time > $now) AND (NOT $admins OR applies_to_admins = 1)
                """, parameters);
            using SqliteDataReader r = c.ExecuteReader();
            return r.Read();
        });

    // ---- the ticket log (blackbox.dm:295) and its history (player_ticket_history.dm) ----

    /// <inheritdoc/>
    public bool LogTicket(long ticket, string action, string message, string recipient, string sender, string roundId, bool urgent)
        => action is { Length: > 0 and <= 20 } && message != null
            && Failed(() => Execute("""
                INSERT INTO ticket (server_ip, server_port, round_id, ticket, action, urgent, message, timestamp, recipient, sender)
                VALUES (0, $port, $round, $ticket, $action, $urgent, $message, $now, $recipient, $sender)
                """, ("$port", Port), ("$round", long.TryParse(roundId, out long round) ? round : null), ("$ticket", ticket), ("$action", action), ("$urgent", urgent ? 1 : 0), ("$message", message),
                ("$now", Now()), ("$recipient", recipient), ("$sender", sender)) == 1);

    /// <inheritdoc/>
    public List<TicketRef> TicketLookup(string ckey, string currentRound, int maxEntries)
        => Failed(() =>
        {
            var rows = new List<TicketRef>();
            using SqliteCommand c = Command("""
                WITH DISTINCT_TICKETS AS (
                    SELECT id, round_id, ticket, sender, recipient FROM ticket
                    WHERE id IN (SELECT MAX(id) FROM ticket GROUP BY round_id, ticket)
                    AND round_id != $current_round
                )
                SELECT round_id, ticket FROM DISTINCT_TICKETS
                WHERE sender = $ckey OR recipient = $ckey
                ORDER BY id DESC
                LIMIT $max_entries
                """, ("$current_round", long.TryParse(currentRound, out long round) ? round : null), ("$ckey", ckey), ("$max_entries", maxEntries));
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new TicketRef(r.GetInt64(0).ToString(CultureInfo.InvariantCulture), r.GetInt64(1)));
            return rows;
        });

    /// <inheritdoc/>
    public List<TicketLogRow> TicketLog(string roundId, long ticket)
        => Failed(() =>
        {
            var rows = new List<TicketLogRow>();
            using SqliteCommand c = Command("SELECT action, message, timestamp, recipient, sender FROM ticket WHERE round_id = $round AND ticket = $ticket ORDER BY id DESC LIMIT $limit",
                ("$round", long.TryParse(roundId, out long round) ? round : null), ("$ticket", ticket), ("$limit", TicketLogLimit));
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new TicketLogRow(r.GetString(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4)));
            return rows;
        });

    // ---- job_exp.dm ----

    /// <inheritdoc/>
    public Dictionary<string, long> RoleTimes(string ckey)
        => Failed(() =>
        {
            var rows = new Dictionary<string, long>();
            using SqliteCommand c = Command("SELECT job, minutes FROM role_time WHERE ckey = $ckey", ("$ckey", ckey));
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows[r.GetString(0)] = r.GetInt64(1);
            return rows;
        });

    /// <inheritdoc/>
    public bool AddRoleTimes(IReadOnlyList<(string Ckey, string Job, long Minutes)> rows)
        => Failed(() =>
        {
            using SqliteTransaction tx = _connection.BeginTransaction();
            foreach ((string ckey, string job, long minutes) in rows)
            {
                if (minutes < 0 || ckey is not { Length: > 0 and <= Limits.MaxNameChars } || job is not { Length: > 0 and <= 32 })
                    continue;
                Execute("""
                    INSERT INTO role_time (ckey, job, minutes) VALUES ($ckey, $job, $minutes)
                    ON CONFLICT (ckey, job) DO UPDATE SET minutes = minutes + excluded.minutes
                    """, ("$ckey", ckey), ("$job", job), ("$minutes", minutes));
            }
            tx.Commit();
            return true;
        });

    /// <inheritdoc/>
    public PlayerFlagsRow PlayerFlags(string ckey)
        => Failed<PlayerFlagsRow>(() => new PlayerFlagsRow(Scalar("SELECT flags FROM player WHERE ckey = $ckey", ("$ckey", ckey)) is long flags ? flags : null));

    /// <inheritdoc/>
    public bool SetPlayerFlags(string ckey, long flags)
        => Failed(() => Execute("UPDATE player SET flags = $flags WHERE ckey = $ckey", ("$flags", flags), ("$ckey", ckey)) >= 0);

    /// <inheritdoc/>
    public long? LivingMinutes(string ckey)
        => Failed<long?>(() => Scalar("SELECT minutes FROM role_time WHERE ckey = $ckey AND job = 'Living'", ("$ckey", ckey)) as long?);
}
