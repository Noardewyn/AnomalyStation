using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Client.Render;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// A body part the body lacks is aimed at on the area its own limb picture would cover (ui-overhaul.md section 19): the zone map and the hit mask
/// include it, the picture does not (nothing is drawn there), and a missing head gets no eyes or mouth. Hand-made 32 x 32 limb pictures named as tg's
/// bodyparts.dmi names them, so every pixel can be named.
/// </summary>
public class BodyZoneAbsentTests
{
    private const string Limbs = "icons/mob/human/bodyparts.dmi";
    private const uint Opaque = 0xFFFFFFFF;
    private const byte South = ByondDir.South;

    // The limb pictures in icon coordinates (x and y from the lower left, boxes inclusive). The right arm's box (columns 20 to 28) overlaps the chest's
    // (columns 10 to 22) on columns 20 to 22, where the present chest keeps the pixel.
    private static readonly Dictionary<string, (int X0, int X1, int Y0, int Y1)> Boxes = new()
    {
        ["human_head_m"] = (12, 20, 24, 30),
        ["human_chest_m"] = (10, 22, 12, 23),
        ["human_l_arm"] = (4, 9, 12, 22),
        ["human_r_arm"] = (20, 28, 12, 22),
        ["human_l_leg"] = (10, 15, 1, 11),
        ["human_r_leg"] = (17, 22, 1, 11),
    };

    private static Raster Box(string state, uint rgba)
    {
        var (x0, x1, y0, y1) = Boxes[state];
        var raster = new Raster(32, 32);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                raster.Set(x - 1, 32 - y, rgba); // Raster rows run from the top
        return raster;
    }

    // A body with the given limbs (tg's state names) on a limb file that draws the states in fileStates (each in rgba).
    private static (TestTables Tables, AppearanceCompositor Compositor, TableRef Look) Body(IEnumerable<string> limbs, IEnumerable<string> fileStates, uint rgba = Opaque)
    {
        var icon = new FakeIcon();
        foreach (string state in fileStates)
            icon.State(state, 1, 1, Box(state, rgba));
        var library = new IconLibrary(new MemoryIconFiles());
        library.Register(Limbs, icon);
        var tables = new TestTables();
        TableRef look = tables.Add(null, null, entry => entry.Overlays.AddRange(limbs.Select(state => tables.Add(Limbs, state)).ToList()));
        return (tables, new AppearanceCompositor(library), look);
    }

    // The alpha of a picture's pixel at icon coordinates (x, y), the picture's origin counted in.
    private static byte Alpha(ComposedRaster picture, Raster raster, int x, int y)
        => raster.Pixels[((raster.Height - 1 - (picture.OriginY + y - 1)) * raster.Width + picture.OriginX + x - 1) * 4 + 3];

    private static readonly string[] AllStates = Boxes.Keys.ToArray();

    [Fact]
    public void AMissingArmIsAimedAtTheAreaItsOwnPictureCovers()
    {
        var (tables, compositor, look) = Body(new[] { "human_head_m", "human_chest_m", "human_l_arm", "human_l_leg", "human_r_leg" }, AllStates);
        BodyZoneMap map = BodyZoneAim.ZoneMap(tables, compositor, look, South);

        Assert.Equal(AimZone.RightArm, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 25, 17)); // where the lost arm was
        Assert.True(map.IsAbsent(25, 17));
        Assert.Equal(AimZone.LeftArm, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 6, 17)); // the arm the body has
        Assert.False(map.IsAbsent(6, 17));
        Assert.Equal(AimZone.Chest, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 16, 18));
        Assert.Equal(AimZone.None, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 1, 1));
    }

    [Fact]
    public void WithBothArmsMissingEachArmIsAimedAtItsOwnArea()
    {
        // No arm is left to copy, so the arms' pictures come from the chest's file: human_chest_m gives the prefix, and an arm's state has no gender suffix.
        var (tables, compositor, look) = Body(new[] { "human_head_m", "human_chest_m", "human_l_leg", "human_r_leg" }, AllStates);
        BodyZoneMap map = BodyZoneAim.ZoneMap(tables, compositor, look, South);

        Assert.Equal(AimZone.RightArm, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 25, 17)); // where the right arm was
        Assert.True(map.IsAbsent(25, 17));
        Assert.Equal(AimZone.LeftArm, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 6, 17)); // where the left arm was
        Assert.True(map.IsAbsent(6, 17));
        Assert.Equal(AimZone.Chest, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 16, 18)); // the chest is drawn there, it keeps the pixel
        Assert.False(map.IsAbsent(16, 18));

        Assert.True(compositor.TryCompose(tables, look, South, 0, out ComposedRaster picture));
        Raster mask = BodyZoneAim.BodyMask(tables, compositor, look, South, picture);
        Assert.Equal(255, Alpha(picture, mask, 25, 17)); // the pick meets the body where the right arm was
        Assert.Equal(255, Alpha(picture, mask, 6, 17));
    }

    [Fact]
    public void WithBothLegsMissingEachLegIsAimedAtItsOwnArea()
    {
        var (tables, compositor, look) = Body(new[] { "human_head_m", "human_chest_m", "human_l_arm", "human_r_arm" }, AllStates);
        BodyZoneMap map = BodyZoneAim.ZoneMap(tables, compositor, look, South);

        Assert.Equal(AimZone.LeftLeg, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 12, 6));
        Assert.True(map.IsAbsent(12, 6));
        Assert.Equal(AimZone.RightLeg, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 20, 6));
        Assert.True(map.IsAbsent(20, 6));
        Assert.Equal(AimZone.Chest, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 16, 18));
    }

    [Fact]
    public void WhereAPresentPartIsDrawnItKeepsThePixelOfTheMissingArm()
    {
        // The missing arm's box reaches under the chest's columns 20 to 22: the chest, drawn there, is what a click finds.
        var (tables, compositor, look) = Body(new[] { "human_head_m", "human_chest_m", "human_l_arm", "human_l_leg", "human_r_leg" }, AllStates);
        Assert.Equal(AimZone.Chest, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 21, 17));
        Assert.False(BodyZoneAim.ZoneMap(tables, compositor, look, South).IsAbsent(21, 17));
    }

    [Fact]
    public void TheMissingArmsAreaIsHitWhereNothingIsDrawnOnceTheBodyIsDrawn()
    {
        var (tables, compositor, look) = Body(new[] { "human_head_m", "human_chest_m", "human_l_arm", "human_l_leg", "human_r_leg" }, AllStates);
        Assert.True(compositor.TryCompose(tables, look, South, 0, out ComposedRaster picture));
        Raster mask = BodyZoneAim.BodyMask(tables, compositor, look, South, picture);

        Assert.Equal(0, Alpha(picture, picture.Image, 25, 17)); // nothing is drawn where the arm was
        Assert.Equal(255, Alpha(picture, mask, 25, 17)); // the pick still meets the body there
        Assert.Equal(255, Alpha(picture, mask, 16, 18)); // a drawn body part
        Assert.Equal(0, Alpha(picture, mask, 1, 1)); // nothing of the body there
    }

    [Fact]
    public void ABodyWhoseFileHasNoPictureOfTheMissingPartGetsNoArea()
    {
        // tg's limb file without the right arm's state: the body is built otherwise, so nothing changes for it.
        var (tables, compositor, look) = Body(new[] { "human_head_m", "human_chest_m", "human_l_arm", "human_l_leg", "human_r_leg" },
            AllStates.Where(state => state != "human_r_arm"));
        BodyZoneMap map = BodyZoneAim.ZoneMap(tables, compositor, look, South);

        Assert.Equal(AimZone.None, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 25, 17));
        Assert.False(map.IsAbsent(25, 17));
        Assert.True(compositor.TryCompose(tables, look, South, 0, out ComposedRaster picture));
        Assert.Equal(0, Alpha(picture, BodyZoneAim.BodyMask(tables, compositor, look, South, picture), 25, 17));
    }

    [Fact]
    public void AMissingHeadGetsItsAreaWithoutEyesOrMouth()
    {
        // The head comes from the chest's picture (human_chest_m becomes human_head_m); its eyes and mouth need no area, as a head that is not there has none.
        var (tables, compositor, look) = Body(new[] { "human_chest_m", "human_l_arm", "human_r_arm", "human_l_leg", "human_r_leg" }, AllStates);
        BodyZoneMap map = BodyZoneAim.ZoneMap(tables, compositor, look, South);

        Assert.Equal(AimZone.Head, BodyZoneAim.ZoneAtPixel(tables, compositor, look, South, 16, 27));
        Assert.True(map.IsAbsent(16, 27));
        for (int y = 1; y <= 32; y++)
            for (int x = 1; x <= 32; x++)
                Assert.False(map.At(x, y) is AimZone.Eyes or AimZone.Mouth, $"a missing head has an eye or mouth zone at {x},{y}");
    }

    [Fact]
    public void AnInvisibleBodysMissingPartIsNotHit()
    {
        // The body's own parts drawn see-through: the mob is not hit where its parts are (BodyMask's drawn-pixel rule), so neither is a missing part's area.
        var (tables, compositor, look) = Body(new[] { "human_head_m", "human_chest_m", "human_l_arm", "human_l_leg", "human_r_leg" }, AllStates, rgba: 0);
        Assert.True(compositor.TryCompose(tables, look, South, 0, out ComposedRaster picture));
        Raster mask = BodyZoneAim.BodyMask(tables, compositor, look, South, picture);

        Assert.Equal(0, Alpha(picture, mask, 25, 17));
        Assert.Equal(0, Alpha(picture, mask, 16, 18));
    }

    [Fact]
    public void APictureOfABodyWithAMissingArmFlagsTheArmsAreaAndNoOtherPixel()
    {
        // The focus paints the lost area only where the picture of the body has it: the flags are the right arm's area in the picture, and the
        // zone set the tags are made from names the right arm alone.
        var (tables, compositor, look) = Body(new[] { "human_head_m", "human_chest_m", "human_l_arm", "human_l_leg", "human_r_leg" }, AllStates);
        BodyZoneMap map = BodyZoneAim.ZoneMap(tables, compositor, look, South);
        Assert.True(compositor.TryCompose(tables, look, South, 0, out ComposedRaster picture));
        AimZone[] zones = BodyZoneAim.PictureZones(tables, compositor, look, picture, map, out bool[] missing);
        Assert.NotNull(zones);

        // the picture's index of an icon-square pixel (x, y), counted as Alpha does it
        int Index(int x, int y) => (picture.Image.Height - 1 - (picture.OriginY + y - 1)) * picture.Image.Width + picture.OriginX + x - 1;
        Assert.True(missing[Index(25, 17)]); // the right arm's area, where nothing is drawn
        Assert.Equal(AimZone.RightArm, zones[Index(25, 17)]);
        Assert.False(missing[Index(6, 17)]); // the left arm the body has
        Assert.False(missing[Index(16, 18)]); // the chest, drawn
        Assert.False(missing[Index(16, 27)]); // the head, drawn
        Assert.False(missing[Index(12, 6)]); // the left leg, drawn

        // every flagged pixel is in the right arm's box (columns 23 to 28 past the chest's, rows 12 to 22) and is the right arm's zone
        var flagged = Enumerable.Range(0, zones.Length).Where(i => missing[i]).ToList();
        Assert.NotEmpty(flagged);
        foreach (int i in flagged)
        {
            int row = i / picture.Image.Width, col = i % picture.Image.Width;
            int x = col - picture.OriginX + 1, y = (picture.Image.Height - 1 - row) - picture.OriginY + 1;
            Assert.Equal(AimZone.RightArm, zones[i]);
            Assert.InRange(x, 23, 28);
            Assert.InRange(y, 12, 22);
        }
        Assert.Equal(new[] { AimZone.RightArm }, AnatomicalFocus.MissingZones(zones, missing));
        Assert.Equal("R ARM MISSING", AnatomicalFocus.TagOf(AimZone.RightArm, missing: true));
    }
}
