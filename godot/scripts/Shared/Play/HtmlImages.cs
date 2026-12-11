using System.Globalization;
using System.Text.RegularExpressions;

namespace Anomaly.Client.Shared;

/// <summary>A piece of a browse() page: its HTML up to the next picture (<see cref="Html"/>), or a picture (<see cref="Source"/>).</summary>
/// <param name="Html">The HTML of a text piece, null for a picture.</param>
/// <param name="Source">The picture's resource (a runtime image <c>rsc/MD5.png</c>, an icon recipe or a plain PNG of tg's icons), null for text.</param>
/// <param name="Width">The picture's width attribute in pixels, 0 when it names none.</param>
/// <param name="Height">The picture's height attribute in pixels, 0 when it names none.</param>
/// <param name="WidthPercent">The picture's width attribute in percent of the page (tg's command report logo, <c>width='50%'</c>), 0 when it names none.</param>
public readonly record struct HtmlPiece(string Html, string Source, int Width, int Height, int WidthPercent = 0);

/// <summary>
/// DV685: the pictures of a browse() page (tg's photo window, <c>&lt;img src='tmp_photo.png' width='480'&gt;</c>, whose source the server's
/// browse_rsc made the picture's resource). The page is split at each <c>&lt;img&gt;</c> whose source is one the client draws (a runtime
/// image, an icon recipe, or a plain PNG of the client's copy of tg's icons such as the command report's logo); any other picture stays
/// in the text, which drops it. Engine-free (compiled into the tests too).
/// </summary>
public static class HtmlImages
{
    private static readonly Regex Img = new("<img\\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex ClassAttribute = new("\\bclass\\s*=\\s*(['\"])([^'\"]*)\\1", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Attribute = new("\\b(src|width|height)\\s*=\\s*(['\"])([^'\"]*)\\2", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>The pieces of <paramref name="html"/> in order; a page with no picture is one text piece.</summary>
    public static List<HtmlPiece> Split(string html)
    {
        var pieces = new List<HtmlPiece>();
        html ??= "";
        int at = 0;
        foreach (Match tag in Img.Matches(html))
        {
            string source = null;
            int width = 0, height = 0, percent = 0;
            foreach (Match a in Attribute.Matches(tag.Value))
            {
                string value = a.Groups[3].Value;
                switch (a.Groups[1].Value.ToLowerInvariant())
                {
                    case "src": source = value; break;
                    case "width": width = Pixels(value); percent = Percent(value); break;
                    case "height": height = Pixels(value); break;
                }
            }
            if (!Drawn(source) || InLine(tag.Value))
                continue;
            if (tag.Index > at)
                pieces.Add(new HtmlPiece(html.Substring(at, tag.Index - at), null, 0, 0));
            pieces.Add(new HtmlPiece(null, source, width, height, percent));
            at = tag.Index + tag.Length;
        }
        if (at < html.Length || pieces.Count == 0)
            pieces.Add(new HtmlPiece(html.Substring(at), null, 0, 0));
        return pieces;
    }

    /// <summary>
    /// Whether the <c>&lt;img&gt;</c> tag <paramref name="tag"/> is an icon picture of the text (its class names <c>icon</c>: tg's
    /// icon2html and icon2base64html, the round-end report's purchases): it stays in its text piece and is drawn in the line, as in the chat.
    /// </summary>
    public static bool InLine(string tag)
        => tag != null && ClassAttribute.Match(tag) is { Success: true } c
            && Array.Exists(c.Groups[2].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries), n => n.Equals("icon", StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether the client draws a picture of <paramref name="source"/>: a runtime image, an icon recipe or a plain icon PNG.</summary>
    public static bool Drawn(string source)
        => source != null && (source.StartsWith("rsc/", StringComparison.Ordinal) || source.StartsWith("iconops:", StringComparison.Ordinal) || PlainPicture(source));

    /// <summary>Whether <paramref name="source"/> is a plain PNG of the client's copy of tg's icons (<c>icons/ui/logos/nanotrasen-logo.png</c>).</summary>
    public static bool PlainPicture(string source)
        => source != null && source.StartsWith("icons/", StringComparison.Ordinal) && source.EndsWith(".png", StringComparison.Ordinal) && !source.Contains("..", StringComparison.Ordinal);

    private static int Pixels(string value)
        => int.TryParse(value.Trim().TrimEnd('x', 'p'), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n is > 0 and <= 4096 ? n : 0;

    private static int Percent(string value)
    {
        value = value.Trim();
        return value.EndsWith('%') && int.TryParse(value.TrimEnd('%'), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n is > 0 and <= 100 ? n : 0;
    }
}
