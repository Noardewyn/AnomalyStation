using Anomaly.Client.Shared;
using Anomaly.Client.Shared.World;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The data HUDs through the real server, with headless clients. Alice wears medical HUD glasses and Carol diagnostic ones. A dog is
/// beaten: its health bar in Alice's replica drops at once (updatehealth's med_hud_set_health, living.dm:832) and comes back as it heals.
/// A launch pad's target indicator is in Carol's replica on the pad's target tile, an image the client lays on the floor, and follows a
/// new offset. A patrolling cleanbot's path to its next beacon arrives in Dave's replica, a ghost's (the ghosts' HUDs include tg's bot path
/// HUD), as images on the tiles of the path, which the client lays on the floor too; Carol's diagnostic glasses do not show paths, as in tg.
/// </summary>
public class DataHudsGameplayTests(ITestOutputHelper output)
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

    private static string StateOf(ReplicaWorld replica, ImageEntry image)
        => replica.TryGetAppearance(image.Appearance, out AppearanceEntry entry) ? replica.ResolveString(entry.IconState) : null;

    private static List<string> StatesOn(ReplicaWorld replica, long body)
        => replica.Images.Values.Where(i => i.AttachedTo == body).Select(i => StateOf(replica, i)).ToList();

    private static List<ImageEntry> OnTiles(ReplicaWorld replica, string state)
        => replica.Images.Values.Where(i => i.TurfX != 0 && StateOf(replica, i) == state).ToList();

    private static void Wear<T>(RealHeadlessWorld w, mob_living_carbon_human who) where T : obj_item
        => Do(w, () => Waiting.NoSleep(who.equip_to_slot(Dm.@new<T>(who.loc), ITEM_SLOT_EYES)));

    // The client lays the image flat on its tile (EntityLayer's flat images: FloorLayers.TryImageLift).
    private static bool LiesFlat(ReplicaWorld replica, ImageEntry image)
        => replica.TryGetAppearance(image.Appearance, out AppearanceEntry look) && FloorLayers.TryImageLift(look.Plane, look.Layer, out _);

    [Fact]
    public void A_medical_hud_shows_a_beaten_dogs_bar_drop_and_a_diagnostic_hud_the_launch_pads_target_and_a_bots_path()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15152, TimeoutSteps = 40000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player carol = w.Join("Carol");
        RealHeadlessWorld.Player dave = w.Join("Dave");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var carolMob = (mob_living_carbon_human)w.MobOf(carol);
        w.Run(10);
        int bootRuntimes = w.World.RuntimeErrorCount;
        Do(w, () =>
        {
            (get_area(locate(10, 10, 1)) as area).requires_power = FALSE; // the room has no APC
            Waiting.NoSleep(aliceMob.forceMove(locate(6, 6, 1)));
            Waiting.NoSleep(carolMob.forceMove(locate(7, 6, 1)));
        });
        Wear<obj_item_clothing_glasses_hud_health>(w, aliceMob);
        Wear<obj_item_clothing_glasses_hud_diagnostic>(w, carolMob);
        var dog = In(w, () => Dm.@new<mob_living_basic_pet_dog_corgi>(locate(8, 8, 1)));
        w.Run(Second);
        ReplicaWorld aliceSees = alice.Session.Replica, carolSees = carol.Session.Replica;

        // 1. the dog is beaten: its bar drops at once in Alice's replica, and comes back as it heals
        Assert.Contains("hudhealth100", StatesOn(aliceSees, dog.dm_id));
        Do(w, () => Waiting.NoSleep(dog.adjust_brute_loss(Dm.num(dog.maxHealth) / 2)));
        w.Run(Second);
        string hurt = "hud" + In(w, () => (string)RoundHealth(dog));
        output.WriteLine("the beaten dog's bar: " + hurt);
        Assert.NotEqual("hudhealth100", hurt);
        Assert.Contains(hurt, StatesOn(aliceSees, dog.dm_id));
        Do(w, () => Waiting.NoSleep(dog.adjust_brute_loss(-Dm.num(dog.maxHealth))));
        w.Run(Second);
        Assert.Contains("hudhealth100", StatesOn(aliceSees, dog.dm_id));

        // 2. a launch pad: its target is in Carol's replica on the target tile, laid on the floor; Alice (medical HUD) has none
        var pad = In(w, () => Dm.@new<obj_machinery_launchpad>(locate(4, 14, 1)));
        Do(w, () => pad.set_offset(2, 1));
        w.Run(Second);
        ImageEntry target = Assert.Single(OnTiles(carolSees, "launchpad_target"));
        Assert.Equal((6, 15, 1), (target.TurfX, target.TurfY, target.TurfZ));
        Assert.True(LiesFlat(carolSees, target), "the client lays the target on the floor");
        Assert.Empty(OnTiles(aliceSees, "launchpad_target"));
        Do(w, () => pad.set_offset(-1, 3));
        w.Run(Second);
        target = Assert.Single(OnTiles(carolSees, "launchpad_target"));
        Assert.Equal((3, 17), (target.TurfX, target.TurfY));

        // 3. Dave dies and ghosts; a patrolling cleanbot between two beacons: its path is drawn on the tiles for him
        mob_living daveBody = w.MobOf(dave);
        Do(w, () => Waiting.NoSleep(daveBody.forceMove(locate(16, 10, 1))));
        Do(w, () => Waiting.NoSleep(daveBody.death()));
        w.Run(5);
        dave.Keys = MoveKeys.Forward;
        w.Run(4);
        dave.Keys = MoveKeys.None;
        w.Run(Second);
        Assert.NotNull(In(w, () => daveBody.mind.get_ghost(TRUE) as mob_dead_observer));
        ReplicaWorld daveSees = dave.Session.Replica;
        Do(w, () =>
        {
            foreach ((int x, int y, string location, string codes) in new[] { (14, 4, "A", "patrol;next_patrol=B"), (20, 18, "B", "patrol;next_patrol=A") })
            {
                var beacon = Dm.@new<obj_machinery_navbeacon>(locate(x, y, 1));
                beacon.location = location;
                beacon.codes_txt = codes;
                beacon.glob_lists_deregister();
                beacon.set_codes();
                beacon.glob_lists_register();
            }
        });
        var bot = In(w, () => Dm.@new<mob_living_basic_bot_cleanbot_autopatrol>(locate(15, 5, 1)));
        List<ImageEntry> path = null;
        for (int i = 0; i < 60 && (path == null || path.Count == 0); i++)
        {
            w.Run(Second);
            path = OnTiles(daveSees, "path_indicator");
        }
        output.WriteLine($"the bot at {In(w, () => $"{bot.x},{bot.y}")}, {path.Count} path images");
        Assert.NotEmpty(path);
        Assert.All(path, p => Assert.True(LiesFlat(daveSees, p), "the client lays the path on the floor"));
        Assert.Empty(OnTiles(carolSees, "path_indicator"));
        Assert.True(bootRuntimes == w.World.RuntimeErrorCount, w.Err.ToString());
    }
}
