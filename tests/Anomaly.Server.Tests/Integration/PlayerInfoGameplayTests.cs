using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// chat.md 7.3 through the real server with a headless client: tg's chat panel "player/set" (protocol 102) reaches the client at the join with the
/// player's job and character name (mob/Login), and again when the mind's role changes (set_assigned_role); the client's highlights then filter
/// on the new job and its automatic entry takes the new job's words.
/// </summary>
public class PlayerInfoGameplayTests(ITestOutputHelper output)
{
    [Fact]
    public void The_server_sends_the_player_info_at_the_join_and_when_the_job_changes()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 102, TimeoutSteps = 2000 }, MapJoinTests.MapConfig("p2load", MapJoinTests.FixtureMaps()), strict: false);
        RealHeadlessWorld.Player p = w.Join("Highlighter");
        w.Run(10);
        mob_living me = w.MobOf(p);
        (string job, string name) = Enter(w, () => (Dm.str(me.mind?.assigned_role?.title), Dm.str(me.client?.prefs?.read_preference(typeof(datum_preference_name_real_name)))));
        output.WriteLine($"joined as {name}, {job}");

        PlayerInfoMessage info = p.Client.PlayerInfo;
        Assert.NotNull(info);
        Assert.Equal("Assistant", info.Job); // the stand-in crew's job (CrewStandIn: tg's overflow role)
        Assert.False(string.IsNullOrEmpty(info.Character));
        Assert.Equal(name, info.Character);
        Assert.Contains(info.Character, info.Characters); // the active slot is among the saved characters
        Assert.Null(Enter(w, () => me.client.dm_player_info)); // sent, not kept

        var options = new ChatHighlightOptions();
        options.Settings[0].Text = "disk";
        options.Settings[0].JobFilter = "Captain";
        Assert.Null(new ChatHighlighter(options, info).Match("the disk", "the disk")); // an assistant's filter does not match yet

        Enter(w, () => me.mind.set_assigned_role(SSjob.get_job_type(typeof(datum_job_captain)) as datum_job));
        w.Run(5);
        PlayerInfoMessage promoted = p.Client.PlayerInfo;
        Assert.NotSame(info, promoted);
        Assert.Equal("Captain", promoted.Job);
        Assert.Equal(name, promoted.Character);
        Assert.NotNull(new ChatHighlighter(options, promoted).Match("the disk", "the disk"));
        Assert.Contains("\"Cap\"", new ChatHighlighter(new ChatHighlightOptions(), promoted).AutoWords);

        PlayerInfoMessage before = p.Client.PlayerInfo;
        w.Run(5);
        Assert.Same(before, p.Client.PlayerInfo); // nothing changed: nothing is sent again
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    private static T Enter<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }
}
