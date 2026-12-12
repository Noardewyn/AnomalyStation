using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Anomaly.Server.Admin;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server;

// M10 slice I (D275, multiplayer.md 13): the host's admin tools. The server's database (ServerDatabase) answers tg's SQL procs,
// which are not translated (rules 13): the round id (RoundDatabaseSeam), the keys and their tokens, tg's world/IsBanned at
// connection, create_ban, unban, create_message and delete_message, with tg's texts,
// logs and message_admins. The admins are tg's (load_admins from config/admins.txt and config/admin_ranks.txt, the client's holder);
// a player's console command needs the right of tg's matching verb (check_rights_for), unless DEV_COMMANDS or CLIENT_CONSOLE open it
// to everyone. A replay has no database: its round id is the recorded one, and its admin commands do their world part only.
public sealed partial class ServerHost
{
    private ServerDatabase _db;
    private string _adminsText, _adminRanksText;

    /// <summary>The server's database (null in a replay).</summary>
    public ServerDatabase Database => _db;

    private void OpenAdmin()
    {
        // tg's admin files are world input (the admins' datums roll the world's RNG); this first read is the text a later read falls back to
        _adminsText = ReadConfigText("admins.txt");
        _adminRanksText = ReadConfigText("admin_ranks.txt");
        if (!_replay)
            _db = new ServerDatabase(_config.DatabasePath, _config.Port);
    }

    private string ReadConfigText(string name)
    {
        string path = Path.Combine(_config.ConfigFolder, name);
        return File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal) : null;
    }

    private void InstallAdmin(World world, DmWorldState state)
    {
        if (_adminsText != null)
            state.Files.WriteText("config/admins.txt", _adminsText);
        if (_adminRanksText != null)
            state.Files.WriteText("config/admin_ranks.txt", _adminRanksText);
        state.Files = new AdminTextFiles(this, world, state.Files);
        RoundDatabaseSeam.Install(world, new RoundRows(this));
        LibraryArchiveSeam.Install(world, new LibraryRows(this));
        AdminSqlSeam.Install(world, new AdminSqlRows(this));
    }

    // tg's load_admins reads the two admin files from disk on every call (the boot, Reload Admins), so an edit is seen without a restart. Once the
    // world is running the read is world input, so it is recorded as the database's answers are (the boot's is the host's cached first read, as
    // before); the text read becomes the cache, so the next round's boot has it. A file that is gone or unreadable leaves the text the world had,
    // so a broken edit cannot strip every admin.
    private sealed class AdminTextFiles(ServerHost host, World world, IDmFileSystem inner) : IDmFileSystem
    {
        private string Fresh(string path)
        {
            if (world.Tick == 0)
                return null;
            string name = path.Replace('\\', '/') switch { "config/admins.txt" => "admins.txt", "config/admin_ranks.txt" => "admin_ranks.txt", _ => null };
            string text = name == null ? null : host.Recorded(() => host.ReadConfigText(name));
            if (text != null && name == "admins.txt")
                host._adminsText = text;
            else if (text != null)
                host._adminRanksText = text;
            return text;
        }

        public bool Exists(string path) => inner.Exists(path);

        public string ReadText(string path)
        {
            if (Fresh(path) is not { } text)
                return inner.ReadText(path);
            inner.WriteText(path, text);
            return text;
        }

        public void WriteText(string path, string text) => inner.WriteText(path, text);

        public void AppendText(string path, string text) => inner.AppendText(path, text);

        public bool Delete(string path) => inner.Delete(path);

        public bool Copy(string source, string destination) => inner.Copy(source, destination);

        public IReadOnlyList<string> List(string path) => inner.List(path);

        public byte[] ReadBytes(string path) => inner.ReadBytes(path);

        public void WriteBytes(string path, byte[] bytes) => inner.WriteBytes(path, bytes);

        public float? OggSeconds(string path) => inner.OggSeconds(path);
    }

    private int _archiveReplayed; // the next recorded archive answer a replay gives

    // The library's archive (D76): the database's library tables. Its answers are world input (the random shelves, the consoles'
    // pages, a printed book), so each one goes into the replay log, and a replay, which has no database, gives the recorded ones
    // back in order; a replay's writes change nothing and answer as recorded.
    private T Answer<T>(Func<ServerDatabase, T> query) => Recorded(() => query(_db));

    // The answer of anything outside the world that the world reads (the database's, an HTTP request's): live, it is recorded; in a replay,
    // which has none, the recorded one is given back
    private T Recorded<T>(Func<T> query)
    {
        if (_db == null)
        {
            IReadOnlyList<string> recorded = _replayLog?.ArchiveAnswers;
            if (recorded == null || _archiveReplayed >= recorded.Count)
                return default;
            return System.Text.Json.JsonSerializer.Deserialize<T>(recorded[_archiveReplayed++]);
        }
        T answer = query();
        Log.AddArchiveAnswer(System.Text.Json.JsonSerializer.Serialize(answer));
        return answer;
    }

    /// <summary>
    /// The HTTP the host's own requests go through (the VPN lookup of ipintel.dm, made before the login): null is the host's own, a test fakes
    /// it so that no test reaches the network. The world's blocking request is answered with that lookup's result, which is world input, so it
    /// is recorded like the database's.
    /// </summary>
    public IHttpRequests HttpRequests { get; set; }

    private sealed class HostHttp(ServerHost host, IHttpRequests own) : IHttpRequests
    {
        private IHttpRequests Inner => host.HttpRequests ?? own;

        public void FireAndForget(string method, string url, string body, string headers)
        {
            if (host._db != null) // a replay sends nothing
                Inner.FireAndForget(method, url, body, headers);
        }

        public string RequestBlocking(string method, string url, string body, string headers, string options)
            => host.Recorded(() => host.IpIntelAnswer(url));
    }

    private sealed class LibraryRows(ServerHost host) : ILibraryArchive
    {
        private T Answer<T>(Func<ServerDatabase, T> query) => host.Answer(query);

        public List<LibraryBookRow> RandomBooks(string category, int limit) => Answer(db => db.RandomBooks(category, limit));

        public long? Count(LibrarySearch search) => Answer(db => db.Count(search));

        public List<LibraryBookRow> Search(LibrarySearch search, int skip, int take) => Answer(db => db.Search(search, skip, take));

        public bool Upload(string author, string title, string content, string category, string ckey, string roundId)
            => Answer(db => db.Upload(author, title, content, category, ckey, roundId));

        public List<LibraryBookRow> Find(string id, bool withDeleted) => Answer(db => db.Find(id, withDeleted));

        public List<LibraryActionRow> History(string id) => Answer(db => db.History(id));

        public bool SetDeleted(string id, bool deleted) => Answer(db => db.SetDeleted(id, deleted));

        public bool LogAction(string book, string reason, string ckey, string action, string ipAddress)
            => Answer(db => db.LogAction(book, reason, ckey, action, ipAddress));
    }

    // The round rows of the database; a replay's round id is the recorded run's first (CommandLog.RoundId).
    private sealed class RoundRows(ServerHost host) : IRoundDatabase
    {
        public string InitializeRound()
        {
            string id = host._db != null ? host._db.InitializeRound() : host._replayLog?.RoundId;
            host.Log.RoundId ??= id;
            return id;
        }

        public void SetRoundStart(string roundId) => host._db?.SetRoundStart(roundId);

        public void SetRoundEnd(string roundId, string modeResult, string stationName) => host._db?.SetRoundEnd(roundId, modeResult, stationName);
    }

    // The admin panels' tables (D76). What they answer decides what the world does (a page's windows and datums, the playtime that gates a
    // job, the notes shown at a login), so each answer is world input as the library's: recorded in the replay log and given back to a
    // replay, which has no database; a replay's writes change nothing and answer as recorded.
    private sealed class AdminSqlRows(ServerHost host) : IAdminSql
    {
        private T A<T>(Func<ServerDatabase, T> query) => host.Answer(query);

        public bool? PlayerKnown(string ckey) => A(db => db.PlayerKnown(ckey));

        public string LaterTime(string text) => A(db => db.LaterTime(text));

        public long? CreateMessage(AdminMessageNew message) => A(db => db.CreateMessage(message));

        public AdminMessageRow FindAdminMessage(long id) => A(db => db.FindAdminMessage(id));

        public bool DeleteMessage(long id, string deletedCkey) => A(db => db.DeleteMessage(id, deletedCkey));

        public bool EditMessageText(long id, string text, string editorCkey, string editText) => A(db => db.EditMessageText(id, text, editorCkey, editText));

        public bool EditMessageExpiry(long id, string expiry, string editorCkey, string editText) => A(db => db.EditMessageExpiry(id, expiry, editorCkey, editText));

        public bool EditMessageSeverity(long id, string severity, string editorCkey, string editText) => A(db => db.EditMessageSeverity(id, severity, editorCkey, editText));

        public bool ToggleMessageSecret(long id, string editorCkey, string editText) => A(db => db.ToggleMessageSecret(id, editorCkey, editText));

        public string MessageEdits(long id) => A(db => db.MessageEdits(id));

        public List<AdminMessageRow> MessagesOfType(string type) => A(db => db.MessagesOfType(type));

        public List<AdminMessageRow> MessagesOfKey(string ckey) => A(db => db.MessagesOfKey(ckey));

        public string PlayerKey(string ckey) => A(db => db.PlayerKey(ckey));

        public List<MessageKeyRow> MessageKeys(MessageKeySearch search, string text) => A(db => db.MessageKeys(search, text));

        public List<AdminMessageRow> MessageOutput(string type, string targetCkey, bool showSecret, string afterTimestamp)
            => A(db => db.MessageOutput(type, targetCkey, showSecret, afterTimestamp));

        public bool MarkMessageRead(long id, string targetCkey) => A(db => db.MarkMessageRead(id, targetCkey));

        // The key's last connection before the one being made: the player's row already holds this one (the connection updated it).
        // DEVIATION(DV1063): a key's first connection has no row before it, and tg then shows no notes; here it is given every note
        // made for the key before it came (an admin can note a key that was never seen), as the server always has
        public string LastSeen(string ckey)
            => A(db => host._connecting is { } connecting && connecting.Ckey == ckey ? connecting.LastSeenBefore ?? "" : db.LastSeen(ckey));

        public List<KnownAltRow> KnownAlts() => A(db => db.KnownAlts());

        public bool? KnownAltExists(string ckey1, string ckey2) => A(db => db.KnownAltExists(ckey1, ckey2));

        public bool AddKnownAlt(string ckey1, string ckey2, string adminCkey) => A(db => db.AddKnownAlt(ckey1, ckey2, adminCkey));

        public KnownAltRow FindKnownAlt(long id) => A(db => db.FindKnownAlt(id));

        public bool DeleteKnownAlt(long id) => A(db => db.DeleteKnownAlt(id));

        public bool? IsServerBanned(string ckey) => A(db => db.IsServerBanned(ckey));

        public List<(string Ckey, string Role, bool AppliesToAdmins)> ActiveRoleBans(IReadOnlyList<string> ckeys) => A(db => db.ActiveRoleBans(ckeys));

        public bool? IsBannedFrom(string ckey, IReadOnlyList<string> roles, bool mustApplyToAdmins) => A(db => db.IsBannedFrom(ckey, roles, mustApplyToAdmins));

        public bool LogTicket(long ticket, string action, string message, string recipient, string sender, string roundId, bool urgent)
            => A(db => db.LogTicket(ticket, action, message, recipient, sender, roundId, urgent));

        public List<TicketRef> TicketLookup(string ckey, string currentRound, int maxEntries) => A(db => db.TicketLookup(ckey, currentRound, maxEntries));

        public List<TicketLogRow> TicketLog(string roundId, long ticket) => A(db => db.TicketLog(roundId, ticket));

        public Dictionary<string, long> RoleTimes(string ckey) => A(db => db.RoleTimes(ckey));

        public bool AddRoleTimes(IReadOnlyList<(string Ckey, string Job, long Minutes)> rows) => A(db => db.AddRoleTimes(rows));

        public PlayerFlagsRow PlayerFlags(string ckey) => A(db => db.PlayerFlags(ckey));

        public bool SetPlayerFlags(string ckey, long flags) => A(db => db.SetPlayerFlags(ckey, flags));

        public long? LivingMinutes(string ckey) => A(db => db.LivingMinutes(ckey));

        public List<PollQuestionRow> LoadPolls() => A(db => db.LoadPolls());

        public List<PollOptionRow> LoadPollOptions(IReadOnlyList<long> pollIds) => A(db => db.LoadPollOptions(pollIds));

        public long? SavePoll(PollSave poll) => A(db => db.SavePoll(poll));

        public PollTimesRow PollTimes(long pollId) => A(db => db.PollTimes(pollId));

        public bool ClearPollVotes(long pollId, bool text) => A(db => db.ClearPollVotes(pollId, text));

        public bool DeletePoll(long pollId) => A(db => db.DeletePoll(pollId));

        public long? SavePollOption(PollOptionSave option) => A(db => db.SavePollOption(option));

        public bool DeletePollOption(long optionId) => A(db => db.DeletePollOption(optionId));

        public List<PollVoteRow> PollVotes(long pollId, string ckey) => A(db => db.PollVotes(pollId, ckey));

        public string PollTextReply(long pollId, string ckey) => A(db => db.PollTextReply(pollId, ckey));

        public PollVoteState ValidatePollVote(long pollId, string ckey, bool text) => A(db => db.ValidatePollVote(pollId, ckey, text));

        public bool SavePollVotes(IReadOnlyList<PollVoteSave> votes) => A(db => db.SavePollVotes(votes));

        public bool SavePollReply(long? replyId, long pollId, string ckey, string ip, string text, string adminRank) => A(db => db.SavePollReply(replyId, pollId, ckey, ip, text, adminRank));

        public bool DeletePlayerPollVotes(long pollId, string ckey) => A(db => db.DeletePlayerPollVotes(pollId, ckey));

        public bool? HasNewPoll(string ckey, bool admin) => A(db => db.HasNewPoll(ckey, admin));

        public StickyBanTables LoadStickyBans() => A(db => db.LoadStickyBans());

        public bool AddStickyBan(string ckey, string reason, string admin) => A(db => db.AddStickyBan(ckey, reason, admin));

        public bool RemoveStickyBan(string ckey) => A(db => db.RemoveStickyBan(ckey));

        public bool RemoveStickyAlt(string ckey, string alt) => A(db => db.RemoveStickyAlt(ckey, alt));

        public bool EditStickyReason(string ckey, string reason) => A(db => db.EditStickyReason(ckey, reason));

        public bool SetStickyExempt(string ckey, string alt, bool exempt) => A(db => db.SetStickyExempt(ckey, alt, exempt));

        public bool? IpIntelWhitelisted(string ckey) => A(db => db.IpIntelWhitelisted(ckey));

        public bool IpIntelWhitelist(string ckey, string adminCkey) => A(db => db.IpIntelWhitelist(ckey, adminCkey));

        public bool IpIntelRevoke(string ckey) => A(db => db.IpIntelRevoke(ckey));

        public IpIntelRow IpIntelCached(string address, double cacheDays) => A(db => db.IpIntelCached(address, cacheDays));

        public bool AddIpIntel(string address, double result) => A(db => db.AddIpIntel(address, result));

        public Dictionary<string, long> AchievementVersions() => A(db => db.AchievementVersions());

        public bool SaveAchievementMetadata(IReadOnlyList<AchievementMetadataRow> rows) => A(db => db.SaveAchievementMetadata(rows));

        public bool SetAchievementVersion(string key, long version) => A(db => db.SetAchievementVersion(key, version));

        public bool DeleteAchievement(string key) => A(db => db.DeleteAchievement(key));

        public Dictionary<string, long?> AchievementValues(string ckey) => A(db => db.AchievementValues(ckey));

        public bool SaveAchievements(IReadOnlyList<AchievementRow> rows) => A(db => db.SaveAchievements(rows));

        public List<AchievementCount> AchievementTimesAchieved() => A(db => db.AchievementTimesAchieved());

        public List<AchievementCount> AchievementHighScores(string key) => A(db => db.AchievementHighScores(key));

        public List<AchievementCount> AchievementUnlockLeaders() => A(db => db.AchievementUnlockLeaders());

        public long? AchievementUnlockCount(string ckey) => A(db => db.AchievementUnlockCount(ckey));

        public List<string> AchievementProgress(string table, string ckey) => A(db => db.AchievementProgress(table, ckey));

        public bool SaveAchievementProgress(string table, IReadOnlyList<(string Ckey, string Entry)> rows) => A(db => db.SaveAchievementProgress(table, rows));

        public List<(string Ckey, string Key)> TutorialCompletions(IReadOnlyList<string> ckeys) => A(db => db.TutorialCompletions(ckeys));

        public bool SaveTutorialCompletion(string ckey, string key) => A(db => db.SaveTutorialCompletion(ckey, key));

        public string PlayerJoinDate(string ckey) => A(db => db.PlayerJoinDate(ckey));
    }

    /// <summary>The IP address of a transport end point (<c>ADDRESS:PORT</c>), or null for one that names none (a loopback test client).</summary>
    internal static string AddressOf(string endPoint)
    {
        if (!IPEndPoint.TryParse(endPoint ?? "", out IPEndPoint ep))
            return null;
        IPAddress address = ep.Address.IsIPv4MappedToIPv6 ? ep.Address.MapToIPv4() : ep.Address;
        return address.ToString();
    }

    private string RoundId
    {
        get
        {
            using (World.Enter())
                return GLOB.round_id == null ? null : Dm.text("[]", GLOB.round_id);
        }
    }

    // ---- connection: tg's world/IsBanned (IsBanned.dm:9), its database part ----

    // The refusal text of a server ban that matches the key or the address, or null. An admin passes a ban that does not apply to
    // admins (tg logs it and tells the admins).
    private string BanRefusal(string ckey, string address)
    {
        if (_db == null)
            return null;
        using (World.Enter())
        {
            bool admin = GLOB.admin_datums[ckey] != null || Dm.truthy(GLOB.deadmins[ckey]);
            foreach (ServerDatabase.BanRow i in _db.ActiveBans(ckey, address, "Server"))
            {
                if (admin)
                {
                    if (i.AppliesToAdmins)
                    {
                        string msg = Dm.text("Admin [] is admin banned, and has been disallowed access.", ckey);
                        log_admin(msg);
                        message_admins(msg);
                    }
                    else
                    {
                        string msg = Dm.text("Admin [] has been allowed to bypass a matching non-admin ban on [] []-[].", ckey, ckey_of(i.Key), i.Ip, null);
                        log_admin(msg);
                        message_admins(msg);
                        // tg: IsBanned.dm:105, shown to the admin when the client connects (client_procs.dm:581)
                        addclientmessage(ckey, span_adminnotice(Dm.text("Admin [] has been allowed to bypass a matching non-admin ban on [] []-[].", ckey, i.Key, i.Ip, null)));
                        continue;
                    }
                }
                string expires = "This is a permanent ban.";
                if (i.ExpirationTime != null)
                    expires = Dm.text(" The ban is for [] and expires on [] (server time).", DisplayTimeText((float)((i.DurationMinutes ?? 0) * 600)), i.ExpirationTime);
                string desc = Dm.text("You, or another user of this computer or connection ([]) is banned from playing here.\nThe ban reason is: []\nThis ban (BanID #[]) was applied by [] on [] during round ID [].\n[]",
                    i.Key, i.Reason, i.Id.ToString(CultureInfo.InvariantCulture), i.AdminKey, i.BanTime, i.RoundId, expires);
                log_suspicious_login(Dm.text("Failed Login: [] [] [] - Banned (#[])", ckey, null, address, i.Id.ToString(CultureInfo.InvariantCulture)));
                return desc;
            }
        }
        return null;
    }

    // tg: IsBanned.dm:11-14, :206-262. BYOND's engine matches a connecting key and address with the sticky bans (a ban's own key, the keys it caught
    // and the addresses they came from) unless the key is exempt, and IsBanned then counts the keys a ban caught this round: past the limits the
    // ban is rogue and goes on timeout until the next round. Matches are recorded as the engine adds them (the key and its address). DEVIATION(DV1065):
    // the matched computer id has no counterpart (the port has none, DV194), and no client is connected under the key while it connects, so
    // the rogue check does not wait (tg's sleep) nor count connected users. An admin is let through and not recorded, but the admins a ban
    // matched count toward tg's STICKYBAN_MAX_ADMIN_MATCHES. This runs once the connection is accepted (see OnConnectionRequested), because it writes.
    private const int STICKYBAN_MAX_MATCHES = 15;
    private const int STICKYBAN_MAX_ADMIN_MATCHES = 2;

    private string StickyBanRefusal(string ckey, string address)
    {
        if (_db == null)
            return null;
        using (World.Enter())
        {
            bool admin = GLOB.admin_datums[ckey] != null || Dm.truthy(GLOB.deadmins[ckey]);
            StickyBanState state = StickyBanState.Current;
            //rogue bans in the process of being reverted are skipped: the next ban that matches applies
            StickyBanRow ban = _db.StickyBanMatching(ckey, address, state.TimedOut);
            if (ban == null)
                return null;
            string bannedckey = ban.Ckey;

            bool newmatch = ckey != bannedckey && !_db.StickyBanHolds(bannedckey, ckey);
            if (newmatch)
            {
                if (!state.Matches.TryGetValue(bannedckey, out HashSet<string> newmatches))
                    state.Matches[bannedckey] = newmatches = new HashSet<string>(StringComparer.Ordinal);
                newmatches.Add(ckey);
                if (admin)
                {
                    if (!state.AdminMatches.TryGetValue(bannedckey, out HashSet<string> adminmatches))
                        state.AdminMatches[bannedckey] = adminmatches = new HashSet<string>(StringComparer.Ordinal);
                    adminmatches.Add(ckey);
                }
                // tg counts the pending matches with the new ones, and its two lists are the same list
                if (newmatches.Count + newmatches.Count > STICKYBAN_MAX_MATCHES || state.AdminMatches.TryGetValue(bannedckey, out HashSet<string> admins) && admins.Count > STICKYBAN_MAX_ADMIN_MATCHES)
                {
                    state.TimedOut.Add(bannedckey);
                    log_game(Dm.text("Stickyban on [] detected as rogue, putting it on timeout for the remainder of the round", bannedckey));
                    message_admins(Dm.text("Stickyban on [] detected as rogue, putting it on timeout for the remainder of the round", bannedckey));
                    return null;
                }
            }
            if (admin)
            {
                string msg = Dm.text("The admin [] has been allowed to bypass a matching host/sticky ban on []", ckey, bannedckey);
                log_admin(msg);
                message_admins(span_adminnotice(msg));
                addclientmessage(ckey, span_adminnotice(Dm.text("You have been allowed to bypass a matching host/sticky ban on []", bannedckey)));
                return null;
            }
            _db.RecordStickyMatch(bannedckey, ckey, address);

            string message = Dm.html_decode(ban.Reason);
            string desc = Dm.text("\nReason:(StickyBan) You, or another user of this computer or connection ([]) is banned from playing here. The ban reason is:\n[]\nThis ban was applied by []\nThis is a BanEvasion Detection System ban, if you think this ban is a mistake, please wait EXACTLY 6 seconds, then try again before filing an appeal.\n",
                bannedckey, message, ban.Admin);
            log_suspicious_login(Dm.text("Failed Login: [] [] [] - StickyBanned [] Target Username: [] Placed by []", ckey, null, address, message, bannedckey, ban.Admin));
            return desc;
        }
    }

    private static string ckey_of(string key) => key == null ? null : Dm.ckey(key);

    // ---- rights ----

    /// <summary>The rights a console verb needs from a player (tg's verb that matches it); 0: any admin.</summary>
    internal static int RightsFor(ConsoleVerb verb, string line) => verb switch
    {
        ConsoleVerb.Spawn => R_SPAWN,                                                       // tg: ADMIN_VERB(spawn_atom, R_SPAWN, ...)
        ConsoleVerb.Teleport or ConsoleVerb.List or ConsoleVerb.Kick => R_ADMIN,            // Jump To Coordinate, the player panel, boot2
        ConsoleVerb.Quit => R_SERVER,                                                       // tg's Shutdown Server
        ConsoleVerb.Status or ConsoleVerb.Hash => R_DEBUG,                                  // the debug tools
        ConsoleVerb.Ban or ConsoleVerb.BanIp or ConsoleVerb.Unban or ConsoleVerb.Bans => R_BAN, // the banning and unbanning panels
        ConsoleVerb.Note or ConsoleVerb.Watch or ConsoleVerb.Notes or ConsoleVerb.NoteDelete => R_ADMIN, // the notes of the player panel
        ConsoleVerb.Tickets => R_ADMIN,                                                     // the tickets' Topic (topic.dm: check_rights(R_ADMIN))
        ConsoleVerb.Pm => 0,                                                                // ADMIN_VERB(cmd_admin_pm_panel, R_NONE, ...)
        ConsoleVerb.CheckAntagonists or ConsoleVerb.TraitorPanel or ConsoleVerb.ComboHud => R_ADMIN, // ADMIN_VERB(check_antagonists | show_traitor_panel | combo_hud, R_ADMIN, ...)
        ConsoleVerb.CheckTeams => R_ADMIN,                                                  // the check_teams Topic (topic.dm:1171: check_rights(R_ADMIN))
        ConsoleVerb.SkillPanel => R_ADMIN,                                                  // ADMIN_VERB(show_skill_panel, R_ADMIN, ...)
        ConsoleVerb.DynamicPanel => R_ADMIN,                                                // ADMIN_VERB(dynamic_panel, R_ADMIN, ...)
        ConsoleVerb.DynamicTester => R_DEBUG,                                               // ADMIN_VERB(dynamic_tester, R_DEBUG, ...)
        ConsoleVerb.Secrets => 0,                                                           // ADMIN_VERB(secrets, R_NONE, ...)
        ConsoleVerb.StationTraits => R_FUN,                                                 // ADMIN_VERB(station_traits_panel, R_FUN, ...)
        ConsoleVerb.Circuits => R_ADMIN,                                                    // ADMIN_VERB(view_all_circuits, R_ADMIN, ...)
        ConsoleVerb.LoadCircuit => R_VAREDIT,                                               // ADMIN_VERB(load_circuit, R_VAREDIT, ...)
        ConsoleVerb.Adventures => R_DEBUG,                                                  // ADMIN_VERB(adventure_manager, R_DEBUG, ...)
        ConsoleVerb.FishingCalculator => R_DEBUG,                                           // ADMIN_VERB(fishing_calculator, R_DEBUG, ...)
        ConsoleVerb.AdminVerb => 0,                                                         // the verb's own rights, checked by SSadmin_verbs.dynamic_invoke_verb
        ConsoleVerb.Readmin => 0,                                                           // GAME_VERB_PROC(/client, readmin): no rights; it checks GLOB.deadmins
        ConsoleVerb.Dev => !DevCommandLine.TryParse(line, out DevCommand dev, out _) ? R_DEBUG : dev.Verb switch
        {
            DevVerb.Shuttle => R_ADMIN, // Call Shuttle
            DevVerb.Reboot => R_SERVER, // Reboot World
            DevVerb.EndRound => R_SERVER, // End Round
            DevVerb.ChangeMap => R_SERVER, // Change Map
            DevVerb.RevertMap => R_SERVER, // Revert Map Vote
            DevVerb.ForceNukies => R_SERVER,
            _ => R_DEBUG,               // the debug tools
        },
        _ => 0,
    };

    // Whether a player's client is an admin (tg's client.holder).
    private bool IsAdmin(Session s)
    {
        if (s.Client == null)
            return false;
        using (World.Enter())
            return s.Client.holder != null;
    }

    private const int DevAccessEveryTicks = 10;

    // D322: tells each player whether it may open the dev menu, at the join and when that changes: an admin, or everyone on a server with DEV_COMMANDS on.
    // The commands are checked on their own. A session between rounds has no client yet and waits.
    private void SendDevAccess()
    {
        foreach (Session s in _sessions)
        {
            if (s.Client == null || (s.DevAccessSent != null && World.Tick % DevAccessEveryTicks != 0))
                continue;
            bool allowed = _config.DevCommandsEnabled || IsAdmin(s);
            if (s.DevAccessSent == allowed)
                continue;
            s.DevAccessSent = allowed;
            s.Outbox.Enqueue(new ServerText(DevAccess.Type, allowed ? DevAccess.Allowed : DevAccess.Denied));
        }
    }

    // tg's check_rights for a player's command: true when the player's admin holder has one of the rights; otherwise the player
    // hears tg's refusal.
    private bool CheckRights(Session s, int rights)
    {
        if (HasRights(s, rights))
            return true;
        if (s.Client != null)
            using (World.Enter())
                ReplyTo(s, Dm.text("Error: You do not have sufficient rights to do that. You require one of the following flags:[].", rights2text(rights, " ")));
        return false;
    }

    // tg's check_rights_for without the refusal (a tool that asks over and over, the gas overlay).
    private bool HasRights(Session s, int rights)
    {
        if (s.Client == null)
            return false;
        using (World.Enter())
            return Dm.truthy(check_rights_for(s.Client, rights));
    }

    // ---- the admin's identity in the database and the logs ----

    private string AdminCkey => _consoleRequester?.Ckey ?? ConsoleName; // the console stands in the admin columns by its name

    private string AdminKey => _consoleRequester?.Key ?? ConsoleName;

    private string AdminIp => _consoleRequester?.Address;

    private string ConsoleActorAdmin => _consoleRequester == null ? ConsoleName
        : MobOf(_consoleRequester) is mob m ? Dm.str(key_name_admin(m)) : _consoleRequester.Key;

    private string NoDatabase(string verb)
    {
        Say(verb + ": no database (a replay)");
        return null;
    }

    // ---- bans: tg's create_ban (sql_ban_system.dm:549), unban (:798), notify_all_banned_players (:1079) ----

    private void ApplyBan(in ConsoleCommand command, bool ipOnly)
    {
        string playerKey = null, playerCkey = null, playerIp = null;
        if (ipOnly)
        {
            playerIp = command.Args[0];
        }
        else
        {
            playerKey = command.Args[0];
            playerCkey = Dm.ckey(playerKey);
            ServerDatabase.PlayerRow row = _db?.FindPlayer(playerCkey);
            if (row != null)
            {
                playerKey = row.Key;
                playerIp = row.Ip; // tg's "use the IP of the last connection" (the panel's default)
            }
            else
            {
                Say($"ban: {playerKey}/({playerCkey}) has not been seen before; banning the key alone");
            }
        }
        ConsoleCommand.TryDuration(command.Args[1], out long? duration);
        string reason = command.Rest(2);
        string time_message = duration is long minutes ? minutes.ToString(CultureInfo.InvariantCulture) + " minute" + (minutes > 1 ? "s" : "") : null;
        string roundId = RoundId;
        var clientsOnline = _sessions.Where(x => x.Client != null).ToList();
        string who = string.Join(", ", clientsOnline.Select(x => x.Key));
        string adminwho = string.Join(", ", clientsOnline.Where(IsAdmin).Select(x => x.Key));
        long id = _db?.CreateBan("Server", playerCkey, playerIp, duration, false, reason, AdminCkey, AdminIp, who, adminwho, roundId) ?? 0;

        string target = ban_target_string(playerKey, playerIp);
        string msg = Dm.text("has created a [] server ban for [].", duration == null ? "permanent" : "temporary " + time_message, target);
        log_admin_private(Dm.text("[] [] Reason: []", ConsoleActor, msg, reason));
        message_admins(Dm.text("[] []\nReason: []", ConsoleActorAdmin, msg, reason));
        if (playerCkey != null)
            _db?.CreateMessage("note", playerCkey, AdminCkey, Dm.html_encode(Dm.text("Banned from the server [] - []", duration == null ? "permanently" : "for " + time_message, reason)), false, null, roundId);

        string expiry = duration == null ? "permanent." : Dm.text("temporary, it will be removed in [].", time_message);
        string player_ban_notification = span_boldannounce(Dm.text("You have been banned by [] from the server.\nReason: []</span><br>[]", AdminKey, reason, span_danger(Dm.text("This ban is [] The round ID is [].", expiry, roundId))));
        string other_ban_notification = span_boldannounce(Dm.text("Another player sharing your IP or CID has been banned by [] from the server.\nReason: []</span><br>[]", AdminKey, reason, span_danger(Dm.text("This ban is [] The round ID is [].", expiry, roundId))));
        notify_all_banned_players(playerCkey, playerIp, player_ban_notification, other_ban_notification);
        Say(id != 0 ? $"ban #{id.ToString(CultureInfo.InvariantCulture)}: {target}" : $"ban: {target} (no database: the players were told and disconnected only)");
    }

    // tg: sql_ban_system.dm:1012
    private static string ban_target_string(string player_key, string player_ip)
        => player_key ?? (player_ip ?? "NULL") + "/NULL";

    // tg: sql_ban_system.dm:1079  notify_all_banned_players (kick_banned_players for a server ban; applies_to_admins is FALSE: an admin stays)
    private void notify_all_banned_players(string banned_player_ckey, string banned_player_ip, string banned_player_message, string banned_other_message)
    {
        object appeal_url = config.Get(typeof(datum_config_entry_string_banappeals)) ?? "No ban appeal url set!";
        foreach (Session s in _sessions.ToList())
        {
            if (s.Client == null || s.State == SessionState.Closed)
                continue;
            bool own = banned_player_ckey != null && s.Ckey == banned_player_ckey;
            if (!own && (banned_player_ip == null || s.Address != banned_player_ip))
                continue;
            client C = s.Client;
            to_chat(C, span_boldannounce(Dm.text("[]<br><span class='danger'>To appeal this ban go to []", own ? banned_player_message : banned_other_message, appeal_url)), confidential: Dm.TRUE);
            if (C.holder != null || Dm.truthy(GLOB.deadmins[s.Ckey]))
                continue;
            if (s.CloseReason == DisconnectReason.None)
            {
                s.CloseReason = DisconnectReason.Banned;
                s.CloseText = Dm.text("You have been banned by [] from the server.", AdminKey);
            }
            qdel(C);
        }
    }

    private void ApplyUnban(in ConsoleCommand command)
    {
        if (_db == null) { NoDatabase("unban"); return; }
        long id = long.Parse(command.Args[0].TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture);
        ServerDatabase.BanRow ban = _db.FindBan(id);
        string target = ban == null ? null : ban_target_string(ban.Key, ban.Ip);
        string change_message = Dm.text("[] unbanned [] from Server on [] during round #[]<hr>", AdminKey, target, _db.Now(), RoundId);
        if (ban == null || !_db.Unban(id, AdminCkey, AdminIp, RoundId, change_message))
        {
            Say($"unban: no active ban #{id.ToString(CultureInfo.InvariantCulture)}");
            return;
        }
        log_admin_private(Dm.text("[] has unbanned [] from Server.", ConsoleActor, target));
        message_admins(Dm.text("[] has unbanned [] from Server.", ConsoleActorAdmin, target));
        foreach (Session s in _sessions)
        {
            if (s.Client == null || s.State == SessionState.Closed)
                continue;
            if (ban.Key != null && s.Ckey == Dm.ckey(ban.Key))
                to_chat(s.Client, span_boldannounce(Dm.text("[] has removed a ban from Server for your key.", AdminKey)), confidential: Dm.TRUE);
            else if (ban.Ip != null && s.Address == ban.Ip)
                to_chat(s.Client, span_boldannounce(Dm.text("[] has removed a ban from Server for your IP or CID.", AdminKey)), confidential: Dm.TRUE);
        }
        Say($"unbanned #{id.ToString(CultureInfo.InvariantCulture)}: {target}");
    }

    private void ApplyBans(in ConsoleCommand command)
    {
        if (_db == null) { NoDatabase("bans"); return; }
        string filter = command.Args.Count > 0 ? command.Args[0] : null;
        bool ip = filter != null && IPAddress.TryParse(filter, out _);
        List<ServerDatabase.BanRow> bans = _db.ListBans(filter == null || ip ? null : Dm.ckey(filter), ip ? filter : null);
        foreach (ServerDatabase.BanRow b in bans)
        {
            Say(string.Create(CultureInfo.InvariantCulture,
                $"  #{b.Id} {b.Key ?? "-"} {b.Ip ?? "-"} by {b.AdminKey} on {b.BanTime} (round {b.RoundId ?? "-"}), {(b.ExpirationTime == null ? "permanent" : "until " + b.ExpirationTime)}: {b.Reason}"));
        }
        Say(string.Create(CultureInfo.InvariantCulture, $"bans: {bans.Count} active"));
    }

    // ---- notes: tg's create_message (sql_message_system.dm:1) and delete_message (:111) ----

    private void ApplyNote(in ConsoleCommand command, string type)
    {
        string target_key = command.Args[0];
        string target_ckey = Dm.ckey(target_key);
        bool secret = type == "watchlist entry" || command.Args[1] == "secret";
        string text = command.Rest(type == "note" && command.Args[1] == "secret" ? 2 : 1);
        if (_db == null) { NoDatabase(type); return; }
        if (_db.FindPlayer(target_ckey) is ServerDatabase.PlayerRow row)
            target_key = row.Key;
        else
            Say($"{(type == "note" ? "note" : "watch")}: {target_key}/({target_ckey}) has not been seen before");
        text = Dm.html_encode(text); // stored encoded, as the panels (tgui_input_text) store it and render it unescaped
        long id = _db.CreateMessage(type, target_ckey, AdminCkey, text, secret, type == "note" ? "none" : null, RoundId);
        string pm = Dm.text("[] has created a [][] for []: []", ConsoleActor, secret ? "secret " : "", type, target_key, text);
        string header = Dm.text("[] has created a [][] for []", ConsoleActorAdmin, secret ? "secret " : "", type, Dm.html_encode(target_key));
        log_admin_private(pm);
        message_admins(Dm.text("[]:<br>[]", header, text));
        Say($"{type} #{id.ToString(CultureInfo.InvariantCulture)} for {target_key}");
    }

    private void ApplyNotes(in ConsoleCommand command)
    {
        if (_db == null) { NoDatabase("notes"); return; }
        List<ServerDatabase.MessageRow> rows = _db.MessagesOf(Dm.ckey(command.Args[0]));
        foreach (ServerDatabase.MessageRow m in rows)
            Say(string.Create(CultureInfo.InvariantCulture, $"  #{m.Id} {m.Type}{(m.Secret ? " (secret)" : "")} by {m.AdminKey} on {m.Timestamp}: {Dm.html_decode(m.Text)}"));
        Say(string.Create(CultureInfo.InvariantCulture, $"notes: {rows.Count} for {command.Args[0]}"));
    }

    private void ApplyNoteDelete(in ConsoleCommand command)
    {
        if (_db == null) { NoDatabase("note-delete"); return; }
        long id = long.Parse(command.Args[0].TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture);
        ServerDatabase.MessageRow message = _db.FindMessage(id);
        if (message == null || !_db.DeleteMessage(id, AdminCkey))
        {
            Say($"note-delete: no note #{id.ToString(CultureInfo.InvariantCulture)}");
            return;
        }
        string forOrBy = message.Type is "note" or "message" or "watchlist entry" ? " for" : " made by";
        log_admin_private(Dm.text("[] has deleted a [][] []: []", ConsoleActor, message.Type, forOrBy, message.TargetKey, message.Text));
        message_admins(Dm.text("[] has deleted a [][] []:<br>[]", ConsoleActorAdmin, message.Type, forOrBy, Dm.html_encode(message.TargetKey), message.Text));
        Say($"deleted {message.Type} #{id.ToString(CultureInfo.InvariantCulture)}");
    }
}
