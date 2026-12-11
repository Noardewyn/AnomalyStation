using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Integration;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 20 (package 6a) on a real human picture from a real headless server: the zone of each pixel of the picture the client
/// draws, the overlay's paint over it, and the key: held over the human the overlay is that human's, let go it is gone. The scene's own node
/// (the billboard and the banner) is engine code and is played in the client, not here; this drives the engine-free path the scene runs each frame.
/// </summary>
public class AnatomicalFocusPictureTests
{
    private const byte SouthDir = ByondDir.South;

    [Fact]
    public void Holding_the_key_over_a_human_paints_its_zones_and_letting_go_removes_them()
    {
        string root = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (root == null)
            return; // no tg icons here
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(10);
        ReplicaWorld replica = alice.Session.Replica;
        var tables = new Tables(replica);
        var compositor = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        ReplicaEntity seen = replica.Entities.Single(e => e.Id == bobMob.dm_id);
        TableRef look = seen.State.Appearance;

        BodyZoneMap map = BodyZoneAim.ZoneMap(tables, compositor, look, SouthDir);
        Assert.NotNull(map);
        Assert.True(compositor.TryCompose(tables, look, SouthDir, 0, out ComposedRaster picture));
        AimZone[] zones = BodyZoneAim.PictureZones(tables, compositor, look, picture, map, out bool[] missing);
        Assert.NotNull(zones);
        Assert.Equal(picture.Image.Width * picture.Image.Height, zones.Length);
        // a whole human: no lost area in the picture (the message names the flagged zones and the body's overlays when it fails)
        string flagged = string.Join(",", zones.Where((zone, i) => missing[i]).Distinct());
        string overlays = string.Join(", ", (tables.TryGetAppearance(look, out AppearanceEntry body) ? body.Overlays : new List<TableRef>())
            .Select(o => tables.TryGetAppearance(o, out AppearanceEntry part) ? tables.ResolveString(part.IconState) : "?"));
        Assert.True(flagged.Length == 0, $"flagged zones [{flagged}]; body overlay states [{overlays}]");

        // every body part is drawn somewhere on the picture, and the overlay's zone of each drawn pixel is the one a click there finds
        foreach (AimZone part in new[] { AimZone.Head, AimZone.Chest, AimZone.LeftArm, AimZone.RightArm, AimZone.LeftLeg, AimZone.RightLeg, AimZone.Eyes })
            Assert.Contains(part, zones);
        int checkedPixels = 0;
        for (int row = 0; row < picture.Image.Height; row++)
            for (int col = 0; col < picture.Image.Width; col++)
            {
                int index = row * picture.Image.Width + col;
                if (zones[index] == AimZone.None)
                    continue;
                int fromBottom = picture.Image.Height - 1 - row;
                Assert.Equal(zones[index], BodyZoneAim.ZoneAtPixel(tables, compositor, look, map, col - picture.OriginX + 1, fromBottom - picture.OriginY + 1));
                checkedPixels++;
            }
        Assert.True(checkedPixels > 100, $"only {checkedPixels} pixels of body");

        // the key held over bob (the crosshair picks him, a human within reach): his overlay, the head painted at 38 %. The mob and the kind are the
        // ones GameScene.UpdateAnatomicalFocus takes from the same two calls.
        const string humanType = "/mob/living/carbon/human";
        long aimed = bobMob.dm_id;
        Raster plain = picture.Image;
        Raster painted = AnatomicalFocus.Tint(plain, zones, AimZone.None);
        long heldMob = AnatomicalFocus.Target(true, aimed, humanType, distance: 3);
        Assert.Equal(aimed, heldMob);
        Assert.Equal(FocusKind.Zones, AnatomicalFocus.KindOf(humanType, zoneMap: true));
        int head = Array.IndexOf(zones, AimZone.Head);
        Assert.True(head >= 0);
        for (int channel = 0; channel < 3; channel++)
        {
            byte source = plain.Pixels[head * 4 + channel];
            byte colour = new[] { (byte)0xFF, (byte)0xE1, (byte)0x56 }[channel];
            double expected = source + (colour - source) * AnatomicalFocus.FillOpacity;
            Assert.True(Math.Abs(painted.Pixels[head * 4 + channel] - expected) <= 0.5 + 1e-6, $"head channel {channel}");
        }
        Assert.False(plain.Pixels.SequenceEqual(painted.Pixels));

        // the held frame paints bob's board through FocusPaint, as GameScene does: the board shows the painted raster
        var board = new FocusTestBoard();
        var focus = new FocusPaint<FocusTestBoard, ComposedRaster>();
        FocusStep<FocusTestBoard> held = focus.ShowZones(board, picture, AimZone.None);
        Assert.Same(board, held.Paint);
        held.Paint.Shown = AnatomicalFocus.Tint(picture.Image, zones, focus.Hovered);
        Assert.Equal(painted.Pixels, ((Raster)board.Shown).Pixels);

        // let go: no target, so the board goes back to its own picture (Shown null) and nothing is left painted
        long released = AnatomicalFocus.Target(false, aimed, humanType, distance: 3);
        Assert.Equal(0, released);
        FocusStep<FocusTestBoard> letGo = focus.Clear();
        Assert.Same(board, letGo.Restore);
        Assert.Null(letGo.Paint);
        letGo.Restore.Shown = null;
        Assert.Null(board.Shown);
        Assert.Null(focus.Board);
    }

    // The client's view of the world's appearance tables (the same adapter the picture tests of this folder use).
    private sealed class Tables(ReplicaWorld replica) : IAppearanceSource
    {
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => replica.TryGetAppearance(reference, out entry);
        public string ResolveString(TableRef reference) => replica.ResolveString(reference);
        public string ResolveResource(TableRef reference) => replica.ResolveResource(reference);
    }
}
