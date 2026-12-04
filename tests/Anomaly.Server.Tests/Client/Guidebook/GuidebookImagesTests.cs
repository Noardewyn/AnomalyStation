using System.IO;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>The window's pictures (<see cref="GuidebookImages"/>): which file an [img] names, and the size its texture is made at.</summary>
public class GuidebookImagesTests
{
    [Fact]
    public void A_picture_is_made_at_the_largest_size_the_page_draws_it_and_never_scaled_up()
    {
        // AI Chamber draws Jobstemp.png (64x64) at 32 and then twice at 64: the texture stays 64, the label scales it down for the 32
        Assert.Null(GuidebookImages.TextureSize(64, 64, new[] { (32, 32), (64, 64), (64, 64) }));
        // a screenshot wider than the column: made at the column's width (the largest size drawn), not at the first tag's smaller one
        Assert.Equal(((int, int)?)(600, 300), GuidebookImages.TextureSize(1000, 500, new[] { (200, 100), (600, 300) }));
        // pixel art drawn larger than it is: kept at its own size, the label scales it up (nearest-neighbour)
        Assert.Null(GuidebookImages.TextureSize(32, 32, new[] { (64, 64) }));
        Assert.Null(GuidebookImages.TextureSize(32, 32, Array.Empty<(int, int)>()));
        // the largest on each side: a wide and a tall drawing of one picture make it wide and tall
        Assert.Equal(((int, int)?)(100, 50), GuidebookImages.TextureSize(200, 200, new[] { (100, 10), (50, 50) }));
    }

    [Fact]
    public void Only_the_folders_own_pictures_are_read()
    {
        string folder = Path.Combine("data", "tg-wiki");
        Assert.Equal(Path.Combine(folder, "images", "Crowbar.png"), GuidebookImages.FileOf(folder, "res://guidebook-wiki/images/Crowbar.png"));
        Assert.Null(GuidebookImages.FileOf(folder, "res://guidebook-wiki/images/../index.json"));
        Assert.Null(GuidebookImages.FileOf(folder, "res://guidebook-wiki/images/.."));
        Assert.Null(GuidebookImages.FileOf(folder, "res://guidebook-wiki/images/."));
        // two dots inside a name are part of it (Fishing, Rod Components)
        Assert.Equal(Path.Combine(folder, "images", "Jawed_fishing_hook..png"), GuidebookImages.FileOf(folder, "res://guidebook-wiki/images/Jawed_fishing_hook..png"));
        Assert.Null(GuidebookImages.FileOf(folder, "res://guidebook-wiki/images//etc/passwd"));
        Assert.Null(GuidebookImages.FileOf(folder, "res://guidebook-wiki/images/C:/Windows/win.ini"));
        Assert.Null(GuidebookImages.FileOf(folder, "res://guidebook-wiki/images/sub\\x.png"));
        Assert.Null(GuidebookImages.FileOf(folder, "res://assets/tg/icons/x.png"));
        Assert.Null(GuidebookImages.FileOf(folder, "res://guidebook-wiki/images/"));
        Assert.Null(GuidebookImages.FileOf(null, "res://guidebook-wiki/images/Crowbar.png"));
    }
}
