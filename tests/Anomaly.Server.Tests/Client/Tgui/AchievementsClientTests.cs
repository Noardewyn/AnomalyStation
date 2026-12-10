using Anomaly.Client.Shared.Audio;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>
/// The client's side of the achievements: tg's Achievements window (Achievements.tsx) shows a tab per category with each award's icon
/// and whether it is unlocked, the high scores with the player's own key in green and the progress scores; the Settings' achievement
/// sound swaps the server's ping for the chosen sound at that sound's volume, or drops it.
/// </summary>
public class AchievementsClientTests
{
    private const string Json = """
        {"categories":["Bosses","Misc"],"user_key":"bob",
         "achievements":[
          {"name":"Boss Killer","desc":"Kill a boss.","category":"Bosses","icon":"icons/ui/achievements/achievements.dmi","icon_state":"bosskiller","value":1,"score":0},
          {"name":"Tendrils Killed","desc":"Tendrils.","category":"Bosses","icon":"icons/ui/achievements/achievements.dmi","icon_state":"tendril","value":3,"score":1},
          {"name":"Meteors","desc":"Look.","category":"Misc","icon":"icons/ui/achievements/achievements.dmi","icon_state":"meteors","value":0,"score":0}],
         "highscores":[{"name":"Tendrils Killed","scores":[{"ckey":"ann","value":9},{"ckey":"bob","value":3}]}],
         "progresses":[{"name":"Fishdex","percent":0.5,"value_text":"1 / 2","entries":[
          {"name":"Goldfish","icon":"icons/obj/aquarium/fish.dmi","icon_state":"goldfish","known":1,"width":64,"height":64},
          {"name":"??????","icon":"icons/obj/aquarium/fish.dmi","icon_state":"lanternfish","known":0,"width":64,"height":64}]}]}
        """;

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().First(n => n.Key == key);

    [Fact]
    public void The_window_shows_the_awards_by_category_the_high_scores_and_the_progress()
    {
        Assert.NotNull(TguiInterfaces.Find("Achievements"));
        var local = new TguiLocalState();
        TguiContext Context() => new(1, "Achievements", "Achievements", 2, UiValue.FromJson(Json), (_, _) => { }, local);

        // the first category: its two awards, the achievement unlocked and the score earned three times; Misc's award is not shown
        UiNode tree = Achievements.Render(Context());
        Assert.Equal(new[] { "Bosses", "Misc", "High Scores", "Progress" }, tree.Walk().Where(n => n.Kind == UiKind.Tab).Select(n => n.Text));
        UiNode killer = ByKey(tree, "award:Boss Killer");
        Assert.Equal("bosskiller", killer.Walk().First(n => n.DmIcon != null).DmIconState);
        Assert.Equal(("Unlocked", "good"), (ByKey(killer, "status").Text, ByKey(killer, "status").Color));
        Assert.Equal("Earned 3 times", ByKey(ByKey(tree, "award:Tendrils Killed"), "status").Text);
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "award:Meteors");

        local.Set("selectedCategory", "Misc");
        Assert.Equal(("Locked", "bad"), (ByKey(ByKey(Achievements.Render(Context()), "award:Meteors"), "status").Text, ByKey(ByKey(Achievements.Render(Context()), "award:Meteors"), "status").Color));

        // the high scores: the first with its crowns, the player's own key in green
        local.Set("selectedCategory", "High Scores");
        tree = Achievements.Render(Context());
        Assert.Equal(2, ByKey(tree, "score:ann").Walk().Count(n => n.Icon == "crown"));
        Assert.Equal("green", ByKey(ByKey(tree, "score:bob"), "key").Color);

        // the progress: the bar and an unknown fish drawn dark
        local.Set("selectedCategory", "Progress");
        tree = Achievements.Render(Context());
        Assert.Equal(("1 / 2", 0.5), (ByKey(tree, "percent").Text, ByKey(tree, "percent").Value));
        Assert.Null(ByKey(ByKey(tree, "entry:Goldfish"), "icon").Color);
        Assert.Equal("#000000", ByKey(ByKey(tree, "entry:??????"), "icon").Color);
    }

    [Fact]
    public void The_achievement_sound_is_the_chosen_one_or_none()
    {
        var ping = new SoundEvent { Kind = SoundKind.Play, File = "sound/effects/achievement/glockenspiel_ping.ogg", Volume = 140 };
        var other = new SoundEvent { Kind = SoundKind.Play, File = "sound/effects/adminhelp.ogg", Volume = 100 };
        SoundEvent[] events = { ping, other };

        Assert.Same(events, AchievementSounds.Apply(events, AchievementSounds.Ping));
        // the fanfare at its own volume (30 for the ping's 70), the progress score's half volume kept half
        IReadOnlyList<SoundEvent> tada = AchievementSounds.Apply(events, AchievementSounds.Tada);
        Assert.Equal(("sound/effects/achievement/tada_fanfare.ogg", (byte)60), (tada[0].File, tada[0].Volume));
        Assert.Equal((byte)30, AchievementSounds.Apply(new[] { ping with { Volume = 70 } }, AchievementSounds.Tada)[0].Volume);
        Assert.Equal(other, tada[1]);
        Assert.Equal(new[] { other }, AchievementSounds.Apply(events, AchievementSounds.Off));
    }
}
