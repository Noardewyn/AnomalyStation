using System.Linq;
using Godot;
using Anomaly.Client.Shared;
using Anomaly.Client.Hud.Tgui;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Protocol;

namespace Anomaly.Client.Hud;

/// <summary>
/// Protocol version 108: tg's stat panel (html/statbrowser.js), drawn from the server's stat panel window
/// (<see cref="Limits.StatPanelUiWindow"/>): the Status tab, a tab for each verb category, and for admins the MC, Tickets and SDQL2
/// tabs. As tg's page it draws only the current tab, tells the server which tab that is (its Set-Tab message, which decides what the
/// server sends) and runs a verb by its name (BYOND's command). It shows while tg's statpanel preference docks the panel; the
/// toggle button and the stat panel key run tg's Toggle Stat Panel verb, as the skin's button does.
/// </summary>
public partial class StatPanelWindow : PanelContainer
{
    /// <summary>tg's skin button's command (skin.dmf "Toggle Stat Panel"): the client's toggle_stat_panel verb.</summary>
    public const string ToggleCommand = "toggle-stat-panel";

    private const string StatusTab = "Status";
    private const string McTab = "MC";
    private const string TicketsTab = "Tickets";
    private const string Sdql2Tab = "SDQL2";
    private const string DebugTab = "Debug Stat Panel";

    private ReplicaWorld _replica;
    private Action<string> _command;
    private Action<string, UiValue> _act;
    private Action<string> _topic;
    private WindowChrome _chrome;
    private TabBar _tabs;
    private VBoxContainer _content;
    private Button _toggle;
    private long _serial = -1;
    private string[] _tabNames = Array.Empty<string>();
    private string _current;
    private bool _syncingTabs;
    private ulong _loadedAt; // when LoadPage last sent the page's load messages (0: the panel is here)

    /// <summary>DV785: the docked layout's strip, where the toggle stands (null: beside the action buttons, as upstream).</summary>
    public Func<Rect2?> DockedIn { get; set; }

    /// <summary>DV790: the docked strip's text size, so the toggle there matches the Settings button beside it.</summary>
    public Func<int> DockedFont { get; set; }

    private Func<float> _rowRight;

    /// <summary>
    /// Binds the window to the world's stat panel window; <paramref name="command"/> runs a BYOND command (a verb's name),
    /// <paramref name="act"/> sends the page's message to the server, <paramref name="topic"/> follows a row's link (an href the server
    /// sent with the rows); the toggle button goes on <paramref name="layer"/>.
    /// </summary>
    /// <param name="rowRight">the right edge of the top-left HUD row (the action buttons), which the toggle goes beside</param>
    /// <param name="firstPlace">the window's place until the player moves it (HudFrame.StatPanelPlace: clear of the minimap)</param>
    public void Bind(ReplicaWorld replica, Action<string> command, Action<string, UiValue> act, Action<string> topic, CanvasLayer layer, PlayOptions options, Action saved,
        Func<float> rowRight, Rect2 firstPlace)
    {
        _rowRight = rowRight;
        _topic = topic;
        _replica = replica;
        _command = command;
        _act = act;
        Name = "StatPanelWindow";
        Visible = false;
        AddThemeStyleboxOverride("panel", TguiRender.Flat(TguiTheme.WindowBg, 1));
        var column = new VBoxContainer();
        AddChild(column);
        // the saved place keeps the Commands window's name, which this window replaces
        _chrome = new WindowChrome(this, "commands", options, saved) { MinSize = new Vector2(260, 180) };
        column.AddChild(_chrome.TitleBar("Stat Panel", Toggle));
        _tabs = new TabBar { ClipTabs = true, FocusMode = FocusModeEnum.None };
        _tabs.TabChanged += OnTab;
        column.AddChild(_tabs);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_content);
        column.AddChild(scroll);
        column.AddChild(_chrome.Grip());
        layer.AddChild(this);
        _chrome.Place(firstPlace.Position, firstPlace.Size);
        _toggle = new Button { Text = "Stat Panel", FocusMode = FocusModeEnum.None, Visible = false, Position = new Vector2(96, 8), TooltipText = "tg's stat panel: the status, the verbs and the admin tabs" };
        _toggle.Pressed += Toggle;
        layer.AddChild(_toggle);
    }

    /// <summary>tg's Toggle Stat Panel: flips the statpanel preference on the server, which shows or hides the window.</summary>
    public void Toggle() => _command?.Invoke(ToggleCommand);

    public override void _Process(double delta)
    {
        Rect2? dockedIn = _toggle.Visible ? DockedIn?.Invoke() : null;
        if (_toggle.Flat != dockedIn.HasValue) // DV790: docked, flat and at the strip's text size as Settings; else upstream's button
        {
            _toggle.Flat = dockedIn.HasValue;
            if (!dockedIn.HasValue)
                _toggle.RemoveThemeFontSizeOverride("font_size");
        }
        if (dockedIn is Rect2 info) // DV785: at the right end of the docked strip, as tall as it
        {
            _toggle.AddThemeFontSizeOverride("font_size", DockedFont?.Invoke() ?? 14);
            HudRect at = HudFrame.CommandsPlace(new HudRect(info.Position.X, info.Position.Y, info.Size.X, info.Size.Y), _toggle.GetCombinedMinimumSize().X, info.Size.Y);
            (_toggle.Position, _toggle.Size) = (new Vector2(at.Left, at.Top), new Vector2(at.Width, at.Height));
        }
        else if (_toggle.Visible) // beside the action buttons, not over them
        {
            _toggle.Size = _toggle.GetCombinedMinimumSize();
            _toggle.Position = new Vector2(Mathf.Max(16f, (_rowRight?.Invoke() ?? 0f) + 8f), 8);
        }
        UiWindowState state = null;
        if (_replica?.UiWindows.TryGetValue(Limits.StatPanelUiWindow, out state) != true || state.Interface != Limits.StatPanelUiInterface)
        {
            _toggle.Visible = Visible = false;
            _serial = -1;
            LoadPage();
            return;
        }
        _loadedAt = 0;
        _toggle.Visible = true;
        Visible = state.Merged.Get("shown")?.Truthy ?? true;
        if (state.Serial == _serial)
            return;
        _serial = state.Serial;
        UiValue data = state.Merged;
        SyncTabs(Tabs(data));
        DrawPanel(data);
    }

    // statbrowser.js: Status first, the verb categories (add_verb_list: "Admin.Game" is "Admin", or "Game" while the admin tabs are
    // split), then the admin tabs (add_admin_tabs, update_sdql2)
    private static string[] Tabs(UiValue data)
    {
        bool split = data.Get("split_admin_tabs")?.Truthy == true;
        var tabs = new List<string> { StatusTab };
        tabs.AddRange(Items(data.Get("verbs")).Select(v => TabOf(Text(Item(v, 0)), split)).Where(c => c.Length > 0).Distinct().OrderBy(c => c, StringComparer.Ordinal));
        // add_admin_tabs makes MC and Tickets permanent tabs; the MC rows come only while MC is the open tab
        bool admin = data.Get("admin")?.Truthy == true;
        if (admin || Items(data.Get("mc")).Any())
            tabs.Add(McTab);
        if (admin || Items(data.Get("tickets")).Any())
            tabs.Add(TicketsTab);
        if (Items(data.Get("sdql2")).Any())
            tabs.Add(Sdql2Tab);
        if (data.Get("debug")?.Truthy == true) // create_debug's permanent tab
            tabs.Add(DebugTab);
        return tabs.Distinct().ToArray();
    }

    private static string TabOf(string category, bool split)
    {
        int dot = category.IndexOf('.');
        if (dot < 0)
            return category;
        return split && category[..dot] == "Admin" ? category[(dot + 1)..] : category[..dot];
    }

    private void SyncTabs(string[] names)
    {
        if (!names.SequenceEqual(_tabNames))
        {
            _syncingTabs = true;
            _tabs.ClearTabs();
            foreach (string name in names)
                _tabs.AddTab(name);
            _tabNames = names;
            int at = Array.IndexOf(names, _current);
            _tabs.CurrentTab = Math.Max(0, at);
            _syncingTabs = false;
            if (at < 0)
                SetTab(names[0]);
        }
        else if (_current == null)
            SetTab(names[0]);
    }

    private void OnTab(long index)
    {
        if (_syncingTabs || index < 0 || index >= _tabNames.Length)
            return;
        SetTab(_tabNames[index]);
        if (_replica?.UiWindows.TryGetValue(Limits.StatPanelUiWindow, out UiWindowState state) == true)
            DrawPanel(state.Merged);
    }

    // statbrowser.js on load: the page opens its Status tab (tab_change) and asks for its verbs (window.onload); its first message marks
    // tg's window ready, before which the server sends the panel nothing. Again every few seconds while the panel has not come (the
    // session not playing yet), and at once after the server reloads the page (its window closes).
    private void LoadPage()
    {
        ulong now = Time.GetTicksMsec();
        if (_loadedAt != 0 && now - _loadedAt < 5000)
            return;
        _loadedAt = now;
        _current = StatusTab;
        _act?.Invoke("Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of(StatusTab))));
        _act?.Invoke("Update-Verbs", UiValue.ObjectOf());
    }

    // statbrowser.js tab_change: the page tells the server its tab (set_byond_tab), which sends the MC and the tickets only while shown
    private void SetTab(string tab)
    {
        if (tab == _current)
            return;
        _current = tab;
        _act?.Invoke("Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of(tab))));
    }

    private void DrawPanel(UiValue data)
    {
        foreach (Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }
        switch (_current)
        {
            case StatusTab: // draw_status: a line, a blank line, or [text, link text, href]
                {
                    UiValue links = data.Get("status_links");
                    int i = 0;
                    foreach (UiValue part in Items(data.Get("status")))
                    {
                        string href = Text(Item(links, i++));
                        if (part.Kind != UiValueKind.Array)
                            Line(Text(part));
                        else if (href.Length == 0)
                            Line(Text(Item(part, 0)) + Text(Item(part, 1)));
                        else
                        {
                            var row = new HBoxContainer();
                            if (Text(Item(part, 0)) != "same_line")
                                row.AddChild(new Label { Text = Text(Item(part, 0)) });
                            row.AddChild(Link(Text(Item(part, 1)), href));
                            _content.AddChild(row);
                        }
                    }
                    break;
                }
            case McTab: // draw_mc: [name, state, text, ref]
                Rows(data.Get("mc"), 3, data.Get("mc_links"));
                break;
            case TicketsTab: // draw_tickets: [text, link text, ahelp id, ref]
                Rows(data.Get("tickets"), 2, data.Get("tickets_links"));
                DrawInterviews(data);
                break;
            case Sdql2Tab: // draw_sdql2: [text, link text, ref]
                Rows(data.Get("sdql2"), 2, data.Get("sdql2_links"));
                break;
            case DebugTab: // draw_debug: the verbs again from the server, the verb tabs and the verbs
                {
                    var update = new Button { Text = "Wipe and Update All Verbs", FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left };
                    update.Pressed += () => _act?.Invoke("Update-Verbs", UiValue.ObjectOf());
                    _content.AddChild(update);
                    Line("Verb Tabs:");
                    bool splitTabs = data.Get("split_admin_tabs")?.Truthy == true;
                    foreach (string tab in Items(data.Get("verbs")).Select(v => TabOf(Text(Item(v, 0)), splitTabs)).Where(c => c.Length > 0).Distinct())
                        Line(tab);
                    Line("Verbs:");
                    Rows(data.Get("verbs"), 2, null);
                    break;
                }
            case not null: // draw_verbs: the tab's verbs by name, a click runs the verb by its name with dashes for spaces
                bool split = data.Get("split_admin_tabs")?.Truthy == true;
                foreach (string name in Items(data.Get("verbs")).Where(v => TabOf(Text(Item(v, 0)), split) == _current).Select(v => Text(Item(v, 1)))
                    .Where(n => n.Length > 0).Distinct().OrderBy(n => n, StringComparer.Ordinal))
                {
                    var button = new Button { Text = name, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left };
                    string command = string.Join('-', name.Split(' '));
                    button.Pressed += () => _command?.Invoke(command);
                    _content.AddChild(button);
                }
                break;
        }
    }

    // draw_interviews: the "Interviews" header, the manager's link, the counts, then a link to each queued interview
    private void DrawInterviews(UiValue data)
    {
        string manager = Text(Item(data.Get("interview_manager_links"), 0));
        if (manager.Length == 0)
            return; // no update_interviews yet
        var header = new Label { Text = "Interviews" };
        header.AddThemeFontSizeOverride("font_size", 17);
        _content.AddChild(header);
        _content.AddChild(Link("Open Interview Manager Panel", manager));
        Rows(data.Get("interview_counts"), 2, null);
        UiValue links = data.Get("interviews_links");
        int i = 0;
        foreach (UiValue part in Items(data.Get("interviews")))
        {
            string href = Text(Item(links, i++));
            string status = Text(part.Get("status"));
            _content.AddChild(href.Length > 0 ? Link(status, href) : new Label { Text = status });
        }
    }

    private void Line(string text) => _content.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart });

    // the rows' columns as text, the last one a link where the row has one
    private void Rows(UiValue rows, int columns, UiValue links)
    {
        var grid = new GridContainer { Columns = columns, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        int r = 0;
        foreach (UiValue row in Items(rows))
        {
            string href = Text(Item(links, r++));
            for (int i = 0; i < columns; i++)
            {
                Control cell = i == columns - 1 && href.Length > 0 ? Link(Text(Item(row, i)), href) : new Label { Text = Text(Item(row, i)) };
                cell.SizeFlagsHorizontal = i == columns - 1 ? SizeFlags.ExpandFill : SizeFlags.Fill;
                grid.AddChild(cell);
            }
        }
        _content.AddChild(grid);
    }

    private LinkButton Link(string text, string href)
    {
        var link = new LinkButton { Text = text, FocusMode = FocusModeEnum.None, Underline = LinkButton.UnderlineMode.OnHover };
        link.Pressed += () => _topic?.Invoke(href);
        return link;
    }

    private static IEnumerable<UiValue> Items(UiValue v) => v?.Kind == UiValueKind.Array ? v.Items : Enumerable.Empty<UiValue>();

    private static UiValue Item(UiValue v, int i) => v?.Kind == UiValueKind.Array && i < v.Items.Count ? v.Items[i] : null;

    private static string Text(UiValue v) => v?.Kind switch
    {
        UiValueKind.String => v.Text,
        UiValueKind.Number => v.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => "",
    };
}
