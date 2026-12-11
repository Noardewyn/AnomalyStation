using System.Linq;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 20 ("A missing limb"): the area a lost body part leaves is drawn over the picture where the picture is see-through, with
/// the zone's colour, solid on diagonal stripes and at 14 % between them; outlined in cyan on its border when its zone is under the crosshair; its
/// tag reads the zone's name and "MISSING". Tested on the raster the focus paints (AnatomicalFocus.Tint), which is the texture the board shows.
/// </summary>
public class MissingLimbFocusTests
{
    private static readonly FocusColour ArmColour = new(0xFF, 0xA6, 0x2B); // the arms' fill (section 20)
    private static readonly FocusColour Cyan = new(0x38, 0xD9, 0xF5); // the outline
    private const byte Gap = 36; // 14 % of 255, rounded

    [Fact]
    public void A_lost_area_is_solid_on_its_diagonal_stripes_and_14_percent_between_them()
    {
        const int size = 6;
        Raster painted = AnatomicalFocus.Tint(Clear(size), Zones(size, AimZone.LeftArm), AimZone.None, Missing(size, lost: true));
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool stripe = (x + y) % 4 < 2;
                AssertPixel(painted, x, y, ArmColour, stripe ? (byte)255 : Gap);
            }
        // the stripes run diagonally: (x + y) mod 4 below 2 is solid, so row 0 is solid at columns 0 and 1 and 14 % at columns 2 and 3
        AssertPixel(painted, 0, 0, ArmColour, 255);
        AssertPixel(painted, 1, 0, ArmColour, 255);
        AssertPixel(painted, 2, 0, ArmColour, Gap);
        AssertPixel(painted, 3, 0, ArmColour, Gap);
        AssertPixel(painted, 4, 0, ArmColour, 255);
        AssertPixel(painted, 1, 1, ArmColour, Gap);
    }

    [Fact]
    public void A_drawn_pixel_of_a_lost_area_takes_its_zone_fill_and_a_see_through_one_takes_the_stripes()
    {
        const int size = 6;
        Raster picture = Clear(size);
        SetPixel(picture, 1, 1, 10, 20, 30, 255); // clothes over the arm's area
        Raster painted = AnatomicalFocus.Tint(picture, Zones(size, AimZone.LeftArm), AimZone.None, Missing(size, lost: true));
        // the ordinary zone fill over the drawn colour: 10 + (255 - 10) * 0.38, 20 + (166 - 20) * 0.38, 30 + (43 - 30) * 0.38, alpha kept
        AssertPixel(painted, 1, 1, new FocusColour(103, 75, 35), 255);
        AssertPixel(painted, 2, 1, ArmColour, (2 + 1) % 4 < 2 ? (byte)255 : Gap);
    }

    [Fact]
    public void A_see_through_pixel_outside_the_lost_area_stays_clear()
    {
        Raster picture = Clear(4);
        AimZone[] zones = Zones(4, AimZone.None);
        zones[0] = AimZone.Head; // a body part drawn at this pixel is not lost: it stays see-through, as it is
        zones[1] = AimZone.LeftArm;
        bool[] missing = new bool[16];
        missing[1] = true;
        Raster painted = AnatomicalFocus.Tint(picture, zones, AimZone.None, missing);
        AssertPixel(painted, 0, 0, new FocusColour(0, 0, 0), 0);
        AssertPixel(painted, 1, 0, ArmColour, 255);
    }

    [Fact]
    public void The_zone_under_the_crosshair_outlines_its_lost_area_in_cyan_on_the_border_only()
    {
        const int size = 5;
        AimZone[] zones = Zones(size, AimZone.LeftArm);
        bool[] missing = Missing(size, lost: true);
        Raster hovered = AnatomicalFocus.Tint(Clear(size), zones, AimZone.LeftArm, missing);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool border = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                if (border)
                    AssertPixel(hovered, x, y, Cyan, 255);
                else
                    AssertPixel(hovered, x, y, ArmColour, (x + y) % 4 < 2 ? (byte)255 : Gap);
            }

        // not under the crosshair: no outline, the area is the same stripes and gaps as the others
        Raster other = AnatomicalFocus.Tint(Clear(size), zones, AimZone.None, missing);
        AssertPixel(other, 0, 0, ArmColour, 255);
        AssertPixel(other, 0, 2, ArmColour, Gap); // (0 + 2) mod 4 is 2: a gap
    }

    [Fact]
    public void A_lost_zone_is_named_missing_and_a_present_one_is_not()
    {
        const int size = 3;
        AimZone[] zones = Zones(size, AimZone.None);
        zones[4] = AimZone.LeftArm;
        zones[0] = AimZone.Head;
        bool[] missing = new bool[size * size];
        missing[4] = true;
        Assert.Equal(new[] { AimZone.LeftArm }, AnatomicalFocus.MissingZones(zones, missing));
        Assert.Empty(AnatomicalFocus.MissingZones(zones, new bool[size * size]));
        Assert.Equal("L ARM MISSING", AnatomicalFocus.TagOf(AimZone.LeftArm, missing: true));
        Assert.Equal("L ARM", AnatomicalFocus.TagOf(AimZone.LeftArm, missing: false));
        Assert.Equal("HEAD", AnatomicalFocus.TagOf(AimZone.Head, missing: false));
    }

    private static Raster Clear(int size) => new(size, size, new byte[size * size * 4]);

    private static AimZone[] Zones(int size, AimZone zone) => Enumerable.Repeat(zone, size * size).ToArray();

    private static bool[] Missing(int size, bool lost) => Enumerable.Repeat(lost, size * size).ToArray();

    private static void SetPixel(Raster raster, int x, int y, byte r, byte g, byte b, byte a)
    {
        int at = (y * raster.Width + x) * 4;
        (raster.Pixels[at], raster.Pixels[at + 1], raster.Pixels[at + 2], raster.Pixels[at + 3]) = (r, g, b, a);
    }

    private static void AssertPixel(Raster raster, int x, int y, FocusColour colour, byte alpha)
    {
        int at = (y * raster.Width + x) * 4;
        Assert.Equal(new[] { colour.R, colour.G, colour.B, alpha }, raster.Pixels.AsSpan(at, 4).ToArray());
    }
}
