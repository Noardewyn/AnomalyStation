using Godot;
using Anomaly.Client.Hud.Tgui;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Client.Hud;

/// <summary>
/// M4a P7 (D125, interaction.md 6.3): the radial menu around the crosshair, drawn from <see cref="RadialModel"/>: tg's context entries for the target with the held
/// item, then the fixed ones. The mouse is captured, so the model's aiming vector (the movement since it opened) picks the entry.
/// <para>
/// ui-overhaul.md 18: one ring of sectors, clockwise from the top in the entries' order, each with its icon (a Font Awesome glyph, a pile item or an item's action its
/// own picture); the aimed sector lifts outward and fills with the accent. tg's clicks have a teal rim, Cancel one of the danger colour. A disc in the middle shows the
/// target's name, or the aimed entry's label and chord, with a pointer on its edge toward the aim; every entry's label and chord stand in a box outside the ring, tied
/// to its sector by a thin line (<see cref="RadialWheel.Place"/>). The colours follow the interface theme (<see cref="WheelColors"/>).
/// </para>
/// <para>
/// Protocol version 15 (M4c slice 4, DV40): tg's own radial menus (<c>show_radial_menu</c>: the suit storage unit, the toolbox) are drawn here too, at the crosshair
/// instead of around the anchor: each slice is tg's picture (<c>icons/hud/radial.dmi</c>'s slice, hovered its <c>_focus</c> state) with the choice's image over it, laid
/// out clockwise from the top as tg lays them out, the centre button in the middle; the hovered slice's name shows under the ring (tg's screentip of the hovered
/// slice), and each slice carries its number key.
/// </para>
/// </summary>
public partial class Radial : Control
{
    private RadialModel _model;
    private ReplicaWorld _replica;
    private IAppearanceTextures _textures;
    private float[] _lift = System.Array.Empty<float>(); // each sector's lift, 0 to 1 (RadialWheel.Ease)
    private ulong _drawnAt;
    private readonly StyleBoxFlat _box = new();
    private FontVariation _bold;
    private static readonly Dictionary<UiTheme, Palette> Palettes = new();

    /// <summary>The player's bindings, so a click entry shows the key that does it (<see cref="RadialWheel.ChordOf(in RadialEntry, KeyBindings)"/>); null: tg's words.</summary>
    public Func<KeyBindings> BindingsOf { get; set; }

    /// <summary>The target's name, shown in the centre disc.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>The HUD scale (the options' UI scale): tg's own radial menus' size (<see cref="DrawServer"/>).</summary>
    public float UiScale { get; set; } = 1f;

    /// <summary>ui-overhaul.md 18: the client's wheel's own size (PlayOptions.RadialScale), not the UI scale.</summary>
    public float WheelSize { get; set; } = 1f;

    /// <summary>The owner (2026-10-30): how opaque the backgrounds and buttons are (PlayOptions.RadialOpacity); text and icons stay solid.</summary>
    public float Opacity { get; set; } = 1f;

    /// <summary>
    /// DV694: where the client's own wheel is centred (the inventory's right-click wheel: opened at the pointer); null: the screen's centre, the
    /// crosshair. Set to where it opens; read back moved in from the screen's edges so the ring and its entries' labels, as wide as they are now,
    /// stay on it (<see cref="RadialWheel.Fit"/>), the place it is drawn and aimed from.
    /// </summary>
    public Vector2? Centre
    {
        get
        {
            if (_openedAt == null)
                return null;
            WheelFit fit = Layout();
            return new Vector2(fit.X, fit.Y);
        }
        set => _openedAt = value;
    }

    private Vector2? _openedAt;

    // The layout follows the entries, screen and size option, and the pointer or docked view it opened on.
    private (IReadOnlyList<RadialEntry> Entries, Vector2 Screen, float Size, Vector2? OpenedAt, Vector2? ViewMiddle) _fitFor;
    private WheelFit _fit;

    // ui-overhaul.md 18: the wheel at the largest size not above the option's at which every label box fits (RadialWheel.Fit), made again only
    // when what it depends on changes
    private WheelFit Layout()
    {
        Vector2 screen = GetViewportRect().Size;
        IReadOnlyList<RadialEntry> entries = _model?.Entries ?? (IReadOnlyList<RadialEntry>)System.Array.Empty<RadialEntry>();
        Vector2? viewMiddle = _openedAt == null ? HudLayer.ViewMiddle : null;
        var key = (entries, screen, WheelSize, _openedAt, viewMiddle);
        if (_fit.Labels != null && ReferenceEquals(_fitFor.Entries, entries) && _fitFor.Screen == screen && _fitFor.Size == WheelSize && _fitFor.OpenedAt == _openedAt && _fitFor.ViewMiddle == viewMiddle)
            return _fit;
        _fitFor = key;
        _fit = RadialWheel.Fit(WheelSizes.For(screen.X, screen.Y, WheelSize), screen.X, screen.Y, _openedAt is Vector2 at ? (at.X, at.Y) : null, s => BoxWidths(s).Boxes,
            viewMiddle is Vector2 middle ? (middle.X, middle.Y) : null);
        return _fit;
    }

    // Each entry's label box width (its label, its chord and the padding) and its label's own width, at the sizes `s`.
    private (float[] Boxes, float[] Labels) BoxWidths(WheelSizes s)
    {
        Font font = ThemeDB.FallbackFont;
        int labelSize = Mathf.RoundToInt(s.LabelFont), chordSize = Mathf.RoundToInt(s.ChordFont);
        IReadOnlyList<RadialEntry> entries = _model?.Entries ?? (IReadOnlyList<RadialEntry>)System.Array.Empty<RadialEntry>();
        var boxes = new float[entries.Count];
        var labels = new float[entries.Count];
        for (int i = 0; i < entries.Count; i++)
        {
            string chord = RadialWheel.ChordOf(entries[i], BindingsOf?.Invoke());
            labels[i] = font.GetStringSize(entries[i].Label ?? string.Empty, HorizontalAlignment.Left, -1, labelSize).X;
            float chordWidth = chord.Length > 0 ? font.GetStringSize(chord, HorizontalAlignment.Left, -1, chordSize).X + s.ChordGap : 0f;
            boxes[i] = labels[i] + chordWidth + 2f * s.PadX;
        }
        return (boxes, labels);
    }

    public void Bind(RadialModel model, ReplicaWorld replica = null, IAppearanceTextures textures = null)
    {
        _model = model;
        _replica = replica;
        _textures = textures;
        Name = "Radial";
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest; // tg's pixel art
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _EnterTree() => InterfaceThemes.Changed += QueueRedraw;

    public override void _ExitTree() => InterfaceThemes.Changed -= QueueRedraw;

    /// <summary>Redraws while open (the aiming vector changes every mouse move, and the aimed sector's lift eases over the frames).</summary>
    public void Refresh()
    {
        bool open = _model != null && _model.Phase == RadialPhase.Open;
        if (open || Visible)
            QueueRedraw();
        if (!open)
            _lift = System.Array.Empty<float>();
        Visible = open;
    }

    // The wheel's colours as Godot colours, one set per theme.
    private sealed record Palette(Color Background, Color Border, Color Control, Color Text, Color Dim, Color Accent, Color Ink, Color Danger, Color Teal);

    private static Palette PaletteOf(UiTheme theme)
    {
        if (!Palettes.TryGetValue(theme, out Palette palette))
        {
            WheelColors c = WheelColors.Of(theme);
            Palettes[theme] = palette = new(new(c.Background), new(c.Border), new(c.Control), new(c.Text), new(c.Dim), new(c.Accent), new(c.Ink), new(c.Danger),
                new(WheelColors.Teal));
        }
        return palette;
    }

    public override void _Draw()
    {
        if (_model == null || _model.Phase != RadialPhase.Open)
            return;
        if (_model.ServerMenu != 0)
        {
            DrawServer();
            return;
        }
        WheelFit fit = Layout(); // ui-overhaul.md 18: the size, centre and label boxes that fit the screen
        Vector2 c = new(fit.X, fit.Y);
        WheelSizes s = fit.Sizes;
        Palette t = PaletteOf(InterfaceThemes.Current);
        Font font = ThemeDB.FallbackFont;
        _bold ??= new FontVariation { BaseFont = font, VariationEmbolden = 0.4f };
        IReadOnlyList<RadialEntry> entries = _model.Entries;
        int n = entries.Count;
        int hi = _model.Highlight;
        float line = Mathf.Max(1f, s.Scale);
        float op = Mathf.Clamp(Opacity, 0f, 1f);

        ulong nowMs = Time.GetTicksMsec();
        if (_lift.Length != n)
            _lift = new float[n];
        RadialWheel.Ease(_lift, hi, _drawnAt == 0 ? 0.0 : (nowMs - _drawnAt) / 1000.0);
        _drawnAt = nowMs;
        double seconds = nowMs / 1000.0;

        // a shade behind the ring, fading out past the labels
        DrawCircle(c, s.Inner, new Color(0f, 0f, 0f, 0.5f * op));
        FillAnnulus(c, s.Inner, s.Outer + 190f * s.Scale, 0f, Mathf.Tau, new Color(0f, 0f, 0f, 0.5f * op), new Color(0f, 0f, 0f, 0f));

        // the sectors
        float span = (float)RadialWheel.Span(n);
        for (int i = 0; i < n; i++)
        {
            RadialEntry entry = entries[i];
            float mid = (float)RadialWheel.Mid(i, n), a0 = mid - span / 2f, a1 = mid + span / 2f, p = _lift[i];
            float r1 = s.Outer + s.Lift * p, gap = n == 1 ? 0f : s.Gap;
            float o0 = a0 + gap / 2f / r1, o1 = a1 - gap / 2f / r1, i0 = a0 + gap / 2f / s.Inner, i1 = a1 - gap / 2f / s.Inner;
            Vector2[] outline = Sector(c, s.Inner, r1, i0, i1, o0, o1);
            FillSector(c, s.Inner, r1, i0, i1, o0, o1, t.Background with { A = WheelColors.Fill(op) });
            if (p > 0f)
                FillSector(c, s.Inner, r1, i0, i1, o0, o1, t.Accent with { A = p });
            DrawPolyline(outline, p > 0.5f ? Colors.White : t.Border with { A = 0.95f * op }, line, true);
            Color? rim = entry.Kind == RadialKind.Hint ? t.Teal : entry.Kind == RadialKind.Cancel ? t.Danger : null;
            if (rim is Color rimColour && p < 0.5f)
            {
                float rr = r1 - 2.5f * s.Scale, inset = (gap / 2f + 2f * s.Scale) / r1;
                DrawArc(c, rr, a0 + inset, a1 - inset, Mathf.Max(4, Mathf.CeilToInt(span * 24f / Mathf.Pi)), rimColour, 3f * s.Scale, true);
            }
            float rm = (s.Inner + r1) / 2f;
            float size = Mathf.Clamp(span * rm * 0.62f, 13f * s.Scale, 26f * s.Scale);
            Vector2 at = c + new Vector2(Mathf.Cos(mid), Mathf.Sin(mid)) * rm;
            Color ink = p > 0.5f ? t.Ink : t.Text;
            bool drawn = (entry.Kind == RadialKind.Item || entry.Kind == RadialKind.Extra && !entry.Icon.IsNone) // an item's action: its button's picture
                && DrawPicture(entry.Icon, at, size * 1.4f / 32f, seconds);
            if (!drawn && FontAwesomeFont.Glyph(entry.IconName ?? "hand-pointer") is string glyph)
                Centred(font, glyph, at, Mathf.RoundToInt(size), ink);
        }

        // the labels outside the ring
        int labelSize = Mathf.RoundToInt(s.LabelFont), chordSize = Mathf.RoundToInt(s.ChordFont);
        float[] labelWidths = BoxWidths(s).Labels;
        WheelLabel[] labels = fit.Labels;
        _box.SetBorderWidthAll(Mathf.Max(1, Mathf.RoundToInt(s.Scale)));
        _box.SetCornerRadiusAll(Mathf.Max(1, Mathf.RoundToInt(3f * s.Scale)));
        foreach (WheelLabel l in labels)
        {
            RadialEntry entry = entries[l.Index];
            bool lit = l.Index == hi;
            float mid = (float)RadialWheel.Mid(l.Index, n);
            if (l.Side != 0)
            {
                Vector2 from = c + new Vector2(Mathf.Cos(mid), Mathf.Sin(mid)) * (s.Outer + s.Lift * _lift[l.Index] + 2f * s.Scale);
                (float ax, float ay) = l.Attach;
                DrawLine(from, new Vector2(ax, ay), lit ? t.Accent : t.Dim with { A = 0.55f }, line, true);
            }
            _box.BgColor = lit ? t.Accent : t.Background with { A = 0.82f * op };
            _box.BorderColor = lit ? Colors.White : t.Border with { A = 0.9f * op };
            DrawStyleBox(_box, new Rect2(l.Left, l.Top, l.Width, l.Height));
            string chord = RadialWheel.ChordOf(entry, BindingsOf?.Invoke());
            Color labelInk = lit ? t.Ink : t.Text, chordInk = lit ? t.Ink with { A = 0.75f } : t.Dim;
            if (!l.Wrapped)
            {
                float textY = l.Top + l.Height / 2f + s.Scale;
                Baseline(font, entry.Label ?? string.Empty, new Vector2(l.Left + s.PadX, textY), labelSize, labelInk);
                if (chord.Length > 0)
                    Baseline(font, chord, new Vector2(l.Left + s.PadX + labelWidths[l.Index] + s.ChordGap, textY + 0.5f * s.Scale), chordSize, chordInk);
                continue;
            }
            // ui-overhaul.md 18: a box the screen left too little width for: its label on two lines, the chord after it (cut only past two lines)
            float room = Mathf.Max(1f, l.Width - 2f * s.PadX), chordWidth = chord.Length > 0 ? font.GetStringSize(chord, HorizontalAlignment.Left, -1, chordSize).X : 0f;
            (List<string> wrapped, bool chordAlone) = RadialWheel.WrapLabel(entry.Label, chord, room, text => font.GetStringSize(text, HorizontalAlignment.Left, -1, labelSize).X, chordWidth, s.ChordGap);
            float y0 = l.Top + l.Height / 2f - s.LineStep / 2f + s.Scale;
            for (int k = 0; k < wrapped.Count; k++)
                Baseline(font, wrapped[k], new Vector2(l.Left + s.PadX, y0 + k * s.LineStep), labelSize, labelInk);
            if (chord.Length > 0)
            {
                float x = chordAlone ? l.Left + s.PadX : l.Left + s.PadX + font.GetStringSize(wrapped[^1], HorizontalAlignment.Left, -1, labelSize).X + s.ChordGap;
                Baseline(font, RadialWheel.Ellipsized(chord, l.Right - s.PadX - x, text => font.GetStringSize(text, HorizontalAlignment.Left, -1, chordSize).X),
                    new Vector2(x, y0 + s.LineStep + 0.5f * s.Scale), chordSize, chordInk);
            }
        }

        // the centre: the target until an entry is aimed, then the entry and its click; a pointer on its edge toward the aim
        DrawCircle(c, s.Disc, t.Background with { A = WheelColors.Fill(op) }); // as see-through as a resting sector; its words stay solid
        DrawArc(c, s.Disc, 0f, Mathf.Tau, 64, t.Border with { A = 0.95f * op }, line, true);
        (double aimX, double aimY) = _model.Aim;
        if (aimX * aimX + aimY * aimY >= RadialModel.DeadZone * RadialModel.DeadZone)
        {
            var u = new Vector2((float)aimX, (float)aimY).Normalized();
            var v = new Vector2(-u.Y, u.X) * 7f * s.Scale;
            Vector2 tip = c + u * (s.Inner - 1f * s.Scale), heel = c + u * (s.Disc - 5f * s.Scale);
            DrawColoredPolygon(new[] { tip, heel + v, heel - v }, t.Accent);
        }
        float inner = 2f * s.Disc;
        if (hi < 0 || hi >= n)
        {
            int titleSize = Mathf.RoundToInt(s.TitleFont), hintSize = Mathf.RoundToInt(s.HintFont);
            List<string> lines = RadialWheel.Wrap(Title, inner - 26f * s.Scale, text => _bold.GetStringSize(text, HorizontalAlignment.Left, -1, titleSize).X);
            for (int k = 0; k < lines.Count; k++)
                Centred(_bold, lines[k], c + new Vector2(0f, (-8f + (k - (lines.Count - 1) / 2f) * 18f) * s.Scale), titleSize, t.Text);
            Centred(font, "release to cancel", c + new Vector2(0f, (8f + lines.Count * 9f + 6f) * s.Scale), hintSize, t.Dim);
        }
        else
        {
            RadialEntry entry = entries[hi];
            int nameSize = Mathf.RoundToInt(s.NameFont), aimedSize = Mathf.RoundToInt(s.AimedFont), chipSize = Mathf.RoundToInt(s.HintFont);
            // cut by whole characters (an emoji in a name is never split)
            string name = RadialWheel.Ellipsized((Title ?? string.Empty).ToUpperInvariant(), inner - 30f * s.Scale,
                text => _bold.GetStringSize(text, HorizontalAlignment.Left, -1, nameSize).X);
            Centred(_bold, name, c + new Vector2(0f, -30f * s.Scale), nameSize, t.Dim);
            List<string> lines = RadialWheel.Wrap(entry.Label, inner - 22f * s.Scale, text => _bold.GetStringSize(text, HorizontalAlignment.Left, -1, aimedSize).X);
            for (int k = 0; k < lines.Count; k++)
                Centred(_bold, lines[k], c + new Vector2(0f, (-2f + (k - (lines.Count - 1) / 2f) * 19f) * s.Scale), aimedSize, t.Text);
            string chord = RadialWheel.ChordOf(entry, BindingsOf?.Invoke());
            if (chord.Length > 0)
            {
                bool tg = entry.Kind == RadialKind.Hint;
                float w = _bold.GetStringSize(chord, HorizontalAlignment.Left, -1, chipSize).X + 14f * s.Scale;
                float y = c.Y + (24f + (lines.Count - 1) * 9f) * s.Scale;
                _box.BgColor = tg ? t.Teal with { A = 0.18f } : t.Control;
                _box.BorderColor = tg ? t.Teal : t.Border;
                DrawStyleBox(_box, new Rect2(c.X - w / 2f, y - 9f * s.Scale, w, 18f * s.Scale));
                Centred(_bold, chord, new Vector2(c.X, y), chipSize, t.Text);
            }
        }
    }

    // The outline of an annular sector: the outer arc from o0 to o1, the inner arc back from i1 to i0, closed.
    private static Vector2[] Sector(Vector2 c, float r0, float r1, float i0, float i1, float o0, float o1)
    {
        int steps = Mathf.Max(2, Mathf.CeilToInt((o1 - o0) / (Mathf.Pi / 32f)));
        var points = new Vector2[2 * (steps + 1) + 1];
        for (int k = 0; k <= steps; k++)
        {
            float a = o0 + (o1 - o0) * k / steps, b = i1 - (i1 - i0) * k / steps;
            points[k] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r1;
            points[steps + 1 + k] = c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r0;
        }
        points[^1] = points[0];
        return points;
    }

    // An annular sector filled as quads (a single polygon of a whole ring would touch itself), its inner and outer arcs each with their own ends.
    private void FillSector(Vector2 c, float r0, float r1, float i0, float i1, float o0, float o1, Color colour)
    {
        int steps = Mathf.Max(2, Mathf.CeilToInt((o1 - o0) / (Mathf.Pi / 32f)));
        var quad = new Vector2[4];
        for (int k = 0; k < steps; k++)
        {
            float a = o0 + (o1 - o0) * k / steps, b = o0 + (o1 - o0) * (k + 1) / steps;
            float ia = i0 + (i1 - i0) * k / steps, ib = i0 + (i1 - i0) * (k + 1) / steps;
            quad[0] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r1;
            quad[1] = c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r1;
            quad[2] = c + new Vector2(Mathf.Cos(ib), Mathf.Sin(ib)) * r0;
            quad[3] = c + new Vector2(Mathf.Cos(ia), Mathf.Sin(ia)) * r0;
            DrawColoredPolygon(quad, colour);
        }
    }

    // A ring from r0 to r1 shaded from one colour at its inner edge to another at its outer edge.
    private void FillAnnulus(Vector2 c, float r0, float r1, float a0, float a1, Color inner, Color outer)
    {
        const int steps = 96;
        var quad = new Vector2[4];
        var colours = new[] { outer, outer, inner, inner };
        for (int k = 0; k < steps; k++)
        {
            float a = a0 + (a1 - a0) * k / steps, b = a0 + (a1 - a0) * (k + 1) / steps;
            quad[0] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r1;
            quad[1] = c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r1;
            quad[2] = c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r0;
            quad[3] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r0;
            DrawPolygon(quad, colours);
        }
    }

    // Text centred on a point, both ways.
    private void Centred(Font font, string text, Vector2 at, int size, Color colour)
    {
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        DrawString(font, new Vector2(at.X - width / 2f, at.Y + (font.GetAscent(size) - font.GetDescent(size)) / 2f), text, HorizontalAlignment.Left, -1, size, colour);
    }

    // Text from a point at its left, centred on the point's height.
    private void Baseline(Font font, string text, Vector2 at, int size, Color colour)
        => DrawString(font, new Vector2(at.X, at.Y + (font.GetAscent(size) - font.GetDescent(size)) / 2f), text, HorizontalAlignment.Left, -1, size, colour);

    // Version 15: tg's radial, its own pictures at twice tg's pixels (times the HUD scale) on a ring around the crosshair.
    private void DrawServer()
    {
        Vector2 centre = HudLayer.ViewCentre(GetViewport()); // DV786
        Font font = ThemeDB.FallbackFont;
        float scale = 2f * Mathf.Max(0.5f, UiScale);
        IReadOnlyList<RadialEntry> entries = _model.Entries;
        // tg's ring: radius 32 pixels for 8 slices of 32; a page of more slices keeps them apart.
        float radius = Mathf.Max(32f, 4.5f * entries.Count) * scale;
        double seconds = Time.GetTicksMsec() / 1000.0;
        bool centreLit = _model.Highlight < 0;
        if (_model.ServerCloseButton)
            DrawPicture(centreLit ? _model.ServerCenterFocus : _model.ServerCenter, centre, scale, seconds);
        else
            DrawCircle(centre, 6f * scale, new Color(0f, 0f, 0f, 0.35f));
        for (int i = 0; i < entries.Count; i++)
        {
            RadialEntry entry = entries[i];
            (double px, double py) = RadialModel.PositionOf(i, entries.Count, radius);
            Vector2 at = centre + new Vector2((float)px, (float)py);
            bool lit = i == _model.Highlight;
            if (!DrawPicture(lit ? entry.BackgroundFocus : entry.Background, at, scale, seconds, Opacity))
                DrawCircle(at, 14f * scale, lit ? new Color(0.95f, 0.85f, 0.3f, 0.8f * Opacity) : new Color(0.1f, 0.15f, 0.25f, 0.8f * Opacity));
            DrawPicture(entry.Icon, at, scale, seconds);
            if (i < 9)
                DrawString(font, at + new Vector2(10f * scale, 15f * scale), (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), HorizontalAlignment.Left, -1, 13, new Color(1f, 1f, 1f, 0.8f));
        }
        string label = _model.Highlight >= 0 && _model.Highlight < entries.Count ? entries[_model.Highlight].Label : (_model.ServerCloseButton ? "Close Menu" : string.Empty);
        if (_model.ServerPage.Length > 0)
            label = (label.Length > 0 ? label + "   " : string.Empty) + "(" + _model.ServerPage + ")";
        if (label.Length > 0)
        {
            var at = centre + new Vector2(-200f, radius + 24f * scale);
            DrawString(font, at + new Vector2(1f, 1f), label, HorizontalAlignment.Center, 400, 18, new Color(0f, 0f, 0f, 0.8f));
            DrawString(font, at, label, HorizontalAlignment.Center, 400, 18, new Color(1f, 0.95f, 0.7f));
        }
    }

    // A table appearance composed (tg's own sprite), its icon square centred at the point; false when it cannot be drawn (yet).
    private bool DrawPicture(TableRef appearance, Vector2 at, float scale, double seconds, float alpha = 1f)
    {
        if (appearance.IsNone || _replica == null || _textures == null || !_textures.TryCompose(_replica, appearance, 2, seconds, out ComposedAppearance composed) || composed.Texture == null)
            return false;
        float left = at.X - 16f * scale - composed.OriginX * scale;
        float bottom = at.Y + 16f * scale + composed.OriginY * scale;
        var rect = new Rect2(left, bottom - composed.PixelHeight * scale, composed.PixelWidth * scale, composed.PixelHeight * scale);
        DrawTextureRect(composed.Texture, rect, false, new Color(1f, 1f, 1f, alpha));
        return true;
    }
}
