using System.Linq;
using System.Text;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>
/// The wiki's tables as the window draws them. A RichTextLabel table has no cells that span columns, so a wiki cell spanning several is written as
/// that cell and empty ones after it ([table=N] with [cell]s, row after row); a navigation box of the wiki then has dozens of mostly empty
/// columns, each squeezed to a sliver. Before a page is drawn, a row with a single filled cell (a heading or an infobox spanning the table) is
/// taken out of the table and drawn on its own between the rows before and after it, and the columns empty in every row that stays are
/// dropped. A list inside a cell is written as lines with a bullet ("• ", "1. "; a list inside it indented): Godot measures a list in a cell
/// at its full unwrapped width, so one list item squeezed every other column of the table to a letter (the wiki's chemistry tables). A short
/// table too wide for the page's longest words (a navigation box of eight lists) is cut into groups of columns (<see cref="MinWidth"/>). Nested
/// tables are tidied the same way; tidying a tidied text changes nothing. Engine-free.
/// </summary>
public static class GuidebookTables
{
    private const string Open = "[table=", Close = "[/table]", CellOpen = "[cell]", CellClose = "[/cell]";

    /// <summary>The BBCode with every table tidied; text that is not a well-formed table is left as it is.</summary>
    public static string Compact(string bbcode)
    {
        if (string.IsNullOrEmpty(bbcode) || !bbcode.Contains(Open, StringComparison.Ordinal))
            return bbcode;
        var sb = new StringBuilder(bbcode.Length);
        int i = 0;
        while (i < bbcode.Length)
        {
            int at = bbcode.IndexOf(Open, i, StringComparison.Ordinal);
            if (at < 0)
            {
                sb.Append(bbcode, i, bbcode.Length - i);
                break;
            }
            sb.Append(bbcode, i, at - i);
            if (TryParse(bbcode, at, out int end, out int columns, out List<string> cells))
            {
                sb.Append(Rebuild(columns, cells.ConvertAll(c => Bullets(Compact(c)))));
                i = end;
            }
            else
            {
                sb.Append(Open);
                i = at + Open.Length;
            }
        }
        return sb.ToString();
    }

    /// <summary>Every well-formed table in the BBCode, nested ones too (after their own table), as its column count and its cells row after row.</summary>
    public static List<(int Columns, List<string> Cells)> Tables(string bbcode)
    {
        var found = new List<(int, List<string>)>();
        if (string.IsNullOrEmpty(bbcode))
            return found;
        for (int at = bbcode.IndexOf(Open, StringComparison.Ordinal); at >= 0; at = bbcode.IndexOf(Open, at + 1, StringComparison.Ordinal))
        {
            if (!TryParse(bbcode, at, out int end, out int columns, out List<string> cells))
                continue;
            found.Add((columns, cells));
            foreach (string cell in cells)
                found.AddRange(Tables(cell));
            at = end - 1;
        }
        return found;
    }

    // A cell's [ul] and [ol] lists as lines with a bullet or a number, a list inside a list in [indent]; a table inside the cell is left as
    // it is (its own cells were done when it was tidied). One pass over the cell.
    private static string Bullets(string cell)
    {
        if (!cell.Contains("[ul]", StringComparison.Ordinal) && !cell.Contains("[ol", StringComparison.Ordinal))
            return cell;
        var sb = new StringBuilder(cell.Length + 64);
        var lists = new List<int>(); // per open list: 0 for a bullet list, else the next number
        int tables = 0, i = 0;
        bool lineStart = true;
        while (i < cell.Length)
        {
            if (cell[i] == '[')
            {
                int close = cell.IndexOf(']', i);
                string tag = close < 0 ? "" : cell.Substring(i + 1, close - i - 1);
                bool list = tag == "ul" || tag.StartsWith("ol", StringComparison.Ordinal) && (tag.Length == 2 || tag[2] == ' ');
                if (tables == 0 && list)
                {
                    if (lists.Count > 0)
                        sb.Append("[indent]");
                    lists.Add(tag == "ul" ? 0 : 1);
                    lineStart = true;
                    i = close + 1;
                    continue;
                }
                if (tables == 0 && (tag == "/ul" || tag == "/ol") && lists.Count > 0)
                {
                    lists.RemoveAt(lists.Count - 1);
                    if (lists.Count > 0)
                        sb.Append("[/indent]");
                    i = close + 1;
                    continue;
                }
                if (tag.StartsWith("table=", StringComparison.Ordinal))
                    tables++;
                else if (tag == "/table")
                    tables = Math.Max(0, tables - 1);
                if (close < 0)
                    close = cell.Length - 1;
                if (lineStart && tables == 0 && lists.Count > 0 && !tag.StartsWith("/", StringComparison.Ordinal) && tag != "lb")
                {
                    // a tag that opens the item's text (bold, a link) comes after the bullet
                    Bullet(sb, lists);
                    lineStart = false;
                }
                else if (tag == "lb" && lineStart && tables == 0 && lists.Count > 0)
                {
                    Bullet(sb, lists);
                    lineStart = false;
                }
                sb.Append(cell, i, close - i + 1);
                i = close + 1;
                continue;
            }
            if (cell[i] == '\n')
                lineStart = true;
            else if (lineStart && tables == 0 && lists.Count > 0)
            {
                Bullet(sb, lists);
                lineStart = false;
            }
            sb.Append(cell[i]);
            i++;
        }
        return sb.ToString();
    }

    private static void Bullet(StringBuilder sb, List<int> lists)
    {
        int n = lists[^1];
        if (n == 0)
            sb.Append(lists.Count == 1 ? "•\u00a0" : "◦\u00a0"); // a no-break space: the bullet never stands alone at a line's end
        else
        {
            sb.Append(n.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(".\u00a0");
            lists[^1] = n + 1;
        }
    }

    // [table=N] then [cell]...[/cell] only (a cell may hold a nested table) then [/table]
    private static bool TryParse(string s, int start, out int end, out int columns, out List<string> cells)
    {
        end = columns = 0;
        cells = new List<string>();
        int pos = start + Open.Length;
        int bracket = s.IndexOf(']', pos);
        if (bracket < 0 || !int.TryParse(s.AsSpan(pos, bracket - pos), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out columns) || columns < 1)
            return false;
        pos = bracket + 1;
        while (true)
        {
            if (string.CompareOrdinal(s, pos, Close, 0, Close.Length) == 0)
            {
                end = pos + Close.Length;
                return true;
            }
            if (string.CompareOrdinal(s, pos, CellOpen, 0, CellOpen.Length) != 0)
                return false;
            int content = pos + CellOpen.Length, depth = 1, scan = content;
            while (depth > 0)
            {
                int open = s.IndexOf(CellOpen, scan, StringComparison.Ordinal), close = s.IndexOf(CellClose, scan, StringComparison.Ordinal);
                if (close < 0)
                    return false;
                if (open >= 0 && open < close)
                {
                    depth++;
                    scan = open + CellOpen.Length;
                }
                else
                {
                    depth--;
                    scan = close + CellClose.Length;
                }
            }
            cells.Add(s.Substring(content, scan - CellClose.Length - content));
            pos = scan;
        }
    }

    private static bool Filled(string cell) => !string.IsNullOrWhiteSpace(cell);

    private static string Rebuild(int columns, List<string> cells)
    {
        int rows = (cells.Count + columns - 1) / columns;
        string Cell(int row, int column) => row * columns + column < cells.Count ? cells[row * columns + column] : "";
        int Count(int row) => Enumerable.Range(0, columns).Count(c => Filled(Cell(row, c)));
        bool wide = Enumerable.Range(0, columns).Count(c => Enumerable.Range(0, rows).Any(r => Filled(Cell(r, c)))) > 1;
        // a row with one filled cell of a table wider than one column comes out of it; the rows between two such rows stay together as a table
        // of their own, with the columns those rows fill (so tidying the result again changes nothing)
        bool Out(int row) => wide && Count(row) == 1;
        var sb = new StringBuilder();
        var run = new List<int>();
        void Flush()
        {
            if (run.Count == 0)
                return;
            var kept = Enumerable.Range(0, columns).Where(c => run.Any(r => Filled(Cell(r, c)))).ToList();
            List<List<int>> groups = Groups(kept, run, Cell);
            if (groups.Count == 1)
            {
                sb.Append(Open).Append(kept.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(']');
                foreach (int r in run)
                    foreach (int c in kept)
                        sb.Append(CellOpen).Append(Cell(r, c)).Append(CellClose);
                sb.Append(Close);
            }
            else
            {
                // each group of columns is a table of its own, tidied by the same rules (a row empty in its columns goes, a row with one
                // filled cell comes out), so that tidying the result again changes nothing; a group fits, so it is never cut again
                for (int g = 0; g < groups.Count; g++)
                {
                    var part = new List<string>(run.Count * groups[g].Count);
                    foreach (int r in run)
                        foreach (int c in groups[g])
                            part.Add(Cell(r, c));
                    string table = Rebuild(groups[g].Count, part).TrimEnd('\n');
                    if (g > 0 && table.Length > 0)
                        sb.Append('\n');
                    sb.Append(table);
                }
            }
            run.Clear();
        }
        for (int r = 0; r < rows; r++)
        {
            if (Count(r) == 0)
                continue;
            if (!Out(r))
            {
                run.Add(r);
                continue;
            }
            if (run.Count > 0)
            {
                Flush();
                sb.Append('\n');
            }
            sb.Append(Enumerable.Range(0, columns).Select(c => Cell(r, c)).First(Filled)).Append('\n');
        }
        Flush();
        return sb.ToString();
    }

    /// <summary>The page's width in pixels at the window's default size (1280 wide: the contents 250, "On this page" 200, the margins 64).</summary>
    public const int PaneWidth = 766;

    /// <summary>The width of an average character of the page's 15-pixel font, and the space between two columns.</summary>
    public const int CharWidth = 8, ColumnGap = 8;

    /// <summary>The most rows a table may have to be cut into groups of columns (a navigation box: a header row and a row of lists).</summary>
    public const int MaxSplitRows = 3;

    private static readonly System.Text.RegularExpressions.Regex Picture = new(@"\[img width=(\d+) height=(\d+)\]", System.Text.RegularExpressions.RegexOptions.Compiled);
    private static readonly System.Text.RegularExpressions.Regex Word = new(@"\S+", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// The narrowest a cell can be drawn without cutting a word: its longest word (<see cref="CharWidth"/> a character) or its widest picture (drawn at <see cref="GuidebookImages.PageSize"/>),
    /// the tables inside it left out (they are measured on their own). An estimate: Godot's table cuts a word that does not fit at any letter.
    /// </summary>
    public static int MinWidth(string cell)
    {
        int at = cell.IndexOf(Open, StringComparison.Ordinal), end = cell.LastIndexOf(Close, StringComparison.Ordinal);
        if (at >= 0)
            cell = end > at ? cell.Substring(0, at) + cell.Substring(end + Close.Length) : cell.Substring(0, at);
        int width = 0;
        foreach (System.Text.RegularExpressions.Match img in Picture.Matches(cell))
            if (int.TryParse(img.Groups[1].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int w)
                && int.TryParse(img.Groups[2].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int h))
                width = Math.Max(width, GuidebookImages.PageSize(w, h).Width);
        foreach (System.Text.RegularExpressions.Match word in Word.Matches(GuidebookData.Plain(cell)))
            width = Math.Max(width, word.Length * CharWidth);
        return width;
    }

    // A short table (at most MaxSplitRows rows: a navigation box) whose columns cannot fit their longest words in the page is cut into groups of
    // columns that do, drawn one under the other, each with the rows it has text in (so each column keeps its heading and its list); a longer table is
    // left whole, since cutting it would part a row's cells.
    private static List<List<int>> Groups(List<int> columns, List<int> rows, Func<int, int, string> cell)
    {
        var whole = new List<List<int>> { columns };
        if (rows.Count > MaxSplitRows || columns.Count < 2)
            return whole;
        var widths = columns.Select(c => rows.Max(r => MinWidth(cell(r, c)))).ToList();
        // summed as long: a damaged cache's picture may claim a width near int.MaxValue
        if (widths.Sum(w => (long)w) + (columns.Count - 1) * ColumnGap <= PaneWidth)
            return whole;
        var groups = new List<List<int>>();
        var group = new List<int>();
        long used = 0;
        for (int i = 0; i < columns.Count; i++)
        {
            long need = (long)widths[i] + (group.Count > 0 ? ColumnGap : 0);
            if (group.Count > 0 && used + need > PaneWidth)
            {
                groups.Add(group);
                (group, used, need) = (new List<int>(), 0, widths[i]);
            }
            group.Add(columns[i]);
            used += need;
        }
        groups.Add(group);
        return groups;
    }
}
