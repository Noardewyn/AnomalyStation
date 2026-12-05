using System.Linq;
using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud.Tgui;

// A page's html as tgui's browser lays it out: its text in RichTextLabels (TguiRender.AppendHtml) and its tables as grids
// (HtmlTableView), one under another; a table's cells are pages of their own, so their pictures and nested tables come with them.

/// <summary>A page's html: its text pieces and its tables, one under another, as tall as they are at the page's width.</summary>
public partial class HtmlView : VBoxContainer
{
    /// <summary>The content's narrowest width (its longest word, its widest picture or table) and its widest unwrapped width.</summary>
    public float MinWidth, MaxWidth;

    private static readonly System.Text.RegularExpressions.Regex MarginFirst = new(@"^\s*<\s*(p|h[1-6]|ul|ol|blockquote|pre)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>The page of <paramref name="html"/>: unstyled text in <paramref name="baseColor"/>, a link click to <paramref name="onMeta"/>.</summary>
    public static HtmlView Build(string html, TguiRenderEnv env, Color baseColor, Action<string> onMeta, bool selectable, MouseFilterEnum mouse = MouseFilterEnum.Pass)
    {
        var view = new HtmlView { MouseFilter = mouse };
        view.AddThemeConstantOverride("separation", 0);
        foreach (HtmlSegment segment in HtmlTables.Split(html ?? ""))
        {
            if (segment.Table != null)
            {
                var table = new HtmlTableView(segment.Table, env, baseColor, onMeta, selectable, mouse) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                view.AddChild(table);
                (view.MinWidth, view.MaxWidth) = (Math.Max(view.MinWidth, table.MinWidth), Math.Max(view.MaxWidth, table.MaxWidth));
                continue;
            }
            // the whitespace between two tables (or around one) is no text of its own
            if (!HtmlImages.Split(segment.Html).Any(p => p.Source != null || HtmlText.ToPage(p.Html, null, null, null).Length > 0))
                continue;
            // a paragraph (or heading, list, quote, pre) right after a table keeps its top margin: a page's leading blank line is dropped
            if (view.GetChildCount() > 0 && view.GetChild(view.GetChildCount() - 1) is HtmlTableView && MarginFirst.IsMatch(segment.Html))
                view.AddChild(new Control { CustomMinimumSize = new Vector2(0, 16), MouseFilter = MouseFilterEnum.Ignore });
            var text = new RichTextLabel
            {
                BbcodeEnabled = false,
                FitContent = true,
                ScrollActive = false,
                SelectionEnabled = selectable,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = mouse,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            ChatText.Style(text, 13);
            text.AddThemeColorOverride("default_color", baseColor);
            (float min, float max) = TguiRender.AppendHtml(text, segment.Html, env, baseColor);
            if (onMeta != null)
                text.MetaClicked += meta => onMeta(meta.AsString());
            view.AddChild(text);
            const float Slack = 4; // the font's measure against the label's own layout: a cell as wide as its text does not wrap it
            (view.MinWidth, view.MaxWidth) = (Math.Max(view.MinWidth, min + Slack), Math.Max(view.MaxWidth, max + Slack));
        }
        return view;
    }
}

/// <summary>
/// A table of a page (<see cref="HtmlTables"/>): its cells laid out on a grid by CSS's automatic table layout at the page's width, each
/// cell's content a page (<see cref="HtmlView"/>) at its vertical alignment, with the table's spacing, padding, borders and backgrounds.
/// </summary>
public partial class HtmlTableView : Container
{
    private readonly HtmlTable _table;
    private readonly List<HtmlView> _cells = new();
    private readonly List<(float Min, float Max)> _cellWidths = new();
    private readonly HtmlView _caption;
    private readonly Color _border;
    private Rect2 _frame;
    private Rect2[] _rects = Array.Empty<Rect2>();
    private float _height;

    /// <summary>The table's narrowest and widest width (its parent cell's sizes).</summary>
    public readonly float MinWidth, MaxWidth;

    // A cell's padding and border on each side, and the table's width beyond its columns (its spacing and its outer border).
    private float Pad => _table.Padding + (_table.Border > 0 ? 1 : 0);
    private float Outer => _table.Spacing * (_table.Columns + 1) + 2 * _table.Border;

    public HtmlTableView(HtmlTable table, TguiRenderEnv env, Color baseColor, Action<string> onMeta, bool selectable, MouseFilterEnum mouse)
    {
        _table = table;
        _border = baseColor with { A = baseColor.A * 0.5f };
        MouseFilter = mouse;
        foreach (HtmlTableCell cell in table.Cells)
        {
            // a th is bold and centred; a cell's align is its text's
            string html = cell.Header ? "<b>" + cell.Html + "</b>" : cell.Html;
            if (cell.Align is HtmlAlign align)
                html = $"<div align='{align.ToString().ToLowerInvariant().Replace("fill", "justify")}'>{html}</div>";
            HtmlView view = HtmlView.Build(html, env, baseColor, onMeta, selectable, mouse);
            AddChild(view);
            _cells.Add(view);
            _cellWidths.Add((view.MinWidth + 2 * Pad, view.MaxWidth + 2 * Pad));
        }
        if (table.Caption != null)
        {
            _caption = HtmlView.Build("<center>" + table.Caption + "</center>", env, baseColor, onMeta, selectable, mouse);
            AddChild(_caption);
        }
        HtmlTable unsized = table with { WidthPx = 0, WidthPercent = 0 };
        MinWidth = HtmlTables.ColumnWidths(unsized, _cellWidths, 0, Outer).Sum() + Outer;
        MaxWidth = HtmlTables.ColumnWidths(unsized, _cellWidths, float.MaxValue, Outer).Sum() + Outer;
        if (table.WidthPx > 0)
            MinWidth = MaxWidth = Math.Max(MinWidth, table.WidthPx);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationSortChildren)
            Layout();
    }

    private void Layout()
    {
        float[] widths = HtmlTables.ColumnWidths(_table, _cellWidths, Size.X, Outer);
        float tableWidth = widths.Sum() + Outer;
        float x0 = _table.Align switch
        {
            HtmlAlign.Center => Math.Max(0, (Size.X - tableWidth) / 2),
            HtmlAlign.Right => Math.Max(0, Size.X - tableWidth),
            _ => 0,
        };
        float top = 0;
        if (_caption != null)
        {
            _caption.Size = new Vector2(tableWidth, 0);
            top = _caption.GetCombinedMinimumSize().Y;
            FitChildInRect(_caption, new Rect2(x0, 0, tableWidth, top));
        }
        var columnX = new float[widths.Length + 1];
        columnX[0] = x0 + _table.Border + _table.Spacing;
        for (int c = 0; c < widths.Length; c++)
            columnX[c + 1] = columnX[c] + widths[c] + _table.Spacing;
        // each cell's content at its width first (its height follows from it), then the rows as tall as their cells
        var heights = new float[_cells.Count];
        var contentWidths = new float[_cells.Count];
        for (int i = 0; i < _cells.Count; i++)
        {
            HtmlTableCell cell = _table.Cells[i];
            int last = Math.Min(widths.Length, cell.Column + cell.ColSpan);
            contentWidths[i] = Math.Max(0, columnX[last] - _table.Spacing - columnX[cell.Column] - 2 * Pad);
            _cells[i].Size = new Vector2(contentWidths[i], _cells[i].Size.Y);
            heights[i] = _cells[i].GetCombinedMinimumSize().Y + 2 * Pad;
        }
        float[] rows = HtmlTables.RowHeights(_table, heights);
        var rowY = new float[rows.Length + 1];
        rowY[0] = top + _table.Border + _table.Spacing;
        for (int r = 0; r < rows.Length; r++)
            rowY[r + 1] = rowY[r] + rows[r] + _table.Spacing;
        _rects = new Rect2[_cells.Count];
        for (int i = 0; i < _cells.Count; i++)
        {
            HtmlTableCell cell = _table.Cells[i];
            int lastColumn = Math.Min(widths.Length, cell.Column + cell.ColSpan), lastRow = Math.Min(rows.Length, cell.Row + cell.RowSpan);
            var rect = new Rect2(columnX[cell.Column], rowY[cell.Row], columnX[lastColumn] - _table.Spacing - columnX[cell.Column], rowY[lastRow] - _table.Spacing - rowY[cell.Row]);
            _rects[i] = rect;
            float content = heights[i] - 2 * Pad;
            float free = Math.Max(0, rect.Size.Y - 2 * Pad - content);
            float offset = cell.VAlign switch { "top" => 0, "bottom" => free, _ => free / 2 }; // a browser's cell is vertically centred
            FitChildInRect(_cells[i], new Rect2(rect.Position.X + Pad, rect.Position.Y + Pad + offset, contentWidths[i], content));
        }
        _frame = new Rect2(x0, top, tableWidth, rowY[rows.Length] - top + _table.Border);
        if (!Mathf.IsEqualApprox(_frame.End.Y, _height))
        {
            _height = _frame.End.Y;
            UpdateMinimumSize();
        }
        QueueRedraw();
    }

    public override Vector2 _GetMinimumSize() => new(0, _height); // narrower than its narrowest it overflows (clipped), as a browser's

    public override void _Draw()
    {
        if (_table.Bg != 0)
            DrawRect(_frame, ChatText.ToColor(_table.Bg));
        for (int i = 0; i < _rects.Length && i < _table.Cells.Count; i++)
        {
            if (_table.Cells[i].Bg != 0)
                DrawRect(_rects[i], ChatText.ToColor(_table.Cells[i].Bg));
            if (_table.Border > 0)
                DrawRect(_rects[i], _border, false, 1);
        }
        if (_table.Border > 0)
            DrawRect(_frame.Grow(-_table.Border / 2f), _border, false, _table.Border);
    }
}
