using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The achievements through the real server and its database: a player who earns one is told so in green and hears tg's ping, the
/// Check achievements verb opens tg's Achievements window with it unlocked, and the next round (the world's reboot saves the
/// achievements, the new world loads them) still shows it unlocked.
/// </summary>
public class AchievementsGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // the Check achievements verb, run as BYOND runs a client's verb: usr the client's mob
    private static UiWindowState CheckAchievements(RealHeadlessWorld w, RealHeadlessWorld.Player p)
    {
        In(w, () =>
        {
            var c = ClientOf("alice");
            object caller = w.World.usr;
            w.World.usr = c.mob;
            try { Waiting.Detach(c.__gvb_checkachievements(Dm.list())); }
            finally { w.World.usr = caller; }
            return 0;
        });
        w.Run(Second / 2);
        return Assert.Single(p.Session.Replica.UiWindows.Values, v => v.Interface == "Achievements");
    }

    private static void RunUntil(RealHeadlessWorld w, Func<bool> until, int maxTicks, string what)
    {
        for (int i = 0; i < maxTicks && !until(); i++)
            w.Run(1);
        Assert.True(until(), what);
    }

    private static client ClientOf(string ckey) => GLOB?.directory?[ckey] as client; // null while the next world builds

    private static UiValue Award(UiWindowState window, string name) => window.Merged.Arr("achievements").Single(a => a.Str("name") == name);

    [Fact]
    public void An_earned_achievement_is_announced_shown_unlocked_and_kept_for_the_next_round()
    {
        var config = new ServerConfig { Seed = 19006, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, DevCommands = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19006, TimeoutSteps = 4000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var heard = new List<string>();
        var sounds = new List<SoundEvent>();
        alice.Client.ServerTextReceived += t => heard.Add(t.Html ?? "");
        alice.Session.Replica.SoundsReceived += e => sounds.AddRange(e);
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(SSachievements.achievements_enabled)));

        // locked at first
        UiWindowState window = CheckAchievements(w, alice);
        Assert.False(Award(window, "Your Life Before Your Eyes").Truthy("value"));
        Assert.Equal("meteors", Award(window, "Your Life Before Your Eyes").Str("icon_state"));
        Assert.Contains("Misc", window.Merged.Arr("categories").Select(c => c.Text));

        In(w, () => ClientOf("alice").give_award(typeof(datum_award_achievement_misc_meteor_examine), w.MobOf(alice)));
        w.Run(Second);
        Assert.Contains(heard, h => h.Contains("Achievement unlocked: Your Life Before Your Eyes!", StringComparison.Ordinal) && h.Contains("greenannounce", StringComparison.Ordinal));
        Assert.Contains(sounds, e => e.File == "sound/effects/achievement/glockenspiel_ping.ogg");
        // the open window took the unlock (update_static_data)
        Assert.True(Award(CheckAchievements(w, alice), "Your Life Before Your Eyes").Truthy("value"));

        // the next round: the reboot saved it, the new world reads it back
        alice.Session.DevCommand("reboot now");
        RunUntil(w, () => w.Host.Restarts == 1, 200, "a new round");
        RunUntil(w, () => alice.Client.Phase == FeedPhase.Playing && In(w, () => ClientOf("alice")?.mob != null), 2000, "alice plays the next round");
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(ClientOf("alice").get_award_status(typeof(datum_award_achievement_misc_meteor_examine)))));
        Assert.True(Award(CheckAchievements(w, alice), "Your Life Before Your Eyes").Truthy("value"));
    }
}
