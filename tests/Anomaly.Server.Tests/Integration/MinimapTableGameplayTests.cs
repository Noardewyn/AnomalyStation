using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.World;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Client.Render;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using MinimapInputKind = Anomaly.Protocol.MinimapInputKind;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The reconnaissance platform through the real server: the operatives' leader touches it, the hologram's startup plays and the station's
/// minimap opens as the leader's window with the pens; an operative who touches it gets the same map without them; the table's light pulses
/// on the clients (protocol version 114); the leader's stroke reaches the operative's window; the window's close button hides the map.
/// </summary>
public class MinimapTableGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static mob_living Implanted<T>(RealHeadlessWorld w, RealHeadlessWorld.Player who) where T : obj_item_implant_tacmap
    {
        mob_living mob = w.MobOf(who);
        In(w, () =>
        {
            var imp = Dm.@new<T>(mob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(imp.implant(mob, mob, 1f))));
            return imp;
        });
        return mob;
    }

    [Fact]
    public void The_leaders_drawing_at_the_table_reaches_the_operative_beside_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19237, TimeoutSteps = 6000 }, MapJoinTests.MapConfig("p2load", MapJoinTests.FixtureMaps()), strict: false);
        RealHeadlessWorld.Player leader = w.Join("Leader"), operative = w.Join("Operative");
        w.Run(Second);
        mob_living lead = Implanted<obj_item_implant_tacmap_nuclear_leader>(w, leader);
        mob_living op = Implanted<obj_item_implant_tacmap_nuclear>(w, operative);
        int errors = w.World.RuntimeErrorCount;
        obj_machinery_minimap_table table = In(w, () =>
        {
            turf at = get_turf(lead);
            if (!Dm.truthy(Dm.length(SSmapping.levels_by_trait(ZTRAIT_STATION))))
                SSmapping.z_trait_levels[ZTRAIT_STATION] = Dm.list(at.z); // a fixture map without the station's trait
            Waiting.NoSleep(op.forceMove(at));
            return Dm.@new<obj_machinery_minimap_table>(at);
        });
        w.Run(Second);
        Assert.True(In(w, () => table.minimap != null && Dm.truthy(table.is_operational)), "the table has no map or no power");

        In(w, () => Waiting.Detach(table.interact(lead)));
        w.Run(Second);
        Assert.Null(leader.Client.MinimapDisplay); // the hologram's startup first
        w.Run(5 * Second);
        MinimapDisplayMessage display = leader.Client.MinimapDisplay;
        Assert.NotNull(display);
        Assert.True(display.CanDraw);
        In(w, () => Waiting.Detach(table.interact(op)));
        w.Run(Second / 2);
        Assert.NotNull(operative.Client.MinimapDisplay);
        Assert.False(operative.Client.MinimapDisplay.CanDraw);

        ReplicaEntity seen = operative.Session.Replica.Entities.FirstOrDefault(e => e.Id == table.dm_id);
        Assert.NotNull(seen);
        output.WriteLine($"the table's light: {seen.Light}");
        Assert.True(seen.Light.Pulse, "the projecting table's light does not pulse on the client");

        int midX = display.Width / 2, midY = display.Height / 2;
        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Tool, 2, 0, false)); // the purple pen
        w.Run(4);
        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Press, midX, midY, false));
        w.Run(2);
        for (int x = midX; x <= midX + 8; x++)
        {
            leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Drag, x, midY, false));
            w.Run(1);
        }
        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Release, midX + 8, midY, false));
        w.Run(6);
        MinimapDisplayMessage theirs = operative.Client.MinimapDisplay;
        Assert.Single(theirs.Colours);
        Assert.Contains(theirs.DrawingRuns, run => run.TypeIndex == 1);
        Assert.Equal(leader.Client.MinimapDisplay.Colours, theirs.Colours);

        operative.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Close, 0, 0, false));
        w.Run(10);
        Assert.Null(operative.Client.MinimapDisplay);
        Assert.NotNull(leader.Client.MinimapDisplay);
        Assert.Equal(errors, w.World.RuntimeErrorCount);
    }

    /// <summary>
    /// The hologram as the client composes it: the startup image reaches the leader on the table (the client draws a private image on a
    /// thing the map renderer draws where that thing stands, VisualAnchor.OnMapDrawnHost) and composes inside the table's picture, and the
    /// idle overlay, shrunk to fit under the ceiling, is drawn smooth over the table rather than as a few scattered pixels.
    /// </summary>
    [Fact]
    public void The_hologram_shows_over_the_table_on_the_client()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19239, TimeoutSteps = 6000 }, MapJoinTests.MapConfig("p2load", MapJoinTests.FixtureMaps()), strict: false);
        RealHeadlessWorld.Player leader = w.Join("Leader");
        w.Run(Second);
        mob_living lead = Implanted<obj_item_implant_tacmap_nuclear_leader>(w, leader);
        obj_machinery_minimap_table table = In(w, () =>
        {
            turf at = get_turf(lead);
            if (!Dm.truthy(Dm.length(SSmapping.levels_by_trait(ZTRAIT_STATION))))
                SSmapping.z_trait_levels[ZTRAIT_STATION] = Dm.list(at.z);
            return Dm.@new<obj_machinery_minimap_table>(at);
        });
        w.Run(Second);
        In(w, () => Waiting.Detach(table.interact(lead)));
        w.Run(Second);
        ReplicaWorld replica = leader.Session.Replica;
        ImageEntry startup = replica.Images.Values.FirstOrDefault(i => i.AttachedTo == table.dm_id);
        Assert.True(replica.TryGetAppearance(startup.Appearance, out AppearanceEntry startupLook), "no hologram image on the table");
        Assert.Equal("startup", replica.ResolveString(startupLook.IconState));
        Assert.NotNull(startupLook.Transform);
        // the client moves an image's own pixel offsets along the floor: tg's offsets are in the transform, or the projection stands behind the table
        Assert.Equal((0, 0), ((int)startupLook.PixelX, (int)startupLook.PixelY));
        Assert.True(VisualAnchor.OnMapDrawnHost(-startup.Id, startup.AttachedTo, isOverride: false, hostIsEntity: false));

        w.Run(5 * Second);
        Assert.True(replica.TryGet(table.dm_id, out ReplicaEntity seen));
        Assert.True(replica.TryGetAppearance(seen.State.Appearance, out AppearanceEntry tableLook));
        TableRef holo = tableLook.Overlays.FirstOrDefault(o => replica.TryGetAppearance(o, out AppearanceEntry l)
            && replica.ResolveResource(l.Icon).EndsWith("minimap_table_hologram.dmi") && replica.ResolveString(l.IconState) == "idle");
        Assert.False(holo.IsNone, "no idle hologram over the projecting table");
        string root = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (root == null)
            return;
        var compositor = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        Assert.True(compositor.TryCompose(new Tables(replica), seen.State.Appearance, ByondDir.South, 0, out ComposedRaster picture), string.Join("; ", compositor.Library.Problems));
        var bare = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        Assert.True(bare.TryCompose(new Without(replica, holo), seen.State.Appearance, ByondDir.South, 0, out ComposedRaster without));
        // the hologram stays inside the table's two tiles under the ceiling
        Assert.Equal((64, 32), (picture.Image.Width, picture.Image.Height));
        int differing = 0, brighter = 0;
        for (int y = 0; y < picture.Image.Height; y++)
            for (int x = 0; x < picture.Image.Width; x++)
            {
                uint a = picture.Image.Get(x, y), b = without.Image.Get(x, y);
                if (a == b)
                    continue;
                differing++;
                if (Sum(a) > Sum(b))
                    brighter++;
            }
        output.WriteLine($"the hologram changes {differing} of the table's pixels, {brighter} brighter");
        Assert.InRange(differing, 400, 33 * 27); // about the whole 33 x 27 px projection, not a few scattered pixels
        var startupPictures = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        Assert.True(startupPictures.TryCompose(new Tables(replica), startup.Appearance, ByondDir.South, 2.5, out ComposedRaster rising));
        Assert.True(Opaque(rising.Image) > 100, "the startup image composes to almost nothing");
        string folder = Environment.GetEnvironmentVariable("ANOMALY_TABLE_PICTURES");
        if (folder != null)
            File.WriteAllBytes(Path.Combine(folder, "table.png"), PngEncoder.Encode(picture.Image, 6, 8, 0, false));
    }

    private static int Sum(uint rgba) => (int)((rgba >> 24) & 255) + (int)((rgba >> 16) & 255) + (int)((rgba >> 8) & 255);

    private static int Opaque(Raster image)
    {
        int n = 0;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if ((image.Get(x, y) & 255) > 0)
                    n++;
        return n;
    }

    private sealed class Tables(ReplicaWorld replica) : IAppearanceSource
    {
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => replica.TryGetAppearance(reference, out entry);
        public string ResolveString(TableRef reference) => replica.ResolveString(reference);
        public string ResolveResource(TableRef reference) => replica.ResolveResource(reference);
    }

    private sealed class Without(ReplicaWorld replica, TableRef hidden) : IAppearanceSource
    {
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry)
        {
            if (reference.Equals(hidden))
            {
                entry = new AppearanceEntry();
                return true;
            }
            return replica.TryGetAppearance(reference, out entry);
        }

        public string ResolveString(TableRef reference) => replica.ResolveString(reference);
        public string ResolveResource(TableRef reference) => replica.ResolveResource(reference);
    }
}
