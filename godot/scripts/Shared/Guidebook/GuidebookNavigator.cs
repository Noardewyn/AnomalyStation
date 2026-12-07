using System.Linq;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>
/// Where the guidebook window is: the open page and the section to show, the pages opened before it (Back) and the ones gone back from
/// (Forward, cleared when another page is opened), and the links between pages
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
    private readonly List<int> _forward = new();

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

    public bool CanGoForward => _forward.Count > 0;

    /// <summary>
    /// The anchor the last link named when no section of its page has it (a table row's or a list item's id on the wiki, such as a
    /// reagent's row): the window looks for its words in the page (<see cref="GuidebookFind.FindAnchor"/>). Null otherwise.
    /// </summary>
    public string LooseAnchor { get; private set; }

    /// <summary>Opens a page at a section; the page open before it goes on the Back list. False for a page that does not exist.</summary>
    public bool Open(int page, int section = 0)
    {
        if (page < 0 || page >= _data.Pages.Count)
            return false;
        if (Page >= 0 && Page != page)
        {
            Push(_history, Page);
            _forward.Clear();
        }
        Page = page;
        LooseAnchor = null;
        Section = section >= 0 && section < _data.Pages[page].Sections.Count ? section : 0;
        return true;
    }

    /// <summary>Follows a link's meta: the page it names (and its section, when the anchor is one of the page's). False for a meta that is not a guidebook link or a page that is not in it.</summary>
    public bool Follow(string meta)
    {
        if (!GuidebookData.TryParseLink(meta, out string title, out string anchor))
            return false;
        int page = FindPage(title);
        int section = FindSection(page, anchor);
        if (page < 0 || !Open(page, section))
            return false;
        if (section == 0 && !string.IsNullOrEmpty(anchor) && !string.Equals(_data.Pages[page].Sections.FirstOrDefault()?.Anchor, anchor, StringComparison.OrdinalIgnoreCase))
            LooseAnchor = anchor;
        return true;
    }

    /// <summary>Goes back to the page open before; false when there is none.</summary>
    public bool Back()
    {
        if (_history.Count == 0)
            return false;
        Push(_forward, Page);
        Page = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        Section = 0;
        LooseAnchor = null;
        return true;
    }

    /// <summary>Goes forward to the page gone back from; false when there is none.</summary>
    public bool Forward()
    {
        if (_forward.Count == 0)
            return false;
        Push(_history, Page);
        Page = _forward[^1];
        _forward.RemoveAt(_forward.Count - 1);
        Section = 0;
        LooseAnchor = null;
        return true;
    }

    private static void Push(List<int> list, int page)
    {
        list.Add(page);
        if (list.Count > MaxHistory)
            list.RemoveAt(0);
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
        // as written, its legacy decoding or another case: pages are downloaded one by one, so a link to a page downloaded later is not fixed when written
        string real = GuidebookBuilder.RealAnchor(sections.Select(s => s.Anchor).ToList(), anchor);
        return real == null ? 0 : Math.Max(0, sections.FindIndex(s => s.Anchor == real));
    }
}
