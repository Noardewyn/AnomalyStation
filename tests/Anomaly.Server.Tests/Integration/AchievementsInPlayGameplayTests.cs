using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's achievements earned in play on the real server: the victim of a fatal swirlie, the player a tilted vendor kills, the
/// player who hits themself and the one whose Heimlich saves a choking man each get their achievement once, and the round's save
/// writes it to the database.
/// </summary>
public class AchievementsInPlayGameplayTests
{
    private const int Second = 20;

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

    private static turf Spot(RealHeadlessWorld w, mob_living m, int dx, int dy = 0) => In(w, () =>
    {
        turf at = get_turf(m);
        return locate(at.x + dx, at.y + dy, at.z);
    });

    private static int Unlocks(RealHeadlessWorld w, List<string> heard, Type award)
    {
        string name = In(w, () => Dm.str(((datum_award)SSachievements.awards[award]).name));
        return heard.Count(h => h.Contains("Achievement unlocked: " + name + "!", StringComparison.Ordinal));
    }

    private static long? Saved(RealHeadlessWorld w, string ckey, Type award)
    {
        Do(w, () => Waiting.Detach(SSachievements.save_achievements_to_db()));
        w.Run(Second / 2);
        return In(w, () =>
        {
            string key = Dm.str(((datum_award)SSachievements.awards[award]).database_id);
            return AdminSqlSeam.Current.AchievementValues(ckey).TryGetValue(key, out long? v) ? v : null;
        });
    }

    [Fact]
    public void A_swirlie_a_vendor_a_self_hit_and_a_heimlich_each_give_their_achievement_once_and_it_is_saved()
    {
        var config = new ServerConfig { Seed = 19020, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, DevCommands = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19020, TimeoutSteps = 6000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice"), bob = w.Join("Bob"), carol = w.Join("Carol");
        var heardA = new List<string>();
        var heardB = new List<string>();
        var heardC = new List<string>();
        alice.Client.ServerTextReceived += t => heardA.Add(t.Html ?? "");
        bob.Client.ServerTextReceived += t => heardB.Add(t.Html ?? "");
        carol.Client.ServerTextReceived += t => heardC.Add(t.Html ?? "");
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(SSachievements.achievements_enabled)));
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        var carolMob = (mob_living_carbon_human)w.MobOf(carol);

        // the swirlie (toilet.dm:159): an aggressive grab holds Alice, 5 oxygen damage from death, over an open, full toilet
        var toilet = In(w, () => Dm.@new<obj_structure_toilet>(get_turf(aliceMob)));
        var bully = In(w, () => Dm.@new<mob_living_carbon_human>(Spot(w, aliceMob, 1)));
        Do(w, () =>
        {
            toilet.cover_open = TRUE;
            Waiting.NoSleep(((datum_reagents)toilet.reagents).add_reagent(typeof(datum_reagent_water), 50));
            Waiting.NoSleep(aliceMob.adjust_oxy_loss(196));
            Waiting.NoSleep(bully.start_pulling(aliceMob));
            Waiting.NoSleep(bully.setGrabState(GRAB_AGGRESSIVE));
            Waiting.Detach(toilet.attack_hand(bully));
        });
        w.Run(4 * Second);
        Assert.Equal(DEAD, In(w, () => aliceMob.stat));
        Assert.Equal(1, Unlocks(w, heardA, typeof(datum_award_achievement_misc_swirlie)));
        Assert.Equal(1L, Saved(w, "alice", typeof(datum_award_achievement_misc_swirlie)));

        // the vendor squish (tilting.dm:233): a vendor falls on Bob and kills him
        var vendor = In(w, () => Dm.@new<obj_machinery_vending_cola>(Spot(w, bobMob, 1)));
        Do(w, () =>
        {
            Waiting.NoSleep(bobMob.adjust_oxy_loss(190));
            Waiting.NoSleep(vendor.tilt(bobMob, forced_crit: VENDOR_CRUSH_CRIT_PIN));
        });
        w.Run(Second);
        Assert.Equal(DEAD, In(w, () => bobMob.stat));
        Assert.Equal(1, Unlocks(w, heardB, typeof(datum_award_achievement_misc_vendor_squish)));
        Assert.Equal(1L, Saved(w, "bob", typeof(datum_award_achievement_misc_vendor_squish)));

        // the samaritan (choke.dm:220): Carol's Heimlich frees a choking man in front of her (her client keeps her facing north)
        var choker = In(w, () => Dm.@new<mob_living_carbon_human>(Spot(w, carolMob, 0, 1)));
        var crumb = In(w, () => Dm.@new<obj_item_food_cookie>(choker));
        var choke = (datum_status_effect_choke)In(w, () => Waiting.NoSleep(choker.apply_status_effect(typeof(datum_status_effect_choke), crumb)));
        Assert.NotNull(choke);
        Do(w, () => Waiting.Detach(choke.heimlich(choker, carolMob)));
        w.Run(8 * Second);
        Assert.Equal(1, Unlocks(w, heardC, typeof(datum_award_achievement_misc_samaritan)));
        Assert.Equal(1L, Saved(w, "carol", typeof(datum_award_achievement_misc_samaritan)));

        // the self-ouch (item_attack.dm:251): Carol hits herself with a toolbox, twice (last, as the blows knock her down)
        var toolbox = In(w, () => Dm.@new<obj_item_storage_toolbox>(get_turf(carolMob)));
        Do(w, () =>
        {
            Waiting.NoSleep(carolMob.put_in_hands(toolbox));
            Waiting.Detach(toolbox.attack__proc(carolMob, carolMob));
        });
        w.Run(Second);
        Do(w, () => Waiting.Detach(toolbox.attack__proc(carolMob, carolMob)));
        w.Run(Second);
        Assert.Equal(1, Unlocks(w, heardC, typeof(datum_award_achievement_misc_selfouch)));
        Assert.Equal(1L, Saved(w, "carol", typeof(datum_award_achievement_misc_selfouch)));
    }
}
