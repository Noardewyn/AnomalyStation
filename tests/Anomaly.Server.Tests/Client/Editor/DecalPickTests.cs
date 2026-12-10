using Anomaly.Client.Shared.Editor;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.Tg;

namespace Anomaly.Server.Tests.Client.Editor;

/// <summary>A click on a floor takes the decal whose picture covers the clicked pixel (D440).</summary>
public sealed class DecalPickTests
{
    private const string Floor = "/turf/open/floor/iron";
    private const string Half = "/obj/effect/turf_decal/half";
    private const string Corner = "/obj/effect/turf_decal/corner";

    // the west half of a 32 x 32 tile drawn, and the south-west 8 x 8 corner drawn
    private static readonly Raster WestHalf = Drawn((x, _) => x < 16);
    private static readonly Raster SouthWest = Drawn((x, y) => x < 8 && y >= 24);

    private static Raster Drawn(Func<int, int, bool> at)
    {
        var raster = new Raster(32, 32);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                raster.Pixels[(y * 32 + x) * 4 + 3] = at(x, y) ? (byte)255 : (byte)0;
        return raster;
    }

    private static readonly MapMember[] Tile =
    {
        new(Floor, null), new(Half, null), new(Corner, null), new("/area/station/hallway", null),
    };

    private static Raster PictureOf(MapMember member) => member.Path == Half ? WestHalf : member.Path == Corner ? SouthWest : null;

    [Fact]
    public void Covers_reads_the_pixel_from_the_south_west()
    {
        Assert.True(DecalPick.Covers(SouthWest, 1, 1));
        Assert.True(DecalPick.Covers(SouthWest, 8, 8));
        Assert.False(DecalPick.Covers(SouthWest, 9, 1));
        Assert.False(DecalPick.Covers(SouthWest, 1, 32));
        Assert.False(DecalPick.Covers(null, 1, 1));
    }

    [Fact]
    public void The_top_decal_under_the_point_comes_first()
    {
        Assert.Equal(2, DecalPick.Pick(Tile, PictureOf, 2, 2, null)); // both cover it: the corner is drawn over the half
        Assert.Equal(1, DecalPick.Pick(Tile, PictureOf, 10, 20, null));
        Assert.Equal(0, DecalPick.Pick(Tile, PictureOf, 30, 20, null)); // bare floor: the turf
    }

    [Fact]
    public void A_click_again_goes_through_what_is_under_the_point_then_the_rest()
    {
        Assert.Equal(1, DecalPick.Pick(Tile, PictureOf, 2, 2, 2));
        Assert.Equal(0, DecalPick.Pick(Tile, PictureOf, 2, 2, 1));
        Assert.Equal(2, DecalPick.Pick(Tile, PictureOf, 2, 2, 0)); // and round again
        // on bare floor the turf, then the decals that cover nothing there
        Assert.Equal(1, DecalPick.Pick(Tile, PictureOf, 30, 20, 0));
        // a decal of the tile that is not under the point is left for the one that is
        Assert.Equal(1, DecalPick.Pick(Tile, PictureOf, 10, 20, 2));
        // the turf, selected by a click on bare floor, is left for the decal clicked
        Assert.Equal(1, DecalPick.Pick(Tile, PictureOf, 10, 20, 0));
    }

    [Fact]
    public void A_tile_with_no_turf_or_decal_gives_none()
        => Assert.Equal(-1, DecalPick.Pick(new MapMember[] { new("/obj/structure/table", null) }, PictureOf, 1, 1, null));
}
