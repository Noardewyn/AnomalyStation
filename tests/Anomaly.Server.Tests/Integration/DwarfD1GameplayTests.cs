using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.DwarfDefines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Dwarf D1 (DV931, docs/ai/specs/dwarf.md) through the real server: the lobby's Character Setup offers the dwarf (the port's roundstart
/// list after tg's), a player picks it and starts the round as a dwarf; another client sees a dwarf drawn with tg's dwarf height filters
/// and 1.08 wide (still so after he lies down and gets up); and a dwarf walks ten tiles at 0.90 of a human's speed.
/// </summary>
public class DwarfD1GameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;
    private const double East = -Math.PI / 2; // Godot's yaw: 0 looks north, +90 degrees west

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static TguiWindow Window(TguiWindows windows, ReplicaWorld replica, string @interface)
    {
        windows.Sync(replica.UiWindows, 1280, 720, 1);
        return windows.Open.FirstOrDefault(x => x.Interface == @interface);
    }

    [Fact]
    public void A_player_picks_the_dwarf_in_character_setup_and_starts_the_round_as_one()
    {
        const ulong seed = 25201;
        var config = new ServerConfig { Seed = seed, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, Lobby = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 8000 }, config, strict: false);
        for (int i = 0; i < 10 * Second && In(w, () => GlobalProcs.SSticker.current_state) < GAME_STATE_PREGAME; i++)
            w.Run(1);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        ReplicaWorld replica = alice.Session.Replica;
        var windows = new TguiWindows
        {
            SendAct = (window, action, parameters) => alice.Session.UiAct(window, action, parameters),
            SendClose = window => alice.Session.UiClose(window),
        };
        w.Run(Second / 2);
        Window(windows, replica, Limits.LobbyUiInterface).Context.Act("character_setup");
        w.Run(Second / 2);
        TguiWindow prefs = Window(windows, replica, "PreferencesMenu");
        Assert.NotNull(prefs);
        Assert.Equal(0, w.Host.SessionOf(1).UiWindowsDropped);

        // the species page lists the dwarf, with its name, description, lore and perks
        UiValue species = prefs.Context.Data.Get("constant_data")?.Get("species");
        output.WriteLine("species on the client: " + string.Join(", ", species?.Fields.Select(f => f.Key) ?? []));
        UiValue dwarf = species?.Get(SPECIES_DWARF);
        Assert.NotNull(dwarf);
        Assert.Equal("Dwarf", dwarf.Str("name"));
        Assert.False(string.IsNullOrEmpty(dwarf.Str("desc")));
        Assert.NotEmpty(dwarf.Get("lore")?.Items ?? []);
        Assert.Contains(dwarf.Get("perks")?.Get("positive")?.Items ?? [], p => p.Str("name") == "Stout Frame");

        // the character preview as a human, then as a dwarf: tg's one height filter on the whole mannequin (preferences_setup.dm:129,
        // dummy.dm:102) draws the dwarf 5 rows shorter, hair and beard included
        string iconRoot = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        AppearanceCompositor compositor = iconRoot == null ? null : new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(iconRoot)));
        string mapRef = prefs.Context.Data.Str("character_preview_view", null);
        Assert.False(string.IsNullOrEmpty(mapRef));
        TableRef Preview() => replica.Screen.Values.Single(e => e.ScreenLoc?.StartsWith(mapRef + ":", StringComparison.Ordinal) == true).Appearance;
        int PreviewRows() => compositor == null ? 0 : DrawnRows(compositor, new Tables(replica), Preview(), rootOffset: true);
        prefs.Context.Act("set_preference", ("preference", "species"), ("value", SPECIES_HUMAN));
        w.Run(Second / 2);
        prefs = Window(windows, replica, "PreferencesMenu");
        Assert.Equal(SPECIES_HUMAN, prefs.Context.Data.Get("character_preferences")?.Get("misc")?.Str("species"));
        int humanPreview = PreviewRows();

        prefs.Content.Walk().Single(n => n.Kind == UiKind.Button && n.Tooltip == "Species").OnClick();
        prefs = Window(windows, replica, "PreferencesMenu");
        prefs.Content.Walk().Single(n => n.Kind == UiKind.Button && n.Key == "species:" + SPECIES_DWARF).OnClick();
        w.Run(Second / 2);
        prefs = Window(windows, replica, "PreferencesMenu");
        Assert.Equal(SPECIES_DWARF, prefs.Context.Data.Get("character_preferences")?.Get("misc")?.Str("species"));
        if (compositor != null)
        {
            int dwarfPreview = PreviewRows();
            output.WriteLine($"preview rows: human {humanPreview}, dwarf {dwarfPreview}");
            Assert.Equal(humanPreview - 5, dwarfPreview);
            // the filter is on the mannequin as a whole, not per overlay (the dummy's apply_height)
            Assert.True(replica.TryGetAppearance(Preview(), out AppearanceEntry look));
            Assert.Equal(new[] { 2f, 3f }, (look.Filters ?? []).Where(x => x.Kind == FilterKind.Displace).Select(x => x.Size).ToArray());
        }

        Window(windows, replica, Limits.LobbyUiInterface).Context.Act("ready_toggle");
        w.Run(Second / 2);
        alice.Session.DevCommand("startnow");
        for (int i = 0; i < 20 * Second && In(w, () => GlobalProcs.SSticker.current_state) != GAME_STATE_PLAYING; i++)
            w.Run(1);
        w.Run(Second);
        Assert.Equal(GAME_STATE_PLAYING, In(w, () => GlobalProcs.SSticker.current_state));
        var body = Assert.IsType<mob_living_carbon_human>(w.MobOf(alice));
        Assert.IsType<datum_species_dwarf>(In(w, () => body.dna.species));
        Assert.Equal(datum_species_dwarf.Width, In(w, () => ((matrix)body.transform).a), 4);
        Assert.IsType<obj_item_organ_liver_dwarf>(In(w, () => body.get_organ_slot(ORGAN_SLOT_LIVER)));
        // and drawn short in the world: tg's dwarf height and its Gnome filters on the body's overlays
        Assert.Equal(HUMAN_HEIGHT_DWARF, In(w, () => body.mob_height));
        Assert.Equal(new HashSet<float> { 2f, 3f }, Seen(replica, body.dm_id).Displace);
    }

    // The client's ReplicaTables (godot/scripts/Render, not in this test project): the replica's tables for the compositor.
    private sealed class Tables(ReplicaWorld replica) : IAppearanceSource
    {
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => replica.TryGetAppearance(reference, out entry);
        public string ResolveString(TableRef reference) => replica.ResolveString(reference);
        public string ResolveResource(TableRef reference) => replica.ResolveResource(reference);
    }

    // How many pixel rows of an appearance's south picture are drawn, from the lowest to the highest opaque row
    private static int DrawnRows(AppearanceCompositor compositor, IAppearanceSource tables, TableRef appearance, bool rootOffset = false, byte dir = ByondDir.South)
    {
        Assert.True(compositor.TryCompose(tables, appearance, dir, 0, out ComposedRaster picture, rootOffset));
        Raster image = picture.Image;
        int top = -1, bottom = -1;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if ((image.Get(x, y) & 255) != 0)
                {
                    if (top < 0)
                        top = y;
                    bottom = y;
                    break;
                }
        return top < 0 ? 0 : bottom - top + 1;
    }

    // The client's view of an entity's appearance: its transform, and the sizes of the displacement filters on it and its overlays (tg's
    // apply_height puts the height filters on each limb's and each worn item's overlay)
    private static (float[] Transform, HashSet<float> Displace) Seen(ReplicaWorld replica, long id)
    {
        ReplicaEntity e = replica.Entities.Single(x => x.Id == id);
        Assert.True(replica.TryGetAppearance(e.State.Appearance, out AppearanceEntry root));
        var sizes = new HashSet<float>();
        var seen = new HashSet<TableRef>();
        void Walk(TableRef r)
        {
            if (!seen.Add(r) || !replica.TryGetAppearance(r, out AppearanceEntry a))
                return;
            foreach (FilterEntry f in a.Filters ?? [])
                if (f.Kind == FilterKind.Displace)
                    sizes.Add(f.Size);
            foreach (TableRef o in a.Underlays)
                Walk(o);
            foreach (TableRef o in a.Overlays)
                Walk(o);
        }
        Walk(e.State.Appearance);
        return (root.Transform, sizes);
    }

    [Fact]
    public void Another_player_sees_the_dwarfs_height_filters_and_width_and_the_dwarf_walks_slower()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 25202, TimeoutSteps = 1200 });
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => runtimes.Add(e.ToString());
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(10);
        (float[] humanTransform, HashSet<float> humanDisplace) = Seen(alice.Session.Replica, bobMob.dm_id);
        Assert.Empty(humanDisplace);
        // Bob's picture as a human, drawn by the client's compositor (without tg's converted icons, the picture checks are skipped)
        string iconRoot = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        AppearanceCompositor compositor = iconRoot == null ? null : new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(iconRoot)));
        var tables = new Tables(alice.Session.Replica);
        TableRef BobSeen() => alice.Session.Replica.Entities.Single(x => x.Id == bobMob.dm_id).State.Appearance;
        int humanRows = compositor == null ? 0 : DrawnRows(compositor, tables, BobSeen());
        int humanSide = compositor == null ? 0 : DrawnRows(compositor, tables, BobSeen(), dir: ByondDir.East);
        Assert.Equal(0, BodyEyes.HeightCut(alice.Session.Replica, BobSeen())); // a human of normal height: the standing eye

        using (w.World.Enter())
            bobMob.set_species(typeof(datum_species_dwarf));
        w.Run(10);
        (float[] transform, HashSet<float> displace) = Seen(alice.Session.Replica, bobMob.dm_id);
        output.WriteLine($"human transform {(humanTransform == null ? "none" : string.Join(" ", humanTransform))}; dwarf {string.Join(" ", transform ?? [])}, displace {string.Join(" ", displace)}");
        Assert.Equal(new HashSet<float> { 2f, 3f }, displace); // tg's Gnome_Cut_Torso (2) and Gnome_Cut_Legs (3)
        Assert.NotNull(transform);
        Assert.Equal(datum_species_dwarf.Width, transform[0], 4);
        Assert.Equal(1f, transform[4], 4);

        // the client's compositor draws the whole dwarf shorter: the Gnome filters displace the limbs and the clothes by tg's 5 of 29 rows,
        // the hair and the beard ride down by pixel_z (5), the shoes stay rooted
        if (compositor != null)
        {
            int dwarfRows = DrawnRows(compositor, tables, BobSeen()), dwarfSide = DrawnRows(compositor, tables, BobSeen(), dir: ByondDir.East);
            output.WriteLine($"drawn rows of Bob's picture: human {humanRows} (side {humanSide}), dwarf {dwarfRows} (side {dwarfSide})");
            Assert.Equal(humanRows - 5, dwarfRows);
            Assert.Equal(humanSide - 5, dwarfSide); // and from the side

            // tg's dwarfism on a dwarf (DV931): the Gnome cut once more, 10 rows; the other client sees the doubled filters, and the eye drops
            // to 19/29 of the standing eye
            using (w.World.Enter())
                Waiting.NoSleep(bobMob.dna.add_mutation(typeof(datum_mutation_dwarfism), MUTATION_SOURCE_ACTIVATED));
            w.Run(10);
            Assert.Equal(new HashSet<float> { 4f, 6f }, Seen(alice.Session.Replica, bobMob.dm_id).Displace);
            int doubleRows = DrawnRows(compositor, tables, BobSeen());
            output.WriteLine($"a dwarf with dwarfism: {doubleRows} rows");
            Assert.Equal(humanRows - 10, doubleRows);
            Assert.Equal(10, BodyEyes.HeightCut(alice.Session.Replica, BobSeen()));
            Assert.Equal(CameraLayer.StandingEye * 19 / 29, BodyEyes.For("/mob/living/carbon/human", doubleRows * 0.05f, heightCut: 10).Value, 4);
            using (w.World.Enter())
                Waiting.NoSleep(bobMob.dna.remove_mutation(typeof(datum_mutation_dwarfism), MUTATION_SOURCE_ACTIVATED));
            w.Run(10);
            Assert.Equal(dwarfRows, DrawnRows(compositor, tables, BobSeen()));

            // Q17: the client's first-person eye reads the body's height from its filters, not from the picture's top: with a huge afro the
            // picture is taller, the eye is the same 24/29 of the standing eye
            Assert.Equal(5, BodyEyes.HeightCut(alice.Session.Replica, BobSeen()));
            using (w.World.Enter())
                bobMob.set_hairstyle("Afro (Huge)", update: 1);
            w.Run(5);
            int afroRows = DrawnRows(compositor, tables, BobSeen());
            output.WriteLine($"dwarf rows with a huge afro {afroRows}");
            Assert.True(afroRows > dwarfRows, "the afro makes the picture taller");
            Assert.Equal(5, BodyEyes.HeightCut(alice.Session.Replica, BobSeen()));
            Assert.Equal(CameraLayer.StandingEye * 24 / 29, BodyEyes.For("/mob/living/carbon/human", afroRows * 0.05f, heightCut: 5).Value, 4);
        }

        // a dwarf made as one (tg's species subtype, as the spawn panel makes it) is drawn short too: his species is set in human/Initialize
        // before the TRAIT_DWARF signal is registered, so the species updates the height itself
        var spawned = In(w, () => Dm.@new<mob_living_carbon_human_species_dwarf>(bobMob.loc));
        w.Run(10);
        Assert.Equal(HUMAN_HEIGHT_DWARF, In(w, () => spawned.mob_height));
        Assert.True(In(w, () => HAS_TRAIT(spawned, TRAIT_PASSTABLE)), "the spawned dwarf walks under tables (on_dwarf_trait)");
        Assert.Equal(new HashSet<float> { 2f, 3f }, Seen(alice.Session.Replica, spawned.dm_id).Displace);
        using (w.World.Enter())
            qdel(spawned);
        w.Run(2);

        // he lies down and gets up: still 1.08 wide on the other client
        using (w.World.Enter())
            Waiting.NoSleep(bobMob.set_resting(1, silent: 1, instant: 1));
        w.Run(Second);
        using (w.World.Enter())
            Waiting.NoSleep(bobMob.set_resting(0, silent: 1, instant: 1));
        w.Run(3 * Second);
        Assert.Equal(0f, In(w, () => bobMob.lying_angle));
        transform = Seen(alice.Session.Replica, bobMob.dm_id).Transform;
        Assert.Equal(datum_species_dwarf.Width, transform[0], 3);
        Assert.Equal(1f, transform[4], 3);
        Assert.Equal(0f, transform[1], 3);
        Assert.Equal(0f, transform[3], 3);

        // ten tiles east, as a dwarf and then as a human
        (int x0, int y0) = In(w, () =>
        {
            for (int y = 2; y < 52; y++)
                for (int x = 2; x < 40; x++)
                    if (Enumerable.Range(x, 11).All(cx => Builtins.locate(cx, y, (int)Dm.num(bobMob.z)) is turf_open t && t is not turf_open_space && !Dm.truthy(t.density)
                        && !Dm.truthy(Waiting.NoSleep(t.is_blocked_turf(1)))))
                        return (x, y);
            return (0, 0);
        });
        Assert.NotEqual(0, x0);
        int Walk()
        {
            using (w.World.Enter())
                Waiting.NoSleep(bobMob.forceMove(Builtins.locate(x0, y0, (int)Dm.num(bobMob.z))));
            w.Run(Second);
            bob.Yaw = East;
            bob.Keys = MoveKeys.Forward;
            int ticks = 0;
            while (ticks < 40 * Second && In(w, () => bobMob.x) < x0 + 10)
            {
                w.Run(1);
                ticks++;
            }
            bob.Keys = MoveKeys.None;
            w.Run(Second);
            output.WriteLine($"walk from ({x0},{y0}) to {In(w, () => (bobMob.x, bobMob.y))} in {ticks}; mods {In(w, () => string.Join(",", Dm.each(bobMob.movespeed_modification).Select(Dm.str)))} stat {In(w, () => bobMob.stat)} body {In(w, () => bobMob.body_position)} mob {w.MobOf(bob)?.dm_id} {bobMob.dm_id}");
            return ticks;
        }
        float dwarfSlowdown = In(w, () => Dm.num(bobMob.cached_multiplicative_slowdown));
        int dwarfTicks = Walk();
        using (w.World.Enter())
            bobMob.set_species(typeof(datum_species_human));
        w.Run(5);
        float humanSlowdown = In(w, () => Dm.num(bobMob.cached_multiplicative_slowdown));
        int humanTicks = Walk();
        output.WriteLine($"ten tiles: human {humanTicks} ticks (slowdown {humanSlowdown}), dwarf {dwarfTicks} ticks (slowdown {dwarfSlowdown})");
        Assert.Equal(humanSlowdown + 0.17f, dwarfSlowdown, 3);
        Assert.True(humanTicks < 40 * Second && dwarfTicks < 40 * Second, "a walker did not arrive");
        // speed is 1 / slowdown (DV15): the dwarf's ten tiles take 1.67 / 1.5 as long, 0.90x the speed
        Assert.InRange((float)humanTicks / dwarfTicks, 0.85f, 0.95f);
        Assert.True(runtimes.Count == 0, string.Join("\n\n", runtimes.Take(3)));
    }
}
