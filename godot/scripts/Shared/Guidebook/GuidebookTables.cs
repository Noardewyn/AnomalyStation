using System.Linq;
using System.Text;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>
/// The wiki's tables as the window draws them. A RichTextLabel table has no cells that span columns, so a wiki cell spanning several is written as
/// that cell and empty ones after it ([table=N] with [cell]s, row after row); a navigation box of the wiki then has dozens of mostly empty
/// columns, each squeezed to a sliver. Before a page is drawn, a row with a single filled cell (a heading or an infobox spanning the table) is
/// taken out of the table and drawn on its own between the rows before and after it, and the columns empty in every row that stays are
/// dropped. Nested tables are tidied the same way; tidying a tidied text changes nothing. Engine-free.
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
                sb.Append(Rebuild(columns, cells.ConvertAll(Compact)));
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
            sb.Append(Open).Append(kept.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(']');
            foreach (int r in run)
                foreach (int c in kept)
                    sb.Append(CellOpen).Append(Cell(r, c)).Append(CellClose);
            sb.Append(Close);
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
}
