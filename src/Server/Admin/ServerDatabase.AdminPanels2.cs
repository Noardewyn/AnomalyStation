using System.Globalization;
using System.Linq;
using System.Net;
using Microsoft.Data.Sqlite;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Admin;

// The second half of the admin panels' tables (D76): tg's polls (poll_question, poll_option, poll_vote, poll_textreply), the sticky bans and
// their matches, the ipintel cache and whitelist, and the achievement metadata, with the queries of poll_management.dm, poll.dm,
// lobby_menu.dm, stickyban.dm, the stickyban subsystem, ipintel.dm, achievements.dm and its admin panel, with tg's columns, conditions and
// order (rules 13: the host runs them in place of SSdbcore's). Every value reaches SQL as a parameter, tg's `IN (...)` too. A query that
// fails (a value the schema refuses, a closed file) answers as tg's failed warn_execute: null or false.
public sealed partial class ServerDatabase
{
    private static readonly string[] PollTypes = { "OPTION", "TEXT", "NUMVAL", "MULTICHOICE", "IRV" };
    private static readonly string[] PollIntervals = { "SECOND", "MINUTE", "HOUR", "DAY", "WEEK", "MONTH", "YEAR" };
    private static readonly string[] TimeFormats = { "yyyy-M-d H:mm:ss", "yyyy-M-d H:mm", "yyyy-M-d" };

    /// <summary>The longest question, subtitle or option of a poll (tg's <c>varchar(255)</c>).</summary>
    public const int PollTextLimit = 255;

    /// <summary>The longest text reply (tg's <c>varchar(2048)</c>).</summary>
    public const int PollReplyLimit = 2048;

    /// <summary>The longest admin rank a vote records (the combined name of an admin's ranks).</summary>
    public const int AdminRankLimit = 255;

    /// <summary>The most vote rows one request writes.</summary>
    public const int PollVotesLimit = 1000;

    // DEVIATION(DV1065, DV1066): tg keeps addresses as INET_ATON numbers, which have no IPv6; the port keeps the address as text, so an IPv6
    // client is matched and cached like an IPv4 one. The text is the address in its canonical form (an IPv4-mapped one as IPv4), null for
    // text that is not an address.
    public static string NormalizeAddress(string address)
    {
        if (address is not { Length: > 0 and <= 64 } || !(address.Contains(':') || address.Count(c => c == '.') == 3) || !IPAddress.TryParse(address, out IPAddress ip))
            return null;
        return (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();
    }

    // a DATETIME's text as the database holds it, null when it is not one
    private static string ParseTime(string text)
        => text is { Length: > 0 and <= 32 } && DateTime.TryParseExact(text.Trim(), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time) ? Time(time) : null;

    private static string NullIfEmpty(string text) => string.IsNullOrEmpty(text) ? null : text;

    // ---- polls: poll_management.dm ----

    /// <inheritdoc/>
    public List<PollQuestionRow> LoadPolls()
        => Failed(() =>
        {
            var rows = new List<PollQuestionRow>();
            using SqliteCommand c = Command("""
                SELECT id, polltype, starttime, endtime, question, subtitle, adminonly, multiplechoiceoptions, dontshow, allow_revoting,
                    CASE WHEN polltype = 'TEXT' THEN (SELECT COUNT(ckey) FROM poll_textreply AS t WHERE t.pollid = q.id AND deleted = 0)
                        ELSE (SELECT COUNT(DISTINCT ckey) FROM poll_vote AS v WHERE v.pollid = q.id AND deleted = 0) END,
                    IFNULL((SELECT byond_key FROM player AS p WHERE p.ckey = q.createdby_ckey), createdby_ckey),
                    CASE WHEN starttime > $now THEN 1 ELSE 0 END
                FROM poll_question AS q WHERE $now < endtime AND deleted = 0 ORDER BY id
                """, ("$now", Now()));
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new PollQuestionRow(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5),
                    r.GetInt64(6) != 0, r.IsDBNull(7) ? null : r.GetInt64(7), r.GetInt64(8) != 0, r.GetInt64(9) != 0, r.GetInt64(10), r.GetString(11), r.GetInt64(12) != 0));
            return rows;
        });

    /// <inheritdoc/>
    public List<PollOptionRow> LoadPollOptions(IReadOnlyList<long> pollIds)
        => pollIds == null || pollIds.Count == 0 ? new List<PollOptionRow>() : Failed(() =>
        {
            // DEVIATION(DV1064): deleted options are not loaded again (tg's query has no deleted condition, so a reload brings them back)
            var rows = new List<PollOptionRow>();
            string[] names = pollIds.Select((_, i) => "$p" + i.ToString(CultureInfo.InvariantCulture)).ToArray();
            using SqliteCommand c = Command($"""
                SELECT id, text, minval, maxval, descmin, descmid, descmax, default_percentage_calc, pollid
                FROM poll_option WHERE deleted = 0 AND pollid IN ({string.Join(", ", names)}) ORDER BY id
                """, names.Select((n, i) => (n, (object)pollIds[i])).ToArray());
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new PollOptionRow(r.GetInt64(0), r.GetInt64(8), r.GetString(1), r.IsDBNull(2) ? null : r.GetInt64(2), r.IsDBNull(3) ? null : r.GetInt64(3),
                    r.IsDBNull(4) ? null : r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), r.IsDBNull(6) ? null : r.GetString(6), r.GetInt64(7) != 0));
            return rows;
        });

    // the end of a poll: NOW() + INTERVAL duration unit, or the text of a time
    private string PollEnd(string duration, string interval)
    {
        if (interval == null || Array.IndexOf(PollIntervals, interval) < 0)
            return ParseTime(duration);
        if (!double.TryParse(duration, NumberStyles.Float, CultureInfo.InvariantCulture, out double amount) || double.IsNaN(amount) || Math.Abs(amount) > 1e6)
            return null;
        long n = (long)Math.Round(amount, MidpointRounding.AwayFromZero);
        DateTime now = _now();
        try
        {
            return Time(interval switch
            {
                "SECOND" => now.AddSeconds(n),
                "MINUTE" => now.AddMinutes(n),
                "HOUR" => now.AddHours(n),
                "DAY" => now.AddDays(n),
                "WEEK" => now.AddDays(7 * n),
                "MONTH" => now.AddMonths((int)n),
                _ => now.AddYears((int)n),
            });
        }
        catch (ArgumentOutOfRangeException)
        {
            return null; // a time the calendar does not have
        }
    }

    /// <inheritdoc/>
    public long? SavePoll(PollSave p)
    {
        string end = PollEnd(p.Duration, p.Interval);
        string start = p.Start == null ? null : ParseTime(p.Start);
        if (end == null || p.Start != null && start == null || Array.IndexOf(PollTypes, p.Type) < 0 || string.IsNullOrEmpty(p.Question) || p.Question.Length > PollTextLimit
            || p.Subtitle is { Length: > PollTextLimit } || p.AdminCkey is not { Length: > 0 and <= Limits.MaxNameChars }
            || p.OptionsAllowed is < int.MinValue or > int.MaxValue)
            return null;
        return Failed<long?>(() =>
        {
            (string, object)[] values =
            {
                ("$type", p.Type), ("$now", Now()), ("$start", start), ("$end", end), ("$question", p.Question), ("$subtitle", NullIfEmpty(p.Subtitle)),
                ("$admin_only", p.AdminOnly ? 1 : 0), ("$options", p.OptionsAllowed), ("$ckey", p.AdminCkey), ("$ip", NormalizeAddress(p.AdminIp) ?? ""),
                ("$dont_show", p.DontShow ? 1 : 0), ("$revoting", p.AllowRevoting ? 1 : 0), ("$id", p.Id),
            };
            if (p.Id is long id)
            {
                int rows = Execute("""
                    UPDATE poll_question SET starttime = IFNULL($start, starttime), endtime = $end, question = $question, subtitle = $subtitle, adminonly = $admin_only,
                        multiplechoiceoptions = $options, dontshow = $dont_show, allow_revoting = $revoting
                    WHERE id = $id
                    """, values);
                return rows == 1 ? id : null;
            }
            return (long)Scalar("""
                INSERT INTO poll_question (polltype, created_datetime, starttime, endtime, question, subtitle, adminonly, multiplechoiceoptions, createdby_ckey, createdby_ip, dontshow, allow_revoting)
                VALUES ($type, $now, IFNULL($start, $now), $end, $question, $subtitle, $admin_only, $options, $ckey, $ip, $dont_show, $revoting);
                SELECT last_insert_rowid();
                """, values);
        });
    }

    /// <inheritdoc/>
    public PollTimesRow PollTimes(long pollId)
        => Failed<PollTimesRow>(() =>
        {
            using SqliteCommand c = Command("SELECT starttime, endtime, CASE WHEN starttime > $now THEN 1 ELSE 0 END FROM poll_question WHERE id = $id", ("$now", Now()), ("$id", pollId));
            using SqliteDataReader r = c.ExecuteReader();
            return r.Read() ? new PollTimesRow(r.GetString(0), r.GetString(1), r.GetInt64(2) != 0) : null;
        });

    /// <inheritdoc/>
    public bool ClearPollVotes(long pollId, bool text)
        => Failed(() => Execute(text ? "UPDATE poll_textreply SET deleted = 1 WHERE pollid = $id" : "UPDATE poll_vote SET deleted = 1 WHERE pollid = $id", ("$id", pollId)) >= 0);

    /// <inheritdoc/>
    public bool DeletePoll(long pollId)
        => Failed(() =>
        {
            // tg's set_poll_deleted procedure (SQL/tgstation_schema.sql:659)
            using SqliteTransaction tx = _connection.BeginTransaction();
            foreach (string table in new[] { "poll_question", "poll_option", "poll_vote", "poll_textreply" })
                Execute($"UPDATE {table} SET deleted = 1 WHERE {(table == "poll_question" ? "id" : "pollid")} = $id", ("$id", pollId));
            tx.Commit();
            return true;
        });

    /// <inheritdoc/>
    public long? SavePollOption(PollOptionSave o)
    {
        if (string.IsNullOrEmpty(o.Text) || o.Text.Length > PollTextLimit || o.DescMin is { Length: > 32 } || o.DescMid is { Length: > 32 } || o.DescMax is { Length: > 32 }
            || o.Min is < int.MinValue or > int.MaxValue || o.Max is < int.MinValue or > int.MaxValue)
            return null;
        return Failed<long?>(() =>
        {
            (string, object)[] values =
            {
                ("$poll", o.PollId), ("$text", o.Text), ("$default", o.DefaultPercentageCalc ? 1 : 0), ("$min", o.Min), ("$max", o.Max),
                ("$descmin", NullIfEmpty(o.DescMin)), ("$descmid", NullIfEmpty(o.DescMid)), ("$descmax", NullIfEmpty(o.DescMax)), ("$id", o.Id),
            };
            if (o.Id is long id)
            {
                int rows = Execute(o.Rating
                    ? "UPDATE poll_option SET text = $text, default_percentage_calc = $default, minval = $min, maxval = $max, descmin = $descmin, descmid = $descmid, descmax = $descmax WHERE id = $id"
                    : "UPDATE poll_option SET text = $text, default_percentage_calc = $default WHERE id = $id", values);
                return rows == 1 ? id : null;
            }
            return (long)Scalar(o.Rating
                ? "INSERT INTO poll_option (pollid, text, default_percentage_calc, minval, maxval, descmin, descmid, descmax) VALUES ($poll, $text, $default, $min, $max, $descmin, $descmid, $descmax); SELECT last_insert_rowid();"
                : "INSERT INTO poll_option (pollid, text, default_percentage_calc) VALUES ($poll, $text, $default); SELECT last_insert_rowid();", values);
        });
    }

    /// <inheritdoc/>
    public bool DeletePollOption(long optionId)
        => Failed(() =>
        {
            // DEVIATION(DV1064): the option is marked deleted whether or not it has votes (tg's INNER JOIN updates nothing for an option nobody voted for)
            using SqliteTransaction tx = _connection.BeginTransaction();
            Execute("UPDATE poll_option SET deleted = 1 WHERE id = $id", ("$id", optionId));
            Execute("UPDATE poll_vote SET deleted = 1 WHERE optionid = $id", ("$id", optionId));
            tx.Commit();
            return true;
        });

    // ---- polls: poll.dm ----

    /// <inheritdoc/>
    public List<PollVoteRow> PollVotes(long pollId, string ckey)
        => Failed(() =>
        {
            var rows = new List<PollVoteRow>();
            using SqliteCommand c = Command("SELECT id, optionid, rating FROM poll_vote WHERE pollid = $poll AND ckey = $ckey AND deleted = 0 ORDER BY id", ("$poll", pollId), ("$ckey", ckey));
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new PollVoteRow(r.GetInt64(0), r.GetInt64(1), r.IsDBNull(2) ? null : r.GetInt64(2)));
            return rows;
        });

    /// <inheritdoc/>
    public string PollTextReply(long pollId, string ckey)
        => Failed<string>(() => Scalar("SELECT replytext FROM poll_textreply WHERE pollid = $poll AND ckey = $ckey AND deleted = 0 ORDER BY id LIMIT 1", ("$poll", pollId), ("$ckey", ckey)) as string);

    /// <inheritdoc/>
    public PollVoteState ValidatePollVote(long pollId, string ckey, bool text)
        => Failed<PollVoteState>(() =>
        {
            string table = text ? "poll_textreply" : "poll_vote";
            using SqliteCommand c = Command($"""
                SELECT (SELECT id FROM {table} WHERE ckey = $ckey AND pollid = $poll AND deleted = 0 LIMIT 1)
                FROM poll_question
                WHERE $now BETWEEN starttime AND endtime AND deleted = 0 AND id = $poll
                """, ("$ckey", ckey), ("$poll", pollId), ("$now", Now()));
            using SqliteDataReader r = c.ExecuteReader();
            return !r.Read() ? new PollVoteState(false, null) : new PollVoteState(true, r.IsDBNull(0) ? null : r.GetInt64(0));
        });

    /// <inheritdoc/>
    public bool SavePollVotes(IReadOnlyList<PollVoteSave> votes)
    {
        if (votes == null || votes.Count > PollVotesLimit || votes.Any(v => v.Ckey is not { Length: > 0 and <= Limits.MaxNameChars } || v.AdminRank is not { Length: > 0 and <= AdminRankLimit }))
            return false;
        return Failed(() =>
        {
            using SqliteTransaction tx = _connection.BeginTransaction();
            foreach (PollVoteSave v in votes)
            {
                (string, object)[] values =
                {
                    ("$now", Now()), ("$poll", v.PollId), ("$option", v.OptionId), ("$ckey", v.Ckey), ("$ip", NormalizeAddress(v.Ip) ?? ""), ("$rank", v.AdminRank), ("$rating", v.Rating), ("$id", v.Id),
                };
                // the id of the player's own vote of this poll updates it; any other starts a new row
                if (v.Id != null && Execute("""
                    UPDATE poll_vote SET datetime = $now, optionid = $option, ip = $ip, adminrank = $rank, rating = $rating
                    WHERE id = $id AND pollid = $poll AND ckey = $ckey
                    """, values) == 1)
                    continue;
                Execute("INSERT INTO poll_vote (datetime, pollid, optionid, ckey, ip, adminrank, rating) VALUES ($now, $poll, $option, $ckey, $ip, $rank, $rating)", values);
            }
            tx.Commit();
            return true;
        });
    }

    /// <inheritdoc/>
    public bool SavePollReply(long? replyId, long pollId, string ckey, string ip, string text, string adminRank)
    {
        if (string.IsNullOrEmpty(text) || text.Length > PollReplyLimit || ckey is not { Length: > 0 and <= Limits.MaxNameChars } || adminRank is not { Length: > 0 and <= AdminRankLimit })
            return false;
        return Failed(() =>
        {
            (string, object)[] values = { ("$now", Now()), ("$poll", pollId), ("$ckey", ckey), ("$ip", NormalizeAddress(ip) ?? ""), ("$text", text), ("$rank", adminRank), ("$id", replyId) };
            if (replyId != null && Execute("UPDATE poll_textreply SET datetime = $now, ip = $ip, replytext = $text, adminrank = $rank WHERE id = $id AND pollid = $poll AND ckey = $ckey", values) == 1)
                return true;
            return Execute("INSERT INTO poll_textreply (datetime, pollid, ckey, ip, replytext, adminrank) VALUES ($now, $poll, $ckey, $ip, $text, $rank)", values) == 1;
        });
    }

    /// <inheritdoc/>
    public bool DeletePlayerPollVotes(long pollId, string ckey)
        => Failed(() => Execute("UPDATE poll_vote SET deleted = 1 WHERE pollid = $poll AND ckey = $ckey", ("$poll", pollId), ("$ckey", ckey)) >= 0);

    /// <inheritdoc/>
    public bool? HasNewPoll(string ckey, bool admin)
        => Failed<bool?>(() => Scalar("""
            SELECT id FROM poll_question
            WHERE (adminonly = 0 OR $isadmin = 1)
            AND $now BETWEEN starttime AND endtime
            AND deleted = 0
            AND id NOT IN (SELECT pollid FROM poll_vote WHERE ckey = $ckey AND deleted = 0)
            AND id NOT IN (SELECT pollid FROM poll_textreply WHERE ckey = $ckey AND deleted = 0)
            LIMIT 1
            """, ("$isadmin", admin ? 1 : 0), ("$now", Now()), ("$ckey", ckey)) != null);

    // ---- sticky bans ----

    private List<T> Rows<T>(string sql, Func<SqliteDataReader, T> row, params (string, object)[] args)
        => Failed(() =>
        {
            var rows = new List<T>();
            using SqliteCommand c = Command(sql, args);
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(row(r));
            return rows;
        });

    /// <inheritdoc/>
    public StickyBanTables LoadStickyBans()
    {
        List<StickyBanRow> bans = Rows("SELECT ckey, reason, banning_admin, datetime FROM stickyban ORDER BY ckey", r => new StickyBanRow(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3)));
        if (bans == null)
            return null;
        return new StickyBanTables(bans,
            Rows("SELECT stickyban, matched_ckey, first_matched, last_matched, exempt FROM stickyban_matched_ckey ORDER BY first_matched, matched_ckey",
                r => new StickyMatchedCkeyRow(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt64(4) != 0)),
            Rows("SELECT stickyban, matched_cid, first_matched, last_matched FROM stickyban_matched_cid ORDER BY first_matched, matched_cid",
                r => new StickyMatchedRow(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3))),
            Rows("SELECT stickyban, matched_ip, first_matched, last_matched FROM stickyban_matched_ip ORDER BY first_matched, matched_ip",
                r => new StickyMatchedRow(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3))));
    }

    /// <inheritdoc/>
    public bool AddStickyBan(string ckey, string reason, string admin)
        => ckey is { Length: > 0 and <= Limits.MaxNameChars } && reason is { Length: > 0 and <= MessageTextLimit } && admin is { Length: > 0 and <= Limits.MaxNameChars }
            && Failed(() => Execute("INSERT INTO stickyban (ckey, reason, banning_admin, datetime) VALUES ($ckey, $reason, $admin, $now)", ("$ckey", ckey), ("$reason", reason), ("$admin", admin), ("$now", Now())) == 1);

    /// <inheritdoc/>
    public bool RemoveStickyBan(string ckey)
        => Failed(() =>
        {
            using SqliteTransaction tx = _connection.BeginTransaction();
            Execute("DELETE FROM stickyban WHERE ckey = $ckey", ("$ckey", ckey));
            foreach (string table in new[] { "stickyban_matched_ckey", "stickyban_matched_cid", "stickyban_matched_ip" })
                Execute($"DELETE FROM {table} WHERE stickyban = $ckey", ("$ckey", ckey));
            tx.Commit();
            return true;
        });

    /// <inheritdoc/>
    public bool RemoveStickyAlt(string ckey, string alt)
        => Failed(() => Execute("DELETE FROM stickyban_matched_ckey WHERE stickyban = $ckey AND matched_ckey = $alt", ("$ckey", ckey), ("$alt", alt)) >= 0);

    /// <inheritdoc/>
    public bool EditStickyReason(string ckey, string reason)
        => reason is { Length: > 0 and <= MessageTextLimit } && Failed(() => Execute("UPDATE stickyban SET reason = $reason WHERE ckey = $ckey", ("$reason", reason), ("$ckey", ckey)) >= 0);

    /// <inheritdoc/>
    public bool SetStickyExempt(string ckey, string alt, bool exempt)
        => Failed(() => Execute("UPDATE stickyban_matched_ckey SET exempt = $exempt WHERE stickyban = $ckey AND matched_ckey = $alt", ("$exempt", exempt ? 1 : 0), ("$ckey", ckey), ("$alt", alt)) >= 0);

    /// <summary>
    /// BYOND's sticky ban engine, which tg leaves to the engine (IsBanned.dm:206 asks it through <c>..()</c>), for the login check: the first sticky
    /// ban that holds the key (its own key, or a caught key that is not exempt) or the address (an address a caught key came from), unless the key is
    /// exempt from it. The host asks the database itself, not through the seam: a replay never makes the connection.
    /// </summary>
    public StickyBanRow StickyBanMatching(string ckey, string address, IEnumerable<string> skip = null)
    {
        string ip = NormalizeAddress(address);
        // the bans on timeout are left out, so the next ban that matches the key or the address applies (IsBanned.dm:148-150)
        string[] skipped = skip?.ToArray() ?? Array.Empty<string>();
        string[] names = skipped.Select((_, i) => "$s" + i.ToString(CultureInfo.InvariantCulture)).ToArray();
        return Failed<StickyBanRow>(() =>
        {
            using SqliteCommand c = Command($"""
                SELECT b.ckey, b.reason, b.banning_admin, b.datetime FROM stickyban AS b
                WHERE (b.ckey = $ckey
                    OR EXISTS (SELECT 1 FROM stickyban_matched_ckey AS m WHERE m.stickyban = b.ckey AND m.matched_ckey = $ckey AND m.exempt = 0)
                    OR ($ip IS NOT NULL AND EXISTS (SELECT 1 FROM stickyban_matched_ip AS i WHERE i.stickyban = b.ckey AND i.matched_ip = $ip)))
                AND NOT EXISTS (SELECT 1 FROM stickyban_matched_ckey AS w WHERE w.stickyban = b.ckey AND w.matched_ckey = $ckey AND w.exempt = 1 AND w.matched_ckey <> b.ckey)
                {(names.Length == 0 ? "" : $"AND b.ckey NOT IN ({string.Join(", ", names)})")}
                ORDER BY b.ckey LIMIT 1
                """, names.Select((n, i) => (n, (object)skipped[i])).Append(("$ckey", ckey)).Append(("$ip", ip)).ToArray());
            using SqliteDataReader r = c.ExecuteReader();
            return r.Read() ? new StickyBanRow(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3)) : null;
        });
    }

    /// <summary>Whether a sticky ban already holds a key as one of its caught keys (what tg's cache read at the round's start).</summary>
    public bool StickyBanHolds(string ban, string ckey)
        => Failed(() => Scalar("SELECT 1 FROM stickyban_matched_ckey WHERE stickyban = $ban AND matched_ckey = $ckey AND exempt = 0", ("$ban", ban), ("$ckey", ckey)) != null);

    /// <summary>The key and the address a sticky ban caught (IsBanned.dm:236): new rows, or the time of the last match for known ones; an exempt key stays exempt.</summary>
    public void RecordStickyMatch(string ban, string ckey, string address)
    {
        Failed(() =>
        {
            string now = Now();
            Execute("""
                INSERT INTO stickyban_matched_ckey (matched_ckey, stickyban, first_matched, last_matched) VALUES ($ckey, $ban, $now, $now)
                ON CONFLICT (stickyban, matched_ckey) DO UPDATE SET last_matched = $now
                """, ("$ckey", ckey), ("$ban", ban), ("$now", now));
            if (NormalizeAddress(address) is string ip)
                Execute("""
                    INSERT INTO stickyban_matched_ip (matched_ip, stickyban, first_matched, last_matched) VALUES ($ip, $ban, $now, $now)
                    ON CONFLICT (stickyban, matched_ip) DO UPDATE SET last_matched = $now
                    """, ("$ip", ip), ("$ban", ban), ("$now", now));
            return true;
        });
    }

    // ---- ipintel.dm ----

    /// <inheritdoc/>
    public bool? IpIntelWhitelisted(string ckey)
        => Failed<bool?>(() => Scalar("SELECT ckey FROM ipintel_whitelist WHERE ckey = $ckey", ("$ckey", ckey)) != null);

    /// <inheritdoc/>
    public bool IpIntelWhitelist(string ckey, string adminCkey)
        => ckey is { Length: > 0 and <= Limits.MaxNameChars } && adminCkey is { Length: > 0 and <= Limits.MaxNameChars }
            && Failed(() => Execute("INSERT INTO ipintel_whitelist (ckey, admin_ckey) VALUES ($ckey, $admin)", ("$ckey", ckey), ("$admin", adminCkey)) == 1);

    /// <inheritdoc/>
    public bool IpIntelRevoke(string ckey)
        => Failed(() => Execute("DELETE FROM ipintel_whitelist WHERE ckey = $ckey", ("$ckey", ckey)) >= 0);

    /// <inheritdoc/>
    public IpIntelRow IpIntelCached(string address, double cacheDays)
    {
        if (NormalizeAddress(address) is not string ip)
            return null;
        string newer = cacheDays > 1 && cacheDays < 36500 ? Time(_now().AddDays(-cacheDays)) : null;
        return Failed<IpIntelRow>(() =>
        {
            using SqliteCommand c = Command("SELECT intel, date FROM ipintel WHERE ip = $ip AND ($newer IS NULL OR date > $newer)", ("$ip", ip), ("$newer", newer));
            using SqliteDataReader r = c.ExecuteReader();
            return r.Read() ? new IpIntelRow(r.GetDouble(0), r.GetString(1)) : null;
        });
    }

    /// <inheritdoc/>
    public bool AddIpIntel(string address, double result)
        => NormalizeAddress(address) is string ip && !double.IsNaN(result) && !double.IsInfinity(result)
            // DEVIATION(DV1066): an address that was cached before is refreshed (tg's INSERT fails on the old row's key)
            && Failed(() => Execute("INSERT INTO ipintel (ip, intel, date) VALUES ($ip, $intel, $now) ON CONFLICT (ip) DO UPDATE SET intel = $intel, date = $now", ("$ip", ip), ("$intel", result), ("$now", Now())) == 1);

    // ---- achievements ----

    /// <inheritdoc/>
    public Dictionary<string, long> AchievementVersions()
        => Failed(() =>
        {
            var rows = new Dictionary<string, long>();
            using SqliteCommand c = Command("SELECT achievement_key, achievement_version FROM achievement_metadata");
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows[r.GetString(0)] = r.GetInt64(1);
            return rows;
        });

    /// <inheritdoc/>
    public bool SaveAchievementMetadata(IReadOnlyList<AchievementMetadataRow> rows)
        => Failed(() =>
        {
            using SqliteTransaction tx = _connection.BeginTransaction();
            foreach (AchievementMetadataRow row in rows)
            {
                if (row.Key is not { Length: > 0 and <= 32 } || row.Name is { Length: > 64 } || row.Description is { Length: > 512 } || row.Type is not ("achievement" or "score" or "award" or null))
                    continue;
                Execute("""
                    INSERT INTO achievement_metadata (achievement_key, achievement_version, achievement_type, achievement_name, achievement_description)
                    VALUES ($key, $version, $type, $name, $description)
                    ON CONFLICT (achievement_key) DO UPDATE SET achievement_version = $version, achievement_type = $type, achievement_name = $name, achievement_description = $description
                    """, ("$key", row.Key), ("$version", row.Version), ("$type", row.Type), ("$name", row.Name), ("$description", row.Description));
            }
            tx.Commit();
            return true;
        });

    /// <inheritdoc/>
    public bool SetAchievementVersion(string key, long version)
        => Failed(() => Execute("UPDATE achievement_metadata SET achievement_version = $version WHERE achievement_key = $key", ("$version", version), ("$key", key)) >= 0);

    /// <inheritdoc/>
    public bool DeleteAchievement(string key)
        => Failed(() =>
        {
            using SqliteTransaction tx = _connection.BeginTransaction();
            Execute("DELETE FROM achievement_metadata WHERE achievement_key = $key", ("$key", key));
            Execute("DELETE FROM achievements WHERE achievement_key = $key", ("$key", key));
            tx.Commit();
            return true;
        });

    /// <inheritdoc/>
    public Dictionary<string, long?> AchievementValues(string ckey)
        => Failed(() =>
        {
            var rows = new Dictionary<string, long?>();
            using SqliteCommand c = Command("SELECT achievement_key, value FROM achievements WHERE ckey = $ckey", ("$ckey", ckey));
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows[r.GetString(0)] = r.IsDBNull(1) ? null : r.GetInt64(1);
            return rows;
        });

    /// <inheritdoc/>
    public bool SaveAchievements(IReadOnlyList<AchievementRow> rows)
        => Failed(() =>
        {
            using SqliteTransaction tx = _connection.BeginTransaction();
            foreach (AchievementRow row in rows)
            {
                if (row.Ckey is not { Length: > 0 and <= 32 } || row.Key is not { Length: > 0 and <= 32 })
                    continue;
                Execute("""
                    INSERT INTO achievements (ckey, achievement_key, value, last_updated) VALUES ($ckey, $key, $value, $now)
                    ON CONFLICT (ckey, achievement_key) DO UPDATE SET value = $value, last_updated = $now
                    """, ("$ckey", row.Ckey), ("$key", row.Key), ("$value", row.Value), ("$now", Now()));
            }
            tx.Commit();
            return true;
        });

    /// <inheritdoc/>
    public List<AchievementCount> AchievementTimesAchieved()
        => Counts("""
            SELECT a.achievement_key, COUNT(a.achievement_key) AS count FROM achievements a
            JOIN achievement_metadata m ON a.achievement_key = m.achievement_key AND m.achievement_type = 'achievement'
            GROUP BY a.achievement_key ORDER BY count DESC
            """);

    /// <inheritdoc/>
    public List<AchievementCount> AchievementHighScores(string key)
        => Counts("SELECT ckey, value FROM achievements WHERE achievement_key = $key ORDER BY value DESC LIMIT 50", ("$key", key));

    // tg's join reads achievement_type = 'Achievement', which MySQL's collation matches case-blind; the rows hold 'achievement'
    /// <inheritdoc/>
    public List<AchievementCount> AchievementUnlockLeaders()
        => Counts("""
            SELECT a.ckey, COUNT(a.ckey) AS c FROM achievements AS a
            JOIN achievement_metadata m ON a.achievement_key = m.achievement_key AND m.achievement_type = 'achievement'
            GROUP BY a.ckey ORDER BY c DESC LIMIT 50
            """);

    /// <inheritdoc/>
    public long? AchievementUnlockCount(string ckey)
        => Failed<long?>(() => (long)Scalar("""
            SELECT COUNT(m.achievement_key) FROM achievements AS a
            JOIN achievement_metadata m ON a.achievement_key = m.achievement_key AND m.achievement_type = 'achievement' WHERE a.ckey = $ckey
            """, ("$ckey", ckey)));

    // the progress scores' tables; a table name is never taken from elsewhere
    private static bool IsProgressTable(string table) => table is "fish_progress" or "pda_themes_progress";

    /// <inheritdoc/>
    public List<string> AchievementProgress(string table, string ckey)
        => !IsProgressTable(table) ? null : Failed(() =>
        {
            var entries = new List<string>();
            using SqliteCommand c = Command($"SELECT progress_entry FROM {table} WHERE ckey = $ckey", ("$ckey", ckey));
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                entries.Add(r.GetString(0));
            return entries;
        });

    /// <inheritdoc/>
    public bool SaveAchievementProgress(string table, IReadOnlyList<(string Ckey, string Entry)> rows)
        => IsProgressTable(table) && Failed(() =>
        {
            using SqliteTransaction tx = _connection.BeginTransaction();
            foreach ((string ckey, string entry) in rows)
            {
                if (ckey is not { Length: > 0 and <= 32 } || entry is not { Length: > 0 and <= 32 })
                    continue;
                Execute($"INSERT INTO {table} (ckey, progress_entry, datetime) VALUES ($ckey, $entry, $now) ON CONFLICT (ckey, progress_entry) DO NOTHING",
                    ("$ckey", ckey), ("$entry", entry), ("$now", Now()));
            }
            tx.Commit();
            return true;
        });

    // ---- tutorials ----

    /// <inheritdoc/>
    public List<(string Ckey, string Key)> TutorialCompletions(IReadOnlyList<string> ckeys)
        => Failed(() =>
        {
            var rows = new List<(string Ckey, string Key)>();
            if (ckeys == null || ckeys.Count == 0)
                return rows;
            var parameters = new (string, object)[ckeys.Count];
            for (int i = 0; i < ckeys.Count; i++)
                parameters[i] = ("$ckey" + (i + 1).ToString(CultureInfo.InvariantCulture), ckeys[i]);
            string options = string.Join(", ", parameters.Select(p => p.Item1));
            using SqliteCommand c = Command($"SELECT ckey, tutorial_key FROM tutorial_completions WHERE ckey IN ({options})", parameters);
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add((r.GetString(0), r.GetString(1)));
            return rows;
        });

    /// <inheritdoc/>
    public bool SaveTutorialCompletion(string ckey, string key)
        => ckey is { Length: > 0 and <= 32 } && key is { Length: > 0 and <= 64 } && Failed(() =>
        {
            Execute("INSERT INTO tutorial_completions (ckey, tutorial_key) VALUES ($ckey, $key) ON CONFLICT (ckey, tutorial_key) DO NOTHING",
                ("$ckey", ckey), ("$key", key));
            return true;
        });

    /// <inheritdoc/>
    public string PlayerJoinDate(string ckey)
        => Failed(() => Scalar("SELECT firstseen FROM player WHERE ckey = $ckey", ("$ckey", ckey)) as string);

    private List<AchievementCount> Counts(string sql, params (string, object)[] parameters)
        => Failed(() =>
        {
            var rows = new List<AchievementCount>();
            using SqliteCommand c = Command(sql, parameters);
            using SqliteDataReader r = c.ExecuteReader();
            while (r.Read())
                rows.Add(new AchievementCount(r.GetString(0), r.IsDBNull(1) ? 0 : r.GetInt64(1)));
            return rows;
        });
}
