using System.Text;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>One match of the find bar: the block it is in and its place in that block's plain text.</summary>
public readonly record struct GuidebookFindMatch(int Block, int Start, int Length);

/// <summary>
/// The guidebook's in-page find (docs/ai/specs/guidebook.md, "Find in the page"): the open page as the window draws it, given as its BBCode
/// blocks in order (each section's heading, then its text, after <see cref="GuidebookTables.Compact"/>), searched as plain text: case-insensitive,
/// tags left out, "[lb]" read as "[", a picture as nothing, and the text inside tables and lists included. A match never runs across a line or a
/// table cell. The matches are kept in page order with the current one; next and previous wrap. Each block's plain text is made once, when the
/// page opens, so a query costs one scan of it. Engine-free.
/// </summary>
public sealed class GuidebookFind
{
    /// <summary>The most matches one page keeps (a one-letter query on the largest page has tens of thousands); the count says "N+" past it.</summary>
    public const int MaxMatches = 2000;

    /// <summary>The longest query searched; longer text is cut (the find box takes no more).</summary>
    public const int MaxQuery = 200;

    private readonly Block[] _blocks;
    private readonly List<GuidebookFindMatch> _matches = new();

    /// <param name="blocks">The page's BBCode blocks in the order they are drawn.</param>
    public GuidebookFind(IReadOnlyList<string> blocks)
    {
        _blocks = new Block[blocks.Count];
        for (int i = 0; i < blocks.Count; i++)
            _blocks[i] = new Block(blocks[i] ?? "");
    }

    /// <summary>A page's blocks as the window draws them: each section's heading (escaped; empty for none), then its tidied text.</summary>
    public static List<string> BlocksOf(GuidebookPage page)
    {
        var blocks = new List<string>(page.Sections.Count * 2);
        foreach (GuidebookSection s in page.Sections)
        {
            blocks.Add(GuidebookData.Escape(s.Heading ?? ""));
            blocks.Add(GuidebookTables.Compact(s.Text ?? ""));
        }
        return blocks;
    }

    public string Query { get; private set; } = "";

    public IReadOnlyList<GuidebookFindMatch> Matches => _matches;

    /// <summary>The current match's number; -1 when there are none.</summary>
    public int Current { get; private set; } = -1;

    /// <summary>Whether there were more matches than <see cref="MaxMatches"/>.</summary>
    public bool Capped { get; private set; }

    /// <summary>"3 of 12" (with "+" past the cap), "No matches", or empty for an empty query.</summary>
    public string Status => Query.Trim().Length == 0 ? "" : _matches.Count == 0 ? "No matches" : $"{Current + 1} of {_matches.Count}{(Capped ? "+" : "")}";

    /// <summary>A block's plain text, as it is searched.</summary>
    public string PlainOf(int block) => _blocks[block].Plain;

    /// <summary>
    /// Finds every match of <paramref name="query"/> (cut to <see cref="MaxQuery"/>; an empty or white-space query finds nothing). The current
    /// match is the first in block <paramref name="fromBlock"/> or after it, else the first of the page.
    /// </summary>
    public void Search(string query, int fromBlock = 0)
    {
        query = (query ?? "").Replace('\n', ' ').Replace('\r', ' '); // the plain text keeps its lines and cells apart with line breaks
        if (query.Length > MaxQuery)
            query = query.Substring(0, MaxQuery);
        Query = query;
        _matches.Clear();
        Capped = false;
        Current = -1;
        if (query.Trim().Length == 0)
            return;
        for (int b = 0; b < _blocks.Length && !Capped; b++)
        {
            string plain = _blocks[b].Plain;
            for (int at = plain.IndexOf(query, StringComparison.OrdinalIgnoreCase); at >= 0;
                 at = at + query.Length <= plain.Length ? plain.IndexOf(query, at + query.Length, StringComparison.OrdinalIgnoreCase) : -1)
            {
                if (_matches.Count == MaxMatches)
                {
                    Capped = true;
                    break;
                }
                _matches.Add(new GuidebookFindMatch(b, at, query.Length));
            }
        }
        if (_matches.Count == 0)
            return;
        Current = 0;
        for (int i = 0; i < _matches.Count; i++)
            if (_matches[i].Block >= fromBlock)
            {
                Current = i;
                break;
            }
    }

    /// <summary>Moves to the next match, after the last back to the first; false when there are none.</summary>
    public bool Next() => Move(1);

    /// <summary>Moves to the previous match, before the first to the last; false when there are none.</summary>
    public bool Previous() => Move(-1);

    private bool Move(int delta)
    {
        if (_matches.Count == 0)
            return false;
        Current = ((Current + delta) % _matches.Count + _matches.Count) % _matches.Count;
        return true;
    }

    /// <summary>
    /// Where a match is drawn: the paragraph of its block it is in (a block's text is cut into the label's paragraphs at its line breaks
    /// outside tables; a whole table is in one) and how far into that paragraph's text it starts, 0 to 1.
    /// </summary>
    public (int Paragraph, double Fraction) Place(int match) => Place(_matches[match]);

    /// <inheritdoc cref="Place(int)"/>
    public (int Paragraph, double Fraction) Place(GuidebookFindMatch m)
    {
        List<int> starts = _blocks[m.Block].ParagraphStarts;
        int p = starts.BinarySearch(m.Start);
        if (p < 0)
            p = ~p - 1;
        p = Math.Max(0, p);
        int from = starts[p], to = p + 1 < starts.Count ? starts[p + 1] : _blocks[m.Block].Plain.Length;
        return (p, to > from ? (double)(m.Start - from) / (to - from) : 0);
    }

    /// <summary>
    /// Where a link's anchor that names no section points (<see cref="GuidebookNavigator.LooseAnchor"/>): the anchor's words ("Mutadone",
    /// "Saline-Glucose_Solution", a legacy ".27" decoded) in the page, best where they start a line or a table cell as a whole word (a row's
    /// name), then at a line's start, then as a whole word, then anywhere; null when the page does not have them. The find bar's state is
    /// left as it is.
    /// </summary>
    public GuidebookFindMatch? FindAnchor(string anchor)
    {
        string words = PageConverter.DecodeLegacyAnchor(anchor ?? "").Replace('_', ' ').Trim();
        if (words.Length == 0 || words.Length > MaxQuery)
            return null;
        GuidebookFindMatch? best = null;
        int bestRank = int.MaxValue;
        for (int b = 0; b < _blocks.Length && bestRank > 0; b++)
        {
            string plain = _blocks[b].Plain;
            for (int at = plain.IndexOf(words, StringComparison.OrdinalIgnoreCase); at >= 0 && bestRank > 0;
                 at = at + 1 < plain.Length ? plain.IndexOf(words, at + 1, StringComparison.OrdinalIgnoreCase) : -1)
            {
                bool lineStart = at == 0 || plain[at - 1] == '\n';
                int after = at + words.Length;
                bool wordEnd = after >= plain.Length || !char.IsLetterOrDigit(plain[after]);
                bool wordStart = lineStart || !char.IsLetterOrDigit(plain[at - 1]);
                int rank = lineStart && wordEnd ? 0 : lineStart ? 1 : wordStart && wordEnd ? 2 : 3;
                if (rank < bestRank)
                    (best, bestRank) = (new GuidebookFindMatch(b, at, words.Length), rank);
            }
        }
        return best;
    }

    /// <summary>
    /// A block's BBCode with its matches marked: each match's text in <c>[bgcolor=..][color=..]</c>, the current one in the stronger colour.
    /// A match that runs over a tag (a link's start, bold text) is marked piece by piece, so every mark nests within the tags around it.
    /// </summary>
    public string Marked(int block, string background, string currentBackground, string ink)
    {
        Block b = _blocks[block];
        string bbcode = b.BbCode;
        // the marks of this block, in order: (BBCode start, BBCode end, current)
        var marks = new List<(int From, int To, bool Current)>();
        for (int i = 0; i < _matches.Count; i++)
        {
            GuidebookFindMatch m = _matches[i];
            if (m.Block != block)
                continue;
            int s = m.Start, last = m.Start + m.Length - 1;
            while (s <= last)
            {
                int e = s;
                while (e < last && b.End[e] == b.Source[e + 1])
                    e++;
                marks.Add((b.Source[s], b.End[e], i == Current));
                s = e + 1;
            }
        }
        if (marks.Count == 0)
            return bbcode;
        var sb = new StringBuilder(bbcode.Length + marks.Count * 48);
        int at = 0;
        foreach ((int from, int to, bool current) in marks)
        {
            sb.Append(bbcode, at, from - at);
            sb.Append("[bgcolor=#").Append(current ? currentBackground : background).Append("][color=#").Append(ink).Append(']');
            sb.Append(bbcode, from, to - from);
            sb.Append("[/color][/bgcolor]");
            at = to;
        }
        sb.Append(bbcode, at, bbcode.Length - at);
        return sb.ToString();
    }

    // a block's plain text: each plain character's place in the BBCode (Source, End: "[lb]" is one character of four), and where its
    // paragraphs start
    private sealed class Block
    {
        public readonly string BbCode, Plain;
        public readonly int[] Source, End;
        public readonly List<int> ParagraphStarts = new() { 0 };

        public Block(string bbcode)
        {
            BbCode = bbcode;
            var plain = new StringBuilder(bbcode.Length);
            var source = new List<int>(bbcode.Length);
            var end = new List<int>(bbcode.Length);
            void Add(char c, int from, int to)
            {
                plain.Append(c);
                source.Add(from);
                end.Add(to);
            }
            int tables = 0, i = 0;
            while (i < bbcode.Length)
            {
                char c = bbcode[i];
                if (c != '[')
                {
                    Add(c, i, i + 1);
                    if (c == '\n' && tables == 0)
                        ParagraphStarts.Add(plain.Length);
                    i++;
                    continue;
                }
                int close = bbcode.IndexOf(']', i);
                if (close < 0)
                {
                    Add(c, i, i + 1); // not a tag the guidebook writes: a plain "["
                    i++;
                    continue;
                }
                string tag = bbcode.Substring(i + 1, close - i - 1);
                int next = close + 1;
                if (tag == "lb")
                    Add('[', i, next);
                else if (tag.StartsWith("img", StringComparison.Ordinal))
                {
                    int imgEnd = bbcode.IndexOf("[/img]", next, StringComparison.Ordinal);
                    next = imgEnd < 0 ? bbcode.Length : imgEnd + 6; // a picture is no text
                }
                else if (tag.StartsWith("table=", StringComparison.Ordinal) || tag == "/table" || tag == "cell" || tag == "/cell")
                {
                    if (tag.StartsWith("table=", StringComparison.Ordinal))
                        tables++;
                    else if (tag == "/table")
                        tables = Math.Max(0, tables - 1);
                    Add('\n', i, i); // cells are apart: no match runs across them (and nothing is marked here)
                }
                i = next;
            }
            Plain = plain.ToString();
            Source = source.ToArray();
            End = end.ToArray();
        }
    }
}
