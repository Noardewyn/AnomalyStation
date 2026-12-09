using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

// DV1030: an item left on a solid thing's tile is moved off it a tick later, flying from the thing.
public class OutputSeamTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE);
        r.Step(Second);
        return (r, bob);
    }

    private static obj_item_pen PenAt(AudioRoom r, int x, int y, mob user = null) => r.In(() =>
    {
        usr = user;
        return Dm.@new<obj_item_pen>(locate(x, y, 1));
    });

    [Fact]
    public void AnItemMadeInAMachineFliesToTheTileItFaces()
    {
        var (r, _) = Room(9701);
        var microwave = Place<obj_machinery_microwave>(r, 7, 5); // faces south, nobody beside it
        var pen = PenAt(r, 7, 5);
        r.Step(2);
        Assert.Same(r.In(() => locate(7, 4, 1)), r.In(() => pen.loc));
        FlightArc flight = r.In(() => pen.dm_flight);
        Assert.True(flight.IsMoving, "it flies out");
        r.Step(Second);
        FlightArc rest = r.In(() => pen.dm_flight);
        Assert.False(rest.IsMoving);
        Assert.False(rest.IsNone);
        // the flight ends where it rests: on the floor, a few pixels off the tile's middle
        (double x, double y, double lift) = flight.At(rest.StartTick);
        Assert.InRange(lift, -3, 3);
        Assert.InRange(x - rest.X0, -0.2, 0.2);
        Assert.InRange(y - rest.Y0, -0.2, 0.2);
        Assert.InRange(rest.Y0, 4 - 0.2f, 4 + 0.2f);
        Assert.NotNull(microwave);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnItemGoesToTheTileInFrontEvenWithTheUserBeside()
    {
        var (r, bob) = Room(9702);
        Place<obj_machinery_microwave>(r, 4, 4); // beside Bob (3, 4), facing south
        var pen = PenAt(r, 4, 4, bob);
        r.Step(2);
        Assert.Same(r.In(() => locate(4, 3, 1)), r.In(() => pen.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnItemGoesToTheUserWhenTheFrontIsBlocked()
    {
        var (r, bob) = Room(9705);
        Place<obj_machinery_microwave>(r, 4, 4);
        Place<obj_machinery_microwave>(r, 4, 3); // in front of the first
        var pen = PenAt(r, 4, 4, bob);
        r.Step(2);
        Assert.Same(r.In(() => bob.loc), r.In(() => pen.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnItemThrownOntoATrayIsMovedOff()
    {
        var (r, bob) = Room(9711);
        var tray = Place<obj_machinery_hydroponics_constructable>(r, 6, 4);
        var pen = PenAt(r, 4, 4);
        r.In(() => Waiting.Detach(pen.throw_at(locate(6, 4, 1), 7, 1, bob)));
        r.Step(Second * 3);
        Assert.NotSame(r.In(() => tray.loc), r.In(() => pen.loc));
        Assert.IsAssignableFrom<turf>(r.In(() => pen.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMapPlacedItemUnderAMachineIsMovedQuietlyOnceTheMapIsMade()
    {
        var (r, _) = Room(9712);
        Place<obj_machinery_microwave>(r, 7, 5);
        var pen = PenAt(r, 7, 5);
        r.In(() =>
        {
            OutputSeam.NoteMapped(pen);
            OutputSeam.SettleMapped();
        });
        Assert.Same(r.In(() => locate(7, 4, 1)), r.In(() => pen.loc)); // at once, before the arrival's tick
        Assert.True(r.In(() => pen.dm_flight).IsNone, "no flight");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAnchoredItemStaysOnAMachinesTile()
    {
        var (r, _) = Room(9713);
        Place<obj_machinery_microwave>(r, 7, 5);
        var intercom = r.In(() => Dm.@new<obj_item_radio_intercom>(locate(7, 5, 1)));
        r.In(() =>
        {
            OutputSeam.NoteMapped(intercom);
            OutputSeam.SettleMapped();
        });
        r.Step(Second);
        Assert.Same(r.In(() => locate(7, 5, 1)), r.In(() => intercom.loc));
        Assert.False(r.In(() => QDELETED(intercom)));
    }

    [Fact]
    public void ItemsLeaveOneAtATimeButAStackAtOnce()
    {
        var (r, _) = Room(9706);
        Place<obj_machinery_microwave>(r, 7, 5);
        var (pens, sheets) = r.In(() =>
        {
            var made = new List<obj_item_pen>();
            for (int i = 0; i < 3; i++)
                made.Add(Dm.@new<obj_item_pen>(locate(7, 5, 1)));
            return (made, Dm.@new<obj_item_stack_sheet_iron>(locate(7, 5, 1), 20));
        });
        turf machine = r.In(() => locate(7, 5, 1) as turf);
        int Out() => r.In(() => pens.Count(p => p.loc != machine));
        r.Step(2);
        Assert.Equal(1, Out()); // the first at once, the rest still waiting
        Assert.NotSame(machine, r.In(() => sheets.loc)); // the stack does not wait
        r.Step(4); // one gap (2 ds, 4 ticks) later the next
        Assert.Equal(2, Out());
        r.Step(Second);
        Assert.Equal(3, Out());
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnItemTakenInHandAtOnceIsLeftAlone()
    {
        var (r, bob) = Room(9703);
        Place<obj_machinery_microwave>(r, 4, 4);
        var pen = r.In(() =>
        {
            var made = Dm.@new<obj_item_pen>(locate(4, 4, 1));
            Waiting.NoSleep(bob.put_in_active_hand(made));
            return made;
        });
        r.Step(2);
        Assert.Same(bob, r.In(() => pen.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnItemOnATableOrUnderADoorStays()
    {
        var (r, _) = Room(9704);
        Place<obj_structure_table>(r, 7, 5);
        Place<obj_machinery_door_airlock>(r, 9, 5);
        var onTable = PenAt(r, 7, 5);
        var inDoor = PenAt(r, 9, 5);
        r.Step(Second);
        Assert.Same(r.In(() => locate(7, 5, 1)), r.In(() => onTable.loc));
        Assert.Same(r.In(() => locate(9, 5, 1)), r.In(() => inDoor.loc));
        r.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(1.0, 0.0, 0.0, 30.0)]
    [InlineData(0.0, 1.5, -12.0, 0.0)]
    [InlineData(0.5, 0.5, 20.0, 80.0)]
    public void AFlightLastsWithinItsBounds(double dx, double dy, double dz, double pitchDegrees)
    {
        const double ticksPerSecond = 20, g = 9.8 * 16 / (ticksPerSecond * ticksPerSecond);
        double ticks = OutputSeam.FlightTicks(dx, dy, dz, pitchDegrees * Math.PI / 180, g, ticksPerSecond);
        Assert.InRange(ticks, OutputSeam.MinFlightSeconds * ticksPerSecond, OutputSeam.MaxFlightSeconds * ticksPerSecond);
    }

    [Fact]
    public void AMachineFacingEastHasNorthOnItsRight()
    {
        System.Numerics.Vector3 w = MachineOutput.ToWorld(new System.Numerics.Vector3(1, 0.5f, 2), 4);
        Assert.Equal(2, w.X, 3);  // its front is east
        Assert.Equal(1, w.Y, 3);  // its right is north
        Assert.Equal(0.5f, w.Z, 3);
    }
}
