using System.Linq;
using Godot;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Client.Hud;

/// <summary>
/// The live HUD's own boxes (ui-overhaul.md section 6, wireframes Mockup 1): slice C's two hand boxes with the held items' pictures, the active
/// one larger, the swap-hands key on the inactive one, a red border on a cuffed or missing hand; the belt hotbar's ten cells between them or tg's six
/// bottom-bar slots round them
/// (ui-overhaul.md section 10); section 16: the boxes and cells drawn with tg's own slot pictures of the player's HUD style; slice D's alert chips by
/// the vitals and the held-item hint strip over the hands; slice 4A's character panel under Tab (its cells and the own sprite). It only draws: <see cref="HudLayer"/> places it first in its root, so tg's pictures (the
/// alerts in their chips) stand over it and it hides with the interface, and reports the hand boxes' rectangles to the HUD pick under their
/// screen entries.
/// </summary>
public partial class LiveHudView : Control
{
    private bool _handsDrawn;
    private readonly StyleBoxFlat _boxStyle = new();

    /// <summary>A picture, where it is drawn, and its tint (<c>0xRRGGBBAA</c>; section 16: tg's slot picture with its entry's colour and alpha and the cell's opacity, <see cref="LiveHud.SlotTint"/>).</summary>
    public readonly record struct Picture(Texture2D Texture, Rect2 Rect, uint Rgba = 0xFFFFFFFFu);

    /// <summary>Slice C: what the hands and the hint strip show this frame (<see cref="HudLayer"/> fills it, then calls <see cref="ShowHands"/>).</summary>
    public sealed class HandsScene
    {
        public bool Shown;
        public HandsLayout Layout;
        public bool LeftActive, RightActive, HasLeft, HasRight;
        public readonly List<Picture> LeftArt = new(), RightArt = new(); // section 16: tg's hand slot picture and its active mark, filling the box
        public readonly List<Picture> Left = new(), Right = new(), LeftOverlays = new(), RightOverlays = new(); // the items, then tg's handcuffs and blocked mark
        public string Swap; // the swap-hands key cap's label (null: unbound)
        public bool LeftMarked, RightMarked; // tg's handcuff or blocked mark on that hand (LiveHud.HandMarked)
        public uint LeftRim, RightRim; // slice 4B-2: a refused move's red blink, or the light rim of a drag over the box (0: none)
        public bool HintShown; // slice D: the held-item hint strip over the row
        public HudRect Hint;
        public float HintShare, HintUnit;
        public List<PromptLine> HintLines = new();
        public float HintAlpha = 1f; // DV760: the options' hint opacity
        public bool HintTextOnly; // DV760: no fill, no chips
        public readonly List<Picture> HintPictures = new();
        public string HintName; // package 3: the held item's name at the strip's head, cut to fit (null: none)
        public readonly CellScene[] Cells = Enumerable.Range(0, HotbarMessage.CellCount).Select(_ => new CellScene()).ToArray(); // ui-overhaul.md section 10: the bar's ten belt hotbar cells or six slots (the rest empty)
    }

    /// <summary>
    /// Package 3: one cell of the bar this frame: where it is, what it shows (<see cref="LiveHud.CellLook"/>) and its item's picture; section 16: tg's
    /// slot picture under it. Slice 4A: a worn slot's cell in the character panel, with tg's marks over its item.
    /// </summary>
    public sealed class CellScene
    {
        public HudRect Rect;
        public HotbarCellLook Look = new(1f, default, 1f, null, 1f, 0u);
        public readonly List<Picture> Art = new(), Pictures = new(), Overlays = new();
    }

    /// <summary>Slice C: the hands; slice D: the hint strip.</summary>
    public HandsScene Hands { get; } = new();

    /// <summary>DV789: tg's inventory button at the bottom left, the worn tab (null: not shown).</summary>
    public Picture? WornTab { get; set; }

    private readonly List<HudRect> _alertChips = new();
    private readonly StyleBoxFlat _chipStyle = new();

    /// <summary>Slice D: the alert chips' boxes this frame (tg's alert pictures are drawn over them).</summary>
    public void ShowAlerts(List<HudRect> chips)
    {
        if (chips.SequenceEqual(_alertChips))
            return;
        _alertChips.Clear();
        _alertChips.AddRange(chips);
        QueueRedraw();
    }

    private readonly List<CellScene> _panelCells = new();
    private float _panelUnit;
    private Texture2D _sprite;
    private Rect2 _spriteAt, _spriteFrom;
    private HudRect _panelBack;
    private readonly StyleBoxFlat _panelBackStyle = new();

    /// <summary>
    /// Slice 4A: the character panel this frame: the cells of tg's worn slots at <paramref name="unit"/> (section 16: tg's slot picture filling each,
    /// the worn item in its picture square), and the own sprite's picture (<paramref name="sprite"/>; null: none), its part <paramref name="from"/>
    /// drawn at <paramref name="at"/>, all over the opaque <paramref name="backing"/> (empty: none).
    /// </summary>
    public void ShowPanel(List<CellScene> cells, float unit, Texture2D sprite, Rect2 at, Rect2 from, HudRect backing)
    {
        if (sprite == null && _sprite == null && cells.Count == 0 && _panelCells.Count == 0)
            return;
        _panelCells.Clear();
        _panelCells.AddRange(cells);
        (_panelUnit, _sprite, _spriteAt, _spriteFrom, _panelBack) = (unit, sprite, at, from, backing);
        QueueRedraw(); // the sprite's and the items' pictures animate and change with what is worn: drawn afresh while shown
    }

    public LiveHudView()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest; // tg's item pictures, pixel for pixel
        SetAnchorsPreset(LayoutPreset.FullRect);
        Column = new ColumnView { Name = "StorageColumn", Visible = false };
        AddChild(Column);
        // slice 4C-2: the pinned panel (its backing and header, then its rows cut under the header), the Nearby strip (likewise) and the line over them
        foreach (ColumnView view in new[]
        {
            Pinned = new ColumnView { Name = "PinnedPanel", Visible = false }, PinnedCells = new ColumnView { Name = "PinnedCells", Visible = false },
            Strip = new ColumnView { Name = "NearbyStrip", Visible = false }, StripCells = new ColumnView { Name = "NearbyCells", Visible = false },
        })
            AddChild(view);
        Line = new ColorRect { Name = "ColumnLine", Color = ChatLines.Rgba(UiTokens.StorageLine), MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(Line);
        StripPanel = new StripPanelView { Name = "StripPanel", Visible = false };
        AddChild(StripPanel);
    }

    // DV740: the chrome's colours follow the interface theme at once (HudChrome)
    public override void _EnterTree() => InterfaceThemes.Changed += QueueRedraw;

    public override void _ExitTree() => InterfaceThemes.Changed -= QueueRedraw;

    /// <summary>Slice C: <see cref="Hands"/> was filled for this frame (the held items' pictures animate, so it is drawn afresh while shown).</summary>
    public void ShowHands()
    {
        if (Hands.Shown || _handsDrawn)
            QueueRedraw();
        _handsDrawn = Hands.Shown;
    }

    private static Rect2 R(HudRect r) => new(r.Left, r.Top, r.Width, r.Height);

    private static int FontPx(float referencePixels, float u) => Math.Max(1, (int)Math.Round(referencePixels * u));

    private DockedLayout _dock;

    /// <summary>DV784: the docked bar's sections this frame (<see cref="HudFrame.Sections"/>) and the HUD's unit they are drawn at.</summary>
    public List<DockSection> DockSections { get; set; } = new();

    public float DockUnit { get; set; } = 1f;

    /// <summary>DV787: the line across the bar where a dragged module would dock; null: none.</summary>
    public HudRect? DropLine { get; set; }

    /// <summary>DV782: the docked layout's bar and strip, drawn under everything else (null: none).</summary>
    public DockedLayout Dock
    {
        get => _dock;
        set
        {
            if (value == _dock)
                return;
            _dock = value;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Font font = ThemeDB.FallbackFont;
        if (_dock != null)
        {
            Color back = ChatLines.Rgba(HudChrome.DockBack), edge = ChatLines.Rgba(HudChrome.DockEdge);
            DrawRect(R(_dock.Bar), back);
            // the bar's edge on the view's side
            DrawRect(new Rect2(_dock.Bar.Left < _dock.World.Left ? _dock.Bar.Right - 2f : _dock.Bar.Left, 0f, 2f, _dock.Bar.Height), edge);
            // DV784: each section's frame and its heading on a tab over the frame's top left
            Color ink = ChatLines.Rgba(HudChrome.StorageText);
            int line = Math.Max(1, (int)Math.Round(DockUnit)), size = HudFrame.StripFont(DockUnit);
            float inset = MathF.Round(HudFrame.SectionPad * DockUnit);
            // a section's heading: a box round its title at the heading's left; DV790: a pane tab fills its own place, its title centred
            void Tab(HudRect heading, string title, bool showing, bool fill)
            {
                title = Anomaly.Core.DmShim.I18n.T(title);
                float textWidth = font.GetStringSize(title, HorizontalAlignment.Left, -1, size).X;
                var box = new Rect2(heading.Left, heading.Top, fill ? heading.Width : textWidth + 2 * inset, heading.Height + line);
                if (showing) // DV790: the tab the pane shows, filled in the edge's colour
                    DrawRect(box, edge with { A = edge.A * 0.35f });
                DrawRect(box, edge, false, line);
                float x = fill ? MathF.Round(heading.Left + (heading.Width - textWidth) / 2f) : heading.Left + inset;
                DrawString(font, new Vector2(x, heading.Bottom - (heading.Height - font.GetAscent(size)) / 2f), title, HorizontalAlignment.Left, -1, size, ink);
            }
            foreach (DockSection s in DockSections)
            {
                DrawRect(R(s.Frame), edge, false, line);
                if (s.Heading.Height > 0f && s.Title.Length > 0) // DV790: the Status pane has no header, the tabbed pane its tabs
                    Tab(s.Heading, s.Title, false, false);
            }
            foreach ((HudModule paneTab, HudRect rect) in _dock.PaneTabs)
                Tab(rect, HudFrame.Title(paneTab), paneTab == _dock.PaneShowing, true);
        }
        if (_dock != null)
        {
            // DV787: a floating piece keeps the frame and no fill (not the map, nor the ability slots, whose cells are their own frames); the drop line
            // in the accent while a module is dragged over the bar
            Color edge = ChatLines.Rgba(HudChrome.DockEdge);
            int line = Math.Max(1, (int)Math.Round(DockUnit));
            foreach (DockModule m in _dock.Modules)
            {
                if (!m.Docked && m.Body.Width > 0f && m.Body.Height > 0f && m.Module is not (HudModule.Map or HudModule.Actions))
                    DrawRect(R(m.Body), edge, false, line);
            }
            if (DropLine is HudRect drop)
                DrawRect(R(drop), edge);
        }
        if (WornTab is Picture tab) // DV783, DV789
            DrawTextureRect(tab.Texture, tab.Rect, false, ChatLines.Rgba(tab.Rgba));
        if (Hands.Shown)
            DrawHands(font);
        foreach (HudRect chip in _alertChips)
        {
            float c = chip.Width / UiTokens.AlertChip; // a chip made smaller to fit has smaller corners too
            _chipStyle.BgColor = ChatLines.Rgba(HudChrome.ChipBack);
            _chipStyle.SetCornerRadiusAll(Math.Max(1, (int)Math.Round(UiTokens.DollPanelRadius * c)));
            DrawStyleBox(_chipStyle, R(chip));
        }
        // slice 4A: the panel's cells as the bar's (section 16: tg's slot picture, the worn item, tg's marks), and the own sprite, on its see-through backing
        if (_panelBack.Width > 0f && (_sprite != null || _panelCells.Count > 0))
        {
            _panelBackStyle.BgColor = ChatLines.Rgba(HudChrome.StorageBack); // see-through, as the storage panels
            _panelBackStyle.SetCornerRadiusAll(Math.Max(1, (int)Math.Round(UiTokens.DollPanelRadius * _panelUnit)));
            DrawStyleBox(_panelBackStyle, R(_panelBack));
        }
        foreach (CellScene cell in _panelCells)
            DrawCell(font, cell, _panelUnit);
        if (_sprite != null)
            DrawTextureRectRegion(_sprite, _spriteAt, _spriteFrom);
    }

    // Slice C: the hand boxes (the active one with its border, a cuffed or missing one red), the swap key on the inactive one, their items, and
    // slice D's hint strip over them.
    private void DrawHands(Font font)
    {
        HandsScene h = Hands;
        float k = h.Layout.Unit;
        if (h.HasLeft)
            DrawHand(h.Layout.Left, h.LeftMarked, h.LeftArt, h.Left, h.LeftOverlays, k, h.LeftRim);
        if (h.HasRight)
            DrawHand(h.Layout.Right, h.RightMarked, h.RightArt, h.Right, h.RightOverlays, k, h.RightRim);
        if (h.Swap != null && (h.LeftActive ? h.HasRight : h.HasLeft))
        {
            int capSize = FontPx(UiTokens.SwapCapFont, k);
            float capWidth = font.GetStringSize(h.Swap, HorizontalAlignment.Left, -1, capSize).X + 2 * UiTokens.SwapCapInset * k;
            HudRect cap = LiveHud.SwapCap(h.Layout, h.LeftActive, h.RightActive, capWidth);
            if (cap.Width > 0f) // over the corner of the item's picture
                DrawCap(this, font, cap, h.Swap, capSize, k, 1f);
        }
        foreach (CellScene cell in h.Cells)
        {
            if (cell.Rect.Width > 0f) // the slot keys' bar leaves the last four empty
                DrawCell(font, cell, k);
        }
        if (!h.HintShown)
            return;
        // slice D: the hint strip over the row: a dark fill and rounded ends, the held item's picture, then each key cap and its verb
        float s = h.HintUnit * h.HintShare, t = s * UiTokens.HintShare;
        float a = h.HintAlpha;
        Color text = ChatLines.Rgba(UiTokens.LocalText, a);
        if (!h.HintTextOnly)
        {
            _boxStyle.BgColor = ChatLines.Rgba(UiTokens.ChipBack, a);
            _boxStyle.SetBorderWidthAll(0);
            _boxStyle.SetCornerRadiusAll(Math.Max(1, (int)(h.Hint.Height / 2f)));
            DrawStyleBox(_boxStyle, R(h.Hint));
        }
        foreach (Picture p in h.HintPictures)
            DrawTextureRect(p.Texture, p.Rect, false, new Color(1f, 1f, 1f, a));
        int hintCap = FontPx(UiTokens.ChipFont, t), verbSize = FontPx(UiTokens.PromptFont, t);
        float x = LiveHud.HintPictureSquare(h.Hint, h.HintUnit, h.HintShare).Right;
        float chipHeight = Math.Min(h.Hint.Height, UiTokens.ChipHeight * t);
        float baseline = h.Hint.Top + (h.Hint.Height + font.GetAscent(verbSize) - font.GetDescent(verbSize)) / 2f;
        if (!string.IsNullOrEmpty(h.HintName)) // package 3: the held item's name leads the line
        {
            x += UiTokens.HintGap * s;
            DrawString(font, new Vector2(x, baseline), h.HintName, HorizontalAlignment.Left, -1, verbSize, text);
            x += font.GetStringSize(h.HintName, HorizontalAlignment.Left, -1, verbSize).X;
        }
        foreach (PromptLine line in h.HintLines)
        {
            x += UiTokens.HintGap * s;
            if (line.Key != null) // DV760: the keys can be left out, or drawn as plain text
            {
                float capWidth = font.GetStringSize(line.Key, HorizontalAlignment.Left, -1, hintCap).X + (h.HintTextOnly ? 0f : 2 * UiTokens.ChipPadX * t);
                if (h.HintTextOnly)
                    DrawString(font, new Vector2(x, baseline), line.Key, HorizontalAlignment.Left, -1, hintCap, text);
                else
                    ChatLines.DrawChip(this, font, new Rect2(x, h.Hint.Top + (h.Hint.Height - chipHeight) / 2f, capWidth, chipHeight), line.Key, hintCap, t, a);
                x += capWidth + UiTokens.HintCapGap * s;
            }
            DrawString(font, new Vector2(x, baseline), line.Text, HorizontalAlignment.Left, -1, verbSize, text);
            x += font.GetStringSize(line.Text, HorizontalAlignment.Left, -1, verbSize).X;
        }
    }

    // A cell of the bar or a panel: section 16's tg slot picture filling it, the item's picture as a hand box draws it (fainter at a look's lower
    // picture opacity), tg's marks over it (a worn slot's), a red rim while a refused move blinks, its key cap in the top left corner (dim on an
    // empty cell); the whole cell at its look's opacity.
    private void DrawCell(Font font, CellScene cell, float k)
    {
        if (cell.Rect.Width > 0f) // DV791: a condensed row leaves the belt's cells out
            DrawCellOn(this, font, cell, k, _frameStyle);
    }

    // the same on any canvas (slice 4B-2: the storage panels' clipped view; ui-overhaul.md section 10: the slot keys' strip), with its own frame style
    public static void DrawCellOn(CanvasItem canvas, Font font, CellScene cell, float k, StyleBoxFlat frame)
    {
        HotbarCellLook look = cell.Look;
        var whole = new Color(1f, 1f, 1f, look.Alpha);
        foreach (Picture p in cell.Art)
            canvas.DrawTextureRect(p.Texture, p.Rect, false, ChatLines.Rgba(p.Rgba)); // the cell's opacity is in the tint (LiveHud.SlotTint)
        var tint = new Color(1f, 1f, 1f, look.Alpha * look.PictureAlpha);
        foreach (Picture p in cell.Pictures)
            canvas.DrawTextureRect(p.Texture, p.Rect, false, tint);
        foreach (Picture p in cell.Overlays)
            canvas.DrawTextureRect(p.Texture, p.Rect, false, whole);
        if (look.Rim != 0u)
            FrameOn(canvas, frame, cell.Rect, look.Rim, look.Alpha, Math.Max(1, (int)Math.Round(k)), k);
        if (look.Cap == null)
            return;
        int capSize = FontPx(UiTokens.SwapCapFont, k);
        HudRect cap = LiveHud.CellCap(cell.Rect, k, font.GetStringSize(look.Cap, HorizontalAlignment.Left, -1, capSize).X + 2 * UiTokens.SwapCapInset * k);
        if (cap.Width > 0f)
            DrawCap(canvas, font, cap, look.Cap, capSize, k, look.Alpha * look.CapAlpha);
    }

    /// <summary>
    /// A key cap (a cell's, the swap-hands cap, an action button's) in <paramref name="cap"/>: its label at <paramref name="size"/>, or smaller
    /// and then cut where it does not fit the cap's inner width (<see cref="LiveHud.CapLabel"/>), never past the cap.
    /// </summary>
    public static void DrawCap(CanvasItem canvas, Font font, HudRect cap, string label, int size, float k, float alpha)
    {
        (string text, int fitted) = LiveHud.CapLabel(label, cap.Width - 2 * UiTokens.SwapCapInset * k, size,
            (t, s) => font.GetStringSize(t, HorizontalAlignment.Left, -1, s).X);
        ChatLines.DrawChip(canvas, font, R(cap), text, fitted, k, alpha);
    }

    /// <summary>The cap of a tg action button's key (its top left corner, <see cref="LiveHud.CellCap"/>): a child of the button's container, drawn over it.</summary>
    public sealed partial class KeyCap : Control
    {
        private HudRect _cap;
        private string _label;
        private float _unit;

        public KeyCap() => MouseFilter = MouseFilterEnum.Ignore;

        /// <summary>The cap for <paramref name="label"/> in the button <paramref name="button"/> at <paramref name="unit"/> screen pixels per reference pixel; in its top right corner when <paramref name="right"/> (DV918, LiveHud.RightCap).</summary>
        public void Set(HudRect button, string label, float unit, bool right = false)
        {
            int size = FontPx(UiTokens.SwapCapFont, unit);
            float width = ThemeDB.FallbackFont.GetStringSize(label, HorizontalAlignment.Left, -1, size).X + 2 * UiTokens.SwapCapInset * unit;
            HudRect cap = right ? LiveHud.RightCap(button, unit, width) : LiveHud.CellCap(button, unit, width);
            if (cap == _cap && label == _label && unit == _unit)
                return;
            (_cap, _label, _unit) = (cap, label, unit);
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_label != null && _cap.Width > 0f)
                DrawCap(this, ThemeDB.FallbackFont, _cap, _label, FontPx(UiTokens.SwapCapFont, _unit), _unit, 1f);
        }
    }

    // Section 16: tg's hand slot picture with its active mark filling the box, the held items, tg's handcuffs or blocked mark over them, and on a
    // cuffed or missing hand a red border over all (LiveHud.HandFrame), active or not.
    private void DrawHand(HudRect box, bool marked, List<Picture> art, List<Picture> pictures, List<Picture> overlays, float k, uint rim)
    {
        foreach (Picture p in art)
            DrawTextureRect(p.Texture, p.Rect, false, ChatLines.Rgba(p.Rgba));
        foreach (Picture p in pictures)
            DrawTextureRect(p.Texture, p.Rect, false);
        foreach (Picture p in overlays)
            DrawTextureRect(p.Texture, p.Rect, false);
        if (LiveHud.HandFrame(marked) is uint frame and not 0u)
            DrawFrame(box, frame, 1f, Math.Max(1, (int)Math.Round(UiTokens.HandBorder * k)), k);
        if (rim != 0u)
            DrawFrame(box, rim, 1f, Math.Max(1, (int)Math.Round(k)), k);
    }

    // A border alone (no fill) round `rect`, with the chips' rounded corners.
    private void DrawFrame(HudRect rect, uint rgba, float alpha, int width, float k) => FrameOn(this, _frameStyle, rect, rgba, alpha, width, k);

    private static void FrameOn(CanvasItem canvas, StyleBoxFlat style, HudRect rect, uint rgba, float alpha, int width, float k)
    {
        style.BorderColor = ChatLines.Rgba(rgba, alpha);
        style.SetBorderWidthAll(width);
        style.SetCornerRadiusAll(Math.Max(1, (int)Math.Round(UiTokens.ChipRadius * k)));
        canvas.DrawStyleBox(style, R(rect));
    }

    private readonly StyleBoxFlat _frameStyle = new() { DrawCenter = false };

    /// <summary>Slice 4B-2: one storage panel this frame: its rectangles, the storage's picture in its header, its title and room, and its cells.</summary>
    public sealed class PanelScene
    {
        public StoragePanelRects Rects;
        public Picture? Header;
        public string Title, Room;
        public bool Locked;
        public readonly List<CellScene> Cells = new();
        public HudRect FooterRect; // ui-overhaul.md 18: the Nearby panel's footer line (empty: none) and the name in it (null: none)
        public string Footer;
    }

    /// <summary>
    /// Slice 4B-2: the right column's storage panels, drawn in a view of their own cut at the column's edges (a cell scrolled half out shows its
    /// part inside), each a dark backing, a header and the cells drawn as the bar's, and the scroll bar's thumb when they overflow.
    /// </summary>
    public sealed partial class ColumnView : Control
    {
        private readonly StyleBoxFlat _back = new(), _frame = new() { DrawCenter = false };
        private readonly List<PanelScene> _panels = new();
        private float _unit;

        public ColumnView()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            ClipContents = true;
            TextureFilter = TextureFilterEnum.Nearest;
        }

        /// <summary>
        /// The panels <paramref name="panels"/> cut at <paramref name="clip"/>, with a scroll bar's <paramref name="thumb"/> (empty for none), at
        /// <paramref name="unit"/> screen pixels per reference pixel; none hides the view. Slice 4C-2: a panel with an empty backing is drawn without
        /// one, and one with no title without its header's text.
        /// </summary>
        public void Show(HudRect clip, List<PanelScene> panels, HudRect thumb, float unit)
        {
            bool shown = panels.Count > 0 && clip.Width > 0f && clip.Height > 0f;
            if (!shown && _panels.Count == 0)
            {
                Visible = false;
                return;
            }
            Visible = shown;
            (_thumb, _unit) = (thumb, unit);
            _panels.Clear();
            if (shown)
                _panels.AddRange(panels);
            Position = new Vector2(clip.Left, clip.Top);
            Size = new Vector2(clip.Width, clip.Height);
            QueueRedraw();
        }

        public override void _Draw()
        {
            DrawSetTransform(-Position); // drawn in the screen's pixels, cut at this view's rectangle
            Font font = ThemeDB.FallbackFont;
            float k = _unit;
            int size = FontPx(UiTokens.StorageHeaderFont, k);
            _back.BgColor = ChatLines.Rgba(HudChrome.StorageBack);
            _back.SetCornerRadiusAll(Math.Max(1, (int)Math.Round(UiTokens.DollPanelRadius * k)));
            foreach (PanelScene p in _panels)
            {
                if (p.Rects.Backing.Width > 0f)
                    DrawStyleBox(_back, R(p.Rects.Backing));
                HudRect header = p.Rects.Header;
                if (p.Header is Picture picture)
                    DrawTextureRect(picture.Texture, picture.Rect, false);
                float baseline = header.Top + (header.Height + font.GetAscent(size) - font.GetDescent(size)) / 2f;
                float room = p.Room == null ? 0f : font.GetStringSize(p.Room, HorizontalAlignment.Left, -1, size).X;
                if (p.Room != null)
                    DrawString(font, new Vector2(header.Right - room, baseline), p.Room, HorizontalAlignment.Left, -1, size, ChatLines.Rgba(HudChrome.StorageText));
                float left = p.Rects.Picture.Width > 0f ? p.Rects.Picture.Right + MathF.Round(UiTokens.StoragePanelPad * k) : header.Left;
                float width = header.Right - room - MathF.Round(UiTokens.StoragePanelPad * 2 * k) - left;
                string title = p.Title == null ? null : LiveHud.HintName(p.Title, width, t => font.GetStringSize(t, HorizontalAlignment.Left, -1, size).X);
                if (!string.IsNullOrEmpty(title) && width > 0f)
                    DrawString(font, new Vector2(left, baseline), title, HorizontalAlignment.Left, -1, size, ChatLines.Rgba(HudChrome.StorageText));
                foreach (CellScene cell in p.Cells)
                    DrawCellOn(this, font, cell, k, _frame);
                // ui-overhaul.md 18: the Nearby panel's footer, a line under its rows and the name of the item the pointer is over
                HudRect footer = p.FooterRect;
                if (footer.Width > 0f)
                {
                    DrawRect(new Rect2(footer.Left, footer.Top - MathF.Ceiling(UiTokens.StoragePanelPad * k / 2f), footer.Width, Math.Max(1f, MathF.Round(k))), ChatLines.Rgba(HudChrome.StorageLine));
                    string name = p.Footer == null ? null : LiveHud.HintName(p.Footer, footer.Width, t => font.GetStringSize(t, HorizontalAlignment.Left, -1, size).X);
                    if (!string.IsNullOrEmpty(name))
                        DrawString(font, new Vector2(footer.Left, footer.Top + (footer.Height + font.GetAscent(size) - font.GetDescent(size)) / 2f), name,
                            HorizontalAlignment.Left, -1, size, ChatLines.Rgba(HudChrome.StorageText));
                }
            }
            if (_thumb.Height > 0f)
                DrawRect(R(_thumb), ChatLines.Rgba(UiTokens.StorageScrollThumb));
        }

        private HudRect _thumb;
    }

    /// <summary>Slice 4B-2: the right column's view of the own storages (<see cref="HudLayer"/> fills it each frame); its children are the cells' stack counts.</summary>
    public ColumnView Column { get; private set; }

    /// <summary>Slice 4C-2: the pinned panel's backing and header, and its rows (cut under the header; their children the stack counts).</summary>
    public ColumnView Pinned { get; private set; }

    /// <inheritdoc cref="Pinned"/>
    public ColumnView PinnedCells { get; private set; }

    /// <summary>Slice 4C-2: the Nearby strip's backing and title, and its row of cells (cut at the row; their children the stack counts).</summary>
    public ColumnView Strip { get; private set; }

    /// <inheritdoc cref="Strip"/>
    public ColumnView StripCells { get; private set; }

    /// <summary>Slice 4C-2: the line between the own storages and what is pinned under them.</summary>
    public ColorRect Line { get; private set; }

    /// <summary>Slice 4D-1: the strip panel (<see cref="HudLayer"/> fills it each frame).</summary>
    public StripPanelView StripPanel { get; private set; }

    /// <summary>Slice 4D-1: one slot of the strip panel this frame: its cell drawn as the bar's, tg's mark over it, and whether tg marks it as being worked on.</summary>
    public sealed class StripCellScene
    {
        public readonly CellScene Cell = new();
        public StripMark Mark;
        public bool Working;
    }

    /// <summary>Slice 4D-1: tg's mark over a strip slot.</summary>
    public enum StripMark : byte
    {
        None = 0,
        Blocked, // tg's "ban" icon: the slot is completely obscured
        Hidden, // a "?": a pocket with something unseen in it
    }

    /// <summary>Slice 4D-1: the strip panel this frame: its backing, the title and the X, the target's sprite and the slots.</summary>
    public sealed class StripScene
    {
        public HudRect Panel, Title, Close;
        public string TitleText;
        public float Unit;
        public Texture2D Sprite;
        public Rect2 SpriteAt, SpriteFrom;
        public readonly List<StripCellScene> Cells = new();
    }

    /// <summary>
    /// Slice 4D-1: the strip panel, drawn in a view of its own cut at the panel's backing: the backing as a storage panel's, the title and an X at its
    /// right, the target's sprite, the slots drawn as the bar's cells with tg's marks, and on a slot tg marks as being worked on a bar along its bottom
    /// that runs back and forth (the client is not told how long the action takes, so the bar does not count down).
    /// </summary>
    public sealed partial class StripPanelView : Control
    {
        private readonly StyleBoxFlat _back = new(), _frame = new() { DrawCenter = false };
        private StripScene _scene;

        public StripPanelView()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            ClipContents = true;
            TextureFilter = TextureFilterEnum.Nearest;
        }

        /// <summary>The panel this frame; null hides it.</summary>
        public void Show(StripScene scene)
        {
            bool shown = scene != null && scene.Panel.Width > 0f && scene.Panel.Height > 0f;
            if (!shown && _scene == null)
            {
                Visible = false;
                return;
            }
            Visible = shown;
            _scene = shown ? scene : null;
            if (shown)
            {
                Position = new Vector2(scene.Panel.Left, scene.Panel.Top);
                Size = new Vector2(scene.Panel.Width, scene.Panel.Height);
            }
            QueueRedraw(); // the sprite and the working bars move: drawn afresh while shown
        }

        public override void _Draw()
        {
            if (_scene == null)
                return;
            DrawSetTransform(-Position); // drawn in the screen's pixels, cut at this view's rectangle
            StripScene s = _scene;
            Font font = ThemeDB.FallbackFont;
            float k = s.Unit;
            _back.BgColor = ChatLines.Rgba(HudChrome.CharacterBack); // opaque, so the target stands out from the room
            _back.SetCornerRadiusAll(Math.Max(1, (int)Math.Round(UiTokens.DollPanelRadius * k)));
            DrawStyleBox(_back, R(s.Panel));
            int size = FontPx(UiTokens.StorageHeaderFont, k);
            float baseline = s.Title.Top + (s.Title.Height + font.GetAscent(size) - font.GetDescent(size)) / 2f;
            float width = (s.Close.Width > 0f ? s.Close.Left - MathF.Round(UiTokens.StoragePanelPad * k) : s.Title.Right) - s.Title.Left;
            string title = LiveHud.HintName(s.TitleText, width, t => font.GetStringSize(t, HorizontalAlignment.Left, -1, size).X);
            if (!string.IsNullOrEmpty(title) && width > 0f)
                DrawString(font, new Vector2(s.Title.Left, baseline), title, HorizontalAlignment.Left, -1, size, ChatLines.Rgba(HudChrome.StorageText));
            if (s.Close.Width > 0f)
            {
                // the X: two strokes in the middle half of its square
                float inset = s.Close.Width / 4f, line = Math.Max(1f, MathF.Round(2f * k));
                Color ink = ChatLines.Rgba(HudChrome.StorageText);
                DrawLine(new Vector2(s.Close.Left + inset, s.Close.Top + inset), new Vector2(s.Close.Right - inset, s.Close.Bottom - inset), ink, line);
                DrawLine(new Vector2(s.Close.Right - inset, s.Close.Top + inset), new Vector2(s.Close.Left + inset, s.Close.Bottom - inset), ink, line);
            }
            if (s.Sprite != null)
                DrawTextureRectRegion(s.Sprite, s.SpriteAt, s.SpriteFrom);
            double seconds = Time.GetTicksMsec() / 1000.0;
            foreach (StripCellScene c in s.Cells)
            {
                DrawCellOn(this, font, c.Cell, k, _frame);
                HudRect r = c.Cell.Rect;
                string mark = c.Mark switch
                {
                    StripMark.Blocked => Tgui.FontAwesomeFont.Glyph("ban") ?? "X", // tg's StripMenu: <Icon name="ban" />
                    StripMark.Hidden => "?",
                    _ => null,
                };
                if (mark != null)
                {
                    int markSize = Math.Max(1, (int)MathF.Round(r.Height * 0.55f));
                    float markBase = r.Top + (r.Height + font.GetAscent(markSize) - font.GetDescent(markSize)) / 2f;
                    DrawString(font, new Vector2(r.Left, markBase), mark, HorizontalAlignment.Center, r.Width, markSize, ChatLines.Rgba(UiTokens.LocalText, c.Cell.Look.Alpha));
                }
                if (c.Working)
                {
                    // a track along the cell's bottom and a third of it running back and forth across it
                    float h = Math.Max(2f, MathF.Round(UiTokens.StripWorkingBar * k)), inset = Math.Max(1f, MathF.Round(2f * k));
                    var track = new Rect2(r.Left + inset, r.Bottom - inset - h, Math.Max(0f, r.Width - 2 * inset), h);
                    DrawRect(track, ChatLines.Rgba(UiTokens.StripWorkingTrack));
                    float run = track.Size.X / 3f, phase = (float)(seconds / UiTokens.StripWorkingSeconds % 2.0);
                    float at = (phase <= 1f ? phase : 2f - phase) * (track.Size.X - run);
                    DrawRect(new Rect2(track.Position.X + at, track.Position.Y, run, h), ChatLines.Rgba(UiTokens.StripWorkingFill));
                }
            }
        }
    }
}
