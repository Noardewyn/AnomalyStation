using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV918 through the real server on MetaStation: the blob overmind's keys press its HUD buttons. A press goes the client's way
/// (GameScene.OnKey: <see cref="KeyBindings.MatchPress"/> with the session's overmind flag, then RunKeyAction: <see cref="LiveHud.ButtonEntry"/> and
/// a left click on that screen object), so the server's own checks and messages apply. Each key finds tg's button of its kind on the overmind's
/// screen; Q places the core and later jumps back to it, 4 builds a node on the eye's blob, H opens the blob's information window. The same keys
/// are a crewman's drop, belt bar and stop pulling, never a blob button.
/// </summary>
public class BlobKeysGameplayTests
{
    private const int Second = 20;

    private readonly ITestOutputHelper _output;

    public BlobKeysGameplayTests(ITestOutputHelper output) => _output = output;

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

    private static bool Clear(turf t) => t is turf_open_floor && !Dm.truthy(t.density)
        && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density) || a is obj_structure_blob);

    // GameScene.OnKey and RunKeyAction for a plain key press: the action, and the screen object clicked (0: none)
    private static (PlayAction? Action, long Clicked) Press(RealHeadlessWorld.Player p, KeyBindings keys, string key)
    {
        PlayAction? action = keys.MatchPress(key, shift: false, overmind: p.Session.Overmind).Action;
        long button = action is PlayAction a && KeyBindings.IsBlob(a) ? LiveHud.ButtonEntry(p.Session.Replica, a) : 0;
        if (button != 0)
            Assert.True(p.Session.Click(new ClickTarget(TargetKind.Screen, button, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        return (action, button);
    }

    [MetaServerFact]
    public void On_MetaStation_the_overminds_keys_press_its_hud_buttons_and_a_crewmans_keys_stay_his()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 918, TimeoutSteps = 60000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        RealHeadlessWorld.Player crew = w.Join("Crew");
        RealHeadlessWorld.Player blob = w.Join("Blob");
        mob_living body = w.MobOf(blob);
        var chat = new List<string>();
        blob.Client.ServerTextReceived += t => chat.Add(t.Html);
        w.Run(4 * Second);
        var runtimes = new List<Exception>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e); previous?.Invoke(e); };
        KeyBindings keys = KeyBindings.Defaults();

        // a crewman's Q, 1 and H are his drop, the default slot keys' suit storage slot and stop pulling: no blob button
        Assert.False(crew.Session.Overmind);
        Assert.Equal<(PlayAction?, long)>((PlayAction.DropItem, 0L), Press(crew, keys, "Q"));
        Assert.Equal<(PlayAction?, long)>((PlayAction.SlotSuitStorage, 0L), Press(crew, keys, "Key1"));
        Assert.Equal<(PlayAction?, long)>((PlayAction.StopPulling, 0L), Press(crew, keys, "H"));

        // the volunteer becomes the overmind at a blobstart (the "Blob" ruleset, as BlobOvermindGameplayTests)
        Do(w, () => body.ghostize(Dm.FALSE));
        w.Run(Second);
        mob ghost = In(w, () => Dm.each<mob_dead_observer>(Dm.world).Single(g => g.client != null && g.ckey == "blob"));
        datum_dynamic_ruleset_midround_from_ghosts_blob ruleset = In(w, () => Dm.@new<datum_dynamic_ruleset_midround_from_ghosts_blob>());
        Do(w, () => Waiting.Detach(ruleset.prepare_for_role(ruleset.get_candidate_mind(ghost) as datum_mind)));
        w.Run(2 * Second);
        mob_eye_blob om = In(w, () => Dm.each<mob_eye_blob>(GLOB.overminds).Single());
        Assert.True(blob.Session.Overmind);
        ReplicaWorld sees = blob.Session.Replica;

        // each key finds tg's button of its kind on his screen: the HUD's eight, Place Blob Core on jump to core, the help on the info action button
        long ScreenOf<T>() where T : atom_movable_screen => In(w, () => Dm.each<T>(om.client.screen).Single().dm_id);
        long help = In(w, () => Dm.each<atom_movable_screen_movable_action_button>(om.client.screen).Single(b => b.linked_action is datum_action_antag_info).dm_id);
        var expected = new Dictionary<PlayAction, long>
        {
            [PlayAction.BlobNode] = ScreenOf<atom_movable_screen_blob_node_blob>(),
            [PlayAction.BlobFactory] = ScreenOf<atom_movable_screen_blob_factory_blob>(),
            [PlayAction.BlobResource] = ScreenOf<atom_movable_screen_blob_resource_blob>(),
            [PlayAction.BlobBlobbernaut] = ScreenOf<atom_movable_screen_blob_blobbernaut>(),
            [PlayAction.BlobReadaptStrain] = ScreenOf<atom_movable_screen_blob_readapt_strain>(),
            [PlayAction.BlobRelocateCore] = ScreenOf<atom_movable_screen_blob_relocate_core>(),
            [PlayAction.BlobJumpToCore] = ScreenOf<atom_movable_screen_blob_jump_to_core>(),
            [PlayAction.BlobJumpToNode] = ScreenOf<atom_movable_screen_blob_jump_to_node>(),
            [PlayAction.BlobPlaceCore] = ScreenOf<atom_movable_screen_blob_jump_to_core>(),
            [PlayAction.BlobHelp] = help,
        };
        foreach ((PlayAction action, long id) in expected)
            Assert.True(LiveHud.ButtonEntry(sees, action) == id, $"{action}: {LiveHud.ButtonEntry(sees, action)}, tg's button {id}");
        // the HUD shows each button's key in its corner (Q for jump to core, the first key that presses it)
        Assert.Equal("4", LiveHud.BlobCap(sees, sees.Screen[expected[PlayAction.BlobNode]], keys, blob.Session.Overmind));
        // 1 to 6 go along the bottom row from the left, as the client places tg's screen_locs
        var row = new[] { PlayAction.BlobBlobbernaut, PlayAction.BlobResource, PlayAction.BlobFactory, PlayAction.BlobNode, PlayAction.BlobReadaptStrain, PlayAction.BlobRelocateCore };
        var metrics = new HudMetrics(1920, 1080, 1f);
        float[] lefts = row.Select(a => ScreenLoc.TryParse(sees.Screen[expected[a]].ScreenLoc, out ScreenLocSpec spec) ? ScreenLoc.Place(spec, metrics, 32, 32, 0, 0, out _).Left : float.NaN).ToArray();
        _output.WriteLine("the row's left edges: " + string.Join(" ", lefts));
        for (int i = 0; i < row.Length; i++)
        {
            Assert.Equal(new[] { "Key" + (i + 1) }, keys.KeysOf(row[i]));
            Assert.True(i == 0 || lefts[i] > lefts[i - 1], $"{row[i]} ({lefts[i]}) is right of {row[Math.Max(0, i - 1)]} ({lefts[Math.Max(0, i - 1)]})");
        }
        float JumpLeft(PlayAction a) => ScreenLoc.TryParse(sees.Screen[expected[a]].ScreenLoc, out ScreenLocSpec spec) ? ScreenLoc.Place(spec, metrics, 32, 32, 0, 0, out _).Left : float.NaN;
        Assert.True(JumpLeft(PlayAction.BlobJumpToNode) < lefts[0] && JumpLeft(PlayAction.BlobJumpToCore) > lefts[^1], "jump to node on the far left, jump to core on the far right");
        Assert.Equal("Q", LiveHud.BlobCap(sees, sees.Screen[expected[PlayAction.BlobJumpToCore]], keys, blob.Session.Overmind));
        Assert.Null(LiveHud.BlobCap(sees, sees.Screen[ScreenOf<atom_movable_screen_blob_blob_power>()], keys, blob.Session.Overmind));
        Assert.Equal("3", LiveHud.BlobCap(sees, sees.Screen[expected[PlayAction.BlobFactory]], keys, blob.Session.Overmind));
        // the information action button shows H, on the overmind's HUD only (every antagonist has that button; only the overmind has the key)
        Assert.Equal("H", LiveHud.BlobCap(sees, sees.Screen[help], keys, blob.Session.Overmind));
        Assert.Null(LiveHud.BlobCap(sees, sees.Screen[help], keys, overmind: false));

        // H: the info window, closed first, opens again
        UiWindowState Info() => sees.UiWindows.Values.SingleOrDefault(v => v.Interface == "AntagInfoBlob");
        Assert.NotNull(Info());
        Assert.True(blob.Session.UiClose(Info().Window));
        w.Run(Second / 2);
        Assert.Null(Info());
        Assert.Equal<(PlayAction?, long)>((PlayAction.BlobHelp, help), Press(blob, keys, "H"));
        w.Run(Second / 2);
        Assert.NotNull(Info());

        // Q before placement: tg's Place Blob Core, on the eye's tile (a blobstart with open floor around it, as BlobOvermindGameplayTests)
        turf start = In(w, () => (turf)Dm.each<turf>(GLOB.blobstart).Where(t => Clear(t) && Dm.each<turf>(range(1, t)).Count(Clear) >= 9).OrderBy(t => t.dm_id).First());
        Do(w, () =>
        {
            Waiting.NoSleep(om.forceMove(start));
            om.manualplace_min_time = Dm.world.time - 1; // the test hook: tg's minute before manual placement
        });
        w.Run(2);
        Assert.Equal(PlayAction.BlobJumpToCore, Press(blob, keys, "Q").Action);
        w.Run(Second / 2);
        obj_structure_blob_special_core core = In(w, () => om.blob_core);
        Assert.True(core != null, "Q placed the core; chat: " + string.Join(" | ", chat.TakeLast(5)));
        Assert.Same(start, In(w, () => core.loc));
        int cz = In(w, () => (int)core.z);

        // a blob tile beside the core (a click, as the overmind expands), then 4 on it builds a node, with the power for it
        turf site = In(w, () => new float[] { Dm.NORTH, Dm.EAST, Dm.SOUTH, Dm.WEST }.Select(d => get_step(start, d) as turf).First(t => t != null && Clear(t)));
        (int sx, int sy) = In(w, () => ((int)site.x, (int)site.y));
        Assert.True(blob.Session.Click(new ClickTarget(TargetKind.Turf, 0, sx, sy, cz), ClickButton.Left, ClickModifiers.None));
        w.Run(Second / 2);
        Assert.True(In(w, () => Dm.locate<obj_structure_blob>(site)) is obj_structure_blob_normal, "the click grew a blob tile; chat: " + string.Join(" | ", chat.TakeLast(5)));
        Do(w, () =>
        {
            om.blob_points = om.max_blob_points;
            Waiting.NoSleep(om.forceMove(site));
        });
        w.Run(2);
        float before = In(w, () => om.blob_points);
        Assert.Equal<(PlayAction?, long)>((PlayAction.BlobNode, expected[PlayAction.BlobNode]), Press(blob, keys, "Key4"));
        w.Run(Second / 2);
        Assert.True(In(w, () => Dm.locate<obj_structure_blob>(site)) is obj_structure_blob_special_node, "4 built a node; chat: " + string.Join(" | ", chat.TakeLast(5)));
        Assert.InRange(In(w, () => om.blob_points), before - BLOB_STRUCTURE_NODE_COST, before - BLOB_STRUCTURE_NODE_COST + 10f); // the node's price (the core may pulse in a point or two meanwhile)

        // Q after placement: jump to core, from the far side of the blob
        Do(w, () => Waiting.NoSleep(om.forceMove(get_step(site, get_dir(start, site)))));
        w.Run(2);
        Assert.NotSame(start, In(w, () => get_turf(om)));
        Assert.Equal(PlayAction.BlobJumpToCore, Press(blob, keys, "Q").Action);
        w.Run(Second / 2);
        Assert.Same(In(w, () => core.drop_location()), In(w, () => get_turf(om)));

        foreach (Exception e in runtimes)
            _output.WriteLine("runtime: " + e);
        Assert.All(runtimes, e => Assert.True(e is NullReferenceException && e.StackTrace.Contains("datum_reagent.expose_mob", StringComparison.Ordinal), e.ToString()));
    }
}
