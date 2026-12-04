using System.IO;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>Where a page's picture is on disk and the size its texture is made at (the window reads the pictures itself). Engine-free.</summary>
public static class GuidebookImages
{
    /// <summary>
    /// The prefix of a picture's path in the pages' [img] tags: no file of the game's; the window reads the picture from the download's
    /// images/ folder and puts its texture in Godot's resource cache under this path, where the page's label finds it.
    /// </summary>
    public const string ResPrefix = "res://guidebook-wiki/images/";

    private static readonly char[] Separators = { '/', '\\', ':' };

    /// <summary>
    /// The file of an [img] path in the downloaded wiki's folder; null for a path that is not one of the folder's pictures: another prefix, a name with a
    /// folder separator or a drive ('/', '\', ':'), a rooted name, or "." or "..". A name that only contains ".." ("Jawed_fishing_hook..png") is a file.
    /// </summary>
    public static string FileOf(string folder, string resPath)
    {
        if (folder == null || resPath == null || !resPath.StartsWith(ResPrefix, StringComparison.Ordinal))
            return null;
        string name = resPath.Substring(ResPrefix.Length);
        if (name.Length == 0 || name is "." or ".." || Path.IsPathRooted(name) || name.IndexOfAny(Separators) >= 0)
            return null;
        return Path.Combine(folder, "images", name);
    }

    /// <summary>
    /// The size to make a picture's texture at, given its own size and every size the page draws it at: on each side the largest size drawn, no
    /// larger than the picture's own, so the label only ever scales the texture down; null to keep the picture's own size (nothing smaller is
    /// drawn, or nothing at all).
    /// </summary>
    public static (int Width, int Height)? TextureSize(int width, int height, IEnumerable<(int Width, int Height)> drawn)
    {
        int w = 0, h = 0;
        foreach ((int dw, int dh) in drawn)
            (w, h) = (Math.Max(w, dw), Math.Max(h, dh));
        if (w <= 0 || h <= 0)
            return null;
        (w, h) = (Math.Min(w, width), Math.Min(h, height));
        return w == width && h == height ? null : (w, h);
    }
}
