using System.Globalization;
using Godot;
using Anomaly.Client.Hud.Tgui;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Client.Hud;

/// <summary>
/// ui-overhaul.md 18, "Things here": the grid panel beside the crosshair listing the pile (its layout is <see cref="ThingsGrid.Layout"/>): a header
/// with the boxes icon, the title and the count; five columns of cells with each item's own sprite, the first nine visible ones numbered; a thin
/// scroll bar when the rows scroll; a footer with the aimed item's name and the key chips. The aimed cell's frame and fill are the accent colour.
/// The colours are the wheel's (<see cref="WheelColors"/>, the interface theme's). It only draws; GameScene runs it.
/// </summary>
public partial class ThingsGridView : Control
{
    private ReplicaWorld _replica;
    private IAppearanceTextures _textures;
    private readonly StyleBoxFlat _box = new();
    private FontVariation _bold;

    /// <summary>The panel this frame (null: hidden).</summary>
    public ThingsGridLayout? Layout { get; private set; }

    private readonly List<(TableRef Picture, string Name)> _items = new();
    private int _aimed = -1;
    private bool _dimmed;

    public void Bind(ReplicaWorld replica, IAppearanceTextures textures)
    {
        (_replica, _textures) = (replica, textures);
        Name = "ThingsGrid";
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest; // tg's pixel art
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    /// <summary>
    /// The panel laid out at <paramref name="layout"/> for <paramref name="items"/>, <paramref name="aimed"/> lit (-1: none), shaded with the screen
    /// while an item's wheel is open over it (<paramref name="dimmed"/>); null hides it.
    /// </summary>
    public void Show(ThingsGridLayout? layout, IEnumerable<(TableRef Picture, string Name)> items, int aimed, bool dimmed = false)
    {
        Layout = layout;
        _items.Clear();
        if (layout != null && items != null)
            _items.AddRange(items);
        (_aimed, _dimmed) = (aimed, dimmed);
        Visible = layout != null;
        QueueRedraw(); // the sprites animate: drawn afresh while shown
    }

    private static Color C(string hex, float alpha = 1f)
    {
        (double r, double g, double b) = WheelColors.Rgb(hex);
        return new Color((float)r, (float)g, (float)b, alpha);
    }

    /// <summary>The chips of the footer: the primary and secondary click's mouse buttons (null: none bound; the owner sets them from the player's bindings).</summary>
    public string PrimaryKey { get; set; } = "LMB";

    /// <summary>See <see cref="PrimaryKey"/>.</summary>
    public string SecondaryKey { get; set; } = "RMB";

    public override void _Draw()
    {
        if (Layout is not ThingsGridLayout l)
            return;
        WheelColors t = WheelColors.Of(InterfaceThemes.Current);
        Font font = ThemeDB.FallbackFont;
        _bold ??= new FontVariation { BaseFont = font, VariationEmbolden = 0.4f };
        float s = l.Scale, line = Mathf.Max(1f, MathF.Round(s));
        Vector2 middle = GetViewportRect().Size / 2f;
        HudRect p = l.Panel;
        // a thin line from the crosshair to the panel, when the panel is level with it
        if (middle.Y > p.Top && middle.Y < p.Bottom && p.Left > middle.X + 26f * s)
            DrawLine(new Vector2(middle.X + 26f * s, middle.Y), new Vector2(p.Left, middle.Y), C(t.Dim, 0.7f), line);
        _box.SetCornerRadiusAll(Math.Max(1, (int)MathF.Round(4f * s)));
        _box.SetBorderWidthAll((int)line);
        _box.BgColor = C(t.Background, 0.9f);
        _box.BorderColor = C(t.Border);
        DrawStyleBox(_box, R(p));
        // the header: the boxes icon, the title, the count at the right
        DrawRect(new Rect2(p.Left + line, p.Top + line, p.Width - 2f * line, l.Header.Height - line), C(t.Control, 0.95f));
        float headerMid = l.Header.Top + l.Header.Height / 2f;
        if (FontAwesomeFont.Glyph("boxes") is string boxes)
            Centred(font, boxes, new Vector2(p.Left + 18f * s, headerMid), Px(13f * s), C(t.Dim));
        Left(_bold, "Things here", new Vector2(p.Left + 34f * s, headerMid), Px(13f * s), C(t.Text));
        string count = l.Count.ToString(CultureInfo.InvariantCulture);
        int countSize = Px(12f * s);
        Left(font, count, new Vector2(p.Right - 12f * s - font.GetStringSize(count, HorizontalAlignment.Left, -1, countSize).X, headerMid), countSize, C(t.Dim));
        // the cells
        double seconds = Time.GetTicksMsec() / 1000.0;
        _box.SetCornerRadiusAll(Math.Max(1, (int)MathF.Round(3f * s)));
        for (int v = 0; v < l.Rows * ThingsGrid.Columns; v++)
        {
            int item = l.ItemAt(v);
            if (item < 0 || item >= _items.Count)
                continue;
            HudRect cell = l.CellAt(v);
            bool lit = item == _aimed;
            _box.BgColor = lit ? C(t.Accent, 0.28f) : C(t.Control, 0.95f);
            _box.BorderColor = lit ? C(t.Accent) : C(t.Border);
            _box.SetBorderWidthAll(lit ? (int)Mathf.Max(2f, MathF.Round(2f * s)) : (int)line);
            DrawStyleBox(_box, R(cell));
            DrawPicture(_items[item].Picture, new Vector2(cell.Left + cell.Width / 2f, cell.Top + cell.Height / 2f), s, seconds);
            int number = ThingsGrid.NumberOf(v);
            if (number > 0)
            {
                int size = Px(10f * s);
                DrawString(_bold, new Vector2(cell.Left + 4f * s, cell.Top + 3f * s + _bold.GetAscent(size)), number.ToString(CultureInfo.InvariantCulture),
                    HorizontalAlignment.Left, -1, size, lit ? C(t.Accent) : C(t.Dim));
            }
        }
        // the scroll bar
        if (l.Track.Height > 0f)
        {
            DrawRect(R(l.Track), C(t.Dim, 0.25f));
            DrawRect(R(l.Thumb), C(t.Dim));
        }
        // the footer: a line, the aimed item's name, the keys
        HudRect f = l.Footer;
        DrawRect(new Rect2(p.Left + line, f.Top, p.Width - 2f * line, line), C(t.Border));
        if (_aimed >= 0 && _aimed < _items.Count)
        {
            int nameSize = Px(14f * s);
            string name = LiveHud.HintName(_items[_aimed].Name ?? string.Empty, p.Width - 24f * s, text => _bold.GetStringSize(text, HorizontalAlignment.Left, -1, nameSize).X);
            Left(_bold, name, new Vector2(p.Left + 12f * s, f.Top + 15f * s), nameSize, C(t.Text));
        }
        float x = p.Left + 12f * s, chipY = f.Top + 37f * s;
        int chipSize = Px(11f * s);
        foreach ((string key, string what) in new[] { (PrimaryKey, "click it"), (SecondaryKey, "its wheel"), ("Esc", "close") })
        {
            if (key == null)
                continue; // that click has no mouse button bound
            float w = Mathf.Max(18f * s, _bold.GetStringSize(key, HorizontalAlignment.Left, -1, chipSize).X + 10f * s);
            _box.BgColor = C(t.Control);
            _box.BorderColor = C(t.Border);
            _box.SetBorderWidthAll((int)line);
            DrawStyleBox(_box, new Rect2(x + 14f * s - w / 2f, chipY - 9f * s, w, 18f * s));
            Centred(_bold, key, new Vector2(x + 14f * s, chipY), chipSize, C(t.Dim));
            x += Mathf.Max(28f * s, w) + 4f * s;
            Left(font, what, new Vector2(x, chipY), chipSize, C(t.Dim));
            x += font.GetStringSize(what, HorizontalAlignment.Left, -1, chipSize).X + 12f * s;
        }
        if (_dimmed)
            DrawRect(new Rect2(Vector2.Zero, GetViewportRect().Size), new Color(0f, 0f, 0f, 0.45f)); // under the item's wheel, as the screen behind it
    }

    private static int Px(float size) => Math.Max(1, (int)MathF.Round(size));

    private static Rect2 R(HudRect r) => new(r.Left, r.Top, r.Width, r.Height);

    // text centred on a point both ways, and text from a point at its left centred on its height
    private void Centred(Font font, string text, Vector2 at, int size, Color colour)
        => Left(font, text, new Vector2(at.X - font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X / 2f, at.Y), size, colour);

    private void Left(Font font, string text, Vector2 at, int size, Color colour)
        => DrawString(font, new Vector2(at.X, at.Y + (font.GetAscent(size) - font.GetDescent(size)) / 2f), text, HorizontalAlignment.Left, -1, size, colour);

    // an item's own sprite, its icon square centred on the point at `scale` screen pixels per sprite pixel (32 at 720 lines in a cell of 46)
    private void DrawPicture(TableRef appearance, Vector2 at, float scale, double seconds)
    {
        if (appearance.IsNone || _replica == null || _textures == null || !_textures.TryCompose(_replica, appearance, 2, seconds, out ComposedAppearance composed, rootOffset: false) || composed.Texture == null)
            return;
        float left = at.X - 16f * scale - composed.OriginX * scale;
        float bottom = at.Y + 16f * scale + composed.OriginY * scale;
        DrawTextureRect(composed.Texture, new Rect2(left, bottom - composed.PixelHeight * scale, composed.PixelWidth * scale, composed.PixelHeight * scale), false);
    }
}
