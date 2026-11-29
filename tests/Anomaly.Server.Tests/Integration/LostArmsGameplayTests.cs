using Anomaly.Client.Shared;
using Anomaly.Protocol;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// A felinid player cuts off both their own arms (tg's dismember()): the arms are gone from the player's composed picture as both their own
/// client and another player's client receive it, and the player's mood takes tg's dismembered moodlets.
/// </summary>
public class LostArmsGameplayTests(ITestOutputHelper output)
{
    [Fact]
    public void A_felinid_who_loses_both_arms_is_drawn_without_them_and_feels_it()
    {
        using var w = new RealHeadlessWorld(config: new ServerConfig { Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(20);
        var her = (mob_living_carbon_human)w.MobOf(alice);
        using (w.World.Enter())
        {
            her.set_species(typeof(datum_species_human_felinid));
            Waiting.NoSleep(w.MobOf(bob).forceMove(Builtins.locate(her.x + 1, her.y, her.z)));
        }
        w.Run(40);
        List<string> before = States(bob, her.dm_id);
        output.WriteLine("before: " + string.Join(", ", before));
        Assert.Contains(before, s => s.Contains("l_arm", StringComparison.Ordinal));
        float moodBefore;
        using (w.World.Enter())
            moodBefore = her.mob_mood.mood_level;

        using (w.World.Enter())
        {
            Waiting.NoSleep(((obj_item_bodypart)her.get_bodypart(BODY_ZONE_L_ARM)).dismember());
            Waiting.NoSleep(((obj_item_bodypart)her.get_bodypart(BODY_ZONE_R_ARM)).dismember());
        }
        w.Run(100);
        foreach (RealHeadlessWorld.Player viewer in new[] { alice, bob })
        {
            List<string> after = States(viewer, her.dm_id);
            output.WriteLine($"{viewer.Name} sees: " + string.Join(", ", after));
            Assert.DoesNotContain(after, s => (s.Contains("_arm", StringComparison.Ordinal) || s.Contains("_hand", StringComparison.Ordinal)) && !s.Contains("stump", StringComparison.Ordinal));
        }
        using (w.World.Enter())
        {
            output.WriteLine($"mood {moodBefore} -> {her.mob_mood.mood_level}, events: {string.Join(", ", Dm.each<object>(her.mob_mood.mood_events).Select(Dm.str))}");
            Assert.NotNull(her.mob_mood.mood_events["dismembered_l_arm"]);
            Assert.NotNull(her.mob_mood.mood_events["dismembered_r_arm"]);
            Assert.True(her.mob_mood.mood_level < moodBefore, "losing both arms makes the mood worse");
        }
        // the mood face on the HUD (mood.dm update_mood_icon: "mood[mood_level]") shows it on the player's own client
        long face = In(w, () => ((atom)her.hud_used.screen_objects[HUD_MOB_MOOD]).dm_id);
        float level = In(w, () => her.mob_mood.mood_level);
        ScreenEntry entry = alice.Session.Replica.Screen.Values.Single(e => e.Id == face);
        List<string> faceStates = CrewOutfitTests.Icons(alice.Session.Replica, entry.Appearance).Select(l => l.State).Where(st => st != null).ToList();
        output.WriteLine("mood face: " + string.Join(", ", faceStates));
        Assert.Contains($"mood{level}", faceStates);
    }

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static List<string> States(RealHeadlessWorld.Player viewer, long id) =>
        viewer.Session.Replica.TryGet(id, out ReplicaEntity e)
            ? CrewOutfitTests.Icons(viewer.Session.Replica, e.State.Appearance).Select(l => l.State).Where(s => s != null).ToList()
            : new();
}
