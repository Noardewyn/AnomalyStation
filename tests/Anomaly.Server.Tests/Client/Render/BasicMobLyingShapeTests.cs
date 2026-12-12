using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Protocol;

namespace Anomaly.Server.Tests.Client.Render;

/// <summary>
/// DEVIATION(DV1082): a dead basic mob is drawn lying on its side only when its picture is taller than wide (by the drawn pixels, after the
/// picture's own transform). A wide or square one is drawn standing as main draws it, and the pick follows what is drawn.
/// </summary>
public class BasicMobLyingShapeTests
{
    private const string Alien = "/mob/living/basic/alien";
    private const string Human = "/mob/living/carbon/human";
    private const uint Opaque = 0xFFFFFFFF;

    // A picture of the given size with the rectangle [x0, x1) x [y0, y1) drawn.
    private static Raster Drawn(int width, int height, int x0, int y0, int x1, int y1)
    {
        var raster = new Raster(width, height);
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                raster.Set(x, y, Opaque);
        return raster;
    }

    [Fact]
    public void TallerThanWideByTheDrawnPixelsOnly()
    {
        Assert.True(BasicMobLying.IsTall(Drawn(6, 6, 2, 0, 4, 6)), "2 wide, 6 tall");
        Assert.True(BasicMobLying.IsTall(Drawn(6, 6, 1, 1, 3, 4)), "2 wide, 3 tall: taller by one row");
        Assert.False(BasicMobLying.IsTall(Drawn(6, 6, 0, 2, 6, 4)), "6 wide, 2 tall");
        Assert.False(BasicMobLying.IsTall(Drawn(6, 6, 1, 1, 4, 4)), "square: 3 by 3 is not taller");
        Assert.False(BasicMobLying.IsTall(new Raster(6, 6)), "nothing drawn is not tall");

        // a pixel with no alpha is not drawn, however it is coloured: only the drawn rows and columns count
        var clear = new Raster(6, 6);
        for (int y = 0; y < 6; y++)
            clear.Set(2, y, 0xFF000000);
        Assert.False(BasicMobLying.IsTall(clear));
        Assert.False(BasicMobLying.IsTall(null));
    }

    [Fact]
    public void TheDrawnPictureOfTheLookDecidesAndItsOwnTransformCounts()
    {
        var tables = new TestTables();
        var library = new IconLibrary(new MemoryIconFiles());
        var icon = new FakeIcon();
        library.Register("a.dmi", icon);
        var compositor = new AppearanceCompositor(library);
        Raster tall = Drawn(6, 6, 2, 0, 4, 6), wide = Drawn(6, 6, 0, 2, 6, 4), square = Drawn(6, 6, 1, 1, 4, 4);
        icon.State("tall", 4, 1, tall, tall, tall, tall);
        icon.State("wide", 4, 1, wide, wide, wide, wide);
        icon.State("square", 4, 1, square, square, square, square);
        TableRef tallLook = tables.Add("a.dmi", "tall");
        TableRef wideLook = tables.Add("a.dmi", "wide");
        TableRef squareLook = tables.Add("a.dmi", "square");
        // the picture's own transform is part of the drawn picture: a wide one turned a quarter is taller than wide
        TableRef turnedWide = tables.Add("a.dmi", "wide", e => e.Transform = new float[] { 0, 1, 0, -1, 0, 0 });
        TableRef missing = tables.Add("a.dmi", "no such state");

        Assert.Equal(true, BasicMobLying.IsTallPicture(compositor, tables, tallLook, ByondDir.South, 0));
        Assert.Equal(false, BasicMobLying.IsTallPicture(compositor, tables, wideLook, ByondDir.South, 0));
        Assert.Equal(false, BasicMobLying.IsTallPicture(compositor, tables, squareLook, ByondDir.South, 0));
        Assert.Equal(true, BasicMobLying.IsTallPicture(compositor, tables, turnedWide, ByondDir.South, 0));
        Assert.Equal(false, BasicMobLying.IsTallPicture(compositor, tables, missing, ByondDir.South, 0)); // a look that draws nothing is not tall, and is not pending
    }

    [Fact]
    public void ADeadBasicMobLiesOnlyWhenItsPictureIsTallerThanWide()
    {
        byte deadLying = PostureBits.Encode(true, 90, limp: true);
        Assert.Equal(deadLying, BasicMobLying.DrawnPosture(Alien, deadLying, () => true));

        byte standing = BasicMobLying.DrawnPosture(Alien, deadLying, () => false);
        Assert.Equal(PostureBits.Encode(false, 0), standing);
        Assert.False(PostureBits.IsLying(standing));

        // a dead mob seated upright (buckled) is drawn standing and stays buckled
        byte seated = PostureBits.Encode(true, 90, limp: true, buckled: true);
        Assert.Equal(PostureBits.Encode(false, 0, buckled: true), BasicMobLying.DrawnPosture(Alien, seated, () => false));
    }

    [Fact]
    public void OnlyADeadBasicMobIsAskedAboutItsPicture()
    {
        Func<bool> never = () => throw new InvalidOperationException("the picture was asked about");
        byte standing = PostureBits.Encode(false, 0);
        byte liveLying = PostureBits.Encode(true, 90); // a basic mob knocked down, not limp
        byte carbonDead = PostureBits.Encode(true, 90, limp: true); // a carbon is turned by the server's own transform
        Assert.Equal(standing, BasicMobLying.DrawnPosture(Alien, standing, never));
        Assert.Equal(liveLying, BasicMobLying.DrawnPosture(Alien, liveLying, never));
        Assert.Equal(carbonDead, BasicMobLying.DrawnPosture(Human, carbonDead, never));
    }

    [Fact]
    public void ThePoseSourceDrawsAndPicksADeadBasicMobByItsPictureShape()
    {
        var tables = new TestTables();
        var library = new IconLibrary(new MemoryIconFiles());
        var icon = new FakeIcon();
        library.Register("a.dmi", icon);
        Raster tall = Drawn(6, 6, 2, 0, 4, 6), wide = Drawn(6, 6, 0, 2, 6, 4);
        icon.State("tall", 4, 1, tall, tall, tall, tall);
        icon.State("wide", 4, 1, wide, wide, wide, wide);
        TableRef tallLook = tables.Add("a.dmi", "tall");
        TableRef wideLook = tables.Add("a.dmi", "wide");

        var world = new ReplicaWorld();
        world.Apply(Msg.FlatMap(16, 16));
        byte dead = PostureBits.Encode(true, 90, limp: true);
        // the replica only checks that the looks are in its table; the pictures come from the test tables bound to the pose source
        // none of the three has a capsule (never player-controlled): the carbon is the control, its posture is not the basic mob's rule
        Snapshot snapshot = Msg.Snapshot(10, 0, 0, new[] { Alien, Human },
            Msg.State(4, 0, 3, 8) with { Posture = dead, Appearance = tallLook },
            Msg.State(5, 0, 7, 8) with { Posture = dead, Appearance = wideLook },
            Msg.State(6, 1, 5, 8) with { Posture = dead, Appearance = tallLook });
        snapshot.Appearances.Add(new AppearanceEntry());
        snapshot.Appearances.Add(new AppearanceEntry());
        world.Apply(snapshot);

        var poses = new PoseSource(world, null);
        poses.BindPictures(new AppearanceCompositor(library), () => tables);
        poses.BeginFrame(10, 1 / 60.0);
        Assert.True(world.TryGet(4, out ReplicaEntity tallMob));
        Assert.True(world.TryGet(5, out ReplicaEntity wideMob));

        Assert.True(poses.TryGetPose(tallMob, out RenderPose tallPose));
        Assert.True(poses.TryGetPose(wideMob, out RenderPose widePose));
        Assert.True(PostureBits.IsLying(tallPose.Posture), "a taller picture is drawn lying");
        Assert.False(PostureBits.IsLying(widePose.Posture), "a wider picture is drawn standing, as main draws it");
        Assert.True(world.TryGet(6, out ReplicaEntity carbon));
        Assert.True(poses.TryGetPose(carbon, out RenderPose carbonPose));
        Assert.False(PostureBits.IsLying(carbonPose.Posture), "a carbon without a capsule keeps the posture main gives it (standing)");

        // the pick takes the same shape as the drawing: a standing candidate for the wide one
        var candidates = new List<PickCandidate>();
        poses.GatherMobs(candidates);
        Assert.True(candidates.Single(c => c.Id == 4).Lying);
        Assert.False(candidates.Single(c => c.Id == 5).Lying);
    }

    // A sheet whose picture is read only once the test opens the gate (a worker thread, as IconLibrary.Background does in the game).
    private sealed class GatedSheet : IIconFiles
    {
        public readonly ManualResetEventSlim Gate = new(false);
        private readonly MemoryIconFiles _files = new();

        public GatedSheet(int width, int height)
        {
            _files.Text("tall.json", "{\"version\":\"4.0\",\"width\":" + width + ",\"height\":" + height + ",\"sheetWidth\":" + width + ",\"sheetHeight\":" + height
                + ",\"states\":[{\"name\":\"dead\",\"dirs\":1,\"frames\":1,\"delays\":null,\"loop\":0,\"rewind\":false,\"movement\":false,\"hotspot\":null,"
                + "\"first\":0,\"rects\":[[0,0," + width + "," + height + "]]}]}");
            _files.Files["tall.png"] = PngEncoder.Encode(Raster.Solid(width, height, 0xFF0000FF), 6, 8, 0, false);
        }

        public bool TryRead(string relativePath, out byte[] bytes)
        {
            if (relativePath.EndsWith(".png", StringComparison.Ordinal))
                Gate.Wait(TimeSpan.FromSeconds(10));
            return _files.TryRead(relativePath, out bytes);
        }
    }

    [Fact]
    public void APictureStillLoadingIsStandingForThatFrameAndIsNotRememberedOnceItLoads()
    {
        // a 2 by 4 picture, taller than wide: lying once its sheet is in, standing while the sheet is still on its worker thread
        var sheet = new GatedSheet(2, 4);
        var library = new IconLibrary(sheet) { Background = true };
        var tables = new TestTables();
        TableRef look = tables.Add("tall.dmi", "dead");
        var compositor = new AppearanceCompositor(library);
        Assert.Null(BasicMobLying.IsTallPicture(compositor, tables, look, ByondDir.South, 0));
        Assert.Equal(1, library.PendingCount);

        var world = new ReplicaWorld();
        world.Apply(Msg.FlatMap(16, 16));
        Snapshot snapshot = Msg.Snapshot(10, 0, 0, new[] { Alien }, Msg.State(4, 0, 3, 8) with { Posture = PostureBits.Encode(true, 90, limp: true), Appearance = look });
        snapshot.Appearances.Add(new AppearanceEntry());
        world.Apply(snapshot);
        var poses = new PoseSource(world, null);
        poses.BindPictures(compositor, () => tables);
        Assert.True(world.TryGet(4, out ReplicaEntity mob));

        poses.BeginFrame(10, 1 / 60.0);
        Assert.True(poses.TryGetPose(mob, out RenderPose pending));
        Assert.False(PostureBits.IsLying(pending.Posture), "still loading: drawn standing this frame");

        sheet.Gate.Set();
        for (int i = 0; i < 1000 && library.PendingCount > 0; i++)
        {
            library.Pump();
            Thread.Sleep(5);
        }
        Assert.Equal(0, library.PendingCount);

        // the standing answer was not remembered: the next frame, with the sheet in, is lying
        poses.BeginFrame(11, 1 / 60.0);
        Assert.True(poses.TryGetPose(mob, out RenderPose loaded));
        Assert.True(PostureBits.IsLying(loaded.Posture), "loaded: the taller picture is drawn lying");
    }
}
