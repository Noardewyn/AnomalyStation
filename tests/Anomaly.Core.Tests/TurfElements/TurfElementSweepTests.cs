using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.Tg.UnitTests;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.TurfElements;

/// <summary>
/// The walls and waters made live with the structure and turf elements: each hot spring, the diamond, uranium and snow walls and
/// the material and meat walls are live, are built over a floor and scraped back cleanly; the meat wall is made of meat and names
/// it; a touched uranium wall sends out a pulse that its uranium neighbour passes on, at most every 1.5 seconds.
/// </summary>
public class TurfElementSweepTests
{
    private static readonly Type[] Roots =
    {
        typeof(turf_open_water_hot_spring), typeof(turf_closed_wall_mineral_diamond), typeof(turf_closed_wall_mineral_uranium),
        typeof(turf_closed_wall_mineral_snow), typeof(turf_closed_wall_material),
    };

    [Fact]
    public void EveryNewlyLiveTurfIsBuiltAndScrapedCleanly()
    {
        var r = new AudioRoom(12, 10, seed: 15661);
        var types = r.In(() => Roots.SelectMany(root => Dm.each_cast<Type>(typesof(root))).Distinct().ToList());
        Assert.True(types.Count >= 9, "the types: " + types.Count);
        foreach (Type type in types)
        {
            r.In(() =>
            {
                var made = (turf)Waiting.NoSleep(((turf)locate(5, 5, 1)).ChangeTurf(type));
                Assert.IsType(type, made);
                Assert.False(InertSeam.IsInert(made), type.Name + " is live");
            });
            r.Step(2);
            r.In(() => Waiting.NoSleep(((turf)locate(5, 5, 1)).ChangeTurf(typeof(turf_open_floor_iron))));
            r.Step(2);
        }
        r.In(() =>
        {
            var meat = (turf_closed_wall_material_meat)Waiting.NoSleep(((turf)locate(6, 6, 1)).ChangeTurf(typeof(turf_closed_wall_material_meat)));
            Assert.Contains("meat", meat.desc);
            Assert.Single(Dm.each(meat.custom_materials));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATouchedUraniumWallPulsesAndItsNeighbourPassesItOn()
    {
        var r = new AudioRoom(12, 10, seed: 15662);
        r.In(() =>
        {
            Waiting.NoSleep(((turf)locate(5, 6, 1)).ChangeTurf(typeof(turf_closed_wall_mineral_uranium)));
            Waiting.NoSleep(((turf)locate(6, 6, 1)).ChangeTurf(typeof(turf_closed_wall_mineral_uranium)));
        });
        var bob = r.Dummy(5, 5);
        r.Step(3 * Second);
        r.In(() => Waiting.NoSleep(TgClicks.click_wrapper(bob, locate(5, 6, 1))));
        r.Step(2);
        r.In(() =>
        {
            var touched = (turf_closed_wall_mineral_uranium)locate(5, 6, 1);
            var neighbour = (turf_closed_wall_mineral_uranium)locate(6, 6, 1);
            Assert.True(touched.last_event > 0, "the touched wall pulsed");
            Assert.True(neighbour.last_event > 0, "its neighbour passed it on");
            float first = touched.last_event;
            touched.radiate();
            Assert.Equal(first, touched.last_event); // within 1.5 seconds: no second pulse
        });
        r.AssertNoRuntimes();
    }
}
