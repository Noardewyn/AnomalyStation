using System.Globalization;
using System.Linq;
using System.Text;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>
/// The guidebook window's own options (docs/ai/specs/guidebook.md, "Reading comfort"), in the options file as <c>guidebook.NAME=VALUE</c> lines
/// (<see cref="PlayOptions"/>): the page text's size, the page and line the window was last left at, and the bookmarked pages. Every default
/// writes no line, so a file that never set one saves as before. Engine-free.
/// </summary>
public sealed class GuidebookOptions
{
    /// <summary>The smallest and largest text size in per cent, and the step of a key or a wheel notch.</summary>
    public const int MinTextSize = 70, MaxTextSize = 200, TextSizeStep = 10;

    /// <summary>The most bookmarks kept, and the longest title (a wiki title is at most 255 characters).</summary>
    public const int MaxBookmarks = 200, MaxTitle = 255;

    /// <summary>The page text's size in per cent (<c>guidebook.text_size</c>).</summary>
    public int TextSizePercent { get; set; } = 100;

    /// <summary>The page the window was last left at (<c>guidebook.last_page</c>); null for none.</summary>
    public string LastPage { get; set; }

    /// <summary>The line (the label's paragraph) at the top of that page's view (<c>guidebook.last_line</c>).</summary>
    public int LastLine { get; set; }

    private readonly List<string> _bookmarks = new();

    /// <summary>The bookmarked pages' titles in the order they were added (<c>guidebook.bookmarks=A|B</c>; "|" is never in a wiki title).</summary>
    public IReadOnlyList<string> Bookmarks => _bookmarks;

    /// <summary>The text size after <paramref name="steps"/> steps (positive bigger), kept within its range.</summary>
    public static int TextSizeAfter(int now, int steps) => Math.Clamp(now + steps * TextSizeStep, MinTextSize, MaxTextSize);

    /// <summary>
    /// The text size after Ctrl with <paramref name="key"/> (an engine key name): = or the keypad's + a step bigger, - or the keypad's - a step
    /// smaller, 0 or the keypad's 0 back to 100; -1 for any other key.
    /// </summary>
    public static int TextSizeAfterKey(string key, int now) => key switch
    {
        "Equal" or "KpAdd" => TextSizeAfter(now, 1),
        "Minus" or "KpSubtract" => TextSizeAfter(now, -1),
        "Key0" or "Kp0" => 100,
        _ => -1,
    };

    /// <summary>A pixel size scaled by <see cref="TextSizePercent"/>.</summary>
    public int Scaled(int size) => Math.Max(1, (int)Math.Round(size * Math.Clamp(TextSizePercent, MinTextSize, MaxTextSize) / 100.0));

    public bool IsBookmarked(string title) => title != null && _bookmarks.Contains(title, StringComparer.Ordinal);

    /// <summary>Bookmarks a page or takes its bookmark away; returns whether it is bookmarked now. A title that cannot be kept (empty, too long, "|", a line break) or a full list changes nothing.</summary>
    public bool Toggle(string title)
    {
        if (!ValidTitle(title))
            return false;
        if (_bookmarks.Remove(title))
            return false;
        if (_bookmarks.Count >= MaxBookmarks)
            return false;
        _bookmarks.Add(title);
        return true;
    }

    private static bool ValidTitle(string title) =>
        !string.IsNullOrWhiteSpace(title) && title.Length <= MaxTitle && title.Trim() == title && title.IndexOf('|') < 0 && !title.Any(char.IsControl);

    public void AppendTo(StringBuilder sb)
    {
        var c = CultureInfo.InvariantCulture;
        if (TextSizePercent != 100)
            sb.Append("guidebook.text_size=").Append(TextSizePercent.ToString(c)).Append('\n');
        if (LastPage != null)
        {
            sb.Append("guidebook.last_page=").Append(LastPage).Append('\n');
            if (LastLine > 0)
                sb.Append("guidebook.last_line=").Append(LastLine.ToString(c)).Append('\n');
        }
        if (_bookmarks.Count > 0)
            sb.Append("guidebook.bookmarks=").Append(string.Join('|', _bookmarks)).Append('\n');
    }

    /// <summary>Sets one option by its name after <c>guidebook.</c>; false with the problem when the name or value is wrong.</summary>
    public bool TrySet(string name, string value, out string problem)
    {
        problem = null;
        var c = CultureInfo.InvariantCulture;
        switch (name)
        {
            case "text_size":
                if (int.TryParse(value, NumberStyles.None, c, out int size) && size >= MinTextSize && size <= MaxTextSize)
                {
                    TextSizePercent = size;
                    return true;
                }
                problem = $"expected a number from {MinTextSize} to {MaxTextSize}";
                return false;
            case "last_page":
                if (ValidTitle(value))
                {
                    LastPage = value;
                    return true;
                }
                problem = "expected a page title";
                return false;
            case "last_line":
                if (int.TryParse(value, NumberStyles.None, c, out int line) && line <= 10_000_000)
                {
                    LastLine = line;
                    return true;
                }
                problem = "expected a line number";
                return false;
            case "bookmarks":
                _bookmarks.Clear();
                foreach (string title in value.Split('|', StringSplitOptions.RemoveEmptyEntries))
                    if (ValidTitle(title) && !_bookmarks.Contains(title, StringComparer.Ordinal) && _bookmarks.Count < MaxBookmarks)
                        _bookmarks.Add(title);
                return true;
            default:
                problem = "not a guidebook option";
                return false;
        }
    }
}
