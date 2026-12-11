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
/// tg's minimap blips on the client's minimap (protocol version 112) through the real server: a player given the operatives' tactical
/// map implant is shown the nuke's and the disk's blips and its own, at their tiles in tg's sprites; a player without one is shown none;
/// the implant's removal clears them.
/// </summary>
public class MinimapBlipGameplayTests(ITestOutputHelper output)
{
    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void An_operative_with_the_tactical_map_implant_sees_the_nukes_blip()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19220, TimeoutSteps = 4000 }, MapJoinTests.MapConfig("p2load", MapJoinTests.FixtureMaps()), strict: false);
        RealHeadlessWorld.Player op = w.Join("Operative"), crew = w.Join("Crewman");
        w.Run(20);
        mob_living opMob = w.MobOf(op);
        (int x, int y, int z) = In(w, () => get_turf(opMob) is turf t ? ((int)t.x, (int)t.y, (int)t.z) : default);
        int errors = w.World.RuntimeErrorCount;

        obj_item_implant_tacmap_nuclear implant = In(w, () =>
        {
            var imp = Dm.@new<obj_item_implant_tacmap_nuclear>(opMob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(imp.implant(opMob, opMob, 1f))));
            return imp;
        });
        obj_machinery_nuclearbomb nuke = In(w, () => Dm.@new<obj_machinery_nuclearbomb_syndicate>(locate(x + 2, y, z)));
        obj_item_disk_nuclear disk = In(w, () => Dm.@new<obj_item_disk_nuclear>(locate(x - 1, y, z)));
        w.Run(40);

        MinimapBlipsMessage blips = op.Client.MinimapBlips;
        Assert.NotNull(blips);
        output.WriteLine(string.Join("; ", blips.Blips));
        Assert.Equal(z, blips.Z);
        Assert.Contains(new MinimapBlip(x + 2, y, "icons/ui_icons/minimap/map_blips_large.dmi", "nuke_off", true, In(w, () => nuke.name)), blips.Blips);
        (int dx, int dy) = In(w, () => get_turf(disk) is turf t ? ((int)t.x, (int)t.y) : default); // the disk may have been sent to a safe tile
        Assert.Contains(new MinimapBlip(dx, dy, "icons/ui_icons/minimap/map_blips_large.dmi", "green_disk_off", true, In(w, () => disk.name)), blips.Blips);
        Assert.Contains(blips.Blips, b => b.X == x && b.Y == y && b.State == "syndicate" && b.Icon == "icons/ui_icons/minimap/map_blips.dmi");
        Assert.Null(crew.Client.MinimapBlips); // tg shows the blips only on the displays that list their tags
        Assert.Equal(errors, w.World.RuntimeErrorCount);

        // the implant comes out: the client draws no blip any more
        In(w, () => Waiting.NoSleep(implant.removed(opMob)));
        w.Run(20);
        Assert.NotNull(op.Client.MinimapBlips);
        Assert.Empty(op.Client.MinimapBlips.Blips);
    }
}
