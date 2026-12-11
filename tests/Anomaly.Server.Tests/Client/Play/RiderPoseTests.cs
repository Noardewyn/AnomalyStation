using Anomaly.Client.Shared;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// DV890: a mob riding a mob (protocol version 103's mount) is drawn on it: at its carrier's drawn spot (the own rider too, whose eye rides there),
/// raised by tg's riding offsets over the carrier's picture, and on a human behind him; an object's rider keeps DV573's host by the tile.
/// </summary>
public class RiderPoseTests
{
    private const string Human = "/mob/living/carbon/human";
    private static readonly string[] Types = { Human, "/obj/structure/bed" };

    [Fact]
    public void TgsCarryAndPiggybackOffsetsRaiseTheRidersFrameOverTheCarriers()
    {
        // the fireman carry (riding_mob.dm:293): pixel_z 6, plus 6 that undoes the lying body's pixel_y of -6 (riding.dm:177): its frame 6 up
        Assert.Equal(6, RiderPose.LiftPixels(0, 0, pixelY: -6, pixelZ: 12));
        // a lying picture has its drawn rows in the frame's middle: they are raised with the frame, not dropped to the floor
        Assert.Equal(16, RiderPose.LiftPixels(riderTrimRows: 11, mountTrimRows: 1, pixelY: -6, pixelZ: 12));
        // the piggyback: 8 up, standing
        Assert.Equal(8, RiderPose.LiftPixels(1, 1, 0, 8));
        Assert.Equal(0, RiderPose.LiftPixels(0, 0, 0, 0));
    }

    [Fact]
    public void AStoolSittersPixelZIsGivenBackAfterThePicturesDropToTheFloor()
    {
        // the bar stool's 7 (chair.dm:376): the picture composed 7 pixels up was dropped by its clear rows, 7 of them the offset's
        Assert.Equal(7, RiderPose.SeatLiftPixels(pixelZ: 7, trimRows: 9));
        // never more than the rows dropped: a picture drawn at the tile scale is not dropped and keeps its offset in it
        Assert.Equal(0, RiderPose.SeatLiftPixels(pixelZ: 4, trimRows: 0));
        Assert.Equal(2, RiderPose.SeatLiftPixels(pixelZ: 4, trimRows: 2));
        // nor below the floor
        Assert.Equal(0, RiderPose.SeatLiftPixels(pixelZ: -4, trimRows: 6));
    }

    [Fact]
    public void ARiderOnAHumanIsBehindHimWhicheverWayHeFaces()
    {
        // tg's piggyback offsets: x -6 on an east facing carrier, 6 on a west facing one; in 3D behind him the other two ways too
        Assert.Equal((-6f, 0f), RiderPose.Back(4, lying: false));
        Assert.Equal((6f, 0f), RiderPose.Back(8, lying: false));
        Assert.Equal((0f, -6f), RiderPose.Back(1, lying: false));
        Assert.Equal((0f, 6f), RiderPose.Back(2, lying: false));
        // the carried body is centred on the shoulders (tg's x 0), a pixel behind for the depth
        Assert.Equal((-1f, 0f), RiderPose.Back(4, lying: true));
        Assert.Equal((0f, 1f), RiderPose.Back(2, lying: true));
        (float east, float north) = RiderPose.Back(5, lying: false); // north-east: behind is south-west, still 6 away
        Assert.True(east < 0 && north < 0 && MathF.Abs(MathF.Sqrt(east * east + north * north) - 6f) < 1e-4f);
        Assert.Equal((0f, 0f), RiderPose.Back(0, lying: false));
        Assert.True(RiderPose.OnBack(Human));
        Assert.True(RiderPose.OnBack(Human + "/species/lizard"));
        Assert.False(RiderPose.OnBack("/mob/living/silicon/robot"));
        Assert.False(RiderPose.OnBack(null));
    }

    [Fact]
    public void TheRadialsCarryAndPiggybackHaveTheirOwnIcons()
    {
        // the server's Carry is a drop onto oneself as Strip is, its Piggyback a drop of oneself as Buckle is (DV891)
        Assert.Equal("people-carry", new RadialEntry(RadialKind.DropOntoSelf, "Carry").IconName);
        Assert.Equal("tshirt", new RadialEntry(RadialKind.DropOntoSelf, "Strip").IconName);
        Assert.Equal("user-friends", new RadialEntry(RadialKind.DropSelf, "Piggyback").IconName);
        Assert.Equal("chair", new RadialEntry(RadialKind.DropSelf, "Buckle").IconName);
    }

    [Fact]
    public void TheMountCountsOnlyWhileThePostureSaysBuckled()
    {
        EntityState rider = Msg.State(4, 0, 3, 8) with { Mount = 5, Posture = PostureBits.Encode(false, 0, buckled: true) };
        Assert.Equal(5, RiderPose.MountId(rider));
        Assert.Equal(0, RiderPose.MountId(rider with { Posture = 0 }));
        Assert.Equal(0, RiderPose.MountId(rider with { Mount = 0 }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARiderIsDrawnAtItsCarriersSpotAndTheOwnRidersEyeRidesThere(bool own)
    {
        var world = new ReplicaWorld();
        world.Apply(Msg.FlatMap(16, 16));
        byte carried = PostureBits.Encode(true, 90, buckled: true);
        // the rider's server tile is the carrier's (tg moves the rider onto it); a passer-by stands on it too
        world.Apply(Msg.Snapshot(10, own ? 4 : 0, 0, Types,
            Msg.State(4, 0, 6, 8) with { Mount = 5, Posture = carried },
            Msg.State(5, 0, 6, 8) with { HasPos = true, PosX = 6 * 256 + 100, PosY = 8 * 256 - 60 },
            Msg.State(6, 0, 6, 8) with { HasPos = true, PosX = 6 * 256 - 90, PosY = 8 * 256 + 70 }));
        var poses = new PoseSource(world, null);
        poses.BeginFrame(10, 1 / 60.0);
        Assert.True(world.TryGet(4, out ReplicaEntity rider));
        Assert.True(world.TryGet(5, out ReplicaEntity carrier));
        Assert.True(poses.TryGetPose(carrier, out RenderPose under));
        Assert.True(poses.TryGetPose(rider, out RenderPose drawn));
        Assert.Equal((under.X, under.Y, under.Z), (drawn.X, drawn.Y, drawn.Z));
        Assert.Same(carrier, poses.DrawnMount(rider));
        Assert.Null(poses.DrawnMount(carrier));

        // set down: no mount, no buckle; the passer-by on the tile is nobody's host (DV573 looks for objects only)
        world.Apply(Msg.Delta(11, changed: new[] { new EntityChange { Id = 4, Mask = NetField.Mount | NetField.Posture, Mount = 0, Posture = PostureBits.Encode(true, 90) } }));
        poses.BeginFrame(11, 1 / 60.0);
        Assert.True(poses.TryGetPose(rider, out drawn));
        Assert.Equal((6f, 8f), (drawn.X, drawn.Y));
        Assert.Null(poses.DrawnMount(rider));
    }

    [Fact]
    public void TwoMobsThatNameEachOtherAsMountsAreNotDrawnOnEachOther()
    {
        var world = new ReplicaWorld();
        world.Apply(Msg.FlatMap(16, 16));
        byte buckled = PostureBits.Encode(false, 0, buckled: true);
        world.Apply(Msg.Snapshot(10, 0, 0, Types, Msg.State(4, 0, 3, 8) with { Mount = 5, Posture = buckled }, Msg.State(5, 0, 7, 8) with { Mount = 4, Posture = buckled }));
        var poses = new PoseSource(world, null);
        poses.BeginFrame(10, 1 / 60.0);
        Assert.True(world.TryGet(4, out ReplicaEntity a));
        Assert.True(world.TryGet(5, out ReplicaEntity b));
        Assert.True(poses.TryGetPose(a, out RenderPose pa));
        Assert.True(poses.TryGetPose(b, out RenderPose pb));
        Assert.Equal((3f, 7f), (pa.X, pb.X));
    }
}
