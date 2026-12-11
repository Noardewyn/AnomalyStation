using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Net;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Package 6b (ui-overhaul.md section 21): a xenomorph's picture is one image, so its shots read the authored zone map of its frame. A spawned
/// hunter takes a fixture map (not the shipped file): a shot through a painted pixel sets that zone, a shot through a pixel no zone is painted on
/// misses the body part (a tail), and the server's zone of every pixel of every fixture frame is the client's (the zone the client's map gives,
/// the limb tg names for it).
/// </summary>
public class ShotGeometryAuthoredZoneTests(ITestOutputHelper output)
{
    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void In(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    // The picture's file as the server names it (ShotGeometry's FileOf for a plain resource or path)
    private static string IconPath(object icon) => icon switch
    {
        DmResource resource => resource.Path,
        string path => path,
        _ => null,
    };

    // The tg limb a client zone names (the server's zone strings; eyes, mouth and groin are their head's and chest's)
    private static string TgLimb(AimZone zone) => BodyZoneMap.LimbOf(zone) switch
    {
        AimZone.Head => BODY_ZONE_HEAD,
        AimZone.Chest => BODY_ZONE_CHEST,
        AimZone.LeftArm => BODY_ZONE_L_ARM,
        AimZone.RightArm => BODY_ZONE_R_ARM,
        AimZone.LeftLeg => BODY_ZONE_L_LEG,
        AimZone.RightLeg => BODY_ZONE_R_LEG,
        _ => null,
    };

    // A frame with every zone in a pattern (eyes, mouth and groin included) and clear pixels; the 32 by 32 ones are south frames
    private static AuthoredZoneMap Patterned(string icon, string state, byte dir, int width, int height, int offset)
    {
        var cells = new byte[width * height];
        for (int row = 0; row < height; row++)
            for (int col = 0; col < width; col++)
                cells[row * width + col] = (byte)((col * col + row * 5 + offset) % 10);
        return new AuthoredZoneMap(icon, state, dir, width, height, 0, false, cells);
    }

    // A frame with only the body parts painted (no eyes, mouth or groin): the derivation of those applies
    private static AuthoredZoneMap LimbsOnly(string icon, string state, byte dir)
    {
        var cells = new byte[32 * 32];
        for (int row = 0; row < 32; row++)
            for (int col = 0; col < 32; col++)
                cells[row * 32 + col] = (byte)(row < 8 && col >= 13 && col < 18 ? 1 : row >= 8 && row < 21 && col >= 11 && col < 20 ? 2 : (col + row) % 7 == 0 ? 3 : 0);
        return new AuthoredZoneMap(icon, state, dir, 32, 32, 0, false, cells);
    }

    // A 64-row queen's south frame with the head (its crest included) on rows 0 to 31 and the chest under it from row 32, the limbs and no face: the
    // client derives the eyes, the mouth and the groin from it, and each must land on the server's head or chest
    private static AuthoredZoneMap QueenLimbsOnly(string icon, string state)
    {
        var cells = new byte[64 * 64];
        for (int row = 0; row < 64; row++)
            for (int col = 0; col < 64; col++)
                cells[row * 64 + col] = (byte)(row < 32 && col >= 16 && col < 48 ? 1 : row >= 32 && col >= 8 && col < 56 ? 2 : row >= 24 && row < 32 && col < 8 ? 3 : 0);
        return new AuthoredZoneMap(icon, state, 2, 64, 64, 0, false, cells);
    }

    [Fact]
    public void The_server_zone_of_every_pixel_of_every_authored_frame_is_the_client_zone()
    {
        const string alien = "icons/mob/nonhuman-player/alien.dmi", queen = "icons/mob/nonhuman-player/alienqueen.dmi";
        AuthoredZoneMap[] frames =
        {
            Patterned(alien, "alienh", 2, 32, 32, 0),
            Patterned(alien, "aliend", 4, 32, 32, 3),
            Patterned(queen, "alienq", 8, 64, 64, 1),
            Patterned("icons/mob/nonhuman-player/alienleap.dmi", "alienh_leap", 1, 48, 32, 2),
            LimbsOnly(alien, "larva0", 2),
            QueenLimbsOnly(queen, "alienq"),
        };
        int compared = 0;
        foreach (AuthoredZoneMap frame in frames)
        {
            BodyZoneMap client = BodyZoneMap.FromAuthored(frame);
            for (int y = 1; y <= frame.Height; y++)
                for (int x = 1; x <= frame.Width; x++)
                {
                    string server = frame.LimbAt(x - 1, y - 1);
                    Assert.Equal(TgLimb(client.At(x, y)), server);
                    compared++;
                }
        }
        Assert.Equal(32 * 32 * 3 + 64 * 64 * 2 + 48 * 32, compared);
    }

    [Fact]
    public void ZoneAt_of_a_painted_pixel_of_a_spawned_xenomorph_is_its_zone_and_of_a_tail_is_none()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 71, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(5);
        mob_living_carbon_alien hunter = null;
        string file = null, state = null;
        In(w, () =>
        {
            hunter = (mob_living_carbon_alien)DevCommands.Spawn(typeof(mob_living_carbon_alien_adult_hunter), aliceMob.loc as turf, 1, 2, out _).Single();
            if (hunter.ai_controller is datum ai)
                qdel(ai);
            file = IconPath(hunter.icon);
            state = hunter.icon_state;
        });
        Assert.NotNull(file);
        Assert.NotNull(state);

        // the front frame: the right arm (4) at the top-left pixel, the head (1) at (16, 26); every other pixel is a tail (0), a clear one
        var cells = new byte[32 * 32];
        cells[0] = 4;
        cells[(32 - 26) * 32 + 15] = 1;
        var fixture = new AuthoredZoneMaps();
        fixture.Set(new AuthoredZoneMap(file, state, 2, 32, 32, 0, false, cells));
        using (AuthoredZoneMaps.Scope(fixture))
        {
            // tg's icon coordinates: (1, 32) is the top-left pixel of the frame, (16, 26) the head pixel above the middle
            Assert.Equal(BODY_ZONE_R_ARM, In(w, () => ShotGeometry.ZoneAt(hunter, ByondDir.South, 1, 32)));
            Assert.Equal(BODY_ZONE_HEAD, In(w, () => ShotGeometry.ZoneAt(hunter, ByondDir.South, 16, 26)));
            Assert.True(In(w, () => ShotGeometry.ZoneAt(hunter, ByondDir.South, 2, 32)) == null, "a tail pixel is not a body part: the shot passes through");
            // the north frame has no map: the xenomorph's frame is then the 2D rule's (no zone from the table)
            Assert.Null(In(w, () => ShotGeometry.ZoneAt(hunter, ByondDir.North, 16, 26)));
        }
        output.WriteLine($"hunter picture {file}:{state}");

        // with no map at all the same frame has no zone: the 2D rule applies
        Assert.Null(In(w, () => ShotGeometry.ZoneAt(hunter, ByondDir.South, 1, 32)));
    }

    [Fact]
    public void ZoneAt_of_a_frame_with_every_zone_clear_is_none()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 72, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(5);
        mob_living_carbon_alien hunter = null;
        In(w, () => hunter = (mob_living_carbon_alien)DevCommands.Spawn(typeof(mob_living_carbon_alien_adult_hunter), aliceMob.loc as turf, 1, 2, out _).Single());
        string file = IconPath(hunter.icon), state = hunter.icon_state;
        var fixture = new AuthoredZoneMaps();
        fixture.Set(new AuthoredZoneMap(file, state, 2, 32, 32, 0, false, new byte[32 * 32]));
        using (AuthoredZoneMaps.Scope(fixture))
            Assert.Null(In(w, () => ShotGeometry.ZoneAt(hunter, ByondDir.South, 16, 26)));
    }

    // A spawned hunter on the player's tile with its AI off (the picture tests' setup)
    private static mob_living_carbon_alien SpawnHunter(RealHeadlessWorld w, RealHeadlessWorld.Player alice)
    {
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        return In(w, () =>
        {
            var hunter = (mob_living_carbon_alien)DevCommands.Spawn(typeof(mob_living_carbon_alien_adult_hunter), aliceMob.loc as turf, 1, 2, out _).Single();
            if (hunter.ai_controller is datum ai)
                qdel(ai);
            return hunter;
        });
    }

    // One map of a frame on all four directions (the same cells): the shot hits whichever frame the viewer's side picks
    private static AuthoredZoneMaps Everywhere(string file, string state, byte[] cells)
    {
        var maps = new AuthoredZoneMaps();
        foreach (byte dir in new byte[] { 1, 2, 4, 8 })
            maps.Set(new AuthoredZoneMap(file, state, dir, 32, 32, 0, false, cells, 4));
        return maps;
    }

    // The centre the server aims at (ShotGeometry's CentreOf): the motion state's point for a moving mob, else its tile's centre, plus its pixel offsets
    private static (double X, double Y) CentreOf(mob_living target)
    {
        double ox = target.pixel_x * ShotGeometry.MobScale, oy = target.pixel_y * ShotGeometry.MobScale;
        if (World.CurrentOrNull is World world && LocomotionSeam.TryGetState(world, target.dm_id, out Anomaly.Core.Motion.MotionState state, out _) && target.loc is turf)
            return (state.X / 8.0 + ox, state.Y / 8.0 + oy);
        return (Dm.num(target.x) * ShotGeometry.PixelsPerTile + ox, Dm.num(target.y) * ShotGeometry.PixelsPerTile + oy);
    }

    // A hitscan shot along angle (the heading in degrees) through the target's picture at tg's icon pixel (iconX, iconY), its line starting
    // originDistance pixels back along the heading (negative: from beyond the target). Returns Cross's result and zone.
    private static (ShotGeometry.Crossing Result, string Zone) CrossAt(RealHeadlessWorld w, mob_living target, double angle, double iconX, double iconY, double originDistance = 160)
        => In(w, () =>
        {
            (double cx, double cy) = CentreOf(target);
            (double ux, double uy) = ShotGeometry.Heading(angle);
            double lateral = (iconX - 0.5 - 16) * ShotGeometry.MobScale, height = (iconY - 0.5) * ShotGeometry.MobScale;
            double px = cx + uy * lateral, py = cy - ux * lateral;
            var p = Dm.@new<obj_projectile_beam_emitter_hitscan>(target.loc as turf);
            p.angle = (float)angle;
            p.dm_aimed = true;
            p.dm_shot = true;
            p.dm_origin_x = (float)(px - ux * originDistance);
            p.dm_origin_y = (float)(py - uy * originDistance);
            p.dm_slope = 0;
            p.dm_origin_h = (float)height;
            ShotGeometry.Crossing result = ShotGeometry.Cross(p, target, out string zone);
            qdel(p);
            return (result, zone);
        });

    [Fact]
    public void Cross_through_a_painted_pixel_hits_its_zone_and_through_a_tail_passes_through()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 75, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(5);
        mob_living_carbon_alien hunter = SpawnHunter(w, alice);
        string file = IconPath(hunter.icon), state = hunter.icon_state;
        var cells = new byte[32 * 32];
        cells[(32 - 26) * 32 + 15] = 1; // the head at tg's (16, 26); every other pixel is a tail, clear
        using (AuthoredZoneMaps.Scope(Everywhere(file, state, cells)))
        {
            (ShotGeometry.Crossing hit, string zone) = CrossAt(w, hunter, 90, 16, 26);
            Assert.Equal(ShotGeometry.Crossing.Hit, hit);
            Assert.Equal(BODY_ZONE_HEAD, zone);
            (ShotGeometry.Crossing tail, string none) = CrossAt(w, hunter, 90, 2, 32);
            Assert.Equal(ShotGeometry.Crossing.Miss, tail);
            Assert.Null(none);
        }
    }

    [Fact]
    public void Cross_of_a_xenomorph_with_no_map_is_not_applicable_so_the_shot_takes_the_2D_rule()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 77, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(5);
        mob_living_carbon_alien hunter = SpawnHunter(w, alice);
        using (AuthoredZoneMaps.Scope(new AuthoredZoneMaps()))
            Assert.Equal(ShotGeometry.Crossing.NotApplicable, CrossAt(w, hunter, 90, 16, 26).Result);
    }

    [Fact]
    public void Cross_from_behind_the_line_misses_even_through_a_painted_pixel()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 78, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(5);
        mob_living_carbon_alien hunter = SpawnHunter(w, alice);
        string file = IconPath(hunter.icon), state = hunter.icon_state;
        var cells = new byte[32 * 32];
        cells[(32 - 26) * 32 + 15] = 1;
        using (AuthoredZoneMaps.Scope(Everywhere(file, state, cells)))
        {
            Assert.Equal(ShotGeometry.Crossing.Hit, CrossAt(w, hunter, 90, 16, 26).Result); // the same shot from in front of the line hits
            Assert.Equal(ShotGeometry.Crossing.Miss, CrossAt(w, hunter, 90, 16, 26, originDistance: -160).Result);
        }
    }

    [Fact]
    public void A_one_direction_lying_state_is_shot_at_the_frame_the_client_draws_from_every_side()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 76, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(5);
        mob_living_carbon_alien hunter = SpawnHunter(w, alice);
        In(w, () =>
        {
            hunter.icon_state = "alienh_dead"; // a one-direction state: the client draws its south frame from every side
            hunter.body_position = LYING_DOWN;
        });
        string file = IconPath(hunter.icon), state = hunter.icon_state;
        var maps = new AuthoredZoneMaps();
        maps.Set(new AuthoredZoneMap(file, state, 2, 32, 32, 0, false, Enumerable.Repeat((byte)1, 32 * 32).ToArray(), 1));
        Assert.Equal(1, maps.DirsOf(file, state));
        using (AuthoredZoneMaps.Scope(maps))
            foreach (double angle in new double[] { 90, 270, 0, 180 }) // both sides, then the front and the back
            {
                (ShotGeometry.Crossing result, string zone) = CrossAt(w, hunter, angle, 16, 16);
                Assert.True(result == ShotGeometry.Crossing.Hit, $"a shot from {angle} degrees: {result}, the south frame is the only one with a map");
                Assert.Equal(BODY_ZONE_HEAD, zone);
            }
        // the client's rule for a one-direction icon and the server's agree: south whatever the side
        Assert.Equal(ByondDir.South, BillboardMath.ChooseLyingDir(0, 10, 10, 10, 5, 1, limp: false));
        Assert.Equal(BillboardMath.ChooseLyingDir(0, 10, 10, 10, 5, 1, limp: false), ShotGeometry.ChooseLyingDir(0, 10, 10, 10, 5, limp: false, directions: 1));
    }

    // A xenomorph's picture as the client's tables describe it: a root state with the given overlays (each an entry of an icon and a state)
    private sealed class PictureTables : IAppearanceSource
    {
        private readonly Dictionary<TableRef, AppearanceEntry> _entries = new();
        private readonly Dictionary<TableRef, string> _strings = new();
        private uint _next = 1;

        public TableRef Text(string value)
        {
            TableRef reference = TableRef.Public(_next++);
            _strings[reference] = value;
            return reference;
        }

        public TableRef Entry(string icon, string state, params TableRef[] overlays)
        {
            TableRef reference = TableRef.Public(_next++);
            var entry = new AppearanceEntry { Icon = Text(icon), IconState = Text(state) };
            foreach (TableRef overlay in overlays)
                entry.Overlays.Add(overlay);
            _entries[reference] = entry;
            return reference;
        }

        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => _entries.TryGetValue(reference, out entry!);
        public string ResolveString(TableRef reference) => _strings[reference];
        public string ResolveResource(TableRef reference) => _strings[reference];
    }

    // Package 6b, client and server agree on the frame: the root state's own count (1 or 4) picks it, so a one-direction picture with a
    // four-direction overlay is drawn and shot at its south frame from every side, while the client's appearance-wide count stays 4.
    [Theory]
    [InlineData("alienother", false, 1)] // standing, one direction
    [InlineData("alienh_dead", true, 1)] // lying, one direction
    [InlineData("alienh", false, 4)]
    [InlineData("alienh", true, 4)]
    public void A_xenomorph_is_aimed_at_the_frame_the_client_draws_from_every_side(string state, bool lying, int dirs)
    {
        string root = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (root == null)
            return; // no tg icons here
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 79, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(5);
        mob_living_carbon_alien hunter = SpawnHunter(w, alice);
        In(w, () =>
        {
            hunter.icon_state = state;
            hunter.body_position = lying ? LYING_DOWN : STANDING_UP;
        });
        string file = IconPath(hunter.icon);

        // the frame of each direction is one zone (a one-direction state has only its south frame): north the head, south the chest,
        // east the left arm, west the right arm
        var frames = dirs == 1
            ? new[] { ((byte)ByondDir.South, AimZone.Head) }
            : new[] { ((byte)ByondDir.North, AimZone.Head), ((byte)ByondDir.South, AimZone.Chest), ((byte)ByondDir.East, AimZone.LeftArm), ((byte)ByondDir.West, AimZone.RightArm) };
        var maps = new AuthoredZoneMaps();
        foreach ((byte dir, AimZone zone) in frames)
            maps.Set(new AuthoredZoneMap(file, state, dir, 32, 32, 0, false, Enumerable.Repeat((byte)zone, 32 * 32).ToArray(), dirs));

        // the client's picture: the root state, and an overlay of a four-direction state of the same sheet
        var tables = new PictureTables();
        TableRef overlay = tables.Entry(file, "alienh");
        TableRef picture = tables.Entry(file, state, overlay);
        var compositor = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        int clientDirs = compositor.Directions(tables, picture);
        Assert.Equal(4, clientDirs); // the appearance's largest count, the one the client's billboard choice is given

        var served = new HashSet<string>();
        using (AuthoredZoneMaps.Scope(maps))
            foreach (double angle in new double[] { 0, 45, 90, 135, 180, 225, 270, 315 })
            {
                (double cx, double cy, byte yaw) = In(w, () =>
                {
                    (double x, double y) = CentreOf(hunter);
                    return (x, y, ShotGeometry.YawOfDir((byte)Dm.num(hunter.dir)));
                });
                (double ux, double uy) = ShotGeometry.Heading(angle);
                double viewerX = cx - ux, viewerY = cy - uy; // the viewer stands where the shot starts (Cross's viewer point)
                byte clientDir = lying
                    ? BillboardMath.ChooseLyingDir(yaw, cx, cy, viewerX, viewerY, clientDirs, limp: false)
                    : BillboardMath.ChooseDir(yaw, cx, cy, viewerX, viewerY, clientDirs);
                AimZone client = BodyZoneAim.ZoneAt(tables, compositor, picture, clientDir, 16, 16);

                (ShotGeometry.Crossing result, string server) = CrossAt(w, hunter, angle, 16, 16);
                Assert.Equal(ShotGeometry.Crossing.Hit, result);
                Assert.NotNull(server);
                Assert.True(TgLimb(client) == server, $"a shot from {angle} degrees: the client draws the frame of {clientDir} and finds {client}, the server shoots {server}");
                served.Add(server);
            }

        if (dirs == 1)
            Assert.Equal(new[] { BODY_ZONE_HEAD }, served); // the one frame, from every side
        else if (!lying)
            Assert.True(served.Count > 1, "a standing four-direction picture shows another frame from another side");
    }

    // Client side only (no server shot): a billboard diagonal, which an eight-direction overlay makes, looks up the root's frame the sheet draws for it,
    // the horizontal side of a four-direction root. The cardinal dirs look up their own frames.
    [Fact]
    public void A_diagonal_of_an_eight_direction_overlay_on_a_four_direction_root_looks_up_the_horizontal_side()
    {
        string root = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (root == null)
            return; // no tg icons here
        const string alien = "icons/mob/nonhuman-player/alien.dmi";
        var maps = new AuthoredZoneMaps();
        foreach ((byte dir, AimZone zone) in new[] { ((byte)ByondDir.North, AimZone.Head), ((byte)ByondDir.South, AimZone.Chest), ((byte)ByondDir.East, AimZone.LeftArm), ((byte)ByondDir.West, AimZone.RightArm) })
            maps.Set(new AuthoredZoneMap(alien, "alienh", dir, 32, 32, 0, false, Enumerable.Repeat((byte)zone, 32 * 32).ToArray(), 4));
        var tables = new PictureTables();
        TableRef picture = tables.Entry(alien, "alienh", tables.Entry("icons/effects/blood.dmi", "splatter1"));
        var compositor = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        Assert.Equal(8, compositor.Directions(tables, picture)); // the billboard is drawn from eight sectors
        using (AuthoredZoneMaps.Scope(maps))
        {
            Assert.Equal(AimZone.Chest, BodyZoneAim.ZoneAt(tables, compositor, picture, ByondDir.South, 16, 16));
            Assert.Equal(AimZone.Head, BodyZoneAim.ZoneAt(tables, compositor, picture, ByondDir.North, 16, 16));
            Assert.Equal(AimZone.LeftArm, BodyZoneAim.ZoneAt(tables, compositor, picture, ByondDir.NorthEast, 16, 16)); // the east side
            Assert.Equal(AimZone.LeftArm, BodyZoneAim.ZoneAt(tables, compositor, picture, ByondDir.SouthEast, 16, 16));
            Assert.Equal(AimZone.RightArm, BodyZoneAim.ZoneAt(tables, compositor, picture, ByondDir.NorthWest, 16, 16)); // the west side
            Assert.Equal(AimZone.RightArm, BodyZoneAim.ZoneAt(tables, compositor, picture, ByondDir.SouthWest, 16, 16));
        }
    }

    // The client's view of the appearance tables (the adapter the picture tests of the client folder use).
    private sealed class ReplicaTables(ReplicaWorld replica) : IAppearanceSource
    {
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => replica.TryGetAppearance(reference, out entry);
        public string ResolveString(TableRef reference) => replica.ResolveString(reference);
        public string ResolveResource(TableRef reference) => replica.ResolveResource(reference);
    }

    [Fact]
    public void The_client_finds_on_a_spawned_xenomorphs_picture_the_zone_the_server_shoots_at_for_every_pixel()
    {
        string root = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (root == null)
            return; // no tg icons here
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 74, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(5);
        mob_living_carbon_alien hunter = null;
        In(w, () =>
        {
            hunter = (mob_living_carbon_alien)DevCommands.Spawn(typeof(mob_living_carbon_alien_adult_hunter), aliceMob.loc as turf, 1, 2, out _).Single();
            if (hunter.ai_controller is datum ai)
                qdel(ai);
        });
        w.Run(10);
        ReplicaEntity seen = alice.Session.Replica.Entities.Single(e => e.Id == hunter.dm_id);
        string file = IconPath(hunter.icon), state = hunter.icon_state;

        // a fixture with every zone of the body in a pattern, eyes, mouth and groin included: the client's map is the painted one, the server's its limbs
        var cells = new byte[32 * 32];
        for (int row = 0; row < 32; row++)
            for (int col = 0; col < 32; col++)
                cells[row * 32 + col] = (byte)((col * 3 + row * 7) % 10);
        var fixture = new AuthoredZoneMaps();
        fixture.Set(new AuthoredZoneMap(file, state, 2, 32, 32, 0, false, cells));
        var compositor = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        var tables = new ReplicaTables(alice.Session.Replica);
        int compared = 0, painted = 0;
        using (AuthoredZoneMaps.Scope(fixture))
            for (int y = 1; y <= 32; y++)
                for (int x = 1; x <= 32; x++)
                {
                    // the server's shot reads limbs (tg's deprecise_zone): the client's eyes, mouth and groin are their limbs here
                    AimZone client = BodyZoneMap.LimbOf(BodyZoneAim.ZoneAt(tables, compositor, seen.State.Appearance, ByondDir.South, (byte)x, (byte)y));
                    string server = In(w, () => ShotGeometry.ZoneAt(hunter, ByondDir.South, x, y));
                    Assert.True(AimedShotGameplayTests.Same(client, server), $"at {x},{y}: the client finds {client}, the server {server ?? "none"}");
                    if (server != null)
                        painted++;
                    compared++;
                }
        Assert.Equal(32 * 32, compared);
        Assert.True(painted > 0, "the frame has painted pixels, so the comparison is not of two empty maps");
    }
}
