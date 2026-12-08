using Anomaly.Core.Kernel;

namespace Anomaly.Core.Tg;

// A host seam, not tg code: tg's admin panels (the notes, memos and watchlist of sql_message_system.dm, known_alts.dm, the player
// ticket history, the playtime tracking of job_exp.dm and the ticket log of the blackbox) read and write tg's MySQL tables through
// SSdbcore's queries, which are not translated (rules 13). The server's SQLite database (D76) holds the same tables with tg's names and
// columns and answers each of tg's queries through this seam, with tg's columns, conditions, ordering and limits. A world without one (the
// Core tests) is tg without a database: SSdbcore cannot connect, and every caller takes its own no-database path. A query that fails
// returns null (tg's failed warn_execute). Times are the database's text (tg's DATETIME as 'YYYY-MM-DD HH:MM:SS').

/// <summary>
/// A row of tg's <c>messages</c> table as the queries of sql_message_system.dm read it. A key is the player's <c>byond_key</c> when the player
/// table knows the ckey, the ckey otherwise (tg's <c>IFNULL((SELECT byond_key ...), ckey)</c>); a query leaves the columns it does not
/// select empty.
/// </summary>
public sealed record AdminMessageRow(long Id, string Type, string TargetKey, string TargetCkey, string AdminKey, string Text, string Timestamp,
    string Server, string EditorKey, string ExpireTimestamp, string Severity, long? Playtime, string RoundId, bool Secret, long Age);

/// <summary>The values of tg's <c>INSERT INTO messages</c> (sql_message_system.dm:93).</summary>
public sealed record AdminMessageNew(string Type, string TargetCkey, string AdminCkey, string Text, string Timestamp, string Server, string RoundId,
    bool Secret, string Expiry, string Severity);

/// <summary>A row of tg's <c>known_alts</c> table.</summary>
public sealed record KnownAltRow(long Id, string Ckey1, string Ckey2, string AdminCkey);

/// <summary>A row of tg's <c>ticket</c> table as the ticket history reads it.</summary>
public sealed record TicketLogRow(string Action, string Message, string Timestamp, string Recipient, string Sender);

/// <summary>The answer of set_db_player_flags's query: the flags of the player's row, null when the player has none.</summary>
public sealed record PlayerFlagsRow(long? Flags);

/// <summary>A key with messages (browse_messages' index): its ckey and its key, null for a ckey the player table does not know.</summary>
public sealed record MessageKeyRow(string Ckey, string Key);

/// <summary>A ticket of the history lookup: the round it was made in and its number in that round.</summary>
public sealed record TicketRef(string RoundId, long Ticket);

/// <summary>The kind of a message search by key (browse_messages' index).</summary>
public enum MessageKeySearch
{
    /// <summary>Every key (<c>^.</c>).</summary>
    All,

    /// <summary>The keys that begin with something that is not a letter (<c>^[^[:alpha:]]</c>).</summary>
    NonAlpha,

    /// <summary>The keys that begin with a given text (<c>^text</c>).</summary>
    Prefix,
}

/// <summary>tg's admin panel tables in a host's database.</summary>
public interface IAdminSql
{
    // ---- sql_message_system.dm ----

    /// <summary>create_message's lookup (:12): whether the player table has the ckey.</summary>
    bool? PlayerKnown(string ckey);

    /// <summary>
    /// The expiry check of create_message (:56) and edit_message_expiry (:216): <c>STR_TO_DATE(text, '%Y-%c-%d %T')</c> when it is later than
    /// now, as the database's text; null when it does not parse or is not later than now.
    /// </summary>
    string LaterTime(string text);

    /// <summary>The INSERT of create_message (:93); the new row's id, null when it fails.</summary>
    long? CreateMessage(AdminMessageNew message);

    /// <summary>The lookups of delete_message, edit_message, edit_message_expiry, edit_message_severity and toggle_message_secrecy (:117, :143...): the message when it is not deleted.</summary>
    AdminMessageRow FindAdminMessage(long id);

    /// <summary>delete_message's UPDATE (:126).</summary>
    bool DeleteMessage(long id, string deletedCkey);

    /// <summary>edit_message's UPDATE (:171): the text, the last editor and the edit log's new entry.</summary>
    bool EditMessageText(long id, string text, string editorCkey, string editText);

    /// <summary>edit_message_expiry's UPDATE (:243): the new expiry (null: none), the last editor and the edit log's new entry.</summary>
    bool EditMessageExpiry(long id, string expiry, string editorCkey, string editText);

    /// <summary>edit_message_severity's UPDATE (:288).</summary>
    bool EditMessageSeverity(long id, string severity, string editorCkey, string editText);

    /// <summary>toggle_message_secrecy's UPDATE (:326): the secret flag flips.</summary>
    bool ToggleMessageSecret(long id, string editorCkey, string editText);

    /// <summary>The Topic's <c>messageedits</c> query: the edit log of a message (null when there is none).</summary>
    string MessageEdits(long id);

    /// <summary>browse_messages' list of one type (:401), a memo or watchlist page: in the database's order.</summary>
    List<AdminMessageRow> MessagesOfType(string type);

    /// <summary>browse_messages' list of a key (:446): not memos, not deleted, not expired, newest first; the age is in days.</summary>
    List<AdminMessageRow> MessagesOfKey(string ckey);

    /// <summary>browse_messages' key lookup (:529): the player's key, null when the ckey is not in the player table.</summary>
    string PlayerKey(string ckey);

    /// <summary>browse_messages' index (:564): the keys with messages (not memos, deleted or expired) matching the search, by ckey; the key is null for a ckey the player table does not know.</summary>
    List<MessageKeyRow> MessageKeys(MessageKeySearch search, string text);

    /// <summary>get_message_output's query (:633).</summary>
    List<AdminMessageRow> MessageOutput(string type, string targetCkey, bool showSecret, string afterTimestamp);

    /// <summary>client/Topic's <c>messageread</c> UPDATE (client_procs.dm:113): the player's own message becomes 'message sent'.</summary>
    bool MarkMessageRead(long id, string targetCkey);

    /// <summary>client/New's lastseen query (client_procs.dm:529): when the key connected before this connection.</summary>
    string LastSeen(string ckey);

    // ---- known_alts.dm ----

    /// <summary>The list of the panel (:134): newest first.</summary>
    List<KnownAltRow> KnownAlts();

    /// <summary>The check of the Add action (:35), either way round.</summary>
    bool? KnownAltExists(string ckey1, string ckey2);

    /// <summary>The Add action's INSERT (:52).</summary>
    bool AddKnownAlt(string ckey1, string ckey2, string adminCkey);

    /// <summary>The Delete action's lookup (:85).</summary>
    KnownAltRow FindKnownAlt(long id);

    /// <summary>The Delete action's DELETE (:112).</summary>
    bool DeleteKnownAlt(long id);

    /// <summary>The check after an alt is added (:78): whether an active server ban holds the ckey; null when the query fails.</summary>
    bool? IsServerBanned(string ckey);

    // ---- the ticket log (blackbox.dm:295) and its history (player_ticket_history.dm) ----

    /// <summary>LogAhelp's INSERT, stamped with the database's time.</summary>
    bool LogTicket(long ticket, string action, string message, string recipient, string sender, string roundId, bool urgent);

    /// <summary>cache_history_for_ckey's lookup (:41): the (round, ticket) pairs of the key's last tickets before the current round, newest first.</summary>
    List<TicketRef> TicketLookup(string ckey, string currentRound, int maxEntries);

    /// <summary>cache_history_for_ckey's per ticket query (:82): the ticket's entries, newest first.</summary>
    List<TicketLogRow> TicketLog(string roundId, long ticket);

    // ---- job_exp.dm: the playtime ----

    /// <summary>set_exp_from_db's query (:96): the key's minutes per job. Recorded for a replay (the playtime gates jobs).</summary>
    Dictionary<string, long> RoleTimes(string ckey);

    /// <summary>update_exp_db's MassInsert (:80): each row's minutes are added to the key's job (ON DUPLICATE KEY UPDATE).</summary>
    bool AddRoleTimes(IReadOnlyList<(string Ckey, string Job, long Minutes)> rows);

    /// <summary>set_db_player_flags's query (:134): the player's flags row; null when the query fails, its flags null when there is no row of the player. Recorded for a replay.</summary>
    PlayerFlagsRow PlayerFlags(string ckey);

    /// <summary>update_flag_db's UPDATE (:117).</summary>
    bool SetPlayerFlags(string ckey, long flags);

    /// <summary>The living playtime that create_message stores with a note (:94): the key's minutes of the Living role.</summary>
    long? LivingMinutes(string ckey);
}

/// <summary>The world's admin SQL database (none by default).</summary>
public static class AdminSqlSeam
{
    /// <summary>Installs the world's database (the host, before the boot; null removes it).</summary>
    public static void Install(World world, IAdminSql database)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.GetExtension(static _ => new Holder()).Database = database;
    }

    /// <summary>The current world's admin SQL database, or null.</summary>
    public static IAdminSql Current => World.CurrentOrNull?.GetExtension(static _ => new Holder()).Database;

    private sealed class Holder
    {
        internal IAdminSql Database;
    }
}
