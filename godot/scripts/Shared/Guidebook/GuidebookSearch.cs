using System.Linq;
using System.Text.RegularExpressions;

namespace Anomaly.Client.Shared.Guidebook;

// The guidebook's search (docs/ai/specs/guidebook.md, "The search"). Engine-free. It ranks as the approved mockup did with
// MiniSearch 6.3.0 and these settings: every section is a document with the fields title (the page title, on the page's
// first section whether or not it has a heading, so a page with no opening text still gets the title boost), aliases (the
// wiki's redirects to it), ptitle (the page title, every section), heading and text; field boosts 10, 7, 4, 3 and 1;
// BM25+ (k 1.2, b 0.7, d 0.5); a query word of 3 or more letters also matches words it begins (weight 0.375 * len /
// (len + 0.3 * extra letters)), one of 5 or more letters also matches words within a Levenshtein distance of
// round(0.2 * length) (weight 0.45 * len / (len + distance)); common English words are dropped; all words must match
// (AND), and when that finds nothing any word may (OR); a result's score is multiplied by the number of query words it
// matched. Pages in the large Locations and More groups count a little less, as in the mockup, and so do pages the wiki
// has not edited in the five years before the scrape (old pages ranked down). The list keeps two results per page.

/// <summary>One search result: a section of a page.</summary>
public sealed class GuidebookHit
{
    public int Page { get; init; }
    public int Section { get; init; }
    public double Score { get; init; }
    /// <summary>The indexed words that matched (after prefix and typo expansion).</summary>
    public IReadOnlyList<string> Terms { get; init; }
    /// <summary>The redirect that matched, when the section was found through one; otherwise null.</summary>
    public string Via { get; init; }
    /// <summary>A short piece of the section's text around the first matched word.</summary>
    public string Excerpt { get; init; }
    /// <summary>The matched words in <see cref="Excerpt"/>: start and length, in order, not overlapping.</summary>
    public IReadOnlyList<(int Start, int Length)> Marks { get; init; }
}

public sealed class GuidebookSearch
{
    public const int MaxResults = 40;
    public const int PerPage = 2;
    /// <summary>The mockup indexed the first 6000 characters of a section's text.</summary>
    public const int TextLimit = 6000;

    private const int Fields = 5;
    private const int Title = 0, Aliases = 1, PageTitle = 2, Heading = 3, Text = 4;
    private static readonly double[] FieldBoost = { 10, 7, 4, 3, 1 };
    private const double K = 1.2, B = 0.7, D = 0.5;
    private const double PrefixWeight = 0.375, FuzzyWeight = 0.45;
    private const int MaxFuzzy = 6;
    private const double OldPageBoost = 0.7;
    private const int OldPageYears = 5;

    /// <summary>The words the mockup ignored, in the index and in queries.</summary>
    public static readonly HashSet<string> StopWords = new(
        ("a an and are as at be by can do does for from get how i if in into is it its me my of on or so some someone something "
         + "the their them then there this to up use using was what when where which who why will with you your").Split(' '),
        StringComparer.Ordinal);

    // MiniSearch's tokenizer: runs of line breaks, separators and punctuation split words.
    private static readonly Regex Splitter = new(@"[\n\r\p{Z}\p{P}]+", RegexOptions.Compiled);

    private readonly GuidebookData _data;
    private readonly List<(int Page, int Section)> _docs = new();
    private readonly List<string> _texts = new();
    private readonly List<double> _docBoost = new();
    private readonly List<int[]> _fieldLength = new();
    private readonly double[] _avgFieldLength = new double[Fields];
    // term -> per field: document -> how often the term is in that field
    private readonly Dictionary<string, Dictionary<int, int>[]> _index = new(StringComparer.Ordinal);
    private readonly string[] _sortedTerms;
    // the terms by their length: the typo search compares a word only with terms that could be within its edit distance
    private readonly List<string>[] _termsByLength;

    public GuidebookSearch(GuidebookData data)
    {
        _data = data;
        DateTime scraped = ParseDate(data.Index.Scraped) ?? DateTime.MaxValue;
        var fields = new string[Fields];
        for (int p = 0; p < data.Pages.Count; p++)
        {
            GuidebookPageInfo info = data.Index.Pages[p];
            GuidebookPage page = data.Pages[p];
            double boost = GroupBoost(info.Group);
            DateTime? modified = ParseDate(info.Modified);
            if (modified != null && scraped != DateTime.MaxValue && modified.Value < scraped.AddYears(-OldPageYears))
                boost *= OldPageBoost;
            for (int s = 0; s < page.Sections.Count; s++)
            {
                GuidebookSection section = page.Sections[s];
                string text = GuidebookData.Plain(section.Text);
                if (text.Length > TextLimit)
                    text = text.Substring(0, TextLimit);
                fields[Title] = s == 0 ? page.Title : "";
                fields[Aliases] = string.Join(" | ", section.Aliases);
                fields[PageTitle] = page.Title;
                fields[Heading] = section.Heading ?? "";
                fields[Text] = text;
                Add(fields, p, s, text, boost);
            }
        }
        _sortedTerms = _index.Keys.ToArray();
        Array.Sort(_sortedTerms, StringComparer.Ordinal);
        int longest = _sortedTerms.Length == 0 ? 0 : _sortedTerms.Max(t => t.Length);
        _termsByLength = new List<string>[longest + 1];
        for (int l = 0; l <= longest; l++)
            _termsByLength[l] = new List<string>();
        foreach (string t in _sortedTerms)
            _termsByLength[t.Length].Add(t);
    }

    public int DocumentCount => _docs.Count;

    /// <summary>The mockup's weights of the large, less often wanted groups.</summary>
    public static double GroupBoost(string group) => group switch
    {
        "Locations" => 0.8,
        "More" => 0.85,
        _ => 1,
    };

    private static DateTime? ParseDate(string s) =>
        DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime d) ? d : null;

    private void Add(string[] fields, int page, int section, string text, double boost)
    {
        int doc = _docs.Count;
        _docs.Add((page, section));
        _texts.Add(text);
        _docBoost.Add(boost);
        var lengths = new int[Fields];
        for (int f = 0; f < Fields; f++)
        {
            string[] tokens = Splitter.Split(fields[f]);
            // MiniSearch counts the distinct raw tokens as the field's length and keeps a running average over documents
            lengths[f] = new HashSet<string>(tokens, StringComparer.Ordinal).Count;
            _avgFieldLength[f] = (_avgFieldLength[f] * doc + lengths[f]) / (doc + 1);
            foreach (string token in tokens)
            {
                string term = ProcessTerm(token);
                if (term == null)
                    continue;
                if (!_index.TryGetValue(term, out Dictionary<int, int>[] perField))
                    _index[term] = perField = new Dictionary<int, int>[Fields];
                Dictionary<int, int> docs = perField[f] ??= new Dictionary<int, int>();
                docs[doc] = docs.TryGetValue(doc, out int n) ? n + 1 : 1;
            }
        }
        _fieldLength.Add(lengths);
    }

    /// <summary>Lower case; null for a stop word or nothing.</summary>
    private static string ProcessTerm(string token)
    {
        if (string.IsNullOrEmpty(token))
            return null;
        string t = token.ToLowerInvariant();
        return StopWords.Contains(t) ? null : t;
    }

    /// <summary>How many words of a query are searched: a pasted paragraph is searched by its first words, not word by word.</summary>
    public const int MaxQueryTerms = 12;

    /// <summary>The query's words as searched: split, lower case, stop words and repeats dropped, the first <see cref="MaxQueryTerms"/>.</summary>
    public static List<string> QueryTerms(string query)
    {
        var terms = new List<string>();
        foreach (string token in Splitter.Split(query ?? ""))
        {
            string t = ProcessTerm(token);
            if (t != null && !terms.Contains(t))
                terms.Add(t);
            if (terms.Count == MaxQueryTerms)
                break;
        }
        return terms;
    }

    private sealed class Raw
    {
        public double Score;
        public readonly List<string> QueryTerms = new();
        public readonly List<string> Matched = new();
        public bool ViaAlias;
    }

    /// <summary>The ranked results, at most <see cref="PerPage"/> per page and <see cref="MaxResults"/> in all; empty for an empty query.</summary>
    public List<GuidebookHit> Search(string query)
    {
        List<string> terms = QueryTerms(query);
        var hits = new List<GuidebookHit>();
        if (terms.Count == 0)
            return hits;
        Dictionary<int, Raw> raw = Combine(terms, and: true);
        if (raw.Count == 0)
            raw = Combine(terms, and: false);

        var ranked = raw.Select(kv => (Doc: kv.Key, Raw: kv.Value, Score: kv.Value.Score * Math.Max(1, kv.Value.QueryTerms.Count)))
            .OrderByDescending(r => r.Score).ThenBy(r => r.Doc);
        var perPage = new Dictionary<int, int>();
        foreach ((int doc, Raw r, double score) in ranked)
        {
            (int page, int section) = _docs[doc];
            int seen = perPage.TryGetValue(page, out int n) ? n : 0;
            if (seen >= PerPage)
                continue;
            perPage[page] = seen + 1;
            (string excerpt, List<(int, int)> marks) = Excerpt(_texts[doc], r.Matched);
            hits.Add(new GuidebookHit
            {
                Page = page,
                Section = section,
                Score = score,
                Terms = r.Matched,
                Via = r.ViaAlias ? MatchedAlias(_data.Pages[page].Sections[section].Aliases, r.Matched) : null,
                Excerpt = excerpt,
                Marks = marks,
            });
            if (hits.Count >= MaxResults)
                break;
        }
        return hits;
    }

    private static string MatchedAlias(List<string> aliases, List<string> terms) =>
        aliases.FirstOrDefault(a => terms.Any(t => a.Contains(t, StringComparison.OrdinalIgnoreCase)));

    private Dictionary<int, Raw> Combine(List<string> terms, bool and)
    {
        Dictionary<int, Raw> combined = null;
        foreach (string term in terms)
        {
            Dictionary<int, Raw> one = QueryTerm(term);
            if (combined == null)
            {
                combined = one;
                continue;
            }
            var next = and ? new Dictionary<int, Raw>() : combined;
            foreach ((int doc, Raw r) in one)
            {
                if (combined.TryGetValue(doc, out Raw existing))
                {
                    existing.Score += r.Score;
                    foreach (string q in r.QueryTerms) if (!existing.QueryTerms.Contains(q)) existing.QueryTerms.Add(q);
                    foreach (string m in r.Matched) if (!existing.Matched.Contains(m)) existing.Matched.Add(m);
                    existing.ViaAlias |= r.ViaAlias;
                    if (and) next[doc] = existing;
                }
                else if (!and)
                    next[doc] = r;
            }
            combined = next;
        }
        return combined ?? new Dictionary<int, Raw>();
    }

    private Dictionary<int, Raw> QueryTerm(string term)
    {
        var results = new Dictionary<int, Raw>();
        if (_index.TryGetValue(term, out Dictionary<int, int>[] exact))
            TermResults(term, term, 1, exact, results);

        Dictionary<string, int> fuzzy = null;
        if (term.Length >= 5)
        {
            int maxDistance = Math.Min(MaxFuzzy, (int)Math.Round(term.Length * 0.2, MidpointRounding.AwayFromZero));
            if (maxDistance > 0)
                fuzzy = FuzzyTerms(term, maxDistance);
        }
        if (term.Length >= 3)
        {
            foreach (string derived in PrefixTerms(term))
            {
                int extra = derived.Length - term.Length;
                if (extra == 0)
                    continue;
                fuzzy?.Remove(derived);
                TermResults(term, derived, PrefixWeight * derived.Length / (derived.Length + 0.3 * extra), _index[derived], results);
            }
        }
        if (fuzzy != null)
        {
            foreach ((string derived, int distance) in fuzzy)
            {
                if (distance == 0)
                    continue;
                TermResults(term, derived, FuzzyWeight * derived.Length / (derived.Length + distance), _index[derived], results);
            }
        }
        return results;
    }

    private void TermResults(string source, string derived, double weight, Dictionary<int, int>[] perField, Dictionary<int, Raw> results)
    {
        for (int f = 0; f < Fields; f++)
        {
            Dictionary<int, int> docs = perField[f];
            if (docs == null)
                continue;
            int matching = docs.Count;
            foreach ((int doc, int freq) in docs)
            {
                double boost = _docBoost[doc];
                double idf = Math.Log(1 + (_docs.Count - matching + 0.5) / (matching + 0.5));
                double bm25 = idf * (D + freq * (K + 1) / (freq + K * (1 - B + B * _fieldLength[doc][f] / _avgFieldLength[f])));
                double score = weight * FieldBoost[f] * boost * bm25;
                if (!results.TryGetValue(doc, out Raw r))
                    results[doc] = r = new Raw();
                r.Score += score;
                if (!r.QueryTerms.Contains(source)) r.QueryTerms.Add(source);
                if (!r.Matched.Contains(derived)) r.Matched.Add(derived);
                if (f == Aliases) r.ViaAlias = true;
            }
        }
    }

    private IEnumerable<string> PrefixTerms(string prefix)
    {
        int i = Array.BinarySearch(_sortedTerms, prefix, StringComparer.Ordinal);
        if (i < 0) i = ~i;
        for (; i < _sortedTerms.Length && _sortedTerms[i].StartsWith(prefix, StringComparison.Ordinal); i++)
            yield return _sortedTerms[i];
    }

    private Dictionary<string, int> FuzzyTerms(string term, int maxDistance)
    {
        var found = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int length = Math.Max(0, term.Length - maxDistance); length <= term.Length + maxDistance && length < _termsByLength.Length; length++)
        {
            foreach (string candidate in _termsByLength[length])
            {
                int d = Levenshtein(term, candidate, maxDistance);
                if (d <= maxDistance)
                    found[candidate] = d;
            }
        }
        return found;
    }

    /// <summary>The edit distance of <paramref name="a"/> and <paramref name="b"/>, or max + 1 once it is sure to exceed <paramref name="max"/>.</summary>
    public static int Levenshtein(string a, string b, int max)
    {
        // two rows of the table in one buffer, on the stack for words of ordinary length (the typo search calls this for thousands of terms)
        int n = b.Length + 1;
        Span<int> rows = n <= 128 ? stackalloc int[2 * n] : new int[2 * n];
        int prev = 0, cur = n;
        for (int j = 0; j < n; j++) rows[prev + j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            rows[cur] = i;
            int rowMin = i;
            for (int j = 1; j < n; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                int v = Math.Min(Math.Min(rows[prev + j] + 1, rows[cur + j - 1] + 1), rows[prev + j - 1] + cost);
                rows[cur + j] = v;
                if (v < rowMin) rowMin = v;
            }
            if (rowMin > max)
                return max + 1;
            (prev, cur) = (cur, prev);
        }
        return rows[prev + b.Length];
    }

    /// <summary>The mockup's excerpt: from 60 characters before the first matched word, 220 characters; the matched words of 3 or more letters marked where a word begins with them.</summary>
    public static (string Text, List<(int Start, int Length)> Marks) Excerpt(string text, IReadOnlyList<string> terms)
    {
        int at = -1;
        foreach (string t in terms)
        {
            int k = text.IndexOf(t, StringComparison.OrdinalIgnoreCase);
            if (k >= 0 && (at < 0 || k < at)) at = k;
        }
        string s;
        if (at < 0)
            s = text.Length > 180 ? text.Substring(0, 180) : text;
        else
        {
            int start = Math.Max(0, at - 60);
            s = (at > 60 ? "…" : "") + text.Substring(start, Math.Min(text.Length, at + 160) - start);
        }
        var marks = new List<(int Start, int Length)>();
        foreach (string t in terms.Where(t => t.Length > 2).OrderByDescending(t => t.Length))
        {
            foreach (Match m in Regex.Matches(s, @"\b" + Regex.Escape(t), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                if (!marks.Any(x => m.Index < x.Start + x.Length && x.Start < m.Index + m.Length))
                    marks.Add((m.Index, m.Length));
            }
        }
        marks.Sort((x, y) => x.Start.CompareTo(y.Start));
        return (s, marks);
    }
}
