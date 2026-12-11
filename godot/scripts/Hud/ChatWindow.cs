using System.Linq;
using Godot;
using Anomaly.Client.Hud.Tgui;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Client.Hud;

/// <summary>
/// M9 slice C (D247, D259, chat.md 3): the big chat window, tg's chat panel (tgui-panel: its tabs with their unread counts, the log in tg's
/// dark chat colours with the "xN" badge of a repeated line, "Scroll to bottom" while scrolled up) drawn by the client over
/// <see cref="ChatLog"/>, with the action row (Say, Whisper, Shout, Radio, Me, Emotes, OOC) and the input row (<see cref="ChatInputModel"/>:
/// the channel button, the text, Send). Its title bar moves it, any edge or corner resizes it; it follows the windows' scale. The log's text
/// can be selected and copied; tg's links in it are clicked as in the feed.
/// In the round (ui-overhaul.md section 13, <see cref="Round"/>) it is see-through while the player is not typing (<see cref="ChatPlace.BackingAlpha"/>;
/// the log's text whole, outlined) and shows its action row and input row only while the player types (<see cref="ChatInputRows"/>).
/// </summary>
public sealed partial class ChatWindow : Control
{
    public static readonly Vector2 MinSize = new(ChatPlace.MinWidth, ChatPlace.MinHeight);
    private const float Edge = 6f;
    /// <summary>tg's chat font size (settings/atoms.ts), before the window's scale.</summary>
    public const int LogFontSize = 13;

    private static readonly string[] ActionChannels = { SayChannels.Say, ChatInputModel.Whisper, ChatInputModel.Shout, SayChannels.Radio, SayChannels.Me, EmotesButton, SayChannels.Ooc, MessageButton };
    private const string EmotesButton = "Emotes";
    private const string MessageButton = "Message"; // M9 slice E (D251): the PDA's messenger

    // M9 slice E: the Radio list (chat.md 3): Common and the worn headset's departments, by their tg radio prefixes (protocol 40)
    private IReadOnlyList<string> _radioPrefixes = Array.Empty<string>();
    private PopupMenu _radioMenu;

    private ChatLog _log;
    private ChatInputModel _input;
    private Panel _frame;
    private Control _bar, _logBox, _actionRow, _inputRow;
    private readonly ChatInputRows _rows = new();
    private bool _outlined;
    private Vector2? _pressAt; // where a left press in the window went down, for a click in it under Tab
    private string _hoveredLink, _pressedLink; // the tg link under the pointer, and the one a left press went down on

    /// <summary>The window is the round's (section 13): see-through at rest, its rows shown only while typing. False: the lobby's, unchanged.</summary>
    public bool Round
    {
        get => _rows.Round;
        set
        {
            _rows.Round = value;
            ApplyRows();
        }
    }

    /// <summary>Whether the pointer is free (cursor mode, Tab): a click in the window types, the pointer over it shows it whole. Set by the scene each frame.</summary>
    public bool CursorMode { get; set; }

    /// <summary>chat.md 7.1: how opaque the window's backgrounds are (PlayOptions.ChatOpacity, 0: none); the text stays solid.</summary>
    public float Opacity { get; set; } = 1f;
    private HBoxContainer _tabs;
    private RichTextLabel _text;
    private Button _scrollButton;
    private readonly Dictionary<string, Button> _actionButtons = new(StringComparer.Ordinal);
    private Button _channel;
    private Button _mic;

    /// <summary>The keys the input's placeholder and the mic button's tooltip name, from the player's bindings (<see cref="SettingsHints"/>).</summary>
    public void SetKeyHints(KeyBindings bindings)
    {
        _edit.PlaceholderText = SettingsHints.ChatPlaceholder(bindings);
        _mic.TooltipText = SettingsHints.Mic(bindings);
    }
    private InputTextEdit _edit;
    private float _scale = 1f;
    private Vector2? _position; // the top left's share of the screen: it keeps it when the game's window is resized
    private Vector2? _size; // at scale 1; null: DefaultShare's
    private int _generation = -1;
    private readonly List<int> _paragraphs = new(); // the paragraph each drawn visible line starts at
    private int _drawnParagraphs;
    private string _tabsKey;
    private bool _syncing;
    private bool _moving;
    private int _resizing; // the edges held: 1 left, 2 right, 4 top, 8 bottom

    /// <summary>The clock (seconds).</summary>
    public Func<double> Now { get; set; } = () => Time.GetTicksMsec() / 1000.0;

    /// <summary>The window was moved or resized: its top left as its share of the screen and its size at scale 1 (the scene keeps them in the options).</summary>
    public event Action<Vector2, Vector2> GeometryChanged;

    /// <summary>The Emotes button: tg's emote panel.</summary>
    public event Action EmotesRequested;

    /// <summary>M9 slice E (D251): the Message button: the carried PDA's messenger.</summary>
    public event Action MessengerRequested;

    /// <summary>M9 slice E: the radio prefixes of the worn headset's channels (the server's RadioChannels), listed under the Radio button.</summary>
    public void SetRadioPrefixes(IReadOnlyList<string> prefixes) => _radioPrefixes = prefixes ?? Array.Empty<string>();

    /// <summary>A tg link in the log was clicked: its href.</summary>
    public event Action<string> LinkClicked;

    /// <summary>The window was closed by its close button.</summary>
    public event Action CloseRequested;

    /// <summary>D309: the microphone button went down (true) or up (false): push to talk.</summary>
    public event Action<bool> MicHeld;

    public bool IsOpen => Visible;

    /// <summary>The input row has the keyboard: the game gets no keys.</summary>
    public bool Typing => Visible && _edit.HasFocus();

    // DV740: the chat's chrome, retinted when the interface theme changes; message colours keep their meaning
    private StyleBoxFlat _frameBg, _barBg, _field, _fieldFocus;
    private Label _title;
    private Button _close;

    // DV740: the window's frame, title bar, title, close button and input in the interface theme's colours; Classic is tgui's default theme, as
    // the chat was drawn before (its colours were read from tgui's default palette)
    private void ApplyTheme()
    {
        TguiTheme.Palette p = UiPresentationPalette.For(InterfaceThemes.Current) is { } theme ? TguiTheme.OfPresentation(theme) : TguiTheme.Nanotrasen;
        _frameBg.BgColor = p.WindowBg;
        _barBg.BgColor = p.TitleBarBg;
        _title.AddThemeColorOverride("font_color", p.TitleText);
        _close.AddThemeColorOverride("font_color", p.TitleText);
        _field.BgColor = _fieldFocus.BgColor = p.InputBg;
        _field.BorderColor = p.InputBorder.Darkened(0.35f);
        _fieldFocus.BorderColor = p.InputBorder;
        _edit.AddThemeColorOverride("font_color", p.Text);
    }

    public override void _EnterTree() => InterfaceThemes.Changed += ApplyTheme;

    public override void _ExitTree() => InterfaceThemes.Changed -= ApplyTheme;

    public override void _Ready()
    {
        Name = "ChatWindow";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _frame = new Panel { MouseFilter = MouseFilterEnum.Stop };
        StyleBoxFlat bg = _frameBg = TguiRender.Flat(TguiTheme.WindowBg, 0);
        bg.SetBorderWidthAll(1);
        bg.BorderColor = new Color(0, 0, 0, 0.6f);
        bg.ShadowColor = new Color(0, 0, 0, 0.45f);
        bg.ShadowSize = 6;
        _frame.AddThemeStyleboxOverride("panel", bg);
        _frame.GuiInput += OnFrameInput;
        AddChild(_frame);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 4);
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        column.OffsetLeft = column.OffsetTop = Edge - 2;
        column.OffsetRight = column.OffsetBottom = -(Edge - 2);
        _frame.AddChild(column);

        // tgui's title bar: the title and the close button; dragging it moves the window.
        var bar = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.Move, CustomMinimumSize = new Vector2(0, (float)TguiWindows.TitleBarHeight) };
        bar.AddThemeStyleboxOverride("panel", _barBg = TguiRender.Flat(TguiTheme.TitleBarBg, 0));
        bar.GuiInput += OnTitleInput;
        _bar = bar;
        var titleRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        Label title = _title = TguiRender.Text("  Chat", null, false, 14, null);
        title.AddThemeColorOverride("font_color", TguiTheme.TitleText);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.MouseFilter = MouseFilterEnum.Ignore;
        titleRow.AddChild(title);
        // tg's ChatPanel settings button: the current page's settings (ChatPageSettings) under the tabs
        var gear = new Button { Text = "⚙", FocusMode = FocusModeEnum.None, Flat = true, CustomMinimumSize = new Vector2(32, 0), TooltipText = "Chat settings" };
        gear.AddThemeColorOverride("font_color", TguiTheme.TitleText);
        gear.Pressed += () =>
        {
            _settings.Visible = !_settings.Visible;
            _settingsKey = null;
        };
        titleRow.AddChild(gear);
        var close = _close = new Button { Text = "✕", FocusMode = FocusModeEnum.None, Flat = true, CustomMinimumSize = new Vector2(32, 0), TooltipText = "Close" };
        close.AddThemeColorOverride("font_color", TguiTheme.TitleText);
        close.AddThemeColorOverride("font_hover_color", TguiTheme.Hex("#ff6060"));
        TguiRender.BareCloseButton(close);
        close.Pressed += () => CloseRequested?.Invoke();
        titleRow.AddChild(close);
        bar.AddChild(titleRow);
        column.AddChild(bar);

        // tg's ChatTabs
        _tabs = new HBoxContainer();
        _tabs.AddThemeConstantOverride("separation", 2);
        // DV782: the tabs scroll sideways in a window narrower than they are (the docked layout's panel), so they never push it wider
        _tabsRow = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _tabsRow.AddChild(_tabs);
        column.AddChild(_tabsRow);
        _settings = new VBoxContainer { Visible = false };
        column.AddChild(_settings);

        // tg's ChatPanel: the log, and "Scroll to bottom" while it is scrolled up
        var logBox = new Panel { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        logBox.AddThemeStyleboxOverride("panel", TguiRender.Flat(TguiTheme.SectionBg, 0));
        column.AddChild(logBox);
        _logBox = logBox;
        _text = new RichTextLabel
        {
            ScrollFollowing = true,
            SelectionEnabled = true,
            ContextMenuEnabled = true,
            // a click in the log never takes the keyboard from the input: the round's rows stay and nothing moves under the pointer mid-click
            FocusMode = FocusModeEnum.None,
            BbcodeEnabled = false,
        };
        _text.GetVScrollBar().FocusMode = FocusModeEnum.None;
        _text.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _text.OffsetLeft = _text.OffsetTop = 4;
        _text.OffsetRight = _text.OffsetBottom = -2;
        ChatText.Style(_text, LogFontSize);
        _text.AddThemeColorOverride("font_outline_color", ChatLines.Rgba(UiTokens.TextOutline));
        // a little room at the sides, so a boxed message's frame is never cut by the log's edge or its scroll bar
        _text.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginLeft = 2, ContentMarginRight = 6 });
        _text.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        _text.MetaHoverStarted += meta => _hoveredLink = meta.AsString();
        _text.MetaHoverEnded += _ => _hoveredLink = null;
        _text.GuiInput += OnLogInput;
        logBox.AddChild(_text);
        _scrollButton = MakeButton("↓ Scroll to bottom", false);
        _scrollButton.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        _scrollButton.GrowHorizontal = GrowDirection.Begin;
        _scrollButton.GrowVertical = GrowDirection.Begin;
        _scrollButton.OffsetRight = -24;
        _scrollButton.OffsetBottom = -12;
        _scrollButton.Pressed += ScrollToBottom;
        _scrollButton.Visible = false;
        logBox.AddChild(_scrollButton);

        // The action row: a click picks the channel and puts the caret in the input (chat.md 3).
        var actions = new HFlowContainer();
        actions.AddThemeConstantOverride("h_separation", 2);
        actions.AddThemeConstantOverride("v_separation", 2);
        foreach (string channel in ActionChannels)
        {
            Button button = MakeButton(channel == SayChannels.Radio ? channel + " ▾" : channel, false);
            string picked = channel;
            if (channel == SayChannels.Radio)
                button.Pressed += () => OpenRadioMenu(button);
            else
                button.Pressed += () => OnAction(picked);
            actions.AddChild(button);
            _actionButtons[channel] = button;
        }
        _radioMenu = new PopupMenu();
        _radioMenu.IdPressed += id =>
        {
            if (id == 0)
                OnAction(SayChannels.Radio); // Common: tg's ";" radio channel
            else if (id - 1 < _radioPrefixes.Count)
            {
                _input?.SetRadioPrefix(_radioPrefixes[(int)id - 1]);
                StartTyping();
                SyncInput();
            }
        };
        AddChild(_radioMenu);
        column.AddChild(actions);
        _actionRow = actions;

        // The input row: the channel button, the text, Send.
        var inputRow = new HBoxContainer();
        inputRow.AddThemeConstantOverride("separation", 4);
        _channel = MakeButton(SayChannels.Say, false);
        _channel.CustomMinimumSize = new Vector2(64, 0);
        _channel.ClipText = true;
        _channel.Pressed += () =>
        {
            _input?.IncrementChannel();
            StartTyping();
            SyncInput();
        };
        inputRow.AddChild(_channel);
        _edit = new InputTextEdit
        {
            Owner_ = this,
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            ScrollFitContentHeight = true,
            ContextMenuEnabled = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 24),
            PlaceholderText = SettingsHints.ChatPlaceholder(KeyBindings.Defaults()),
        };
        StyleBoxFlat field = _field = TguiRender.Flat(TguiTheme.InputBg, 2);
        field.SetBorderWidthAll(1);
        field.BorderColor = TguiTheme.InputBorder.Darkened(0.35f);
        field.ContentMarginLeft = field.ContentMarginRight = 4;
        StyleBoxFlat focus = _fieldFocus = (StyleBoxFlat)field.Duplicate();
        focus.BorderColor = TguiTheme.InputBorder;
        _edit.AddThemeStyleboxOverride("normal", field);
        _edit.AddThemeStyleboxOverride("focus", focus);
        _edit.AddThemeColorOverride("font_color", TguiTheme.Text);
        _edit.AddThemeFontSizeOverride("font_size", LogFontSize);
        ApplyTheme(); // DV740: the theme already chosen
        _edit.TextChanged += OnTextChanged;
        _edit.FocusEntered += () =>
        {
            _input?.Focus();
            _rows.Type(); // however the input got the keyboard (a click into it too), its rows show
            ApplyRows();
        };
        _edit.FocusExited += () =>
        {
            _input?.Blur();
            if (!_edit.IsVisibleInTree())
            {
                // the interface was hidden under it (a cinematic, the round starting): the line being typed may take the keyboard back (Update)
                _rows.LostWhileHidden();
                return;
            }
            _rows.Leave(); // sent, cancelled or a click elsewhere: the round's rows hide
            ApplyRows();
        };
        inputRow.AddChild(_edit);
        Button mic = _mic = MakeButton("Mic", false);
        mic.TooltipText = SettingsHints.Mic(KeyBindings.Defaults());
        mic.ButtonDown += () => MicHeld?.Invoke(true);
        mic.ButtonUp += () => MicHeld?.Invoke(false);
        inputRow.AddChild(mic);
        Button send = MakeButton("Send", false);
        send.Pressed += Send;
        inputRow.AddChild(send);
        column.AddChild(inputRow);
        _inputRow = inputRow;

        Visible = false;
    }

    /// <summary>
    /// Slice 4A: the place the window is docked at as the Tab inventory's left column, screen pixels, at its normal opacity (null: at its own place).
    /// Docking never moves the player's own place, never opens a closed window, and the title bar and edges neither move nor resize it meanwhile.
    /// </summary>
    public HudRect? Docked { get; set; }

    private ScrollContainer _tabsRow;
    private bool _openedForBar;

    /// <summary>DV782: the window is the docked bar's Chat section: always open, its close button not shown.</summary>
    public bool InBar
    {
        get => !_close.Visible;
        set
        {
            if (InBar == value)
                return;
            _close.Visible = !value;
            _tabsRow.HorizontalScrollMode = value ? ScrollContainer.ScrollMode.ShowNever : ScrollContainer.ScrollMode.Disabled;
            if (value)
            {
                _openedForBar = !Visible;
                if (_openedForBar)
                    Open();
            }
            else if (_openedForBar)
            {
                _openedForBar = false;
                Close();
            }
        }
    }

    /// <summary>The place and size, as shares of the screen, of a window with no saved place or size.</summary>
    public Rect2 DefaultShare { get; set; } = new(0.01f, 0.4f, 0.3f, 0.35f);

    /// <summary>The place and size, screen pixels, of a window with no saved place or size, from the screen's size and the window's scale (the round's, <see cref="ChatPlace.RoundDefault"/>); null: <see cref="DefaultShare"/>'s.</summary>
    public Func<Vector2, float, Rect2> DefaultPlace { get; set; }

    /// <summary>Binds the log and the input.</summary>
    public void Bind(ChatLog log, ChatInputModel input)
    {
        _log = log;
        _input = input;
        // tg's loadChatFromStorage: the pages and lines of the last session
        if (FileAccess.FileExists(SavedChatPath))
            _log.Load(FileAccess.GetFileAsString(SavedChatPath), Time.GetTicksMsec() / 1000.0);
    }

    private const string SavedChatPath = "user://chat.json";
    private double _savedAt;

    // tg's saveChatToStorage, every MESSAGE_SAVE_INTERVAL
    private void SaveChat()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (now < _savedAt + ChatLog.SaveInterval)
            return;
        _savedAt = now;
        using FileAccess file = FileAccess.Open(SavedChatPath, FileAccess.ModeFlags.Write);
        file?.StoreString(_log.Save());
    }

    // tg's saveToDisk: the current page's lines as an HTML file in the user folder, named as tg names it
    private void SaveChatLog()
    {
        string name = "ss13-chatlog-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".html";
        using (FileAccess file = FileAccess.Open("user://" + name, FileAccess.ModeFlags.Write))
            file?.StoreString(_log.SaveHtml());
        _log.Add(ChatLog.TypeInternal, "<span class='notice'>Chat log saved: " + System.Net.WebUtility.HtmlEncode(ProjectSettings.GlobalizePath("user://" + name)) + "</span>", Time.GetTicksMsec() / 1000.0);
    }

    /// <summary>Puts the window at its saved place (the top left's share of the screen) and size (at scale 1); null: <see cref="DefaultShare"/>'s.</summary>
    public void SetGeometry(Vector2? position, Vector2? size)
    {
        _position = position;
        _size = size is Vector2 s ? new Vector2(Math.Max(MinSize.X, s.X), Math.Max(MinSize.Y, s.Y)) : null;
    }

    /// <summary>The floating window's open state for the lobby or round. While docked, restore that state on leaving the bar.</summary>
    public void SetPlaceOpen(bool open)
    {
        if (InBar)
            _openedForBar = !open;
        else if (open)
            Open();
        else
            Close();
    }

    public void Open()
    {
        Visible = true;
        _generation = -1; // drawn afresh
    }

    public void Close()
    {
        if (_edit.HasFocus())
            _edit.ReleaseFocus();
        _rows.Leave();
        ApplyRows();
        Visible = false;
    }

    /// <summary>Focuses the input (showing the round's rows); with <paramref name="channel"/> (a speech key's, ui-overhaul.md section 5) it is selected first, as its action button does.</summary>
    public void FocusInput(string channel = null)
    {
        if (channel != null)
            _input?.SetChannel(channel);
        StartTyping();
        if (channel != null)
            SyncInput();
    }

    // The player goes to type: the rows show first, as a hidden input cannot take the keyboard.
    private void StartTyping()
    {
        _rows.Type();
        ApplyRows();
        _edit.GrabFocus();
        if (!_edit.HasFocus()) // refused (the window hidden): the rows do not stay shown under an input without the keyboard
        {
            _rows.Leave();
            ApplyRows();
        }
    }

    private void ApplyRows()
    {
        if (_actionRow != null)
            _actionRow.Visible = _inputRow.Visible = _rows.Shown;
    }

    // Enter or Send: the line goes; in the round the input then lets the keyboard go and the rows hide, in the lobby it keeps it for the next line
    private void Send()
    {
        _input?.Enter();
        SyncInput();
        if (_rows.Sent() && _edit.HasFocus())
            _edit.ReleaseFocus();
        ApplyRows();
    }

    // Section 13: a click in the round's window under Tab (a press and release on its own body, moving at most UiTokens.ChatClickSlop) types.
    // _Input sees every click, so the control under the pointer decides: nothing drawn over the window, a modal or a menu takes it.
    public override void _Input(InputEvent e)
    {
        // the log's selection is copied with the pointer over the window, as the log takes no keyboard of its own
        if (Visible && e is InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.C } copy && copy.IsCommandOrControlPressed() && !_edit.HasFocus()
            && GetViewport().GuiGetHoveredControl() is Control over && (over == _frame || _frame.IsAncestorOf(over)) && CopyLogSelection())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!Visible || !Round || e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
            return;
        if (button.Pressed)
        {
            _pressAt = CursorMode && !_rows.Shown && OnBody() && _hoveredLink == null ? button.Position : null; // a link's click is the link's
            return;
        }
        if (_pressAt is Vector2 at && at.DistanceTo(button.Position) <= UiTokens.ChatClickSlop && OnBody())
            Callable.From(ClickIn).CallDeferred(); // after the window's own controls took the release
        _pressAt = null;
    }

    // The pointer is on the window itself (the frame or one of its controls), not on a button (a tab, the X, an action), a scroll bar, or anything
    // drawn over the window (another window, a menu, a modal).
    private bool OnBody()
    {
        Control hovered = GetViewport().GuiGetHoveredControl();
        return hovered != null && (hovered == _frame || _frame.IsAncestorOf(hovered)) && hovered is not BaseButton and not ScrollBar;
    }

    // tg's links are clicked here rather than by the label's meta_clicked, which a press that starts a selection or a new line scrolling the log
    // between the press and the release drops: a press on a link starts no selection, its release on the same link clicks it
    private void OnLogInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
            return;
        if (button.Pressed)
            _pressedLink = _hoveredLink;
        else if (_pressedLink != null && _pressedLink == _hoveredLink)
            LinkClicked?.Invoke(_pressedLink);
        if (_pressedLink != null)
            _text.AcceptEvent();
        if (!button.Pressed)
            _pressedLink = null;
    }

    private bool CopyLogSelection()
    {
        string selected = _text.GetSelectedText();
        if (string.IsNullOrEmpty(selected))
            return false;
        DisplayServer.ClipboardSet(selected);
        return true;
    }

    private void ClickIn()
    {
        if (Visible && _rows.Click(CursorMode, OnBody()))
            StartTyping();
    }

    /// <summary>D307: speech to text's words after what is typed, for the player to send or fix.</summary>
    public void AppendInput(string text)
    {
        if (_input == null || string.IsNullOrWhiteSpace(text))
            return;
        _input.Input(_input.Value.Length == 0 ? text : _input.Value.TrimEnd() + " " + text, Now());
        SyncInput();
        StartTyping();
        _edit.SetCaretLine(_edit.GetLineCount() - 1);
        _edit.SetCaretColumn(_edit.GetLine(_edit.GetLineCount() - 1).Length);
    }

    /// <summary>Esc: the input lets the keyboard go (true), or nothing had it (false: the scene closes the window).</summary>
    public bool LeaveInput()
    {
        if (!_edit.HasFocus())
            return false;
        _edit.ReleaseFocus();
        return true;
    }

    /// <summary>Per frame: the place and scale, the tabs, the log's new lines and its scroll state.</summary>
    public void Update(float scale)
    {
        if (_log == null)
            return;
        _input?.Advance(Now());
        _log.Advance(Now());
        if (!Visible)
            return;
        // a line typed when the interface was hidden takes the keyboard back when it shows, unless the player typed somewhere else meanwhile
        Control owner = GetViewport().GuiGetFocusOwner();
        switch (_rows.Resume(_edit.IsVisibleInTree(), owner != null && owner != _edit))
        {
            case ChatResume.TakeBack:
                StartTyping();
                break;
            case ChatResume.Dropped:
                ApplyRows();
                break;
        }
        _scale = Math.Max(0.5f, scale);
        // section 13: the round's backing (the panel, the title bar, the tabs) at its rest share unless typed in or hovered under Tab; the log's text whole
        float backing = Round && Docked == null ? ChatPlace.BackingAlpha(_edit.HasFocus(), CursorMode, CursorMode && _frame.GetGlobalRect().HasPoint(GetViewport().GetMousePosition())) : 1f;
        _frame.SelfModulate = _logBox.SelfModulate = new Color(1, 1, 1, Opacity * backing);
        _bar.SelfModulate = new Color(1, 1, 1, Opacity);
        _bar.Modulate = _tabs.Modulate = new Color(1, 1, 1, backing);
        if (_outlined != ChatPlace.TextOutlined(Opacity, backing))
        {
            _outlined = ChatPlace.TextOutlined(Opacity, backing);
            _text.AddThemeConstantOverride("outline_size", _outlined ? UiTokens.ChatLogOutline : 0);
        }
        ApplyRows();
        if (s_buttonOpacity != Opacity)
        {
            s_buttonOpacity = Opacity;
            FadeButtons(_frame);
        }
        Place();
        SyncTabs();
        SyncSettings();
        SaveChat();
        SyncLog();
        bool tracking = IsAtBottom();
        _log.SetScrollTracking(tracking);
        _scrollButton.Visible = !tracking;
        SyncInput();
    }

    // the place and size, screen pixels, of a window with no saved place or size
    private Rect2 DefaultRect
    {
        get
        {
            Vector2 screen = GetViewportRect().Size;
            if (DefaultPlace != null)
                return DefaultPlace(screen, _scale);
            return new Rect2(DefaultShare.Position * screen, new Vector2(Math.Max(MinSize.X * _scale, DefaultShare.Size.X * screen.X), Math.Max(MinSize.Y * _scale, DefaultShare.Size.Y * screen.Y)));
        }
    }

    private Vector2 Size1 => _size ?? DefaultRect.Size / _scale;

    private void Place()
    {
        Vector2 screen = GetViewportRect().Size;
        Rect2 fallback = DefaultRect;
        HudRect own = ChatPlace.Placed(new HudRect(fallback.Position.X, fallback.Position.Y, fallback.Size.X, fallback.Size.Y), screen.X, screen.Y, _scale,
            _position is Vector2 at ? (at.X, at.Y) : null, _size is Vector2 size ? (size.X, size.Y) : null);
        HudRect placed = ChatPlace.Docked(own, Docked);
        _frame.Scale = new Vector2(_scale, _scale);
        _frame.Position = new Vector2(placed.Left, placed.Top);
        _frame.Size = new Vector2(placed.Width, placed.Height) / _scale;
    }

    // tg's ChatTabs: a tab per page, its unread count (up to 99) unless it is muted.
    private void SyncTabs()
    {
        string key = string.Join("|", _log.Pages.Select(p => p.Name + ":" + (p == _log.Current) + ":" + (p.HideUnreadCount ? 0 : p.UnreadCount)));
        if (key == _tabsKey)
            return;
        _tabsKey = key;
        foreach (Node child in _tabs.GetChildren())
            child.QueueFree();
        foreach (ChatPage page in _log.Pages)
        {
            string text = page.Name + (!page.HideUnreadCount && page.UnreadCount > 0 ? "  " + Math.Min(page.UnreadCount, 99) : "");
            Button tab = MakeButton(text, page == _log.Current, transparent: true);
            ChatPage picked = page;
            tab.Pressed += () =>
            {
                _log.ChangePage(picked);
                _tabsKey = null;
            };
            _tabs.AddChild(tab);
        }
        // tg's ChatTabs: the button that adds a page (addChatPage), whose settings then open
        Button add = MakeButton("+", false, transparent: true);
        add.TooltipText = "New tab";
        add.Pressed += () =>
        {
            _log.AddPage();
            _settings.Visible = true;
            _tabsKey = _settingsKey = null;
        };
        _tabs.AddChild(add);
    }

    private VBoxContainer _settings;
    private string _settingsKey;

    // tg's ChatPageSettings: the current page's place, name, mute and removal, and the message types it shows (the admin ones apart)
    private void SyncSettings()
    {
        if (!_settings.Visible)
            return;
        ChatPage page = _log.Current;
        string key = page.Id + ":" + _log.Pages.IndexOf(page) + ":" + page.HideUnreadCount + ":" + string.Join(",", page.AcceptedTypes.Where(t => t.Value).Select(t => t.Key));
        if (key == _settingsKey)
            return;
        _settingsKey = key;
        foreach (Node child in _settings.GetChildren())
            child.QueueFree();

        var row = new HBoxContainer();
        if (!page.IsMain)
            row.AddChild(SettingsButton("«", "Reorder tab to the left", () => _log.MovePage(-1)));
        var name = new LineEdit { Text = page.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        name.FocusExited += () => Rename(name.Text);
        name.TextSubmitted += Rename;
        row.AddChild(name);
        if (!page.IsMain)
            row.AddChild(SettingsButton("»", "Reorder tab to the right", () => _log.MovePage(1)));
        var mute = new CheckBox { Text = "Mute", ButtonPressed = page.HideUnreadCount, FocusMode = FocusModeEnum.None, TooltipText = "Disables unread counter" };
        mute.Toggled += on => Changed(() => _log.SetHideUnreadCount(on));
        row.AddChild(mute);
        if (!page.IsMain)
            row.AddChild(SettingsButton("Remove", null, () => _log.RemovePage()));
        row.AddChild(SettingsButton("Save chat log", "Export current tab history into HTML file", SaveChatLog));
        _settings.AddChild(row);

        void Types(string heading, bool admin)
        {
            _settings.AddChild(TguiRender.Text(heading, null, true, 13, null));
            var flow = new HFlowContainer();
            foreach (ChatMessageType type in ChatLog.MessageTypes.Where(t => !t.Important && t.Admin == admin))
            {
                var box = new CheckBox { Text = type.Name, ButtonPressed = page.AcceptedTypes.GetValueOrDefault(type.Type), FocusMode = FocusModeEnum.None, TooltipText = type.Description };
                string picked = type.Type;
                box.Toggled += _ => Changed(() => _log.ToggleAcceptedType(picked));
                flow.AddChild(box);
            }
            _settings.AddChild(flow);
        }
        Types("Messages to display", admin: false);
        Types("Admin stuff", admin: true);
    }

    private void Rename(string name)
    {
        if (name != _log.Current.Name)
            Changed(() => _log.RenamePage(name));
    }

    // a settings change: the tabs and the panel are drawn again from the log
    private void Changed(Action change)
    {
        change();
        _tabsKey = _settingsKey = null;
    }

    private Button SettingsButton(string text, string tooltip, Action pressed)
    {
        Button button = MakeButton(text, false);
        button.TooltipText = tooltip;
        button.Pressed += () => Changed(pressed);
        return button;
    }

    // The log's new and re-counted lines (tg's processBatch), or all of it after a page change, a prune or a clear.
    private void SyncLog()
    {
        int from = _log.TakeChanges();
        if (_generation != _log.Generation)
        {
            _generation = _log.Generation;
            from = 0;
        }
        IReadOnlyList<ChatEntry> visible = _log.Visible;
        from = Math.Min(from, _paragraphs.Count);
        if (from >= visible.Count && from >= _paragraphs.Count)
            return;
        if (from == 0)
        {
            _text.Clear();
            _drawnParagraphs = 0;
        }
        else if (from < _paragraphs.Count)
        {
            // a re-counted line (tg's badge): it and the lines after it are drawn again
            for (int p = _text.GetParagraphCount() - 1; p >= _paragraphs[from]; p--)
                _text.RemoveParagraph(p);
            _drawnParagraphs = _paragraphs[from];
        }
        _paragraphs.RemoveRange(from, _paragraphs.Count - from);
        for (int i = from; i < visible.Count; i++)
            DrawEntry(visible[i]);
    }

    private void DrawEntry(ChatEntry entry)
    {
        if (_drawnParagraphs > 0)
            _text.Newline();
        _paragraphs.Add(_drawnParagraphs);
        AppendEntry(_text, entry);
        _drawnParagraphs = _text.GetParagraphCount(); // a boxed line's table counts as the paragraphs the label made of it
    }

    /// <summary>One line of the log into <paramref name="label"/> (the window's log, or the chat lines over the view while the say bar is open, chat.md
    /// 7.2): its text in its styles and links, then tg's badge when it was repeated; chat.md 7.3: its highlights over its styles, and a highlighted
    /// whole line in tg's ChatMessage--highlighted (a bar of the colour at its left on a faint background of it).</summary>
    internal static void AppendEntry(RichTextLabel label, ChatEntry entry)
    {
        string text = entry.Plain;
        IReadOnlyList<ChatSpan> spans = entry.Highlight != null ? ChatHighlighter.Apply(entry.Spans, text.Length, entry.Highlight) : entry.Spans;
        uint whole = entry.Highlight?.Whole ?? 0;
        if (whole != 0)
        {
            label.PushTable(2);
            label.SetTableColumnExpand(0, false);
            label.SetTableColumnExpand(1, true, 1, false);
            label.PushCell();
            label.SetCellRowBackgroundColor(ToColor(whole | 0xFF), ToColor(whole | 0xFF));
            label.SetCellPadding(new Rect2(1, 0, 1, 0));
            label.Pop();
            label.PushCell();
            label.SetCellRowBackgroundColor(ToColor(ChatHighlighter.WholeBack(whole)), ToColor(ChatHighlighter.WholeBack(whole)));
            label.SetCellPadding(new Rect2(LogFontSize * 0.5f, 0, 0, 0));
        }
        AppendBody(label, entry, text, spans);
        if (whole != 0)
        {
            label.Pop();
            label.Pop();
        }
    }

    // A line's text: its alignment, rules and tables as tgui's chat draws them (while its text is still the one they were read from).
    private static void Body(RichTextLabel label, ChatEntry entry, string text, IReadOnlyList<ChatSpan> spans)
    {
        if (entry.Blocks != null && text == entry.Plain)
            ChatText.AppendBlocks(label, text, spans ?? Array.Empty<ChatSpan>(), entry.Links ?? Array.Empty<ChatLink>(), entry.Blocks, LogFontSize, ChatText.ToColor(ChatStyles.Base.Rgba) with { A = 0.5f });
        else
            ChatText.Append(label, text, spans, entry.Links, LogFontSize);
    }

    private static void AppendBody(RichTextLabel label, ChatEntry entry, string text, IReadOnlyList<ChatSpan> spans)
    {
        if (entry.Box is ChatBox box)
        {
            // D184: a boxed message, a framed block of the log's width in its box's colours: a cell in the border's colour whose padding
            // is the border (thin with a thick left edge; an announcement's thick all round), around a cell in the box's colour
            const float Thin = 1, Thick = 3;
            float left = Thick, edge = box.Alert ? Thick : Thin;
            label.PushTable(1);
            label.SetTableColumnExpand(0, true, 1, false); // not shrunk to the text: tg's box is the log's width
            label.PushCell();
            label.SetCellRowBackgroundColor(ToColor(box.Border), ToColor(box.Border));
            label.SetCellPadding(new Rect2(left, edge, edge, edge));
            label.PushTable(1);
            label.SetTableColumnExpand(0, true, 1, false);
            label.PushCell();
            label.SetCellRowBackgroundColor(ToColor(box.Bg), ToColor(box.Bg));
            label.SetCellPadding(new Rect2(LogFontSize * 0.75f, LogFontSize * 0.5f, LogFontSize * 0.75f, LogFontSize * 0.5f));
            Body(label, entry, text, spans);
            label.Pop();
            label.Pop();
            label.Pop();
            label.Pop();
        }
        else
            Body(label, entry, text, spans);
        if (entry.Times > 1)
        {
            // tg's Chat__badge: "x" and the count, white on red
            label.AddText(" ");
            label.PushBgcolor(ToColor(ChatStyles.Hsl(348, 83, 47)));
            label.PushColor(Colors.White);
            label.PushFontSize((int)MathF.Round(LogFontSize * 0.7f));
            label.AddText(" x" + entry.Times + " ");
            label.Pop();
            label.Pop();
            label.Pop();
        }
    }

    // tg's SCROLL_TRACKING_TOLERANCE: within 24 px of the end counts as at the end.
    private bool IsAtBottom()
    {
        VScrollBar bar = _text.GetVScrollBar();
        return bar.MaxValue - bar.Page - bar.Value < 24;
    }

    private void ScrollToBottom()
    {
        VScrollBar bar = _text.GetVScrollBar();
        bar.Value = bar.MaxValue;
        _text.ScrollFollowing = true;
    }

    // The Radio list under its button: Common, then the headset's departments by tg's say window labels (SayModel.RadioPrefixes).
    private void OpenRadioMenu(Control under)
    {
        _radioMenu.Clear();
        _radioMenu.AddItem("Common", 0);
        for (int i = 0; i < _radioPrefixes.Count; i++)
        {
            string prefix = _radioPrefixes[i];
            _radioMenu.AddItem(SayModel.RadioPrefixes.TryGetValue(prefix, out string label) ? label + " (" + prefix.Trim() + ")" : prefix.Trim(), i + 1);
        }
        Rect2 rect = under.GetGlobalRect();
        _radioMenu.Popup(new Rect2I((int)rect.Position.X, (int)rect.End.Y, 0, 0));
    }

    private void OnAction(string channel)
    {
        if (channel == EmotesButton)
        {
            EmotesRequested?.Invoke();
            return;
        }
        if (channel == MessageButton)
        {
            MessengerRequested?.Invoke();
            return;
        }
        _input?.SetChannel(channel);
        StartTyping();
        SyncInput();
    }

    // The input model's state into the controls.
    private void SyncInput()
    {
        if (_input == null)
            return;
        foreach ((string channel, Button button) in _actionButtons)
            button.Disabled = !_input.Allowed(channel); // M10x slice A: in the lobby only OOC and Pray reach anyone
        if (_edit.Text != _input.Value)
        {
            _syncing = true;
            _edit.Text = _input.Value;
            _edit.SetCaretLine(_edit.GetLineCount() - 1);
            _edit.SetCaretColumn(_edit.GetLine(_edit.GetLineCount() - 1).Length);
            _syncing = false;
        }
        if (_channel.Text != _input.ButtonContent)
        {
            _channel.Text = _input.ButtonContent;
            (float r, float g, float b) = SayColours.Of(_input.Theme);
            var colour = new Color(r, g, b);
            foreach (string name in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
                _channel.AddThemeColorOverride(name, colour);
        }
    }

    private void OnTextChanged()
    {
        if (_syncing || _input == null)
            return;
        // Enter sends: a pasted line break is a space, as in tg's say window
        _input.Input(_edit.Text.Replace("\r", "").Replace('\n', ' '), Now());
        SyncInput();
    }

    // tg's say window keys in the input, before the text field's own handling.
    private bool Key(InputEventKey key)
    {
        if (_input == null)
            return false;
        switch (key.Keycode)
        {
            case Godot.Key.Up:
            case Godot.Key.Down:
                _input.Arrow(key.Keycode == Godot.Key.Up);
                SyncInput();
                return true;
            case Godot.Key.Delete:
            case Godot.Key.Backspace:
                _input.BackspaceDelete();
                return false;
            case Godot.Key.Enter:
            case Godot.Key.KpEnter:
                // sent: in the lobby the input keeps the keys for the next message (Tab, Esc or a click outside goes back to the game, D292);
                // in the round it goes back to the game and the rows hide (ui-overhaul.md section 13)
                Send();
                return true;
            case Godot.Key.Tab: // Shift+Tab (D292, DV224): the game takes a plain Tab first (back to the game) unless cursor mode is bound elsewhere
                _input.IncrementChannel();
                SyncInput();
                return true;
            case Godot.Key.Escape:
                _edit.ReleaseFocus();
                return true;
            case Godot.Key.C when key.IsCommandOrControlPressed() && !_edit.HasSelection():
                return CopyLogSelection(); // nothing selected in the input: the log's selection
        }
        return false;
    }

    private HudRect _grabbed; // the window's place and size at scale 1 when the title bar or an edge was pressed

    private HudRect Geometry => new(_frame.Position.X, _frame.Position.Y, Size1.X, Size1.Y);

    // A press on the title bar or an edge notes the window's place and size; its release saves them as the player's only when a move or a resize
    // changed them (a plain click keeps the default place, which follows the screen and the UI scale).
    private void PressedOrReleased(bool pressed)
    {
        if (pressed)
            _grabbed = Geometry;
        else if (ChatPlace.GeometryChanged(_grabbed, Geometry))
            GeometryChanged?.Invoke(_frame.Position / GetViewportRect().Size, Size1);
    }

    private void OnTitleInput(InputEvent e)
    {
        if (Docked != null) // slice 4A: docked, it keeps the Tab inventory's column
        {
            _moving = false;
            return;
        }
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } press:
                _moving = press.Pressed;
                PressedOrReleased(press.Pressed);
                break;
            case InputEventMouseMotion motion when _moving:
                _position = (_frame.Position + motion.Relative * _scale) / GetViewportRect().Size;
                Place();
                break;
        }
    }

    // Any edge or corner resizes the window (the owner, 2026-10-20: the game's windows can be resized).
    private void OnFrameInput(InputEvent e)
    {
        if (Docked != null) // slice 4A: docked, it keeps the Tab inventory's column
        {
            _resizing = 0;
            _frame.MouseDefaultCursorShape = CursorShape.Arrow;
            return;
        }
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } press:
                _resizing = press.Pressed ? EdgesAt(press.Position) : 0;
                PressedOrReleased(press.Pressed);
                break;
            case InputEventMouseMotion motion when _resizing != 0:
                Vector2 d = motion.Relative;
                Vector2 at = _frame.Position;
                Vector2 size = Size1;
                if ((_resizing & 2) != 0) size.X += d.X;
                if ((_resizing & 8) != 0) size.Y += d.Y;
                if ((_resizing & 1) != 0)
                {
                    float w = Math.Max(MinSize.X, size.X - d.X);
                    at.X += (size.X - w) * _scale;
                    size.X = w;
                }
                if ((_resizing & 4) != 0)
                {
                    float h = Math.Max(MinSize.Y, size.Y - d.Y);
                    at.Y += (size.Y - h) * _scale;
                    size.Y = h;
                }
                _size = new Vector2(Math.Max(MinSize.X, size.X), Math.Max(MinSize.Y, size.Y));
                _position = at / GetViewportRect().Size;
                Place();
                break;
            case InputEventMouseMotion hover:
                _frame.MouseDefaultCursorShape = EdgesAt(hover.Position) switch
                {
                    1 or 2 => CursorShape.Hsize,
                    4 or 8 => CursorShape.Vsize,
                    5 or 10 => CursorShape.Fdiagsize,
                    6 or 9 => CursorShape.Bdiagsize,
                    _ => CursorShape.Arrow,
                };
                break;
        }
    }

    private int EdgesAt(Vector2 local)
    {
        int edges = 0;
        if (local.X < Edge) edges |= 1;
        else if (local.X > Size1.X - Edge) edges |= 2;
        if (local.Y < Edge) edges |= 4;
        else if (local.Y > Size1.Y - Edge) edges |= 8;
        return edges;
    }

    private static float s_buttonOpacity = 1f; // what the buttons' backgrounds are faded to (Opacity), for the ones built later too
    private static readonly StringName BaseAlpha = "chat_base_alpha"; // a button background's own alpha, so a fade to 0 can be undone

    // the buttons' backgrounds at their own alpha times s_buttonOpacity
    private static void FadeButtons(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is Button button)
            {
                foreach (string state in new[] { "normal", "hover", "pressed" })
                {
                    if (button.GetThemeStylebox(state) is StyleBoxFlat flat && button.HasThemeStyleboxOverride(state))
                        Fade(flat);
                }
            }
            FadeButtons(child);
        }
    }

    // a background never faded yet is at its own alpha (MakeButton notes it for the ones it fades as it builds them)
    private static void Fade(StyleBoxFlat flat)
    {
        if (!flat.HasMeta(BaseAlpha))
            flat.SetMeta(BaseAlpha, flat.BgColor.A);
        flat.BgColor = flat.BgColor with { A = (float)flat.GetMeta(BaseAlpha) * s_buttonOpacity };
    }

    // tgui's Button: blue, green when selected; a tab is transparent until selected.
    private static Button MakeButton(string text, bool selected, bool transparent = false)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
        Color bg = transparent && !selected ? new Color(0, 0, 0, 0) : transparent ? new Color(1, 1, 1, 0.12f) : TguiTheme.ButtonColor(null, selected);
        StyleBoxFlat normal = TguiRender.Flat(bg, 2);
        normal.ContentMarginLeft = normal.ContentMarginRight = 6;
        normal.ContentMarginTop = normal.ContentMarginBottom = 1;
        StyleBoxFlat hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = transparent ? new Color(1, 1, 1, 0.18f) : bg.Lightened(0.15f);
        StyleBoxFlat pressed = (StyleBoxFlat)normal.Duplicate();
        pressed.BgColor = transparent ? new Color(1, 1, 1, 0.12f) : bg.Darkened(0.1f);
        foreach (StyleBoxFlat style in new[] { normal, hover, pressed })
            Fade(style);
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        Color colour = transparent && !selected ? TguiTheme.TransparentText : TguiTheme.Text;
        button.AddThemeColorOverride("font_color", colour);
        button.AddThemeColorOverride("font_hover_color", TguiTheme.Text);
        button.AddThemeColorOverride("font_pressed_color", colour);
        button.AddThemeFontSizeOverride("font_size", TguiRender.FontSize);
        button.CustomMinimumSize = new Vector2(0, 20);
        return button;
    }

    private static Color ToColor(uint rgba) => ChatText.ToColor(rgba);

    /// <summary>The input: tg's say keys go to the window before the field types them.</summary>
    private sealed partial class InputTextEdit : TextEdit
    {
        public ChatWindow Owner_;

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventKey { Pressed: true } key && Owner_.Key(key))
                AcceptEvent();
        }
    }
}
