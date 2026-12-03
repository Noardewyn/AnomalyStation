using Anomaly.Client.Shared;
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
/// The riding minigame's arrows and hearts on the rider's HUD through the real server (DV899): tg's two images over the rider's own tile
/// reach his client as screen objects, the four blank arrows one tile right of the screen's middle and the eleven hearts one tile below
/// it; a rising arrow, a won arrow's flash and a filled heart show there, a wrong step flashes the arrows red, another player sees
/// none of it, and it all goes when the game ends.
/// </summary>
public class RidingMinigameHudGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action f)
    {
        using (w.World.Enter())
            f();
    }

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    // Facing north (yaw 0), the movement keys go the world's way
    private static MoveKeys KeyFor(string arrow) => arrow switch
    {
        "north" => MoveKeys.Forward,
        "south" => MoveKeys.Back,
        "west" => MoveKeys.Left,
        _ => MoveKeys.Right,
    };

    private static string StateOf(ReplicaWorld replica, TableRef appearance)
        => replica.TryGetAppearance(appearance, out AppearanceEntry e) ? replica.ResolveString(e.IconState) : null;

    private static ScreenEntry? EntryOf(ReplicaWorld replica, long id)
    {
        foreach (ScreenEntry e in replica.Screen.Values)
            if (e.Id == id)
                return e;
        return null;
    }

    // A rider on a wild raptor that bucks: the minigame running, with its arrows' and hearts' objects.
    private (RealHeadlessWorld W, RealHeadlessWorld.Player P, mob_living_carbon_human Me, datum_riding_minigame Game) Mounted(ulong seed)
    {
        var w = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 6000 });
        RealHeadlessWorld.Player p = w.Join("Rider");
        var me = (mob_living_carbon_human)w.MobOf(p);
        p.Yaw = 0;
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        w.Run(Second);
        var raptor = In(w, () =>
        {
            var r = Dm.@new<mob_living_basic_raptor_green>(get_step(me, EAST));
            if (r.ai_controller is datum_ai_controller ai)
                Waiting.NoSleep(ai.set_ai_status(AI_STATUS_OFF));
            return r;
        });
        w.Run(5);
        Assert.True(p.Session.Drop(new DragRelease(On(me), On(raptor), ClickButton.Left, ClickModifiers.None, 4)));
        w.Run(5);
        var game = In(w, () => Dm.each<datum>(SSprocessing.processing).OfType<datum_riding_minigame>().FirstOrDefault());
        Assert.NotNull(game);
        return (w, p, me, game);
    }

    private static atom Blank(RealHeadlessWorld w, datum_riding_minigame game, string dir)
        => In(w, () => (game.cached_arrows[dir] as DmList)["visual_object"] as atom);

    [Fact]
    public void The_rider_sees_the_arrows_and_hearts_over_the_middle_of_his_screen_and_a_bystander_does_not()
    {
        (RealHeadlessWorld w, RealHeadlessWorld.Player p, mob_living_carbon_human me, datum_riding_minigame game) = Mounted(17653);
        using var _ = w;
        RealHeadlessWorld.Player witness = w.Join("Witness");
        w.Run(5);
        ReplicaWorld replica = p.Session.Replica;

        // the four blank arrows, one tile right of the middle, each drawn in its own direction (north, west, south, east from the left)
        foreach ((string dir, byte byond) in new[] { ("north", (byte)1), ("west", (byte)8), ("south", (byte)2), ("east", (byte)4) })
        {
            atom blank = Blank(w, game, dir);
            ScreenEntry? entry = EntryOf(replica, blank.dm_id);
            Assert.True(entry.HasValue, $"the {dir} blank arrow is on the rider's screen");
            Assert.Equal("CENTER+1,CENTER", entry.Value.ScreenLoc);
            Assert.Equal("blank_arrow", StateOf(replica, entry.Value.Appearance));
            Assert.True(replica.TryGetAppearance(entry.Value.Appearance, out AppearanceEntry look));
            Assert.Equal(byond, look.Dir);
            Assert.Equal(RidingMinigameHud.ArrowIcon, replica.ResolveResource(look.Icon) ?? replica.ResolveString(look.Icon));
            Assert.Null(EntryOf(witness.Session.Replica, blank.dm_id));
        }
        // the eleven empty hearts, one tile below the middle, from 32 pixels left of it, 8 apart
        List<atom> hearts = In(w, () => Dm.each<atom>(game.hearts_list).ToList());
        Assert.Equal(11, hearts.Count);
        for (int i = 0; i < hearts.Count; i++)
        {
            ScreenEntry? entry = EntryOf(replica, hearts[i].dm_id);
            Assert.True(entry.HasValue, $"heart {i + 1} is on the rider's screen");
            Assert.Equal("CENTER,CENTER-1", entry.Value.ScreenLoc);
            Assert.Equal("empty_heart", StateOf(replica, entry.Value.Appearance));
            Assert.True(replica.TryGetAppearance(entry.Value.Appearance, out AppearanceEntry look));
            Assert.Equal(-32 + 8 * i, look.PixelX);
        }
        // tg's two holder images ("nothing") are not sent as private images: their children are the screen entries
        Assert.DoesNotContain(replica.Images.Values, i => i.Holder == me.dm_id);

        // the game ends: the arrows and hearts leave the screen
        List<atom> blanks = new[] { "north", "west", "south", "east" }.Select(d => Blank(w, game, d)).ToList();
        Do(w, () => qdel(game));
        w.Run(5);
        foreach (atom shown in blanks.Concat(hearts))
            Assert.Null(EntryOf(replica, shown.dm_id));
    }

    [Fact]
    public void A_rising_arrow_won_flashes_its_column_and_fills_a_heart_and_a_wrong_step_flashes_every_column()
    {
        (RealHeadlessWorld w, RealHeadlessWorld.Player p, mob_living_carbon_human me, datum_riding_minigame game) = Mounted(17654);
        using var _ = w;
        ReplicaWorld replica = p.Session.Replica;
        atom firstHeart = In(w, () => game.hearts_list[1f] as atom);

        // the first arrow that lights up: it rises on the rider's screen, then he steers its way
        string up = null;
        atom rising = null;
        for (int tick = 0; tick < 10 * Second && up == null; tick++)
        {
            w.Run(1);
            (up, rising) = In(w, () =>
            {
                foreach (object d in Dm.each<object>(game.cached_arrows))
                    if ((game.cached_arrows[d] as DmList)["is_active"] is atom a)
                        return (d as string, a);
                return ((string)null, (atom)null);
            });
        }
        Assert.NotNull(up);
        ScreenEntry? arrow = EntryOf(replica, rising.dm_id);
        Assert.True(arrow.HasValue, "the rising arrow is on the rider's screen");
        Assert.Equal("CENTER+1,CENTER", arrow.Value.ScreenLoc);
        Assert.Equal(up + "_arrow", StateOf(replica, arrow.Value.Appearance));
        Assert.NotNull(arrow.Value.Animation); // its rise (animate pixel_y) plays on the client
        output.WriteLine($"the {up} arrow rises; steering {up}");

        atom column = Blank(w, game, up);
        p.Keys = KeyFor(up);
        w.Run(1);
        p.Keys = MoveKeys.None;
        w.Run(2);
        Assert.Equal(1, In(w, () => (int)game.current_succeeded));
        ScreenEntry? won = EntryOf(replica, column.dm_id);
        Assert.True(won.HasValue);
        Assert.Equal("blank_arrow_win", StateOf(replica, won.Value.FlickAppearance));
        ScreenEntry? heart = EntryOf(replica, firstHeart.dm_id);
        Assert.True(heart.HasValue);
        Assert.Equal("full_heart", StateOf(replica, heart.Value.Appearance));
        Assert.NotNull(heart.Value.Animation); // tg's heart pops in at twice its size and shrinks back
        Assert.Null(EntryOf(replica, rising.dm_id)); // the won arrow is gone

        // a step while no arrow is lit: every column flashes the losing state
        Do(w, () => game.failure_cooldown = 0);
        for (int tick = 0; tick < 5 * Second && In(w, () => Dm.each<object>(game.cached_arrows).Any(d => (game.cached_arrows[d] as DmList)["is_active"] != null)); tick++)
            w.Run(1);
        int failures = In(w, () => (int)game.current_failures);
        p.Keys = MoveKeys.Forward;
        w.Run(1);
        p.Keys = MoveKeys.None;
        w.Run(5); // the step's private block reaches the client a few ticks later
        Assert.Equal(failures + 1, In(w, () => (int)game.current_failures));
        foreach (string dir in new[] { "north", "west", "south", "east" })
            Assert.Equal("blank_arrow_lose", StateOf(replica, EntryOf(replica, Blank(w, game, dir).dm_id).Value.FlickAppearance));
    }
}
