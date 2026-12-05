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
    /// The size a picture is drawn at on the page before it is fitted to the page's width: twice its own, since the wiki's pictures are made for
    /// its narrow column (sprites of 32 pixels, screenshots of about 300) and are hard to read at their own size.
    /// </summary>
    public static (int Width, int Height) PageSize(int width, int height) => (Twice(width), Twice(height));

    private static int Twice(int size) => (int)Math.Min(2L * size, int.MaxValue); // a page's [img] size is downloaded text

    /// <summary>The longest side of a picture drawn as pixel art in the picture view (a sprite: whole-number steps, no smoothing).</summary>
    public const int PixelArtMaxSide = 256;

    /// <summary>
    /// The size a clicked picture is shown at in the picture view (docs/ai/specs/guidebook.md, "Reading comfort"): as large as fits
    /// <paramref name="roomWidth"/> x <paramref name="roomHeight"/>, the shape kept. Pixel art (not a photo, at most <see cref="PixelArtMaxSide"/>
    /// on its long side) grows by a whole number, drawn without smoothing so its pixels stay sharp; a photo or a larger picture is scaled
    /// smoothly to fit; a picture larger than the room is made smaller. A size or room of nothing gives the picture's own size.
    /// </summary>
    /// <param name="photo">Whether the picture is a photo or a screenshot (the download keeps those as WebP).</param>
    public static (int Width, int Height, bool Smooth) ViewSize(int width, int height, int roomWidth, int roomHeight, bool photo)
    {
        bool pixelArt = !photo && Math.Max(width, height) <= PixelArtMaxSide;
        if (width <= 0 || height <= 0 || roomWidth <= 0 || roomHeight <= 0)
            return (Math.Max(1, width), Math.Max(1, height), !pixelArt);
        double scale = Math.Min((double)roomWidth / width, (double)roomHeight / height);
        if (pixelArt && scale >= 1)
        {
            int times = (int)Math.Floor(scale);
            return (width * times, height * times, false);
        }
        return (Math.Clamp((int)Math.Round(width * scale), 1, roomWidth), Math.Clamp((int)Math.Round(height * scale), 1, roomHeight), !pixelArt);
    }

    /// <summary>The prefix of a picture's own link (<see cref="Clickable"/>): a click on the picture shows it larger.</summary>
    public const string PictureLink = "gbpic:";

    /// <summary>
    /// The BBCode with each picture that is not inside a link made a link to itself (<c>[url=gbpic:PATH][img ...]PATH[/img][/url]</c>), so a click
    /// on it shows it larger; a picture inside a link keeps that link. One pass.
    /// </summary>
    public static string Clickable(string bbcode)
    {
        if (string.IsNullOrEmpty(bbcode) || !bbcode.Contains("[img", StringComparison.Ordinal))
            return bbcode;
        var sb = new System.Text.StringBuilder(bbcode.Length + 64);
        int links = 0, i = 0;
        while (i < bbcode.Length)
        {
            int open = bbcode.IndexOf('[', i);
            if (open < 0)
            {
                sb.Append(bbcode, i, bbcode.Length - i);
                break;
            }
            sb.Append(bbcode, i, open - i);
            if (string.CompareOrdinal(bbcode, open, "[url=", 0, 5) == 0)
                links++;
            else if (string.CompareOrdinal(bbcode, open, "[/url]", 0, 6) == 0)
                links = Math.Max(0, links - 1);
            else if (string.CompareOrdinal(bbcode, open, "[img", 0, 4) == 0 && links == 0)
            {
                int tagEnd = bbcode.IndexOf(']', open);
                int end = tagEnd < 0 ? -1 : bbcode.IndexOf("[/img]", tagEnd, StringComparison.Ordinal);
                if (end > 0)
                {
                    string path = bbcode.Substring(tagEnd + 1, end - tagEnd - 1);
                    if (path.IndexOf(']') < 0)
                    {
                        sb.Append("[url=").Append(PictureLink).Append(path).Append(']').Append(bbcode, open, end + 6 - open).Append("[/url]");
                        i = end + 6;
                        continue;
                    }
                }
            }
            sb.Append('[');
            i = open + 1;
        }
        return sb.ToString();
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
