using Anomaly.Client.Shared.Icons;

namespace Anomaly.Server.Tests.Client.Render;

/// <summary>
/// DV700: the photo item's small picture as the server makes it (Core's _pictures.cs regenerate_small_icon, this recipe) composed by the
/// client: a 36 x 36 card, its 1-pixel grey edge and white border, with the shot scaled to 32 x 32 inside.
/// </summary>
public class PhotoCardTests
{
    [Fact]
    public void ThePhotosPictureIs32PixelsInsideItsFrame()
    {
        var library = new IconLibrary(new MemoryIconFiles());
        library.Register("icons/obj/art/camera.dmi", new FakeIcon().Solid("photo", 0xFF0000FF));
        library.Register("rsc/shot.png", new FakeIcon().Solid("photo", 0x00FF00FF, 192));
        const string recipe = "iconops:icons/obj/art/camera.dmi|photo|0|102,-1,-1,k,34,34|100,1,1,b,#535353,36,36|100,2,2,b,#eeeeee,35,35"
            + "|3,3,3,i,rsc/shot.png,,1|103,1,1,s,32,32";
        Assert.True(library.TryGetIcon(recipe, out IIcon icon));
        Assert.True(icon.TryGetState("photo", out IIconState state));
        Raster card = state.Get(0, 0);
        Assert.Equal((36, 36), (card.Width, card.Height));
        foreach ((int x, int y) in new[] { (0, 0), (35, 0), (0, 35), (35, 35), (18, 0), (0, 18) })
            RasterAssert.Pixel(card, x, y, 0x535353FF); // the grey edge
        foreach ((int x, int y) in new[] { (1, 1), (34, 34), (18, 1), (1, 18) })
            RasterAssert.Pixel(card, x, y, 0xEEEEEEFF); // the white border
        foreach ((int x, int y) in new[] { (2, 2), (33, 33), (2, 33), (33, 2), (18, 18) })
            RasterAssert.Pixel(card, x, y, 0x00FF00FF); // the shot, 32 x 32 from 2 to 33
    }
}
