using System.IO;
using System.Text.RegularExpressions;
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
/// The admin side of speech through the real server: the say window's Admin channel and the say keys (:d dsay, a ghost's :j for
/// its body) reach the admins; a muted player cannot talk in OOC; a proposed station name reaches the admins with its REJECT
/// link, which stops the name; an admin's VV impediment; the admins are told when an admin logs out during the round.
/// </summary>
public sealed class AdminSpeechGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminspeech-" + Guid.NewGuid().ToString("N"));

    public AdminSpeechGameplayTests()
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

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, params string[] parts)
        => chat.Any(t => t.Html != null && parts.All(part => t.Html.Contains(part, StringComparison.Ordinal)));

    private static void Say(RealHeadlessWorld w, RealHeadlessWorld.Player p, string channel, string text)
    {
        p.Session.Say(new SayOut(SayTypes.Entry, channel, text, false));
        w.Run(Second);
    }

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.LastOrDefault(v => v.Interface == @interface);

    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.NotNull(window);
        Assert.True(p.Session.UiAct(window.Window, "submit", UiValue.ObjectOf(("entry", entry))));
        w.Run(Second / 2);
    }

    private static RealHeadlessWorld.Player JoinFrom(RealHeadlessWorld w, string name, string address)
    {
        LoopbackClientTransport transport = w.Network.CreateClient();
        transport.Address = address;
        var client = new GameClient(transport, "127.0.0.1", w.Server.Port, name, default);
        Assert.Equal(FeedPhase.Playing, w.Connect(client));
        return w.Adopt(name, client);
    }

    private static string Href(List<ServerText> chat, string part)
    {
        foreach (ServerText t in chat.AsEnumerable().Reverse())
        {
            Match m = Regex.Match(t.Html ?? "", "href='(byond://[^']*" + Regex.Escape(part) + "[^']*)'", RegexOptions.IgnoreCase);
            if (m.Success)
                return m.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal);
        }
        return null;
    }

    [Fact]
    public void An_admin_talks_in_asay_and_dsay_from_the_say_window_and_the_say_keys()
    {
        using var w = new RealHeadlessWorld(config: Config(19260));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> modChat = Listen(mod);
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);

        // the say window's Admin channel is asay: every admin reads it, a player does not
        Say(w, boss, SayChannels.Admin, "window line");
        Assert.True(Heard(modChat, "ADMIN:", "window line"));
        Assert.False(Heard(plebChat, "window line"));

        // :p is not asay in tg: its entertainment channel's key, later in the radio keys, takes the letter (living_say.dm:25, :31)
        Say(w, boss, SayChannels.Say, ":p key line");
        Assert.False(Heard(modChat, "ADMIN:", "key line"));

        // :d is the admins' dead chat
        Say(w, boss, SayChannels.Say, ":d dead line");
        Assert.True(Heard(modChat, "DEAD:", "dead line"));
        Assert.False(Heard(plebChat, "dead line"));

        // an admin's ghost: :d as alive, and :j speaks with the body it left
        boss.Session.DevCommand("admin-verb admin_ghost");
        w.Run(Second);
        Assert.True(In(w, () => GLOB.directory["boss"] is client c && c.mob is mob_dead_observer));
        Say(w, boss, SayChannels.Say, ":d ghost dead");
        Assert.True(Heard(modChat, "DEAD:", "ghost dead"));
        // the player stands by the body to hear it
        Do(w, () =>
        {
            var body = ((client)GLOB.directory["boss"]).mob.mind.current;
            Waiting.NoSleep(w.MobOf(pleb).forceMove(get_step(body, Dm.EAST) ?? get_turf(body)));
        });
        Say(w, boss, SayChannels.Say, ":j hello from the body");
        Assert.True(Heard(plebChat, "ello from the body"));
        Assert.False(Heard(plebChat, ":j"));
    }

    [Fact]
    public void A_muted_player_cannot_talk_in_ooc()
    {
        using var w = new RealHeadlessWorld(config: Config(19261));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> bossChat = Listen(boss);
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);

        Say(w, pleb, SayChannels.Ooc, "before the mute");
        Assert.True(Heard(bossChat, "OOC:", "before the mute"));

        Do(w, () =>
        {
            w.World.usr = w.MobOf(boss);
            cmd_admin_mute(GLOB.directory["pleb"], MUTE_OOC);
        });
        w.Run(Second / 2);
        Assert.True(Heard(plebChat, "You have been muted from OOC"));

        Say(w, pleb, SayChannels.Ooc, "while muted");
        Assert.True(Heard(plebChat, "You cannot use OOC (muted)."));
        Assert.False(Heard(bossChat, "while muted"));

        // the second toggle lifts it
        Do(w, () =>
        {
            w.World.usr = w.MobOf(boss);
            cmd_admin_mute(GLOB.directory["pleb"], MUTE_OOC);
        });
        Say(w, pleb, SayChannels.Ooc, "after the mute");
        Assert.True(Heard(bossChat, "OOC:", "after the mute"));
    }

    [Fact]
    public void A_proposed_station_name_reaches_the_admins_with_its_reject_link()
    {
        using var w = new RealHeadlessWorld(config: Config(19262));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> bossChat = Listen(boss);
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);

        string before = In(w, () => Dm.str(station_name()));
        obj_item_station_charter charter = In(w, () =>
        {
            mob_living pm = w.MobOf(pleb);
            var made = Dm.@new<obj_item_station_charter>(pm.loc);
            made.approval_time = 30; // three seconds
            Waiting.NoSleep(pm.put_in_hands(made));
            Waiting.Detach(made.attack_self(pm));
            return made;
        });
        w.Run(Second / 2);
        Submit(w, pleb, "TextInputModal", UiValue.Of("Bobs Own"));
        Assert.True(Heard(plebChat, "sent to your employers"));

        // the admins read the proposal with the proposer's links and the REJECT link
        Assert.True(Heard(bossChat, "CUSTOM STATION RENAME:", "Bobs Own", "REJECT"));
        string reject = Href(bossChat, "reject_custom_name=");
        Assert.NotNull(reject);
        Assert.True(In(w, () => Dm.truthy(charter.response_timer_id)));

        // the player cannot click it
        pleb.Session.Topic(reject);
        w.Run(Second / 2);
        Assert.True(In(w, () => Dm.truthy(charter.response_timer_id)));

        // the admin's click stops the name: the timer is gone and the admins are told
        Assert.True(boss.Session.Topic(reject));
        w.Run(Second / 2);
        Assert.False(In(w, () => Dm.truthy(charter.response_timer_id)));
        Assert.True(Heard(bossChat, "has rejected the proposed station name"));
        Assert.True(Heard(plebChat, "been rejected"));
        w.Run(5 * Second);
        Assert.Equal(before, In(w, () => Dm.str(station_name())));
    }

    [Fact]
    public void An_admin_impedes_a_mobs_speech_from_its_variables()
    {
        using var w = new RealHeadlessWorld(config: Config(19263));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);

        mob_living plebMob = w.MobOf(pleb);
        Do(w, () =>
        {
            w.World.usr = w.MobOf(boss);
            Waiting.Detach(plebMob.admin_give_speech_impediment(w.MobOf(boss)));
        });
        w.Run(Second / 2);
        Submit(w, boss, "ListInputWindow", UiValue.Of("stutter"));
        Submit(w, boss, "NumberInputModal", UiValue.Of(30));
        Assert.NotNull(In(w, () => plebMob.has_status_effect(typeof(datum_status_effect_speech_stutter))));
    }

    [Fact]
    public void The_admins_are_told_when_an_admin_logs_out_during_the_round()
    {
        using var w = new RealHeadlessWorld(config: Config(19264));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        List<ServerText> bossChat = Listen(boss);
        w.Run(4 * Second);
        Assert.True(In(w, () => Dm.truthy(SSticker.HasRoundStarted())));

        w.Leave(mod);
        w.Run(2 * Second);
        Assert.Contains(bossChat, t => t.Html != null && t.Html.Contains("Admin logout:", StringComparison.Ordinal) && t.Html.Contains("mod", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void An_admin_who_asked_to_deadmin_as_a_silicon_loses_his_rights_in_a_drone()
    {
        using var w = new RealHeadlessWorld(config: Config(19265));
        RealHeadlessWorld.Player boss = JoinFrom(w, "Boss", "10.1.2.3"); // not localhost, which tg never deadmins
        RealHeadlessWorld.Player mod = JoinFrom(w, "Mod", "10.1.2.4");
        w.Run(4 * Second);

        Do(w, () =>
        {
            var bossClient = (client)GLOB.directory["boss"];
            bossClient.prefs.toggles = (int)Dm.num(bossClient.prefs.toggles) | DEADMIN_POSITION_SILICON;
            var drone = Dm.@new<mob_living_basic_drone>(w.MobOf(boss).loc);
            drone.PossessByPlayer(bossClient.key);
            var modClient = (client)GLOB.directory["mod"];
            var other = Dm.@new<mob_living_basic_drone>(w.MobOf(mod).loc);
            other.PossessByPlayer(modClient.key);
        });
        w.Run(Second);
        Assert.Null(In(w, () => ((client)GLOB.directory["boss"]).holder));
        // without the preference (or the server's flag) an admin keeps his rights
        Assert.NotNull(In(w, () => ((client)GLOB.directory["mod"]).holder));
    }
}
