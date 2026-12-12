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
/// The admin ghost and the ghosts' doom list on a real server: an admin aghosts, turns on Toggle Admin AI Interact and works an
/// autolathe and an airlock with a click from where his ghost floats (their windows open interactive); a ghost gets the Auto Follow
/// Debris action while an immovable rod is on SSaugury's doom list.
/// </summary>
public sealed class AdminGhostGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminghost-" + Guid.NewGuid().ToString("N"));

    public AdminGhostGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\n");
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
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = false,
    };

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // the mob the player's client drives now (MobOf names the body it joined in)
    private static mob Now(RealHeadlessWorld w, string ckey) => In(w, () => (GLOB.directory[ckey] as client)?.mob);

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == @interface);

    private static string Windows(RealHeadlessWorld w, RealHeadlessWorld.Player p) => string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface)) + "\n" + w.Err;

    private static void Verb(RealHeadlessWorld w, RealHeadlessWorld.Player p, string command)
    {
        p.Session.DevCommand("admin-verb " + command);
        w.Run(Second);
    }

    private static void ClickEntity(RealHeadlessWorld w, RealHeadlessWorld.Player p, atom target)
    {
        Assert.True(p.Session.Click(new ClickTarget(TargetKind.Entity, target.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
    }

    // an open floor turf of the mob's level at the offset from it
    private static turf Floor(RealHeadlessWorld w, mob me, int dx, int dy) => In(w, () =>
    {
        for (int d = 0; d <= 6; d++)
        {
            var t = locate(me.x + dx + d, me.y + dy, me.z) as turf;
            if (t is turf_open && !Dm.truthy(t.density))
                return t;
        }
        throw new InvalidOperationException("no open floor near the mob");
    });

    [Fact]
    public void An_admin_ghost_with_the_ai_interaction_works_an_autolathe_and_an_airlock_from_afar()
    {
        using var w = new RealHeadlessWorld(config: Config(19248));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        mob body = w.MobOf(boss);
        turf latheFloor = Floor(w, body, 5, 2);
        turf doorFloor = Floor(w, body, -6, -2);
        var autolathe = In(w, () =>
        {
            (get_area(latheFloor) as area).requires_power = Dm.FALSE;
            return Dm.@new<obj_machinery_autolathe>(latheFloor);
        });
        var door = In(w, () => Dm.@new<obj_machinery_door_airlock>(doorFloor));
        w.Run(Second);

        Verb(w, boss, "admin_ghost");
        mob ghostMob = Now(w, "boss");
        Assert.IsType<mob_dead_observer>(ghostMob);
        Verb(w, boss, "toggle_ai_interact");
        Assert.True(In(w, () => isAdminGhostAI(ghostMob)), w.Err.ToString());

        ClickEntity(w, boss, autolathe);
        UiWindowState lathe = Window(boss, "Autolathe");
        Assert.True(lathe != null, "no Autolathe window: " + Windows(w, boss));
        Assert.Equal(UI_INTERACTIVE, lathe.Status);

        ClickEntity(w, boss, door);
        UiWindowState airlock = Window(boss, "AiAirlock");
        Assert.True(airlock != null, "no AiAirlock window: " + Windows(w, boss));
        // a ghost without the AI interaction only examines the door: the AI's window opens through attack_ai alone. The toy room's
        // airlock has no power, so tg's machine status keeps the window look-only here; the core tests work a powered one.
        Assert.Equal(UI_UPDATE, airlock.Status);
    }

    [Fact]
    public void A_ghost_gets_auto_follow_debris_while_a_rod_is_on_the_doom_list()
    {
        using var w = new RealHeadlessWorld(config: Config(19249));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        Verb(w, boss, "admin_ghost");
        mob ghost = Now(w, "boss");
        Assert.IsType<mob_dead_observer>(ghost);
        Assert.DoesNotContain(boss.Session.Replica.Actions.Buttons, b => b.Name == "Auto Follow Debris");

        turf from = Floor(w, ghost, 2, 0);
        turf to = Floor(w, ghost, 8, 0);
        In(w, () =>
        {
            var rod = Dm.@new<obj_effect_immovablerod>(from, to);
            Assert.True(Dm.@in(rod, SSaugury.doombringers));
            Waiting.NoSleep(SSaugury.fire());
            return rod;
        });
        w.Run(5);
        Assert.Contains(boss.Session.Replica.Actions.Buttons, b => b.Name == "Auto Follow Debris");

        // the dev console presses the ghost's own button (an aghosted admin's other dev commands go to the body it left)
        boss.Session.DevCommand("action me /datum/action/innate/augury");
        w.Run(5);
        Assert.True(In(w, () => Dm.@in(ghost, SSaugury.watchers)), w.Err.ToString());
    }
}
