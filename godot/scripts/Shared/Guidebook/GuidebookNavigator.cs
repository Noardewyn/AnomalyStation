namespace Anomaly.Client.Shared.Guidebook;

/// <summary>
/// Where the guidebook window is: the open page and the section to show, the pages opened before it (Back), and the links between pages
/// (<c>[url=gb:Title#Anchor]</c>, <see cref="GuidebookData.TryParseLink"/>). Engine-free.
/// </summary>
public sealed class GuidebookNavigator
{
    /// <summary>How many pages Back remembers.</summary>
    public const int MaxHistory = 100;

    private readonly GuidebookData _data;
    private readonly Dictionary<string, int> _byTitle = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _byTitleIgnoringCase = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<int> _history = new();

    public GuidebookNavigator(GuidebookData data)
    {
        _data = data;
        for (int i = 0; i < data.Pages.Count; i++)
        {
            _byTitle.TryAdd(data.Index.Pages[i].Title, i);
            _byTitleIgnoringCase.TryAdd(data.Index.Pages[i].Title, i);
        }
    }

    /// <summary>The open page; -1 before the first.</summary>
    public int Page { get; private set; } = -1;

    /// <summary>The section of <see cref="Page"/> to show (0: the top).</summary>
    public int Section { get; private set; }

    public bool CanGoBack => _history.Count > 0;

    /// <summary>Opens a page at a section; the page open before it goes on the Back list. False for a page that does not exist.</summary>
    public bool Open(int page, int section = 0)
    {
        if (page < 0 || page >= _data.Pages.Count)
            return false;
        if (Page >= 0 && Page != page)
        {
            _history.Add(Page);
            if (_history.Count > MaxHistory)
                _history.RemoveAt(0);
        }
        Page = page;
        Section = section >= 0 && section < _data.Pages[page].Sections.Count ? section : 0;
        return true;
    }

    /// <summary>Follows a link's meta: the page it names (and its section, when the anchor is one of the page's). False for a meta that is not a guidebook link or a page that is not in it.</summary>
    public bool Follow(string meta)
    {
        if (!GuidebookData.TryParseLink(meta, out string title, out string anchor))
            return false;
        int page = FindPage(title);
        return page >= 0 && Open(page, FindSection(page, anchor));
    }

    /// <summary>Goes back to the page open before; false when there is none.</summary>
    public bool Back()
    {
        if (_history.Count == 0)
            return false;
        Page = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        Section = 0;
        return true;
    }

    /// <summary>A page by its title (exactly, else ignoring case); -1 when none has it.</summary>
    public int FindPage(string title)
    {
        if (string.IsNullOrEmpty(title))
            return -1;
        return _byTitle.TryGetValue(title, out int page) ? page : _byTitleIgnoringCase.TryGetValue(title, out page) ? page : -1;
    }

    /// <summary>The section of a page with that anchor (exactly, else ignoring case); 0 (the top) when none has it.</summary>
    public int FindSection(int page, string anchor)
    {
        if (string.IsNullOrEmpty(anchor) || page < 0 || page >= _data.Pages.Count)
            return 0;
        List<GuidebookSection> sections = _data.Pages[page].Sections;
        int found = sections.FindIndex(s => s.Anchor == anchor);
        if (found < 0)
            found = sections.FindIndex(s => string.Equals(s.Anchor, anchor, StringComparison.OrdinalIgnoreCase));
        return found >= 0 ? found : 0;
    }
}
