using System.Linq;
using System.Globalization;
using System.Text;
using Anomaly.Client.Shared.Maptext;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>A cell of an <see cref="HtmlTable"/>, placed on the table's grid as a browser places it (rowspans push later cells right).</summary>
/// <param name="Html">The cell's own html, drawn as a page of its own (its pictures and nested tables with it).</param>
/// <param name="Align">Its align attribute or text-align (a th is centred), or null for the text's own.</param>
/// <param name="VAlign">top, middle (a browser's default) or bottom.</param>
/// <param name="Bg">Its background (or its row's) as RGBA, 0 for none.</param>
/// <param name="WidthPx">Its width attribute or style in pixels, 0 for none.</param>
public sealed record HtmlTableCell(int Row, int Column, int RowSpan, int ColSpan, bool Header, string Html, HtmlAlign? Align, string VAlign, uint Bg, float WidthPx);

/// <summary>A table of a page's html (<see cref="HtmlTables.Split"/>): its grid of cells and the table's own attributes.</summary>
/// <param name="Border">The border attribute in pixels (0: none; a bordered table's cells have a 1 px border).</param>
/// <param name="Spacing">cellspacing (a browser's default 2).</param>
/// <param name="Padding">cellpadding (a browser's default 1).</param>
/// <param name="WidthPx">The table's width in pixels, 0 for none.</param>
/// <param name="WidthPercent">The table's width in percent of the page, 0 for none.</param>
/// <param name="Align">Where the table sits: its align attribute, or centred inside a center.</param>
/// <param name="Caption">Its caption's html (drawn centred above it), or null.</param>
public sealed record HtmlTable(int Rows, int Columns, IReadOnlyList<HtmlTableCell> Cells, int Border, int Spacing, int Padding, float WidthPx, float WidthPercent, HtmlAlign Align, uint Bg, string Caption);

/// <summary>A piece of a page's html: its text (<see cref="Html"/>) or one of its tables (<see cref="Table"/>).</summary>
public readonly record struct HtmlSegment(string Html, HtmlTable Table);

/// <summary>
/// A page's tables out of its html, as a browser lays them out: <see cref="Split"/> cuts the html into its text and its outermost
/// tables (a nested table stays in its cell's html), <see cref="ColumnWidths"/> and <see cref="RowHeights"/> size a table's grid by
/// CSS's automatic table layout.
/// </summary>
public static class HtmlTables
{
    /// <summary>The pixels of a CSS em (the page's 12px text).</summary>
    public const float EmPx = 12f;

    private static readonly HashSet<string> VoidTags = new(StringComparer.Ordinal) { "br", "img", "hr", "input", "meta", "link", "wbr", "col", "area", "base", "source" };

    /// <summary>
    /// The html's text and its outermost tables in order. The tags still open where a table starts (a center, a font) are opened again
    /// after it, so the text after a table keeps them; a center (or a centred block) around a table centres the table.
    /// </summary>
    public static List<HtmlSegment> Split(string html)
    {
        var segments = new List<HtmlSegment>();
        if (string.IsNullOrEmpty(html))
            return segments;
        var open = new List<(string Name, string Raw)>(); // the tags open outside the tables
        int textStart = 0, i = 0;
        string reopen = "";
        while (i < html.Length)
        {
            int lt = html.IndexOf('<', i);
            if (lt < 0)
                break;
            int gt = html.IndexOf('>', lt + 1);
            if (gt < 0)
                break;
            string raw = html.Substring(lt + 1, gt - lt - 1).Trim();
            bool closing = raw.StartsWith('/');
            string name = HtmlText.TagName((closing ? raw.Substring(1) : raw).ToLowerInvariant());
            if (name == "table" && !closing)
            {
                if (lt > textStart)
                    segments.Add(new HtmlSegment(reopen + html.Substring(textStart, lt - textStart), null));
                int end = ParseTable(html, lt, out HtmlTable table, Centred(open));
                segments.Add(new HtmlSegment(null, table));
                reopen = string.Concat(open.Select(t => "<" + t.Raw + ">"));
                textStart = i = end;
                continue;
            }
            if (name.Length > 0 && !VoidTags.Contains(name) && !raw.EndsWith('/'))
            {
                if (!closing)
                    open.Add((name, raw));
                else if (open.FindLastIndex(t => t.Name == name) is int at and >= 0)
                    open.RemoveRange(at, open.Count - at);
            }
            i = gt + 1;
        }
        if (textStart < html.Length)
            segments.Add(new HtmlSegment(reopen + html.Substring(textStart), null));
        return segments;
    }

    private static bool Centred(List<(string Name, string Raw)> open)
        => open.Any(t => t.Name == "center" || (t.Name is "div" or "p" && (HtmlText.AttrOf(t.Raw, "align")?.Equals("center", StringComparison.OrdinalIgnoreCase) ?? false
            || (HtmlText.AttrOf(t.Raw, "style")?.Replace(" ", "").Contains("text-align:center", StringComparison.OrdinalIgnoreCase) ?? false))));

    private sealed class RawCell
    {
        public bool Header;
        public string Attrs, RowAttrs;
        public int Start, End = -1;
    }

    // The table whose tag starts at `start`: its rows and cells (a cell or row left open ends at the next one, as old html leaves them)
    // up to its closing tag (or the html's end); returns the index after it.
    private static int ParseTable(string html, int start, out HtmlTable table, bool centred)
    {
        int gt0 = html.IndexOf('>', start);
        string tableAttrs = html.Substring(start + 1, gt0 - start - 1);
        var rows = new List<List<RawCell>>();
        List<RawCell> row = null;
        string rowAttrs = "";
        RawCell cell = null;
        int captionStart = -1, captionEnd = -1;
        int depth = 1, i = gt0 + 1, end = html.Length;
        void CloseCell(int at)
        {
            if (cell != null)
                cell.End = at;
            cell = null;
        }
        while (i < html.Length)
        {
            int lt = html.IndexOf('<', i);
            if (lt < 0)
                break;
            int gt = html.IndexOf('>', lt + 1);
            if (gt < 0)
                break;
            string raw = html.Substring(lt + 1, gt - lt - 1).Trim();
            bool closing = raw.StartsWith('/');
            string name = HtmlText.TagName((closing ? raw.Substring(1) : raw).ToLowerInvariant());
            i = gt + 1;
            if (name == "table")
            {
                depth += closing ? -1 : 1;
                if (depth == 0)
                {
                    CloseCell(lt);
                    end = gt + 1;
                    break;
                }
                continue;
            }
            if (depth != 1)
                continue;
            switch (name)
            {
                case "tr" when !closing:
                    CloseCell(lt);
                    rows.Add(row = new List<RawCell>());
                    rowAttrs = raw;
                    break;
                case "tr":
                    CloseCell(lt);
                    row = null;
                    break;
                case "td" or "th" when !closing:
                    CloseCell(lt);
                    if (row == null)
                    {
                        rows.Add(row = new List<RawCell>());
                        rowAttrs = "";
                    }
                    row.Add(cell = new RawCell { Header = name == "th", Attrs = raw, RowAttrs = rowAttrs, Start = gt + 1 });
                    break;
                case "td" or "th":
                    CloseCell(lt);
                    break;
                case "caption" when !closing:
                    captionStart = gt + 1;
                    break;
                case "caption":
                    captionEnd = lt;
                    break;
            }
        }
        if (cell != null)
            cell.End = Math.Min(end, html.Length);

        // the grid: a cell goes to its row's next column that no rowspan from above holds
        var cells = new List<HtmlTableCell>();
        var taken = new HashSet<(int, int)>();
        int columns = 0, rowCount = rows.Count;
        for (int r = 0; r < rows.Count; r++)
        {
            int c = 0;
            foreach (RawCell rc in rows[r])
            {
                while (taken.Contains((r, c)))
                    c++;
                int colSpan = Math.Clamp(IntAttr(rc.Attrs, "colspan", 1), 1, 100);
                int rowSpan = IntAttr(rc.Attrs, "rowspan", 1);
                rowSpan = rowSpan <= 0 ? Math.Max(1, rows.Count - r) : Math.Min(rowSpan, 100); // rowspan=0: to the table's end
                for (int dr = 0; dr < rowSpan; dr++)
                    for (int dc = 0; dc < colSpan; dc++)
                        taken.Add((r + dr, c + dc));
                string inner = rc.End > rc.Start ? html.Substring(rc.Start, rc.End - rc.Start) : "";
                HtmlAlign? align = AlignOf(rc.Attrs) ?? AlignOf(rc.RowAttrs) ?? (rc.Header ? HtmlAlign.Center : null);
                string valign = (HtmlText.AttrOf(rc.Attrs, "valign") ?? HtmlText.AttrOf(rc.RowAttrs, "valign") ?? "middle").ToLowerInvariant();
                uint bg = BgOf(rc.Attrs) is uint own ? own : BgOf(rc.RowAttrs) ?? 0;
                (float widthPx, _) = WidthOf(rc.Attrs);
                cells.Add(new HtmlTableCell(r, c, rowSpan, colSpan, rc.Header, inner, align, valign, bg, widthPx));
                columns = Math.Max(columns, c + colSpan);
                rowCount = Math.Max(rowCount, r + rowSpan);
                c += colSpan;
            }
        }
        int border = IntAttr(tableAttrs, "border", 0);
        if (border == 0 && (HtmlText.AttrOf(tableAttrs, "border") is "" || (HtmlText.AttrOf(tableAttrs, "style")?.Contains("border", StringComparison.OrdinalIgnoreCase) ?? false)))
            border = 1; // a bare border attribute or a css border
        (float tablePx, float tablePercent) = WidthOf(tableAttrs);
        HtmlAlign tableAlign = (HtmlText.AttrOf(tableAttrs, "align") ?? "").ToLowerInvariant() switch
        {
            "center" => HtmlAlign.Center,
            "right" => HtmlAlign.Right,
            "left" => HtmlAlign.Left,
            _ => centred ? HtmlAlign.Center : HtmlAlign.Left,
        };
        string caption = captionStart >= 0 && captionEnd > captionStart ? html.Substring(captionStart, captionEnd - captionStart) : null;
        table = new HtmlTable(rowCount, columns, cells, border, Math.Max(0, IntAttr(tableAttrs, "cellspacing", 2)), Math.Max(0, IntAttr(tableAttrs, "cellpadding", 1)),
            tablePx, tablePercent, tableAlign, BgOf(tableAttrs) ?? 0, caption);
        return end;
    }

    private static int IntAttr(string raw, string name, int fallback)
    {
        string value = HtmlText.AttrOf(raw, name);
        return value != null && int.TryParse(value.Trim().TrimEnd('x', 'p'), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : fallback;
    }

    private static HtmlAlign? AlignOf(string raw)
    {
        string value = HtmlText.AttrOf(raw ?? "", "align") ?? CssValue(raw, "text-align");
        return value?.Trim().ToLowerInvariant() switch
        {
            "center" or "middle" => HtmlAlign.Center,
            "right" => HtmlAlign.Right,
            "left" => HtmlAlign.Left,
            "justify" => HtmlAlign.Fill,
            _ => null,
        };
    }

    private static uint? BgOf(string raw)
    {
        string value = HtmlText.AttrOf(raw ?? "", "bgcolor") ?? CssValue(raw, "background-color") ?? CssValue(raw, "background");
        return value != null && MaptextMarkup.TryColor(value.Trim(), out uint rgba) ? rgba : null;
    }

    // A width attribute or style: pixels (an em is EmPx) or percent.
    internal static (float Px, float Percent) WidthOf(string raw)
    {
        string value = (CssValue(raw, "width") ?? HtmlText.AttrOf(raw ?? "", "width"))?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(value))
            return (0, 0);
        static float Number(string text) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? Math.Max(0, n) : 0;
        if (value.EndsWith('%'))
            return (0, Number(value[..^1]));
        if (value.EndsWith("em", StringComparison.Ordinal))
            return (Number(value[..^2]) * EmPx, 0);
        return (Number(value.EndsWith("px", StringComparison.Ordinal) ? value[..^2] : value), 0);
    }

    private static string CssValue(string raw, string property)
    {
        string style = raw == null ? null : HtmlText.AttrOf(raw, "style");
        if (style == null)
            return null;
        foreach (string declaration in style.Split(';'))
        {
            int colon = declaration.IndexOf(':');
            if (colon > 0 && declaration.Substring(0, colon).Trim().Equals(property, StringComparison.OrdinalIgnoreCase))
                return declaration.Substring(colon + 1).Trim();
        }
        return null;
    }

    /// <summary>
    /// CSS's automatic table layout: the columns' widths from each cell's narrowest (its longest word) and widest (unwrapped) width,
    /// both with the cell's padding and border; a spanning cell's excess spread over its columns. The table is as wide as its widest
    /// content up to <paramref name="available"/> (or its own width), at least its narrowest; between the two the columns grow from
    /// their narrowest in proportion to how much more they want.
    /// </summary>
    /// <param name="spacing">The table's width beyond its columns (its cell spacing and outer border).</param>
    public static float[] ColumnWidths(HtmlTable table, IReadOnlyList<(float Min, float Max)> cellWidths, float available, float spacing)
    {
        int n = Math.Max(1, table.Columns);
        var min = new float[n];
        var max = new float[n];
        var fixedPx = new float[n];
        // single-column cells first, then the spanning ones (narrowest span first) spread what their columns lack
        foreach (int index in Enumerable.Range(0, table.Cells.Count).OrderBy(k => table.Cells[k].ColSpan))
        {
            HtmlTableCell cell = table.Cells[index];
            (float cellMin, float cellMax) = cellWidths[index];
            if (cell.WidthPx > 0)
                cellMax = Math.Max(cellMin, cell.WidthPx);
            if (cell.ColSpan == 1)
            {
                min[cell.Column] = Math.Max(min[cell.Column], cellMin);
                max[cell.Column] = Math.Max(max[cell.Column], cellMax);
                if (cell.WidthPx > 0)
                    fixedPx[cell.Column] = Math.Max(fixedPx[cell.Column], cell.WidthPx);
                continue;
            }
            int first = cell.Column, last = Math.Min(n, cell.Column + cell.ColSpan);
            float inner = table.Spacing * (last - first - 1);
            Spread(min, first, last, cellMin - inner);
            Spread(max, first, last, cellMax - inner);
        }
        for (int c = 0; c < n; c++)
        {
            if (fixedPx[c] > 0)
                max[c] = Math.Max(min[c], fixedPx[c]);
            max[c] = Math.Max(max[c], min[c]);
        }
        float sumMin = min.Sum(), sumMax = max.Sum();
        float room = Math.Max(0, available - spacing);
        float target = table.WidthPercent > 0 ? room * table.WidthPercent / 100f
            : table.WidthPx > 0 ? Math.Min(table.WidthPx - spacing, room)
            : Math.Min(sumMax, room);
        target = Math.Max(target, sumMin);
        var widths = new float[n];
        if (target >= sumMax)
        {
            // wider than its content wants (its own width): the extra goes to the columns without a fixed width, by how wide they want to be
            float extra = target - sumMax;
            float weight = Enumerable.Range(0, n).Where(c => fixedPx[c] <= 0).Sum(c => max[c]);
            int free = Enumerable.Range(0, n).Count(c => fixedPx[c] <= 0);
            for (int c = 0; c < n; c++)
                widths[c] = max[c] + (free == 0 ? extra / n : fixedPx[c] > 0 ? 0 : weight > 0 ? extra * max[c] / weight : extra / free);
        }
        else
        {
            float span = sumMax - sumMin;
            for (int c = 0; c < n; c++)
                widths[c] = min[c] + (span > 0 ? (max[c] - min[c]) * (target - sumMin) / span : 0);
        }
        return widths;
    }

    // What a spanning cell needs beyond its columns' widths, spread over them by their widths (evenly when they have none).
    private static void Spread(float[] widths, int first, int last, float need)
    {
        float have = 0;
        for (int c = first; c < last; c++)
            have += widths[c];
        if (need <= have || last <= first)
            return;
        float extra = need - have;
        for (int c = first; c < last; c++)
            widths[c] += have > 0 ? extra * widths[c] / have : extra / (last - first);
    }

    /// <summary>
    /// The rows' heights from the cells' heights at their widths: a row is as tall as its tallest single-row cell; a cell spanning rows
    /// adds what its rows lack to its last row.
    /// </summary>
    public static float[] RowHeights(HtmlTable table, IReadOnlyList<float> cellHeights)
    {
        var heights = new float[Math.Max(0, table.Rows)];
        foreach (int index in Enumerable.Range(0, table.Cells.Count).OrderBy(k => table.Cells[k].RowSpan))
        {
            HtmlTableCell cell = table.Cells[index];
            int first = cell.Row, last = Math.Min(heights.Length, cell.Row + cell.RowSpan);
            if (last <= first)
                continue;
            float have = table.Spacing * (last - first - 1);
            for (int r = first; r < last; r++)
                have += heights[r];
            if (cellHeights[index] > have)
                heights[last - 1] += cellHeights[index] - have;
        }
        return heights;
    }
}
