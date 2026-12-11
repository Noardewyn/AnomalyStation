using System.Linq;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Integration;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 20 (anatomical focus) on a xenomorph queen: a 64 by 64 picture with its authored zone map and no body-part overlays.
/// Held over it, the zoned raster keeps every pixel the plain picture draws, at the same place, and the head zone sits on drawn pixels only.
/// </summary>
public class QueenFocusPictureTests
{
    [Fact]
    public void Held_over_a_queen_the_zoned_picture_keeps_every_drawn_pixel_and_its_head_is_on_the_drawn_head()
    {
        string root = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (root == null)
            return; // no tg icons here
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 81, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(5);
        mob_living_carbon_alien_adult_royal_queen queen = null;
        using (w.World.Enter())
        {
            queen = (mob_living_carbon_alien_adult_royal_queen)DevCommands.Spawn(typeof(mob_living_carbon_alien_adult_royal_queen), aliceMob.loc as turf, 1, 2, out _).Single();
            if (queen.ai_controller is datum ai)
                qdel(ai);
        }
        w.Run(10);
        ReplicaWorld replica = alice.Session.Replica;
        var tables = new Tables(replica);
        var compositor = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        TableRef look = replica.Entities.Single(e => e.Id == queen.dm_id).State.Appearance;

        using (AuthoredZoneMaps.Scope(AuthoredZoneMaps.LoadEmbedded()))
        {
            BodyZoneMap map = BodyZoneAim.ZoneMap(tables, compositor, look, ByondDir.South);
            Assert.NotNull(map);
            Assert.True(compositor.TryCompose(tables, look, ByondDir.South, 0, out ComposedRaster picture));
            AimZone[] zones = BodyZoneAim.PictureZones(tables, compositor, look, picture, map, out bool[] missing);
            Assert.NotNull(zones);
            Raster plain = picture.Image;
            Assert.Equal(64 * 64, zones.Length);

            // the zoned raster as the board shows it: the same size, and every pixel drawn in the plain picture is drawn in it at the same place
            Raster painted = AnatomicalFocus.Tint(plain, zones, AimZone.None, missing);
            Assert.Equal(plain.Width, painted.Width);
            Assert.Equal(plain.Height, painted.Height);
            int changed = Enumerable.Range(0, zones.Length).Count(i => (plain.Pixels[i * 4 + 3] == 0) != (painted.Pixels[i * 4 + 3] == 0));
            Assert.True(changed == 0, $"{changed} pixels changed between drawn and see-through in the zoned picture");

            // the head zone is painted on the picture's drawn pixels only
            int headOnClear = Enumerable.Range(0, zones.Length).Count(i => zones[i] == AimZone.Head && plain.Pixels[i * 4 + 3] == 0);
            int head = zones.Count(zone => zone == AimZone.Head);
            Assert.True(head > 300, $"only {head} head pixels");
            Assert.Equal(0, headOnClear);

            // the face under the crest, with the teeth marks (rows 25 to 31, the middle columns), is head: none of its drawn pixels is chest
            (int faceDrawn, int faceNotHead) = CountDrawn(plain, zones, 25, 31, 27, 38, AimZone.Head);
            Assert.True(faceDrawn > 40, $"only {faceDrawn} drawn face pixels");
            Assert.True(faceNotHead == 0, "face not head: " + Describe(plain, zones, 25, 31, 27, 38, AimZone.Head));

            // the crest's tips (rows 0 to 3) are drawn and head
            (int tipDrawn, int tipNotHead) = CountDrawn(plain, zones, 0, 3, 20, 43, AimZone.Head);
            Assert.True(tipDrawn > 0, "no drawn crest tips");
            Assert.True(tipNotHead == 0, "crest tips not head: " + Describe(plain, zones, 0, 3, 20, 43, AimZone.Head));

            // the chest starts below the jaw: the drawn pixels of rows 33 to 36 in the middle columns are chest
            (int chestDrawn, int chestNotChest) = CountDrawn(plain, zones, 33, 36, 27, 38, AimZone.Chest);
            Assert.True(chestDrawn > 40, $"only {chestDrawn} drawn chest pixels below the jaw");
            Assert.True(chestNotChest == 0, "below the jaw not chest: " + Describe(plain, zones, 33, 36, 27, 38, AimZone.Chest));
        }
    }

    // The first drawn pixels of a box that are not the wanted zone, with their alpha and zone, for an assert message.
    private static string Describe(Raster plain, AimZone[] zones, int row0, int row1, int col0, int col1, AimZone wanted)
    {
        var parts = new System.Collections.Generic.List<string>();
        for (int row = row0; row <= row1; row++)
            for (int col = col0; col <= col1; col++)
            {
                int i = row * plain.Width + col;
                if (plain.Pixels[i * 4 + 3] != 0 && BodyZoneMap.LimbOf(zones[i]) != wanted && parts.Count < 12)
                    parts.Add($"({col},{row}) a{plain.Pixels[i * 4 + 3]} z{(int)zones[i]}");
            }
        return string.Join(" ", parts);
    }

    // The drawn pixels (alpha above zero) of a box of rows and columns, and how many of them are not the zone wanted.
    private static (int Drawn, int NotZone) CountDrawn(Raster plain, AimZone[] zones, int row0, int row1, int col0, int col1, AimZone wanted)
    {
        int drawn = 0, notZone = 0;
        for (int row = row0; row <= row1; row++)
            for (int col = col0; col <= col1; col++)
            {
                int i = row * plain.Width + col;
                if (plain.Pixels[i * 4 + 3] == 0)
                    continue;
                drawn++;
                if (BodyZoneMap.LimbOf(zones[i]) != wanted) // the eyes and the mouth are the head's limb, the groin the chest's
                    notZone++;
            }
        return (drawn, notZone);
    }

    // The client's view of the world's appearance tables (the same adapter the picture tests of this folder use).
    private sealed class Tables(ReplicaWorld replica) : IAppearanceSource
    {
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => replica.TryGetAppearance(reference, out entry);
        public string ResolveString(TableRef reference) => replica.ResolveString(reference);
        public string ResolveResource(TableRef reference) => replica.ResolveResource(reference);
    }
}
