using Godot;
using Anomaly.Client.Hud.Tgui;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud;

/// <summary>
/// chat.md 7.2: the chat's recent lines while the say bar is open and the chat window is closed: the window's log alone, in the round's chat
/// window's place and size (<see cref="ChatPlace.Mini"/>), at its log's font and size and its backing at the chat opacity, without its title bar,
/// tabs, buttons, scroll bar or input. As many whole messages as fit, newest at the bottom (<see cref="ChatPlace.FirstFitting"/>); they do not fade.
/// It takes no input.
/// </summary>
public sealed partial class MiniChat : Control
{
    private const float Inset = 4f; // the window's log box inside its frame (ChatWindow's column)

    private Panel _frame, _logBox;
    private StyleBoxFlat _frameBg, _logBg;
    private Control _clip;
    private RichTextLabel _text;
    private bool _outlined;
    private readonly List<(ChatEntry Entry, string Plain, int Times, ChatHighlight Highlight)> _drawn = new();
    private bool _drawnSinceShown; // false while hidden: the next Show draws afresh, an empty page too
    private readonly List<int> _paragraphs = new(); // the paragraph each drawn message starts at
    private readonly List<float> _tops = new();

    public override void _EnterTree() => InterfaceThemes.Changed += ApplyTheme;

    public override void _ExitTree() => InterfaceThemes.Changed -= ApplyTheme;

    public override void _Ready()
    {
        Name = "MiniChat";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // the chat window's frame and log box, in its theme's colours
        _frameBg = TguiRender.Flat(TguiTheme.WindowBg, 0);
        _frameBg.SetBorderWidthAll(1);
        _frameBg.BorderColor = new Color(0, 0, 0, 0.6f);
        _frameBg.ShadowColor = new Color(0, 0, 0, 0.45f);
        _frameBg.ShadowSize = 6;
        _frame = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        _frame.AddThemeStyleboxOverride("panel", _frameBg);
        AddChild(_frame);
        _logBox = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        _logBox.AddThemeStyleboxOverride("panel", _logBg = TguiRender.Flat(TguiTheme.SectionBg, 0));
        _logBox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _logBox.OffsetLeft = _logBox.OffsetTop = Inset;
        _logBox.OffsetRight = _logBox.OffsetBottom = -Inset;
        _frame.AddChild(_logBox);
        _clip = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        _logBox.AddChild(_clip);
        _text = new RichTextLabel { FitContent = true, ScrollActive = false, BbcodeEnabled = false, MouseFilter = MouseFilterEnum.Ignore };
        ChatText.Style(_text, ChatWindow.LogFontSize);
        _text.AddThemeColorOverride("font_outline_color", ChatLines.Rgba(UiTokens.TextOutline));
        _text.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginLeft = 2, ContentMarginRight = 6 });
        _clip.AddChild(_text);
        ApplyTheme();
        Visible = false;
    }

    private void ApplyTheme()
    {
        TguiTheme.Palette p = UiPresentationPalette.For(InterfaceThemes.Current) is { } theme ? TguiTheme.OfPresentation(theme) : TguiTheme.Nanotrasen;
        _frameBg.BgColor = p.WindowBg;
        _logBg.BgColor = p.SectionBg;
    }

    /// <summary>Hides the lines (the say bar closed or the chat window opened); they are drawn afresh when shown again.</summary>
    public void Close()
    {
        Visible = false;
        _drawnSinceShown = false;
        _text?.Clear();
        _drawn.Clear();
        _paragraphs.Clear();
    }

    /// <summary>
    /// Per frame while shown: the log's current page's newest messages at <paramref name="place"/> (screen pixels), at the chat window's scale
    /// <paramref name="scale"/>, its backing at <paramref name="opacity"/> (the chat opacity: the player is typing, so its whole strength).
    /// </summary>
    public void Show(ChatLog log, HudRect place, float scale, float opacity)
    {
        Visible = true;
        scale = Math.Max(0.5f, scale);
        _frame.Scale = new Vector2(scale, scale);
        _frame.Position = new Vector2(place.Left, place.Top);
        _frame.Size = new Vector2(place.Width, place.Height) / scale;
        _frame.SelfModulate = _logBox.SelfModulate = new Color(1, 1, 1, opacity);
        if (_outlined != ChatPlace.TextOutlined(opacity, 1f))
        {
            _outlined = !_outlined;
            _text.AddThemeConstantOverride("outline_size", _outlined ? UiTokens.ChatLogOutline : 0);
        }

        // the room for the text: the log box less the label's margins as the window places its label (4 at the top and left, 2 at the right and bottom)
        Vector2 box = _frame.Size - new Vector2(Inset, Inset) * 2;
        float width = Math.Max(1f, box.X - 6f), height = Math.Max(1f, box.Y - 6f);
        Redraw(log.Visible, (int)Math.Ceiling(height / ChatWindow.LogFontSize));

        _text.Size = new Vector2(width, 0);
        float content = _text.GetContentHeight();
        _tops.Clear();
        foreach (int paragraph in _paragraphs)
            _tops.Add(_text.GetParagraphOffset(paragraph));
        int first = ChatPlace.FirstFitting(_tops, content, height);
        float top = _tops.Count > 0 ? _tops[first] : 0f;
        float shown = Math.Min(height, content - top);
        // the clip holds the whole messages that fit, its bottom at the log's; the older ones above it are cut away
        _clip.Position = new Vector2(4f, 4f + height - shown);
        _clip.Size = new Vector2(width, shown);
        _text.Position = new Vector2(0, -top - Math.Max(0f, content - top - height));
    }

    // The newest messages that can fit (every message is at least a line of the font's size), drawn again only when they changed.
    private void Redraw(IReadOnlyList<ChatEntry> visible, int most)
    {
        int from = Math.Max(0, visible.Count - most);
        if (ChatPlace.MiniUpToDate(_drawnSinceShown, _drawn, visible, from))
            return;
        _drawnSinceShown = true;
        _text.Clear();
        _drawn.Clear();
        _paragraphs.Clear();
        int paragraphs = 0;
        for (int i = from; i < visible.Count; i++)
        {
            ChatEntry entry = visible[i];
            if (paragraphs > 0)
                _text.Newline();
            _paragraphs.Add(paragraphs);
            ChatWindow.AppendEntry(_text, entry);
            paragraphs = _text.GetParagraphCount();
            _drawn.Add((entry, entry.Plain, entry.Times, entry.Highlight));
        }
    }
}
