using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Client.Hud;

/// <summary>
/// The in-game guidebook (docs/ai/specs/guidebook.md): the /tg/station wiki's pages and the game's own, in a window the Esc menu's Guidebook
/// opens. Left: a search box, the contents in groups, the open page highlighted, and the "/tg/station wiki" panel; middle: the page with its
/// title, group and last wiki edit, links that open pages and Back; right: "On this page", the page's sections; foot: the page's source and
/// licence. Ctrl+K or the search box opens the search palette over the window. The wiki's pages are not part of the game: the panel's
/// "Get guides from the wiki" downloads their list into the user data folder (<see cref="WikiDownloader"/>, off the main thread, only when the
/// player asks), and each listed page is downloaded when the player opens it and presses its Download; until then the guidebook has the game's
/// own pages only. The pages and the search index are loaded off the main thread on the first open and after each download. Moved, resized and remembered as
/// every window (<see cref="WindowChrome"/>); colours from the interface theme (DV740).
/// </summary>
public partial class GuidebookWindow : PanelContainer
{
    private const float SideWidth = 250, TocWidth = 200;

    private PlayOptions _options;
    private Func<List<GuidebookSetting>> _settings;
    private string _loadError;
    private GuidebookData _data;
    private GuidebookSearch _search;
    private GuidebookNavigator _nav;
    private GuidebookPalette _palette;
    private int _controlsPage = -1, _settingsPage = -1;

    private Control _titleBar;
    private Label _crumbs;
    private Button _back, _searchButton, _searchBox;
    private Tree _tree;
    private readonly Dictionary<int, TreeItem> _treeItems = new();
    private bool _selecting;
    private Label _pageTitle, _meta, _foot;
    private RichTextLabel _body;
    private VBoxContainer _toc;
    private PanelContainer _side, _tocPanel, _footPanel, _bar;
    private readonly List<int> _sectionParagraphs = new();
    private string _shownTitle; // the shown page's title in the contents, for its Download (null for the game's own pages)
    private Dictionary<string, (Texture2D Texture, string Sizes)> _images = new(StringComparer.Ordinal);

    private Control _overlay;
    private PanelContainer _paletteBox;
    private LineEdit _query;
    private VBoxContainer _results;
    private ScrollContainer _resultsScroll;
    private Label _stat;

    private Look _look;

    public bool IsOpen => Visible;

    // DV740: the window's colours, from the interface theme (Classic: the Esc menu's look)
    private readonly record struct Look(Color Window, Color Side, Color Line, Color Ink, Color Dim, Color Accent, Color Selected, Color Input);

    private static Look LookOf(UiTheme theme)
    {
        if (InterfaceColors.Of(theme) is InterfaceColors c)
        {
            var window = new Color(c.PanelBackground);
            return new Look(window, window.Darkened(0.2f), new Color(c.PanelBorder), new Color(c.Text), new Color(c.DimText), new Color(c.Accent), new Color(c.Selected),
                window.Darkened(0.35f));
        }
        return new Look(new Color(0.07f, 0.08f, 0.11f), new Color(0.055f, 0.065f, 0.09f), new Color(0.35f, 0.4f, 0.5f, 0.6f), MenuStyle.Text, MenuStyle.Dim,
            MenuStyle.Accent, new Color(0.16f, 0.19f, 0.26f), new Color(0.04f, 0.04f, 0.05f));
    }

    /// <param name="settings">The Settings window's rows, for the Settings page (read when the guidebook loads and when that page opens).</param>
    /// <param name="save">Saves the options file (the text size, the place the window was left at and the bookmarks are kept there).</param>
    public void Bind(PlayOptions options, WindowChrome chrome, Func<List<GuidebookSetting>> settings, Action save)
    {
        _options = options;
        _settings = settings;
        _save = save;
        Name = "Guidebook";
        Visible = false;
        chrome.MinSize = new Vector2(640, 400);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 0);
        AddChild(column);
        column.AddChild(_titleBar = chrome.TitleBar("Guidebook", Close));

        _bar = new PanelContainer();
        var barRow = new HBoxContainer();
        barRow.AddThemeConstantOverride("separation", 8);
        _bar.AddChild(barRow);
        _crumbs = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        barRow.AddChild(_crumbs);
        _back = SmallButton("← Back", GoBack);
        barRow.AddChild(_back);
        _forward = SmallButton("Forward →", GoForward);
        barRow.AddChild(_forward);
        _searchButton = SmallButton("Search  Ctrl K", () => OpenPalette(""));
        barRow.AddChild(_searchButton);
        column.AddChild(_bar);

        var main = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation", 0);
        column.AddChild(main);

        _side = new PanelContainer { CustomMinimumSize = new Vector2(SideWidth, 0) };
        var sideColumn = new VBoxContainer();
        _side.AddChild(sideColumn);
        _searchBox = new Button { Text = "Search the guidebook    Ctrl K", Alignment = HorizontalAlignment.Left, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.Ibeam };
        _searchBox.Pressed += () => OpenPalette("");
        sideColumn.AddChild(_searchBox);
        _tree = new Tree { HideRoot = true, SizeFlagsVertical = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None, SelectMode = Tree.SelectModeEnum.Single };
        _tree.ItemSelected += OnTreeSelected;
        _tree.GuiInput += OnTreeInput;
        sideColumn.AddChild(_tree);
        sideColumn.AddChild(BuildWikiPanel());
        main.AddChild(_side);

        var middle = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach ((string side, int px) in new[] { ("margin_left", 24), ("margin_right", 16), ("margin_top", 14), ("margin_bottom", 4) })
            middle.AddThemeConstantOverride(side, px);
        var page = new VBoxContainer();
        middle.AddChild(page);
        page.AddChild(BuildFindBar());
        var header = new HBoxContainer();
        _pageTitle = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _pageTitle.AddThemeFontOverride("font", MenuStyle.TitleFont);
        _pageTitle.AddThemeFontSizeOverride("font_size", 30);
        header.AddChild(_pageTitle);
        header.AddChild(BuildStar());
        page.AddChild(header);
        _meta = new Label();
        _meta.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _meta.AddThemeFontSizeOverride("font_size", 13);
        page.AddChild(_meta);
        page.AddChild(BuildPagePanel());
        _body = new RichTextLabel
        {
            BbcodeEnabled = true, ScrollActive = true, SizeFlagsVertical = SizeFlags.ExpandFill, SelectionEnabled = true, FocusMode = FocusModeEnum.None, MetaUnderlined = false,
            TextureFilter = TextureFilterEnum.Nearest, // the wiki's pixel art stays sharp; every picture is drawn at its own size (LoadImages)
        };
        _body.MetaClicked += meta => OnMeta(meta.AsString());
        page.AddChild(_body);
        main.AddChild(middle);

        _tocPanel = new PanelContainer { CustomMinimumSize = new Vector2(TocWidth, 0) };
        var tocScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _toc = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tocScroll.AddChild(_toc);
        _tocPanel.AddChild(tocScroll);
        main.AddChild(_tocPanel);

        _footPanel = new PanelContainer();
        var footRow = new HBoxContainer();
        _footPanel.AddChild(footRow);
        _foot = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _foot.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _foot.AddThemeFontSizeOverride("font_size", 12);
        footRow.AddChild(_foot);
        footRow.AddChild(chrome.Grip());
        column.AddChild(_footPanel);

        BuildPalette();
        BuildPictureView();
        ApplyTheme();
        Vector2 screen = GetViewportRect().Size;
        var size = new Vector2(Mathf.Min(1280, screen.X * 0.9f), Mathf.Min(820, screen.Y * 0.88f));
        chrome.Place(((screen - size) / 2f).Floor(), size);
        ShotSetup();
    }

    public void Open()
    {
        Visible = true;
        if (_wiki.Loading == null && _data == null)
            StartLoading();
        else if (_data != null && _nav.Page >= 0 && (_nav.Page == _controlsPage || _nav.Page == _settingsPage))
            ShowPage(); // the controls as the player has bound them now
    }

    public void Close()
    {
        ClosePalette();
        ClosePicture();
        _requests.Cancel();
        SaveLastPlace();
        Visible = false;
    }

    // ---- loading (off the main thread: 324 page files and the search index, about a second)

    private void StartLoading()
    {
        // what the game's own pages are made of, read here on the main thread: the copies go to the loading thread (GuidebookWiki.Load)
        KeyBindings keys = _options.Bindings.Clone();
        ControlPreset preset = _options.ControlPreset;
        List<GuidebookSetting> settings = _settings?.Invoke() ?? new();
        string maps = GuidebookGenerated.FindMapsFolder(DataPaths.Find("maps"), ProjectSettings.GlobalizePath("res://"), OS.GetExecutablePath(), System.IO.Directory.GetCurrentDirectory());
        if (_data == null)
            _body.Text = "Loading the guidebook…";
        _wiki.StartLoading(keys, preset, settings, maps);
        UpdateWikiPanel();
    }

    public override void _Process(double delta)
    {
        StepSearch();
        StepReading();
        StepDownload();
        if (_wiki.Loading is not { IsCompleted: true })
            return;
        GuidebookLoaded loaded;
        try
        {
            loaded = _wiki.TakeLoaded();
        }
        catch (Exception e)
        {
            _loadError = e.Message;
            GD.PrintErr($"[anomaly] guidebook: could not load {_wiki.Folder}: {_loadError}");
            _body.Text = "The guidebook could not be loaded: " + GuidebookData.Escape(_loadError);
            UpdateWikiPanel();
            return;
        }
        GD.Print($"[anomaly] guidebook: {loaded.Data.Pages.Count} pages, {loaded.Search.DocumentCount} sections, loaded and indexed in {loaded.Milliseconds} ms");
        if (loaded.WikiError != null)
            GD.PrintErr($"[anomaly] guidebook: could not read the downloaded wiki at {_wiki.Folder}: {loaded.WikiError}");
        // a reload after a download: a search still running is for the pages before, and their pictures may have changed
        (_searching, _pendingQuery) = (null, null);
        _requests.Cancel();
        _images = new Dictionary<string, (Texture2D Texture, string Sizes)>(StringComparer.Ordinal);
        string open = _nav != null && _nav.Page >= 0 ? _data.Index.Pages[_nav.Page].Title : null; // a reload keeps the page
        (_data, _search) = (loaded.Data, loaded.Search);
        _nav = new GuidebookNavigator(_data);
        _palette = new GuidebookPalette(q => _search.Search(q));
        int Own(string title) => _data.Index.Pages.FindIndex(p => GuidebookGenerated.IsGenerated(p) && p.Title == title);
        (_controlsPage, _settingsPage) = (Own(GuidebookGenerated.ControlsTitle), Own(GuidebookGenerated.SettingsTitle));
        BuildTree();
        UpdateWikiPanel();
        // a reload keeps the page; the first load opens the page the window was last left at, at the line it was left at
        int again = _nav.FindPage(open ?? _options.Guidebook.LastPage);
        if (open == null && again >= 0)
            _restoreLine = _options.Guidebook.LastLine;
        Navigate(() => _nav.Open(again >= 0 ? again : FirstPage()));
        ShotLoaded();
        if (_overlay.Visible)
            RequestSearch(true); // a search typed while the index was being built
    }

    private int FirstPage()
    {
        string group = _data.Index.Groups.FirstOrDefault() ?? "";
        int first = _data.Index.Pages.FindIndex(p => p.Group == group);
        return Math.Max(0, first);
    }

    // ---- the contents tree

    private void BuildTree()
    {
        _tree.Clear();
        _treeItems.Clear();
        TreeItem root = _tree.CreateItem();
        AddBookmarks(root);
        foreach (string group in _data.Index.Groups)
        {
            var pages = Enumerable.Range(0, _data.Pages.Count).Where(i => _data.Index.Pages[i].Group == group).ToList();
            if (pages.Count == 0)
                continue;
            TreeItem header = _tree.CreateItem(root);
            header.SetText(0, group);
            header.SetSuffix(0, pages.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            header.SetSelectable(0, false);
            header.SetCustomFont(0, MenuStyle.TitleFont);
            header.SetCustomFontSize(0, 17);
            header.SetMetadata(0, -1);
            header.SetCustomColor(0, _look.Ink);
            header.Collapsed = group is not ("Guides" or "Jobs" or GuidebookGenerated.Group);
            foreach (int i in pages)
            {
                TreeItem item = _tree.CreateItem(header);
                item.SetText(0, _data.Index.Pages[i].Title);
                item.SetMetadata(0, i);
                _treeItems[i] = item;
            }
        }
    }

    private void OnTreeSelected()
    {
        if (_selecting || _tree.GetSelected() is not TreeItem item || item.GetMetadata(0).AsInt32() is int page && page < 0)
            return;
        Navigate(() => _nav.Open(item.GetMetadata(0).AsInt32()));
    }

    // a click on a group's name folds or opens it (its pages are the selectable items)
    private void OnTreeInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click && _tree.GetItemAtPosition(click.Position) is TreeItem item
            && item.GetMetadata(0).AsInt32() < 0)
        {
            item.Collapsed = !item.Collapsed;
            _tree.AcceptEvent();
        }
    }

    private void HighlightInTree()
    {
        if (!_treeItems.TryGetValue(_nav.Page, out TreeItem item))
            return;
        _selecting = true;
        item.GetParent().Collapsed = false;
        item.Select(0);
        _tree.ScrollToItem(item, true);
        _selecting = false;
    }

    // ---- the page

    private void Navigate(Func<bool> move)
    {
        if (_nav != null && move())
            ShowPage();
    }

    private void GoBack() => Navigate(() => _nav.Back());

    private void GoForward() => Navigate(() => _nav.Forward());

    private void Follow(string meta) => Navigate(() => _nav.Follow(meta));

    private GuidebookPage PageAt(int page) => page == _controlsPage ? GuidebookGenerated.Controls(_options.Bindings, _options.ControlPreset)
        : page == _settingsPage && _settings != null ? GuidebookGenerated.Settings(_settings())
        : _data.Pages[page];

    private void ShowPage()
    {
        int index = _nav.Page;
        GuidebookPageInfo info = _data.Index.Pages[index];
        GuidebookPage page = PageAt(index);
        bool own = GuidebookGenerated.IsGenerated(info);
        _pageTitle.Text = info.Title;
        _shownTitle = own ? null : info.Title;
        _meta.Text = own ? info.Group + "  ·  the game's own page, made from its data" : info.Group + (string.IsNullOrEmpty(info.Modified) ? "" : "  ·  last edited on the wiki " + info.Modified);
        _crumbs.Text = info.Group + "  ›  " + info.Title;
        _foot.Text = page.Foot ?? "";
        _back.Disabled = !_nav.CanGoBack;
        _forward.Disabled = !_nav.CanGoForward;
        UpdateStar();
        HighlightInTree();

        string accent = _look.Accent.ToHtml(false);
        LoadImages(page);
        foreach (Node child in _toc.GetChildren())
        {
            _toc.RemoveChild(child);
            child.QueueFree();
        }
        var tocTitle = new Label { Text = "ON THIS PAGE" };
        tocTitle.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        tocTitle.AddThemeFontSizeOverride("font_size", 11);
        tocTitle.AddThemeColorOverride("font_color", _look.Dim);
        _toc.AddChild(tocTitle);
        bool any = false;
        // the page as blocks: each section's heading, then its text, each made once here (the find bar marks them, RenderBody draws them)
        _shown = page;
        UpdatePagePanel();
        _blocks.Clear();
        for (int s = 0; s < page.Sections.Count; s++)
        {
            GuidebookSection section = page.Sections[s];
            _blocks.Add(GuidebookData.Escape(section.Heading ?? ""));
            _blocks.Add(GuidebookImages.Clickable(Colorize(FitImages(GuidebookTables.Compact(section.Text)), accent)));
            if (string.IsNullOrEmpty(section.Heading))
                continue;
            any = true;
            int at = s;
            var entry = new Button { Text = section.Heading, Flat = true, Alignment = HorizontalAlignment.Left, FocusMode = FocusModeEnum.None, ClipText = true, TooltipText = section.Heading };
            entry.AddThemeFontOverride("font", ThemeDB.FallbackFont);
            entry.AddThemeFontSizeOverride("font_size", 13);
            entry.AddThemeColorOverride("font_color", _look.Dim);
            entry.AddThemeColorOverride("font_hover_color", _look.Ink);
            entry.AddThemeConstantOverride("h_separation", 0);
            foreach (string state in new[] { "normal", "hover", "pressed", "focus" })
                entry.AddThemeStyleboxOverride(state, new StyleBoxFlat { BgColor = Colors.Transparent, ContentMarginLeft = Math.Max(0, section.Level - 2) * 12, ContentMarginTop = 2, ContentMarginBottom = 2 });
            entry.Pressed += () => ScrollToSection(at);
            _toc.AddChild(entry);
        }
        _tocPanel.Visible = any;
        int target = _nav.Section;
        _find = new GuidebookFind(_blocks);
        if (FindOpen)
            _find.Search(_findBox.Text, 2 * target); // the bar stays open: the query again, from the section shown
        (_queryChanged, _findDue) = (false, 0);
        UpdateFindCount();
        RenderBody();
        _body.ScrollToLine(0);
        string loose = _nav.LooseAnchor;
        int restore = _restoreLine;
        _restoreLine = -1;
        Callable.From(() => // once the text is laid out
        {
            if (restore >= 0)
                _body.ScrollToParagraph(Math.Min(restore, Math.Max(0, _body.GetParagraphCount() - 1)));
            else if (_find.Current >= 0)
                ScrollToMatch(_find.Matches[_find.Current]);
            else if (loose != null && _find.FindAnchor(loose) is GuidebookFindMatch row)
                ScrollToMatch(row); // a link to a table row's or a list item's anchor: where its words are
            else
                ScrollToSection(target);
        }).CallDeferred();
    }

    // The page's blocks into the label: a blank line above each heading (not right under a heading with no text of its own), the heading in
    // the title font, then the text; the find bar's matches marked. Records where each section and block starts.
    private void RenderBody()
    {
        GuidebookPage page = _shown;
        _body.Clear();
        _sectionParagraphs.Clear();
        _blockParagraphs.Clear();
        const string background = "ffe58a", current = "ff9632", ink = "101010"; // pale yellow, the current one orange: dark text reads on both in every theme
        _marked = _find != null && _find.Matches.Count > 0;
        string Block(int b) => _marked ? _find.Marked(b, background, current, ink) : _blocks[b];
        for (int s = 0; s < page.Sections.Count; s++)
        {
            GuidebookSection section = page.Sections[s];
            if (s > 0)
                _body.Newline();
            bool heading = !string.IsNullOrEmpty(section.Heading);
            if (heading && s > 0 && !string.IsNullOrWhiteSpace(page.Sections[s - 1].Text))
                _body.Newline();
            int at = Math.Max(0, _body.GetParagraphCount() - 1);
            _sectionParagraphs.Add(at);
            _blockParagraphs.Add(at);
            if (heading)
            {
                int size = section.Level <= 2 ? 24 : section.Level == 3 ? 20 : 17;
                _body.PushFont(MenuStyle.TitleFont, _options.Guidebook.Scaled(size));
                _body.PushColor(section.Level <= 2 ? _look.Ink : _look.Ink.Lerp(_look.Dim, 0.25f));
                _body.AppendText(Block(2 * s));
                _body.Pop();
                _body.Pop();
                _body.Newline();
            }
            _blockParagraphs.Add(Math.Max(0, _body.GetParagraphCount() - 1));
            _body.AppendText(Block(2 * s + 1));
        }
        if (page.Sections.Count == 0)
            _body.AddText("This page is empty on the wiki.");
    }

    private void ScrollToSection(int section)
    {
        if (section <= 0 || section >= _sectionParagraphs.Count)
            _body.ScrollToLine(0);
        else
            _body.ScrollToParagraph(_sectionParagraphs[section]);
    }

    private static readonly Regex ImageTag = new(@"\[img width=(\d+) height=(\d+)\](" + Regex.Escape(GuidebookImages.ResPrefix) + @"[^\[\]]+)\[/img\]", RegexOptions.Compiled);

    // The widest picture the page shows at its size (GuidebookImages.PageSize); a wider one is drawn smaller (LoadImages makes it that size).
    // shortcut: measured when the page opens; a page left open while the window is resized keeps its pictures' sizes until it is opened again.
    private int MaxImageWidth => (int)Math.Max(200, (_body.Size.X > 0 ? _body.Size.X : Size.X - SideWidth - TocWidth - 60) - 24);

    private (int Width, int Height) Fit(int width, int height)
    {
        (width, height) = GuidebookImages.PageSize(width, height);
        int max = MaxImageWidth;
        return width <= max ? (width, height) : (max, Math.Max(1, (int)Math.Round(height * (double)max / width)));
    }

    // every [img] at its fitted size; one whose file was not read (LoadImages) is taken out, so the page shows nothing in its place and the
    // label never asks Godot's loader for a file it cannot load
    private string FitImages(string bbcode) => ImageTag.Replace(bbcode, m =>
    {
        if (!_images.ContainsKey(m.Groups[3].Value))
            return "";
        (int w, int h) = Fit(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        return $"[img width={w} height={h}]{m.Groups[3].Value}[/img]";
    });

    // links in the theme's accent, underlined (the label underlines no link itself: a picture made clickable, GuidebookImages.Clickable, is not)
    private static string Colorize(string bbcode, string accent) => bbcode.Replace("[url=", "[color=#" + accent + "][u][url=").Replace("[/url]", "[/url][/u][/color]");

    /// <summary>
    /// The page's pictures from the files (Godot does not import the folder): each is read once, made the largest size the page draws it at when
    /// that is smaller than the picture (nearest-neighbour for the PNG pixel art, never scaled up, GuidebookImages.TextureSize), or the largest
    /// size for a WebP screenshot (smooth, also when enlarged), and put in Godot's resource cache under the path the page's [img] names, where the label finds it and scales
    /// it to each tag's size. Only the open page's pictures are kept.
    /// </summary>
    private void LoadImages(GuidebookPage page)
    {
        var drawn = new Dictionary<string, List<(int Width, int Height)>>(StringComparer.Ordinal);
        foreach (GuidebookSection section in page.Sections)
        {
            foreach (Match m in ImageTag.Matches(section.Text))
            {
                string path = m.Groups[3].Value;
                if (!drawn.TryGetValue(path, out var sizes))
                    drawn[path] = sizes = new List<(int Width, int Height)>();
                sizes.Add(Fit(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)));
            }
        }
        var keep = new Dictionary<string, (Texture2D Texture, string Sizes)>(StringComparer.Ordinal);
        foreach ((string path, List<(int Width, int Height)> sizes) in drawn)
        {
            string key = string.Join(";", sizes.Distinct().OrderBy(x => x));
            if (_images.TryGetValue(path, out var had) && had.Sizes == key)
            {
                keep[path] = had;
                continue;
            }
            string file = GuidebookImages.FileOf(_wiki.Folder, path);
            if (file == null || !File.Exists(file))
                continue; // a missing picture shows nothing in its place
            Image image = Image.LoadFromFile(file);
            if (image == null || image.IsEmpty())
                continue;
            bool photo = file.EndsWith(".webp", StringComparison.OrdinalIgnoreCase);
            if (photo && sizes.Max(x => x.Width) is int pw && pw != image.GetWidth())
                image.Resize(pw, sizes.Max(x => x.Height), Image.Interpolation.Lanczos); // enlarged smoothly: the label's nearest filter would make it blocky
            else if (!photo && GuidebookImages.TextureSize(image.GetWidth(), image.GetHeight(), sizes) is (int w, int h))
                image.Resize(w, h, Image.Interpolation.Nearest);
            ImageTexture texture = ImageTexture.CreateFromImage(image);
            texture.TakeOverPath(path);
            keep[path] = (texture, key);
        }
        _images = keep;
    }

    // ---- the search palette

    private void BuildPalette()
    {
        _overlay = new Control { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        _overlay.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                ClosePalette(); // a click beside the palette
        };
        _overlay.AddChild(new ColorRect { Color = new Color(0.02f, 0.03f, 0.05f, 0.55f), MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1 });
        _paletteBox = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        _overlay.AddChild(_paletteBox);
        var column = new VBoxContainer();
        _paletteBox.AddChild(column);
        var input = new HBoxContainer();
        _query = new LineEdit { PlaceholderText = "Search pages, sections and text…", SizeFlagsHorizontal = SizeFlags.ExpandFill, Flat = true, CaretBlink = true, MaxLength = 200 };
        _query.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _query.AddThemeFontSizeOverride("font_size", 18);
        _query.TextChanged += _ => RequestSearch(false);
        _query.GuiInput += OnQueryKey;
        input.AddChild(_query);
        input.AddChild(Small("Esc"));
        column.AddChild(input);
        _resultsScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 360) };
        _results = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _results.AddThemeConstantOverride("separation", 0);
        _resultsScroll.AddChild(_results);
        column.AddChild(_resultsScroll);
        var foot = new HBoxContainer();
        foot.AddThemeConstantOverride("separation", 16);
        foot.AddChild(Small("↑ ↓ choose"));
        foot.AddChild(Small("Enter open"));
        foot.AddChild(Small("Esc close"));
        foot.AddChild(_stat = Small(""));
        column.AddChild(foot);
        AddChild(_overlay);
        _overlay.Resized += PlacePalette;
    }

    private void PlacePalette()
    {
        float width = Mathf.Min(760, _overlay.Size.X - 32);
        _paletteBox.Size = new Vector2(width, 0);
        _paletteBox.Position = new Vector2((_overlay.Size.X - width) / 2f, Mathf.Round(_overlay.Size.Y * 0.08f));
        _resultsScroll.CustomMinimumSize = new Vector2(0, Mathf.Max(120, _overlay.Size.Y * 0.6f));
    }

    public bool PaletteOpen => _overlay.Visible;

    private void OpenPalette(string text)
    {
        _overlay.Visible = true;
        PlacePalette();
        _query.Text = text;
        _query.CaretColumn = text.Length;
        _requests.Cancel(); // a new palette: nothing from before is shown or opened
        _query.GrabFocus();
        RequestSearch(true);
    }

    private void ClosePalette()
    {
        if (!_overlay.Visible)
            return;
        _overlay.Visible = false;
        _query.ReleaseFocus();
        _pendingQuery = null;
        _requests.Cancel(); // Enter pressed while searching does not open anything once the palette is closed
    }

    // ---- searching off the main thread: a typed query waits SearchDelay for the next key, then runs on the thread pool; only the latest
    // query's results are shown (an older search that finishes later is dropped), and Enter pressed meanwhile opens its first result

    private const ulong SearchDelayMsec = 100;
    private string _pendingQuery;
    private ulong _pendingSince;
    private Task<(int Serial, string Query, List<GuidebookHit> Hits)> _searching;
    private readonly GuidebookSearchRequests _requests = new();

    private void RequestSearch(bool now)
    {
        string query = GuidebookPalette.Trim(_query.Text);
        _requests.TextChanged(keepOpen: now); // a search still running is for an older text
        if (_palette == null)
        {
            ShowResults(); // still loading
            return;
        }
        if (query.Length == 0)
        {
            _pendingQuery = null;
            _requests.Cancel();
            _palette.Show("", null);
            ShowResults();
            return;
        }
        _pendingQuery = query;
        _pendingSince = now ? 0 : Time.GetTicksMsec();
        StepSearch();
    }

    private bool SearchBusy => _pendingQuery != null || _searching != null;

    private void StepSearch()
    {
        if (_pendingQuery != null && _search != null && Time.GetTicksMsec() - _pendingSince >= SearchDelayMsec)
        {
            int serial = _requests.Serial;
            string query = _pendingQuery;
            GuidebookSearch search = _search;
            _pendingQuery = null;
            _searching = Task.Run(() => (serial, query, search.Search(query)));
        }
        if (_searching == null || !_searching.IsCompleted)
            return;
        Task<(int Serial, string Query, List<GuidebookHit> Hits)> done = _searching;
        _searching = null;
        if (done.IsFaulted)
        {
            GD.PrintErr($"[anomaly] guidebook: search failed: {done.Exception?.GetBaseException().Message}");
            return;
        }
        (bool show, bool open) = _requests.Finished(done.Result.Serial, SearchBusy, _overlay.Visible);
        if (!show)
            return; // a newer text was typed since, or the palette was closed
        _palette.Show(done.Result.Query, done.Result.Hits);
        ShowResults();
        if (open)
            OpenChosen();
    }

    private void ShowResults()
    {
        foreach (Node child in _results.GetChildren())
        {
            _results.RemoveChild(child);
            child.QueueFree();
        }
        if (_palette == null)
        {
            _results.AddChild(Padded(Small(_loadError == null ? "Loading the guidebook…" : "The guidebook could not be loaded.", true)));
            _stat.Text = "";
            return;
        }
        if (_palette.ShowsSuggestions)
        {
            var empty = new VBoxContainer();
            var text = new Label { Text = "Type what you want to know. Pages, sections and the text inside them are searched; spelling mistakes are fine.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            text.AddThemeFontOverride("font", ThemeDB.FallbackFont);
            text.AddThemeColorOverride("font_color", _look.Dim);
            empty.AddChild(text);
            var tries = new HFlowContainer();
            foreach (string suggestion in GuidebookPalette.Suggestions)
                tries.AddChild(SmallButton(suggestion, () => OpenPalette(suggestion)));
            empty.AddChild(tries);
            _results.AddChild(Padded(empty));
            _stat.Text = $"{_data.Pages.Count} pages, {_search.DocumentCount} sections";
            return;
        }
        if (_palette.Results.Count == 0)
        {
            _results.AddChild(Padded(Small("Nothing found for \"" + _palette.Query + "\". Try fewer words.", true)));
            _stat.Text = "";
            return;
        }
        string accent = _look.Accent.ToHtml(false), dim = _look.Dim.ToHtml(false);
        for (int n = 0; n < _palette.Results.Count; n++)
        {
            GuidebookHit hit = _palette.Results[n];
            GuidebookPageInfo info = _data.Index.Pages[hit.Page];
            GuidebookSection section = _data.Pages[hit.Page].Sections[hit.Section];
            var row = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand };
            row.AddThemeStyleboxOverride("panel", RowBox(n == _palette.Selected));
            var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            var title = new StringBuilder("[b]").Append(GuidebookData.Escape(info.Title)).Append("[/b]");
            if (!string.IsNullOrEmpty(section.Heading))
                title.Append(" [color=#").Append(accent).Append("]› ").Append(GuidebookData.Escape(section.Heading)).Append("[/color]");
            if (hit.Via != null)
                title.Append(" [color=#").Append(accent).Append("](also \"").Append(GuidebookData.Escape(hit.Via)).Append("\")[/color]");
            title.Append("   [color=#").Append(dim).Append("][font_size=12]").Append(GuidebookData.Escape(info.Group)).Append("[/font_size][/color]");
            lines.AddChild(Rich(title.ToString(), 15));
            lines.AddChild(Rich(Marked(hit.Excerpt, hit.Marks, accent), 13, _look.Dim));
            row.AddChild(lines);
            int index = n;
            row.GuiInput += e =>
            {
                if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && _palette.Choose(index))
                    OpenChosen();
            };
            _results.AddChild(row);
        }
        _stat.Text = $"{_palette.Results.Count} results";
        Callable.From(KeepChosenInView).CallDeferred();
    }

    private void KeepChosenInView()
    {
        if (_palette != null && _palette.Selected < _results.GetChildCount() && _results.GetChild(_palette.Selected) is Control chosen)
            _resultsScroll.EnsureControlVisible(chosen);
    }

    private void SelectResult(int delta)
    {
        if (_palette == null || _palette.Results.Count == 0)
            return;
        int before = _palette.Selected;
        _palette.Move(delta);
        if (_results.GetChild(before) is PanelContainer old)
            old.AddThemeStyleboxOverride("panel", RowBox(false));
        if (_results.GetChild(_palette.Selected) is PanelContainer now)
            now.AddThemeStyleboxOverride("panel", RowBox(true));
        KeepChosenInView();
    }

    private void OpenChosen()
    {
        if (!_overlay.Visible || _palette?.Chosen is not GuidebookHit hit)
            return;
        ClosePalette();
        Navigate(() => _nav.Open(hit.Page, hit.Section));
    }

    private void OnQueryKey(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key)
            return;
        switch (key.PhysicalKeycode)
        {
            case Key.Down:
                SelectResult(1);
                break;
            case Key.Up:
                SelectResult(-1);
                break;
            case Key.Enter or Key.KpEnter:
                if (_palette == null || SearchBusy)
                {
                    _requests.Enter(); // the results of what is typed now are on their way
                    if (_pendingQuery != null)
                        _pendingSince = 0;
                }
                else
                    OpenChosen();
                break;
            default:
                return;
        }
        _query.AcceptEvent();
    }

    // Ctrl+K opens the search and Ctrl+F the find bar; Esc closes the search, the picture or the find bar, else the window (before the game's
    // Esc, which would open the menu); the text size, history and mouse keys are ReadingInput's
    public override void _Input(InputEvent e)
    {
        if (!Visible)
            return;
        if (ReadingInput(e))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (e is not InputEventKey { Pressed: true, Echo: false } key)
            return;
        if (key.PhysicalKeycode == Key.Escape && !key.ShiftPressed)
        {
            if (_overlay.Visible)
                ClosePalette();
            else if (PictureOpen)
                ClosePicture();
            else if (FindOpen)
                CloseFind();
            else
                Close();
            GetViewport().SetInputAsHandled();
        }
        else if (key.PhysicalKeycode == Key.K && (key.CtrlPressed || key.MetaPressed) && !_overlay.Visible)
        {
            ClosePicture();
            OpenPalette("");
            GetViewport().SetInputAsHandled();
        }
        else if (key.PhysicalKeycode == Key.F && (key.CtrlPressed || key.MetaPressed) && !_overlay.Visible)
        {
            ClosePicture();
            OpenFind(null);
            GetViewport().SetInputAsHandled();
        }
    }

    // ---- the look

    private void ApplyTheme()
    {
        UiTheme theme = InterfaceThemes.Current;
        _look = LookOf(theme);
        AddThemeStyleboxOverride("panel", Box(_look.Window, _look.Line, 1, 0));
        MenuStyle.Restyle(_titleBar, theme);
        Theme = MenuStyle.ThemeFor(theme);
        _bar.AddThemeStyleboxOverride("panel", Box(_look.Window.Lightened(0.04f), _look.Line, 0, 6, bottom: 1));
        _crumbs.AddThemeColorOverride("font_color", _look.Dim);
        _crumbs.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _crumbs.AddThemeFontSizeOverride("font_size", 13);
        _side.AddThemeStyleboxOverride("panel", Box(_look.Side, _look.Line, 0, 6, right: 1));
        _tocPanel.AddThemeStyleboxOverride("panel", Box(_look.Window, _look.Line, 0, 12, left: 1));
        _footPanel.AddThemeStyleboxOverride("panel", Box(_look.Window, _look.Line, 0, 6, top: 1));
        _foot.AddThemeColorOverride("font_color", _look.Dim);
        StyleWikiPanel();
        _meta.AddThemeColorOverride("font_color", _look.Dim);
        _pageTitle.AddThemeColorOverride("font_color", _look.Ink);

        _searchBox.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _searchBox.AddThemeFontSizeOverride("font_size", 13);
        _searchBox.AddThemeColorOverride("font_color", _look.Dim);
        _searchBox.AddThemeColorOverride("font_hover_color", _look.Ink);
        _searchBox.AddThemeStyleboxOverride("normal", Box(_look.Input, _look.Line, 1, 8, radius: 4));
        _searchBox.AddThemeStyleboxOverride("hover", Box(_look.Input, _look.Accent, 1, 8, radius: 4));
        _searchBox.AddThemeStyleboxOverride("pressed", Box(_look.Input, _look.Accent, 1, 8, radius: 4));

        _tree.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        _tree.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        _tree.AddThemeStyleboxOverride("selected", Box(_look.Selected, _look.Selected, 0, 0, radius: 4));
        _tree.AddThemeStyleboxOverride("selected_focus", Box(_look.Selected, _look.Selected, 0, 0, radius: 4));
        _tree.AddThemeStyleboxOverride("hovered", Box(_look.Selected with { A = 0.45f }, _look.Selected, 0, 0, radius: 4));
        _tree.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _tree.AddThemeFontSizeOverride("font_size", 13);
        _tree.AddThemeColorOverride("font_color", _look.Dim);
        _tree.AddThemeColorOverride("font_hovered_color", _look.Ink);
        _tree.AddThemeColorOverride("font_selected_color", _look.Ink);
        _tree.AddThemeColorOverride("children_hl_line_color", Colors.Transparent);
        _tree.AddThemeColorOverride("relationship_line_color", Colors.Transparent);
        _tree.AddThemeColorOverride("parent_hl_line_color", Colors.Transparent);
        _tree.AddThemeColorOverride("guide_color", Colors.Transparent);
        foreach (TreeItem header in _tree.GetRoot()?.GetChildren() ?? new Godot.Collections.Array<TreeItem>())
            header.SetCustomColor(0, _look.Ink);

        ApplyTextSize();
        _findBar.AddThemeStyleboxOverride("panel", Box(_look.Input, _look.Accent with { A = 0.6f }, 1, 6, radius: 4));
        _findCount.AddThemeColorOverride("font_color", _look.Dim);
        _findBox.AddThemeColorOverride("font_color", _look.Ink);
        _findBox.AddThemeColorOverride("font_placeholder_color", _look.Dim);
        Font body = ThemeDB.FallbackFont;
        var slant = new Transform2D(new Vector2(1, 0), new Vector2(0.2f, 1), Vector2.Zero);
        _body.AddThemeFontOverride("normal_font", body);
        _body.AddThemeFontOverride("bold_font", new FontVariation { BaseFont = body, VariationEmbolden = 0.6f });
        _body.AddThemeFontOverride("italics_font", new FontVariation { BaseFont = body, VariationTransform = slant });
        _body.AddThemeFontOverride("bold_italics_font", new FontVariation { BaseFont = body, VariationEmbolden = 0.6f, VariationTransform = slant });
        _body.AddThemeFontOverride("mono_font", new SystemFont { FontNames = new[] { "Consolas", "DejaVu Sans Mono", "Menlo", "monospace" } });
        _body.AddThemeColorOverride("default_color", _look.Ink);
        _body.AddThemeColorOverride("table_border", _look.Line);
        _body.AddThemeColorOverride("table_odd_row_bg", _look.Window.Lightened(0.03f));
        _body.AddThemeColorOverride("table_even_row_bg", _look.Window);
        _body.AddThemeConstantOverride("table_h_separation", 8);
        _body.AddThemeConstantOverride("table_v_separation", 4);
        _body.AddThemeConstantOverride("line_separation", 3);
        _body.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        _body.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());

        _paletteBox.AddThemeStyleboxOverride("panel", Box(_look.Window.Lightened(0.02f), _look.Accent with { A = 0.6f }, 1, 10, radius: 8));
        _query.AddThemeColorOverride("font_color", _look.Ink);
        _query.AddThemeColorOverride("font_placeholder_color", _look.Dim);
        foreach (Node node in _paletteBox.FindChildren("*", "Label", true, false))
            ((Label)node).AddThemeColorOverride("font_color", _look.Dim);
        if (_nav?.Page >= 0)
            ShowPage();
        if (_overlay.Visible)
            ShowResults();
    }

    public override void _EnterTree()
    {
        InterfaceThemes.Changed += ApplyTheme;
        if (_titleBar != null)
            ApplyTheme();
    }

    public override void _ExitTree()
    {
        InterfaceThemes.Changed -= ApplyTheme;
        _wiki?.Cancel(); // leaving the game stops a download; the earlier one stays
        if (Visible)
            SaveLastPlace(); // leaving the game with the window open: it opens there next time
    }

    private StyleBoxFlat RowBox(bool chosen)
    {
        StyleBoxFlat box = Box(chosen ? _look.Selected : Colors.Transparent, _look.Line with { A = 0.5f }, 0, 12, bottom: 1);
        box.ContentMarginTop = box.ContentMarginBottom = 7;
        return box;
    }

    private static StyleBoxFlat Box(Color fill, Color border, int width, float margin, int radius = 0, int left = -1, int right = -1, int top = -1, int bottom = -1)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border };
        box.BorderWidthLeft = left >= 0 ? left : width;
        box.BorderWidthRight = right >= 0 ? right : width;
        box.BorderWidthTop = top >= 0 ? top : width;
        box.BorderWidthBottom = bottom >= 0 ? bottom : width;
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(margin);
        return box;
    }

    private Label Small(string text, bool wrap = false)
    {
        var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off };
        label.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        label.AddThemeFontSizeOverride("font_size", 12);
        label.AddThemeColorOverride("font_color", _look.Dim);
        return label;
    }

    private static Control Padded(Control inner)
    {
        var margin = new MarginContainer();
        foreach (string side in new[] { "margin_left", "margin_top", "margin_right", "margin_bottom" })
            margin.AddThemeConstantOverride(side, 12);
        margin.AddChild(inner);
        return margin;
    }

    private Button SmallButton(string text, Action pressed)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
        button.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        button.AddThemeFontSizeOverride("font_size", 12);
        button.Pressed += pressed;
        return button;
    }

    private RichTextLabel Rich(string bbcode, int size, Color? color = null)
    {
        var label = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        foreach (string name in new[] { "normal_font_size", "bold_font_size" })
            label.AddThemeFontSizeOverride(name, size);
        label.AddThemeFontOverride("normal_font", ThemeDB.FallbackFont);
        label.AddThemeFontOverride("bold_font", new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.6f });
        label.AddThemeColorOverride("default_color", color ?? _look.Ink);
        label.AppendText(bbcode);
        return label;
    }

    // the excerpt with its matched words marked
    private static string Marked(string excerpt, IReadOnlyList<(int Start, int Length)> marks, string accent)
    {
        var sb = new StringBuilder();
        int at = 0;
        foreach ((int start, int length) in marks)
        {
            if (start < at || start + length > excerpt.Length)
                continue;
            sb.Append(GuidebookData.Escape(excerpt.Substring(at, start - at)));
            sb.Append("[color=#").Append(accent).Append("][b]").Append(GuidebookData.Escape(excerpt.Substring(start, length))).Append("[/b][/color]");
            at = start + length;
        }
        sb.Append(GuidebookData.Escape(excerpt.Substring(at)));
        return sb.ToString();
    }
}
