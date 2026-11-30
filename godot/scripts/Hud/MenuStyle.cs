using Godot;
using Anomaly.Client.Hud.Maptext;
using Anomaly.Client.Hud.Tgui;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Maptext;

namespace Anomaly.Client.Hud;

/// <summary>
/// The Esc menu's look (D282), which Settings, the bug report and the changelog share (the owner, 2026-10-28): tg's Pixellari for
/// titles, tabs and buttons, Grand9K Pixel for text, the dark blue panel with the menu's gold hover. Each font falls back to the
/// default one, so icons (Font Awesome is its fallback) and symbols such as the close button's still draw.
/// </summary>
internal static class MenuStyle
{
    public static readonly Color Text = new(0.85f, 0.85f, 0.85f);
    public static readonly Color Accent = new(1f, 0.85f, 0.4f);
    public static readonly Color Dim = new(0.65f, 0.65f, 0.65f);
    public static readonly Color Disabled = new(0.4f, 0.4f, 0.4f);
    public static readonly Color TitleBar = new(0.11f, 0.13f, 0.18f);
    public static readonly Color Heading = new(0.75f, 0.9f, 1f);
    public static readonly Color FrameFill = new(1, 1, 1, 0.04f);
    public static readonly Color FrameBorder = new(1, 1, 1, 0.18f);

    /// <summary>The faint frame around a group of rows in Settings.</summary>
    public static StyleBoxFlat Frame()
    {
        var box = new StyleBoxFlat { BgColor = FrameFill, BorderColor = FrameBorder, ContentMarginLeft = 8, ContentMarginTop = 6, ContentMarginRight = 8, ContentMarginBottom = 8 };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(4);
        return box;
    }

    private static Font _title, _text;
    private static readonly System.Collections.Generic.Dictionary<UiTheme, Theme> Themes = new();

    public static Font TitleFont => _title ??= WithFallback(MaptextRenderer.Shared.Fonts.Get(MaptextFont.Pixellari, false, false));

    public static Font TextFont => _text ??= WithFallback(MaptextRenderer.Shared.Fonts.Get(MaptextFont.Grand9K, false, false));

    /// <summary>The Godot theme of a window in this look: set it on the window's root.</summary>
    public static Theme Theme => ThemeFor(UiTheme.Classic);

    /// <summary>DV740: <see cref="Theme"/> in an interface theme's colours (its text, accent, dim text and control colour; Classic: this look's own).</summary>
    public static Theme ThemeFor(UiTheme theme)
    {
        if (!Themes.TryGetValue(theme, out Theme made))
            Themes[theme] = made = BuildTheme(ColorsOf(theme));
        return made;
    }

    /// <summary>DV740: the colours a window in this look is drawn in: this look's own, or an interface theme's.</summary>
    internal readonly record struct Look(Color Text, Color Accent, Color Dim, Color Disabled, Color Bar, Color Rim);

    internal static Look ColorsOf(UiTheme theme) => UiPresentationPalette.For(theme) is { } p
        ? new Look(p.Text, p.Accent, p.Disabled, p.Disabled.Darkened(0.35f), p.Control, p.Disabled with { A = 0.6f })
        : new Look(Text, Accent, Dim, Disabled, TitleBar, new Color(0.35f, 0.4f, 0.5f));

    /// <summary>The tgui window palette in this look (a window drawn by TguiHost, the changelog).</summary>
    public static readonly TguiTheme.Palette Palette = new(new Color(0.07f, 0.08f, 0.11f), new Color(0.07f, 0.08f, 0.11f), TitleBar, Accent,
        new Color(0, 0, 0, 0.25f), Accent, Text, Dim, new Color(0.04f, 0.04f, 0.05f), new Color(0.35f, 0.4f, 0.5f), new Color(1, 1, 1, 0.1f),
        new Color(0.16f, 0.19f, 0.26f), new Color(1, 1, 1, 0.5f));

    /// <summary>
    /// DV740: <see cref="Palette"/> in an interface theme's colours (its panel, title bar, accent, text and dim text over this look's inputs and
    /// rules); Classic: <see cref="Palette"/>.
    /// </summary>
    public static TguiTheme.Palette PaletteFor(UiTheme theme)
    {
        if (UiPresentationPalette.For(theme) is not { } p)
            return Palette;
        Look look = ColorsOf(theme);
        return Palette with
        {
            WindowBg = p.Surface, WindowBgEnd = p.Surface, TitleBarBg = look.Bar, TitleText = look.Accent, SectionRule = look.Accent,
            Text = look.Text, Label = look.Dim, InputBorder = look.Rim, ButtonDefault = look.Bar,
        };
    }

    /// <summary>A <see cref="WindowChrome.TitleBar"/> in this look: the menu's title font and colours; DV740: its bar in an interface theme's control colour.</summary>
    public static Control Restyle(Control bar, UiTheme theme = UiTheme.Classic)
    {
        Look look = ColorsOf(theme);
        bar.AddThemeStyleboxOverride("panel", TguiRender.Flat(look.Bar, 0));
        foreach (Node node in bar.FindChildren("*", "Label", true, false))
        {
            var label = (Label)node;
            label.AddThemeFontOverride("font", TitleFont);
            label.AddThemeFontSizeOverride("font_size", 20);
            label.AddThemeColorOverride("font_color", look.Accent);
        }
        return bar;
    }

    /// <summary>
    /// The owner (2026-10-28): a button looks like one, apart from the text around it: a framed box, gold framed under the pointer,
    /// darker pressed, faint when off.
    /// </summary>
    public static void StyleButton(Button button, UiTheme theme = UiTheme.Classic)
    {
        foreach ((string state, StyleBox box) in ButtonBoxes(ColorsOf(theme)))
            button.AddThemeStyleboxOverride(state, box);
    }

    private static (string, StyleBox)[] ButtonBoxes(Look look)
    {
        StyleBoxFlat Box(Color bg, Color border)
        {
            var box = new StyleBoxFlat { BgColor = bg, BorderColor = border, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 3, ContentMarginBottom = 3 };
            box.SetBorderWidthAll(1);
            box.SetCornerRadiusAll(3);
            return box;
        }
        return new (string, StyleBox)[]
        {
            ("normal", Box(new Color(1, 1, 1, 0.06f), look.Rim)),
            ("hover", Box(look.Accent with { A = 0.12f }, look.Accent)),
            ("pressed", Box(new Color(0, 0, 0, 0.3f), look.Accent)),
            ("disabled", Box(new Color(1, 1, 1, 0.02f), new Color(0.22f, 0.24f, 0.28f))),
            ("focus", new StyleBoxEmpty()),
        };
    }

    private static Font WithFallback(Font face) => new FontVariation { BaseFont = face, Fallbacks = new Godot.Collections.Array<Font> { ThemeDB.FallbackFont } };

    private static Theme BuildTheme(Look look)
    {
        var theme = new Theme { DefaultFont = TextFont, DefaultFontSize = 16 };
        theme.SetColor("font_color", "Label", look.Text);
        foreach (string type in new[] { "Button", "TabContainer", "TabBar" })
        {
            theme.SetFont("font", type, TitleFont);
            theme.SetFontSize("font_size", type, 19);
        }
        theme.SetColor("font_color", "Button", look.Text);
        theme.SetColor("font_hover_color", "Button", look.Accent);
        theme.SetColor("font_pressed_color", "Button", Colors.White);
        theme.SetColor("font_disabled_color", "Button", look.Disabled);
        foreach ((string state, StyleBox box) in ButtonBoxes(look))
            theme.SetStylebox(state, "Button", box);
        foreach (string type in new[] { "TabContainer", "TabBar" })
        {
            theme.SetColor("font_selected_color", type, look.Accent);
            theme.SetColor("font_unselected_color", type, look.Dim);
            theme.SetColor("font_hovered_color", type, look.Text);
            var selected = new StyleBoxFlat { BgColor = look.Bar, BorderColor = look.Accent, BorderWidthBottom = 2, ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4 };
            var idle = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4 };
            theme.SetStylebox("tab_selected", type, selected);
            theme.SetStylebox("tab_unselected", type, idle);
            theme.SetStylebox("tab_hovered", type, idle);
        }
        theme.SetStylebox("panel", "TabContainer", new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.2f), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 6, ContentMarginBottom = 6 });
        return theme;
    }
}
