using System.IO;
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
/// Through the real server: a joined player uses a skateboard in hand and stands on it, rides it east with his movement keys, and
/// presses the kickflip button on his HUD: the board flips up and comes back into his hand, with tg's ollie sound. Then the
/// holodeck's skate park: its holographic board carries a player who drags himself onto it, and his kickflip leaves it on the
/// floor, since a holographic board cannot be picked up.
/// </summary>
public class SkateboardGameplayTests(ITestOutputHelper output)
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

    private static ClickTarget Entity(long id) => new(TargetKind.Entity, id, 0, 0, 0, 16, 16);

    private static ClickTarget Screen(long id) => new(TargetKind.Screen, id, 0, 0, 0, 16, 16);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AnomalyStation.sln")))
            dir = dir.Parent;
        return dir!.FullName;
    }

    // a clear row of floor east of the player
    private static void ClearRow(RealHeadlessWorld w, mob me, int length)
    {
        Do(w, () =>
        {
            for (int dx = 0; dx <= length; dx++)
            {
                var t = locate(me.x + dx, me.y, me.z) as turf;
                if (t is not turf_open_floor)
                    Waiting.NoSleep(t.ChangeTurf(typeof(turf_open_floor_iron)));
                foreach (atom_movable thing in Dm.each<atom_movable>(t).ToList())
                    if (thing != me && Dm.truthy(thing.density))
                        qdel(thing);
            }
        });
    }

    private static void Kickflip(RealHeadlessWorld w, RealHeadlessWorld.Player p, mob_living_carbon_human me)
    {
        var button = In(w, () => Dm.each<datum_action_vehicle_ridden_scooter_skateboard_kickflip>(me.actions).Single().viewers[me.hud_used] as atom_movable_screen_movable_action_button);
        Assert.NotNull(button);
        w.Run(Second / 2);
        Assert.Contains(p.Session.Replica.Screen.Values, e => e.Id == button.dm_id);
        Assert.True(p.Session.Click(Screen(button.dm_id), ClickButton.Left, ClickModifiers.None));
    }

    [Fact]
    public void A_player_rides_a_skateboard_with_his_keys_and_kickflips_it_back_into_his_hand()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16819, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player p = w.Join("Skater");
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e.Message.Split('\n')[0]);
        w.Run(Second);
        var me = (mob_living_carbon_human)w.MobOf(p);
        ClearRow(w, me, 4);
        var heard = new List<SoundEvent>();
        p.Session.Replica.SoundsReceived += events => heard.AddRange(events);
        var chat = new List<string>();
        p.Client.ServerTextReceived += t => chat.Add(t.Html ?? "");

        // the skateboard in his hand; used in hand, it goes down under him and he stands on it
        var item = In(w, () =>
        {
            var board = Dm.@new<obj_item_melee_skateboard>(me.loc);
            Waiting.NoSleep(me.drop_all_held_items());
            Waiting.NoSleep(me.put_in_active_hand(board));
            return board;
        });
        w.Run(Second / 2);
        p.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(Second / 2);
        var ridden = In(w, () => me.buckled as obj_vehicle_ridden_scooter_skateboard);
        Assert.NotNull(ridden);
        Assert.Contains(p.Session.Replica.Entities, e => e.Id == ridden.dm_id);
        float startX = In(w, () => me.x);

        // he holds forward facing east: the board rolls him along
        p.Yaw = -Math.PI / 2; // Godot's yaw: 0 faces north, +90 degrees west
        p.Keys = MoveKeys.Forward;
        w.Run(Second);
        p.Keys = MoveKeys.None;
        w.Run(Second / 2);
        float boardX = In(w, () => ridden.x);
        output.WriteLine($"start {startX}, board {boardX}, rider {In(w, () => me.x)}");
        Assert.True(boardX >= startX + 2, $"the board did not roll east: {startX} -> {boardX}\n" + w.Err);
        Assert.Equal(boardX, In(w, () => me.x));

        // the kickflip button on his HUD: the board flips up and lands back in his hand
        Kickflip(w, p, me);
        w.Run(Second);
        Assert.Null(In(w, () => me.buckled));
        Assert.True(In(w, () => QDELETED(ridden)));
        Assert.Same(item, In(w, () => me.get_active_held_item()));
        Assert.Contains(heard, h => h.File == "sound/vehicles/skateboard_ollie.ogg");
        Assert.Contains(chat, c => c.Contains("sick kickflip", StringComparison.Ordinal));
    }

    [Fact]
    public void The_holodecks_skate_park_board_carries_a_player_and_stays_on_the_floor_after_his_kickflip()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16820, TimeoutSteps = 8000 });
        RealHeadlessWorld.Player p = w.Join("Skater");
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e.Message.Split('\n')[0]);
        var me = (mob_living_carbon_human)w.MobOf(p);
        w.Run(Second);

        // a 9x10 holodeck west of him, its console east of him: the programs at tg's paths, as the host mounts maps/templates
        string templates = Path.Combine(RepoRoot(), "maps", "templates");
        Do(w, () => Waiting.NoSleep(me.forceMove(locate(15, 10, me.z))));
        w.Run(Second / 2);
        (int x, int y) = In(w, () => ((int)me.x, (int)me.y));
        obj_machinery_computer_holodeck console = In(w, () =>
        {
            IDmFileSystem files = DmWorldState.Of(w.World).Files;
            foreach (string converted in Directory.GetFiles(templates, "holodeck_*" + MapText.Extension))
                files.WriteText("_maps/templates/" + Path.GetFileNameWithoutExtension(converted) + ".dmm", File.ReadAllText(converted));
            SSmapping.preloadHolodeckTemplates();
            var holodeck = Dm.@new<area_station_holodeck_rec_center>();
            foreach (turf t in Dm.each<turf>(block(x - 11, y - 5, (int)me.z, x - 3, y + 4, (int)me.z)))
            {
                t.change_area((area)t.loc, holodeck);
                Waiting.NoSleep(t.ChangeTurf(typeof(turf_open_floor_holofloor_plating)));
            }
            ((area)get_area(me)).requires_power = FALSE;
            return Dm.@new<obj_machinery_computer_holodeck>(get_step(me, EAST));
        });
        w.Run(3 * Second);
        Assert.NotNull(In(w, () => console.linked));

        // the skate park: its holographic boards are projected live
        Do(w, () => Waiting.NoSleep(console.load_program("holodeck_skatepark", TRUE)));
        w.Run(2 * Second);
        Assert.Equal("holodeck_skatepark", In(w, () => console.program));
        var boards = In(w, () => Dm.each<obj_vehicle_ridden_scooter_skateboard_pro_holodeck>(console.spawned).ToList());
        output.WriteLine($"holographic boards: {boards.Count}");
        Assert.NotEmpty(boards);
        var board = boards[0];
        Assert.False(In(w, () => InertSeam.IsInert(board)));
        Assert.True(In(w, () => Dm.truthy(Dm.bitand(board.flags_1, HOLOGRAM_1))), "the board is not holographic");

        // he steps onto the board's tile and drags himself onto it
        Do(w, () => Waiting.NoSleep(me.forceMove(board.loc)));
        w.Run(Second / 2);
        Assert.True(p.Session.Drop(new DragRelease(Entity(me.dm_id), Entity(board.dm_id), ClickButton.Left, ClickModifiers.None, 4)));
        w.Run(Second);
        Assert.Same(board, In(w, () => me.buckled));
        Assert.NotNull(In(w, () => board.GetComponent(typeof(datum_component_riding_vehicle_scooter_skateboard_pro))));

        // the kickflip: he lands beside the board, which a holographic board does not let him pick up
        Kickflip(w, p, me);
        w.Run(Second);
        Assert.Null(In(w, () => me.buckled));
        Assert.False(In(w, () => QDELETED(board)));
        Assert.DoesNotContain(In(w, () => Dm.each(me.held_items).ToList()), h => h is obj_item_melee_skateboard);
        Assert.True(In(w, () => isturf(board.loc)));
    }
}
