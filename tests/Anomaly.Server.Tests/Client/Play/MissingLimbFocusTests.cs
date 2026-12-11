using System.Linq;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 20 ("A missing limb"): the area a lost body part leaves is drawn over the picture where the picture is see-through, evenly
/// faint in the zone's colour (about 35 %); its edge pixels carry a dashed outline (2 on, 1 off) in the same colour, cyan when the zone is under the
/// crosshair; its tag reads the zone's name and "MISSING". Tested on the raster the focus paints (AnatomicalFocus.Tint), which is the texture the board shows.
/// </summary>
public class MissingLimbFocusTests
{
    private static readonly FocusColour ArmColour = new(0xFF, 0xA6, 0x2B); // the arms' fill (section 20)
    private static readonly FocusColour Cyan = new(0x38, 0xD9, 0xF5); // the outline
    private const byte Faint = 89; // 35 % of 255, rounded

    [Fact]
    public void A_lost_area_is_evenly_faint_inside_and_dashed_solid_on_its_own_edge()
    {
        const int size = 6;
        Raster painted = AnatomicalFocus.Tint(Clear(size), Zones(size, AimZone.LeftArm), AimZone.None, Missing(size, lost: true));

        // the inside is faint in the zone's colour, whatever the dashes
        AssertPixel(painted, 2, 2, ArmColour, Faint);
        AssertPixel(painted, 3, 3, ArmColour, Faint);
        AssertPixel(painted, 1, 4, ArmColour, Faint);

        // the edge (the picture's border here): solid on the dashes, (x + y) mod 3 below 2, faint between them
        AssertPixel(painted, 0, 0, ArmColour, 255); // 0 mod 3: on
        AssertPixel(painted, 0, 1, ArmColour, 255); // 1 mod 3: on
        AssertPixel(painted, 0, 2, ArmColour, Faint); // 2 mod 3: off
        AssertPixel(painted, 5, 0, ArmColour, Faint); // 5 mod 3: off
        AssertPixel(painted, 5, 1, ArmColour, 255); // 6 mod 3: on
    }

    [Fact]
    public void A_lost_area_next_to_present_pixels_is_dashed_on_the_edge_only()
    {
        // a 5 x 5 picture: the lost area is its centre 3 x 3; the ring around it is the body's own chest, see-through and not lost
        const int size = 5;
        AimZone[] zones = Zones(size, AimZone.Chest);
        bool[] missing = new bool[size * size];
        for (int y = 1; y <= 3; y++)
            for (int x = 1; x <= 3; x++)
            {
                zones[y * size + x] = AimZone.LeftArm;
                missing[y * size + x] = true;
            }
        Raster painted = AnatomicalFocus.Tint(Clear(size), zones, AimZone.None, missing);

        AssertPixel(painted, 2, 2, ArmColour, Faint); // the middle is inside the area: no edge, no dash
        AssertPixel(painted, 1, 1, ArmColour, Faint); // an edge pixel: (1 + 1) mod 3 is 2, off
        AssertPixel(painted, 2, 1, ArmColour, 255); // an edge pixel: (2 + 1) mod 3 is 0, on
        AssertPixel(painted, 3, 2, ArmColour, Faint); // an edge pixel: (3 + 2) mod 3 is 2, off
        AssertPixel(painted, 0, 0, new FocusColour(0, 0, 0), 0); // the chest's ring is clear and not lost: nothing is drawn outside the area
    }

    [Fact]
    public void A_drawn_pixel_of_a_lost_area_takes_its_zone_fill_and_a_see_through_one_takes_the_faint_fill()
    {
        const int size = 6;
        Raster picture = Clear(size);
        SetPixel(picture, 1, 1, 10, 20, 30, 255); // clothes over the arm's area
        Raster painted = AnatomicalFocus.Tint(picture, Zones(size, AimZone.LeftArm), AimZone.None, Missing(size, lost: true));
        // the ordinary zone fill over the drawn colour: 10 + (255 - 10) * 0.38, 20 + (166 - 20) * 0.38, 30 + (43 - 30) * 0.38, alpha kept
        AssertPixel(painted, 1, 1, new FocusColour(103, 75, 35), 255);
        AssertPixel(painted, 2, 2, ArmColour, Faint);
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
        AssertPixel(painted, 1, 0, ArmColour, 255); // an edge pixel: 1 mod 3 is on
    }

    [Fact]
    public void The_zone_under_the_crosshair_dashes_its_lost_edge_in_cyan_and_its_inside_stays_zone_coloured()
    {
        const int size = 5;
        AimZone[] zones = Zones(size, AimZone.LeftArm);
        bool[] missing = Missing(size, lost: true);
        Raster hovered = AnatomicalFocus.Tint(Clear(size), zones, AimZone.LeftArm, missing);

        AssertPixel(hovered, 0, 0, Cyan, 255); // an edge dash, on
        AssertPixel(hovered, 1, 0, Cyan, 255); // an edge dash, on
        AssertPixel(hovered, 0, 2, ArmColour, Faint); // an edge gap, off: the zone's faint fill, not cyan
        AssertPixel(hovered, 2, 2, ArmColour, Faint); // the inside: the zone's faint fill, not cyan

        // not under the crosshair: the same dashes in the zone's own colour
        Raster other = AnatomicalFocus.Tint(Clear(size), zones, AimZone.None, missing);
        AssertPixel(other, 0, 0, ArmColour, 255);
        AssertPixel(other, 0, 2, ArmColour, Faint);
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
