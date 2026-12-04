namespace Anomaly.Client.Shared.Guidebook;

/// <summary>
/// The search palette's state (docs/ai/specs/guidebook.md, "The search"): the query, its results as the player types, the chosen result
/// (up and down move it, Enter opens it) and the suggestions an empty query shows. Engine-free.
/// </summary>
public sealed class GuidebookPalette
{
    /// <summary>The mockup's suggestions for an empty search.</summary>
    public static readonly IReadOnlyList<string> Suggestions = new[] { "supermatter", "how do i set up the engine", "botny", "space law", "cuffs", "medical", "cling", "toxins bomb" };

    private readonly Func<string, List<GuidebookHit>> _search;

    /// <param name="search">The search (<see cref="GuidebookSearch.Search"/>); null while its index is not built yet.</param>
    public GuidebookPalette(Func<string, List<GuidebookHit>> search) => _search = search;

    public string Query { get; private set; } = "";

    public IReadOnlyList<GuidebookHit> Results { get; private set; } = Array.Empty<GuidebookHit>();

    /// <summary>The chosen result's number; 0 when there are none.</summary>
    public int Selected { get; private set; }

    /// <summary>Whether the suggestions show: the query is empty.</summary>
    public bool ShowsSuggestions => Query.Length == 0;

    /// <summary>The chosen result; null when there are none.</summary>
    public GuidebookHit Chosen => Results.Count > 0 ? Results[Selected] : null;

    /// <summary>Searches for <paramref name="query"/> (trimmed) at once; the first result is chosen.</summary>
    public void SetQuery(string query)
    {
        string trimmed = Trim(query);
        Show(trimmed, trimmed.Length == 0 || _search == null ? Array.Empty<GuidebookHit>() : _search(trimmed));
    }

    /// <summary>Shows a search's results that were found elsewhere (the window searches off its main thread); the first result is chosen.</summary>
    public void Show(string query, IReadOnlyList<GuidebookHit> results)
    {
        Query = Trim(query);
        Results = Query.Length == 0 ? Array.Empty<GuidebookHit>() : results ?? Array.Empty<GuidebookHit>();
        Selected = 0;
    }

    /// <summary>The query as searched: without the spaces around it.</summary>
    public static string Trim(string query) => (query ?? "").Trim();

    /// <summary>Moves the choice by <paramref name="delta"/> (up -1, down +1), kept within the results.</summary>
    public void Move(int delta)
    {
        if (Results.Count == 0)
            return;
        Selected = Math.Clamp(Selected + delta, 0, Results.Count - 1);
    }

    /// <summary>Chooses a result by its number (a click); false when there is no such result.</summary>
    public bool Choose(int index)
    {
        if (index < 0 || index >= Results.Count)
            return false;
        Selected = index;
        return true;
    }
}
