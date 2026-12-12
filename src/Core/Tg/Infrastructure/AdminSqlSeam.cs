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


/// <summary>A running or future poll as load_poll_data's query reads it (poll_management.dm:698): the votes are the players who voted or replied.</summary>
public sealed record PollQuestionRow(long Id, string Type, string Start, string End, string Question, string Subtitle, bool AdminOnly, long? OptionsAllowed,
    bool DontShow, bool AllowRevoting, long Votes, string CreatorKey, bool Future);

/// <summary>A row of tg's <c>poll_option</c> table as load_poll_data's second query reads it (poll_management.dm:708).</summary>
public sealed record PollOptionRow(long Id, long PollId, string Text, long? Min, long? Max, string DescMin, string DescMid, string DescMax, bool DefaultPercentageCalc);

/// <summary>
/// The values of save_poll_data's INSERT ... ON DUPLICATE KEY UPDATE (poll_management.dm:401): <c>Id</c> null inserts, otherwise it updates. The end is
/// <c>NOW() + INTERVAL Duration Interval</c> when <c>Interval</c> names a unit, otherwise <c>Duration</c> is the end's text; a null <c>Start</c> is now.
/// </summary>
public sealed record PollSave(long? Id, string Type, string Start, string Duration, string Interval, string Question, string Subtitle, bool AdminOnly,
    long? OptionsAllowed, string AdminCkey, string AdminIp, bool DontShow, bool AllowRevoting);

/// <summary>The times of a saved poll (poll_management.dm:417).</summary>
public sealed record PollTimesRow(string Start, string End, bool Future);

/// <summary>The values of save_option's INSERT ... ON DUPLICATE KEY UPDATE (poll_management.dm:657); the rating columns are written for a rating poll only.</summary>
public sealed record PollOptionSave(long? Id, long PollId, string Text, bool DefaultPercentageCalc, bool Rating, long? Min, long? Max, string DescMin, string DescMid, string DescMax);

/// <summary>A player's undeleted vote row of a poll (poll.dm:34, :99, :246).</summary>
public sealed record PollVoteRow(long Id, long OptionId, long? Rating);

/// <summary>The answer of vote_on_poll_handler's validation (poll.dm:350): whether the poll is running and the id of the player's vote, null when there is none.</summary>
public sealed record PollVoteState(bool Open, long? VoteId);

/// <summary>A vote row to insert or, with an id, to update (poll.dm:384, :256, :290, :324).</summary>
public sealed record PollVoteSave(long? Id, long PollId, long OptionId, string Ckey, string Ip, string AdminRank, long? Rating);

/// <summary>A row of tg's <c>stickyban</c> table.</summary>
public sealed record StickyBanRow(string Ckey, string Reason, string Admin, string Date);

/// <summary>The four sticky ban tables as Populatedbcache reads them; a table whose query failed is null.</summary>
public sealed record StickyBanTables(List<StickyBanRow> Bans, List<StickyMatchedCkeyRow> Ckeys, List<StickyMatchedRow> Cids, List<StickyMatchedRow> Ips);

/// <summary>A row of tg's <c>stickyban_matched_ckey</c> table.</summary>
public sealed record StickyMatchedCkeyRow(string Ban, string Ckey, string First, string Last, bool Exempt);

/// <summary>A row of tg's <c>stickyban_matched_ip</c> (the address as text) or <c>stickyban_matched_cid</c> table.</summary>
public sealed record StickyMatchedRow(string Ban, string Value, string First, string Last);

/// <summary>An ipintel cache row: the probability and the time it was stored (ipintel.dm:134).</summary>
public sealed record IpIntelRow(double Result, string Date);

/// <summary>A row of tg's <c>achievement_metadata</c> table (achievements.dm:71).</summary>
public sealed record AchievementMetadataRow(string Key, long Version, string Type, string Name, string Description);

/// <summary>A row of tg's <c>achievements</c> table: a player's value of an award (MassInsert's row, achievements.dm:80).</summary>
public sealed record AchievementRow(string Ckey, string Key, long? Value);

/// <summary>A name and a number of the achievements' queries: a player's score (LoadHighScores) or an award's unlock count.</summary>
public sealed record AchievementCount(string Key, long Value);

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

    // ---- sql_ban_system.dm's role bans and SSban_cache ----

    /// <summary>
    /// The ban cache's query: the active bans (not lifted, not expired) of the ckeys, each a ckey, a role and its <c>applies_to_admins</c>
    /// (SSban_cache's batch, ban_cache.dm:41, and build_ban_cache's one-ckey form, sql_ban_system.dm:164); null when it fails.
    /// </summary>
    List<(string Ckey, string Role, bool AppliesToAdmins)> ActiveRoleBans(IReadOnlyList<string> ckeys);

    /// <summary>
    /// is_banned_from's query for a player without a client (sql_ban_system.dm:64): whether an active ban of the ckey holds one of the
    /// roles; with <paramref name="mustApplyToAdmins"/> only a ban that applies to admins counts. Null when it fails.
    /// </summary>
    bool? IsBannedFrom(string ckey, IReadOnlyList<string> roles, bool mustApplyToAdmins);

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

    // ---- poll_management.dm and poll.dm: the polls ----

    /// <summary>load_poll_data's first query (:698): the polls that have not ended and are not deleted.</summary>
    List<PollQuestionRow> LoadPolls();

    /// <summary>load_poll_data's second query (:708): the options of the polls with these ids.</summary>
    List<PollOptionRow> LoadPollOptions(IReadOnlyList<long> pollIds);

    /// <summary>save_poll_data's INSERT (:401); the poll's id, null when it fails.</summary>
    long? SavePoll(PollSave poll);

    /// <summary>The query after the save (:417): the poll's start, end and whether it is in the future; null when it fails or the poll is gone.</summary>
    PollTimesRow PollTimes(long pollId);

    /// <summary>clear_poll_votes' UPDATE (:467): the votes, or the replies of a text poll, are marked deleted.</summary>
    bool ClearPollVotes(long pollId, bool text);

    /// <summary>delete_poll's CALL set_poll_deleted (:358): the poll, its options, votes and replies are marked deleted.</summary>
    bool DeletePoll(long pollId);

    /// <summary>save_option's INSERT (:657); the option's id, null when it fails.</summary>
    long? SavePollOption(PollOptionSave option);

    /// <summary>delete_option's UPDATE (:681): the option and its votes are marked deleted.</summary>
    bool DeletePollOption(long optionId);

    /// <summary>The votes of a player in a poll (the pages of poll.dm and vote_on_poll_rating's lookup), oldest first.</summary>
    List<PollVoteRow> PollVotes(long pollId, string ckey);

    /// <summary>poll_player_text's lookup (:67): the player's reply; null when there is none.</summary>
    string PollTextReply(long pollId, string ckey);

    /// <summary>vote_on_poll_handler's validation (:350); null when the query fails.</summary>
    PollVoteState ValidatePollVote(long pollId, string ckey, bool text);

    /// <summary>The INSERT ... ON DUPLICATE KEY UPDATE of a vote on an option poll (:384) or of a rating or multiple choice or IRV poll's rows (:256).</summary>
    bool SavePollVotes(IReadOnlyList<PollVoteSave> votes);

    /// <summary>vote_on_poll_text's INSERT ... ON DUPLICATE KEY UPDATE (:290).</summary>
    bool SavePollReply(long? replyId, long pollId, string ckey, string ip, string text, string adminRank);

    /// <summary>The UPDATE that deletes all of a player's votes before a multiple choice or IRV ballot is inserted (:324, :371).</summary>
    bool DeletePlayerPollVotes(long pollId, string ckey);

    /// <summary>check_new_polls' query (lobby_menu.dm:280): whether a poll the player may vote on is running and not yet answered.</summary>
    bool? HasNewPoll(string ckey, bool admin);

    // ---- stickyban.dm and the stickyban subsystem ----

    /// <summary>Populatedbcache's four queries (stickyban.dm:50-53): null when the first fails.</summary>
    StickyBanTables LoadStickyBans();

    /// <summary>The Add action's INSERT (stickyban.dm:50).</summary>
    bool AddStickyBan(string ckey, string reason, string admin);

    /// <summary>The Remove action's four DELETEs (stickyban.dm:92).</summary>
    bool RemoveStickyBan(string ckey);

    /// <summary>The Remove Alt action's DELETE.</summary>
    bool RemoveStickyAlt(string ckey, string alt);

    /// <summary>The Edit action's UPDATE.</summary>
    bool EditStickyReason(string ckey, string reason);

    /// <summary>The Exempt and Unexempt actions' UPDATE.</summary>
    bool SetStickyExempt(string ckey, string alt, bool exempt);

    // ---- ipintel.dm ----

    /// <summary>is_whitelisted's query (ipintel.dm:176); null when it fails.</summary>
    bool? IpIntelWhitelisted(string ckey);

    /// <summary>ipintel_allow's INSERT (:204).</summary>
    bool IpIntelWhitelist(string ckey, string adminCkey);

    /// <summary>ipintel_revoke's DELETE (:229).</summary>
    bool IpIntelRevoke(string ckey);

    /// <summary>fetch_cached_ip_intel's query (:133): the cached probability of an address, newer than <paramref name="cacheDays"/> days when that is more than 1; null when there is none.</summary>
    IpIntelRow IpIntelCached(string address, double cacheDays);

    /// <summary>add_intel_to_database's INSERT (:119).</summary>
    bool AddIpIntel(string address, double result);

    // ---- achievements.dm and admin_panel.dm ----

    /// <summary>The key and version of every achievement metadata row (achievements.dm:71, :95); null when the query fails.</summary>
    Dictionary<string, long> AchievementVersions();

    /// <summary>update_metadata's MassInsert ... ON DUPLICATE KEY UPDATE (achievements.dm:86).</summary>
    bool SaveAchievementMetadata(IReadOnlyList<AchievementMetadataRow> rows);

    /// <summary>archive_achievement's UPDATE (admin_panel.dm:64).</summary>
    bool SetAchievementVersion(string key, long version);

    /// <summary>cleanup_outdated_achievement's two DELETEs (admin_panel.dm:53).</summary>
    bool DeleteAchievement(string key);

    /// <summary>Every award value of a player, by achievement key (_achievement_data.dm:37, and get_raw_value's query, _awards.dm:60, read from
    /// it); null when the query fails.</summary>
    Dictionary<string, long?> AchievementValues(string ckey);

    /// <summary>save_achievements_to_db's MassInsert ... ON DUPLICATE KEY UPDATE (achievements.dm:80).</summary>
    bool SaveAchievements(IReadOnlyList<AchievementRow> rows);

    /// <summary>How many players unlocked each achievement, the most first (achievements.dm:44); null when the query fails.</summary>
    List<AchievementCount> AchievementTimesAchieved();

    /// <summary>LoadHighScores's query (_awards.dm:168): the 50 best values of a score, the best first, by ckey; null when it fails.</summary>
    List<AchievementCount> AchievementHighScores(string key);

    /// <summary>The achievements score's high scores (_awards.dm:206): the 50 players with the most achievements unlocked; null when it fails.</summary>
    List<AchievementCount> AchievementUnlockLeaders();

    /// <summary>How many achievements a player has unlocked (_awards.dm:190, :220); null when the query fails.</summary>
    long? AchievementUnlockCount(string ckey);

    /// <summary>A progress score's entries of a player from its table (fish_progress or pda_themes_progress, _awards.dm:316); null when it
    /// fails or the table is not one of them.</summary>
    List<string> AchievementProgress(string table, string ckey);

    /// <summary>insert_entries's MassInsert into a progress score's table (_awards.dm:363); the rows are (ckey, progress_entry).</summary>
    bool SaveAchievementProgress(string table, IReadOnlyList<(string Ckey, string Entry)> rows);

    // ---- tutorials.dm, _tutorial.dm, client_procs.dm ----

    /// <summary>
    /// The tutorials the players have finished (SStutorials' <c>SELECT ckey, tutorial_key FROM tutorial_completions WHERE ckey in (...)</c>,
    /// tutorials.dm:58, and its one-ckey form, :89); null when it fails.
    /// </summary>
    List<(string Ckey, string Key)> TutorialCompletions(IReadOnlyList<string> ckeys);

    /// <summary>log_completion_to_database's INSERT (_tutorial.dm:237); a row already there stays.</summary>
    bool SaveTutorialCompletion(string ckey, string key);

    /// <summary>The player's <c>firstseen</c> (set_client_age_from_db's query, client_procs.dm:747): tg's player_join_date; null for a key never seen.</summary>
    string PlayerJoinDate(string ckey);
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
