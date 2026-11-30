using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Core.Tests.M4bAudio;
using Xunit;
using static Anomaly.Core.Tests.Gaps.FaunaTestSteps;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The wall_tearer element on a rock: three tears mine it away (torn_wall.dm:60), and the tearer's re-check then sees the floor
/// the rock left, as tg's location reference does (wall_tearer.dm:65), so the chain stops there.
/// </summary>
public class WallTearerTests
{
    [Fact]
    public void A_mook_tears_a_rock_away_and_stops_at_its_floor()
    {
        var r = new AudioRoom(13, 9, seed: 13240);
        r.In(() => Waiting.NoSleep(locate(5, 4, 1).ChangeTurf(typeof(turf_closed_mineral_iron))));
        var mook = r.In(() => Dm.@new<mob_living_basic_mining_mook>(locate(4, 4, 1)));
        r.In(() => mook.ai_controller = null);
        r.In(() => Waiting.Detach(mook.melee_attack(locate(5, 4, 1))));
        RunFor(r, 10 * Second);
        Assert.True(r.In(() => locate(5, 4, 1) is turf_open), "the rock was not torn away");
        r.AssertNoRuntimes();
    }
}
