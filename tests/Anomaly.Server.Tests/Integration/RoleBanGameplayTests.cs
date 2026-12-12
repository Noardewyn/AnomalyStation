using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's role bans through the real server: is_banned_from reads a connected player's ban cache, built from the server database's
/// ban table when the client connects, and asks the database for a key without a client; a ban that does not apply to admins
/// leaves an admin out. A role banned player cannot talk in OOC, and his custom say emote is dropped. An admin who passed a
/// server ban reads why in his chat when he connects (tg's messages kept for a key until its client connects).
/// </summary>
public sealed class RoleBanGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-roleban-" + Guid.NewGuid().ToString("N"));

    public RoleBanGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config(ulong seed) => new()
    {
        Seed = seed, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"),
    };

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static List<ServerText> Listen(GameClient c)
    {
        var chat = new List<ServerText>();
        c.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, params string[] parts)
        => chat.Any(t => t.Html != null && parts.All(part => t.Html.Contains(part, StringComparison.Ordinal)));

    private static void Ban(RealHeadlessWorld w, string role, string ckey, bool appliesToAdmins = false, long? minutes = null)
        => w.Host.Database.CreateBan(role, ckey, null, minutes, appliesToAdmins, "testing", "boss", null, ckey, "boss", null);

    [Fact]
    public void A_role_banned_player_cannot_talk_in_ooc_and_loses_his_custom_say_emote()
    {
        using var w = new RealHeadlessWorld(config: Config(19266));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> bossChat = Listen(boss.Client);
        // the bans are in the database before the players connect: their clients' ban caches are built from it
        Ban(w, "OOC", "pleb");
        Ban(w, "Emote", "pleb");
        Ban(w, "OOC", "mod");                          // not for admins: the moderator is left out
        Ban(w, "Emote", "mod", appliesToAdmins: true);
        Ban(w, "Cyborg", "absent");                     // a key without a client: the database answers
        Ban(w, "AI", "absent", minutes: 0);             // expired already
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        List<ServerText> plebChat = Listen(pleb.Client);
        w.Run(4 * Second);

        In(w, () =>
        {
            Assert.True(Dm.truthy(is_banned_from("Pleb", "OOC")));
            Assert.True(Dm.truthy(is_banned_from("pleb", Dm.list("Chaplain", "Emote"))));
            Assert.False(Dm.truthy(is_banned_from("pleb", "Chaplain")));
            Assert.False(Dm.truthy(is_banned_from("mod", "OOC")));
            Assert.True(Dm.truthy(is_banned_from("mod", "Emote")));
            Assert.False(Dm.truthy(is_banned_from("boss", "OOC")));
            Assert.True(Dm.truthy(is_banned_from("Absent", Dm.list("AI", "Cyborg"))));
            Assert.False(Dm.truthy(is_banned_from("absent", "AI")));
            // the cache of a connected client is what is read: a ban made after the build waits for the next one
            Ban(w, "Chaplain", "pleb");
            Assert.False(Dm.truthy(is_banned_from("pleb", "Chaplain")));
            Assert.True(Dm.truthy(build_ban_cache(GLOB.directory["pleb"] as client) is DmList));
            Assert.True(Dm.truthy(is_banned_from("pleb", "Chaplain")));
            // the subsystem's batch builds the caches of the clients that have none, with the admins' rule
            var plebClient = (client)GLOB.directory["pleb"];
            var modClient = (client)GLOB.directory["mod"];
            plebClient.ban_cache = null;
            modClient.ban_cache = null;
            SSban_cache.generate_queries();
            Assert.Equal(new[] { "Chaplain", "Emote", "OOC" }, Dm.each<string>(plebClient.ban_cache).Order(StringComparer.Ordinal).ToArray());
            Assert.Equal(new[] { "Emote" }, Dm.each<string>(modClient.ban_cache).ToArray());
            Assert.Equal(0f, plebClient.ban_cache_start);
            return 0;
        });

        pleb.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Ooc, "banned words", false));
        w.Run(Second);
        Assert.True(Heard(plebChat, "You have been banned from OOC."));
        Assert.False(Heard(bossChat, "banned words"));

        mod.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Ooc, "admin words", false));
        w.Run(Second);
        Assert.True(Heard(bossChat, "OOC:", "admin words"));

        // the custom say emote ("emote*message") of an Emote banned mob: the message alone is spoken
        In(w, () =>
        {
            DmList mods = Dm.list();
            Assert.Equal("hello", w.MobOf(pleb).check_for_custom_say_emote("waves*hello", mods));
            Assert.Null(mods[MODE_CUSTOM_SAY_EMOTE]);
            DmList bossMods = Dm.list();
            Assert.Equal("hello", w.MobOf(boss).check_for_custom_say_emote("waves*hello", bossMods));
            Assert.Equal("waves", bossMods[MODE_CUSTOM_SAY_EMOTE]);
            return 0;
        });
    }

    [Fact]
    public void An_admin_who_passed_a_server_ban_reads_why_when_he_connects()
    {
        using var w = new RealHeadlessWorld(config: Config(19267));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> bossChat = Listen(boss.Client);
        Ban(w, "Server", "mod");
        In(w, () =>
        {
            // a message kept for a key: its ckey, nothing for an empty one
            addclientmessage("Pleb", "kept for the player");
            addclientmessage(null, "lost");
            addclientmessage("pleb", null);
            Assert.Equal(1f, Dm.length(GLOB.clientmessages));
            return 0;
        });

        var modClient = new GameClient(w.Network.CreateClient(), "127.0.0.1", w.Server.Port, "Mod", default);
        List<ServerText> modChat = Listen(modClient);
        Assert.Equal(FeedPhase.Playing, w.Connect(modClient));
        w.Adopt("Mod", modClient);
        var plebClient = new GameClient(w.Network.CreateClient(), "127.0.0.1", w.Server.Port, "Pleb", default);
        List<ServerText> plebChat = Listen(plebClient);
        Assert.Equal(FeedPhase.Playing, w.Connect(plebClient));
        w.Adopt("Pleb", plebClient);
        w.Run(2 * Second);

        Assert.True(Heard(bossChat, "has been allowed to bypass a matching non-admin ban on mod"));
        Assert.True(Heard(modChat, "Admin mod has been allowed to bypass a matching non-admin ban on"));
        Assert.True(Heard(plebChat, "kept for the player"));
        Assert.Equal(0f, In(w, () => Dm.length(GLOB.clientmessages)));
    }
}
