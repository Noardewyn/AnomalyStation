using System.IO;
using System.Linq;
using Godot;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Client.Hud;

/// <summary>
/// The guidebook's reading aids (docs/ai/specs/guidebook.md, "Find in the page" and "Reading comfort"): the find bar over the page (Ctrl+F;
/// the matching is <see cref="GuidebookFind"/>'s), Forward beside Back (Alt+Left, Alt+Right and the mouse's side buttons over the window), the
/// page text's size (Ctrl and the wheel, Ctrl+=, Ctrl+-, Ctrl+0), the page and line the window was left at, bookmarks (the star by the title,
/// a "Bookmarks" group atop the contents) and a picture shown larger when clicked. The text size, the place and the bookmarks are kept in the
/// options file (<see cref="GuidebookOptions"/>).
/// </summary>
public partial class GuidebookWindow
{
    /// <summary>How long the find bar waits after a key before it marks the page (marking lays the page out again).</summary>
    private const ulong FindDelayMsec = 150;

    /// <summary>How long a step to the next or previous match waits for the next key (holding Enter draws the page once it is let go).</summary>
    private const ulong FindStepDelayMsec = 60;

    /// <summary>How long a text size change waits for the next one before the page is laid out again.</summary>
    private const ulong TextSizeDelayMsec = 120;

    private Action _save;
    private Button _forward, _star;
    private GuidebookPage _shown;
    private readonly List<string> _blocks = new();
    private readonly List<int> _blockParagraphs = new();
    private int _restoreLine = -1;
    private bool _marked; // the label shows the find bar's marks

    private PanelContainer _findBar;
    private LineEdit _findBox;
    private Label _findCount;
    private GuidebookFind _find;
    private ulong _findDue, _textSizeDue;
    private bool _queryChanged; // the query changed since the page was last marked

    private Control _pictureView;
    private TextureRect _picture;
    private Label _pictureCaption;
    private bool _picturePhoto;

    // ---- the find bar

    private Control BuildFindBar()
    {
        _findBar = new PanelContainer { Visible = false };
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        _findBar.AddChild(row);
        _findBox = new LineEdit { PlaceholderText = "Find in this page", SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = GuidebookFind.MaxQuery, CaretBlink = true };
        _findBox.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _findBox.AddThemeFontSizeOverride("font_size", 14);
        _findBox.TextChanged += _ => OnFindText();
        _findBox.GuiInput += OnFindKey;
        row.AddChild(_findBox);
        _findCount = new Label { CustomMinimumSize = new Vector2(90, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        _findCount.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _findCount.AddThemeFontSizeOverride("font_size", 13);
        row.AddChild(_findCount);
        Button previous = SmallButton("↑", () => FindStep(-1)), next = SmallButton("↓", () => FindStep(1)), close = SmallButton("×", CloseFind);
        previous.TooltipText = "Previous match (Shift+Enter or Up)";
        next.TooltipText = "Next match (Enter or Down)";
        close.TooltipText = "Close (Esc)";
        row.AddChild(previous);
        row.AddChild(next);
        row.AddChild(close);
        return _findBar;
    }

    private bool FindOpen => _findBar?.Visible == true;

    /// <summary>Opens the find bar (with <paramref name="text"/> when given, else what it had) and searches the page at once.</summary>
    private void OpenFind(string text)
    {
        _findBar.Visible = true;
        if (text != null)
            _findBox.Text = text;
        _findBox.GrabFocus();
        _findBox.SelectAll();
        if (_find == null)
            return;
        _find.Search(_findBox.Text, TopBlock());
        UpdateFindCount();
        _findDue = 0;
        RenderFind();
    }

    private void CloseFind()
    {
        if (!FindOpen)
            return;
        _findBar.Visible = false;
        _findBox.ReleaseFocus();
        _findDue = 0;
        _queryChanged = false;
        _find?.Search("");
        UpdateFindCount();
        // what the label shows decides, not the last query: marks of an earlier query whose redraw was still pending must go too
        if (_marked)
            RedrawKeepingScroll(); // the marks go, the place stays
    }

    // a key in the box: the matches are counted at once, the page is marked when the typing pauses
    private void OnFindText()
    {
        if (_find == null)
            return;
        _find.Search(_findBox.Text, TopBlock());
        UpdateFindCount();
        _queryChanged = true;
        _findDue = Time.GetTicksMsec() + FindDelayMsec;
    }

    private void OnFindKey(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key)
            return;
        switch (key.PhysicalKeycode)
        {
            case Key.Enter or Key.KpEnter:
                FindStep(key.ShiftPressed ? -1 : 1);
                break;
            case Key.Down:
                FindStep(1);
                break;
            case Key.Up:
                FindStep(-1);
                break;
            default:
                return;
        }
        _findBox.AcceptEvent();
    }

    // Enter right after typing shows the query's current match at once; after that it moves to the next, and the page is marked again when
    // the steps pause (the count shows each step at once)
    private void FindStep(int delta)
    {
        if (_find == null || _find.Matches.Count == 0)
            return;
        if (!_queryChanged)
        {
            if (delta > 0)
                _find.Next();
            else
                _find.Previous();
        }
        UpdateFindCount();
        _findDue = Time.GetTicksMsec() + (_queryChanged ? 0 : FindStepDelayMsec);
    }

    private void UpdateFindCount() => _findCount.Text = _find?.Status ?? "";

    // the page drawn again with the matches marked, the current one in view
    private void RenderFind()
    {
        _queryChanged = false;
        if (_shown == null)
            return;
        if (_find.Current < 0)
        {
            RedrawKeepingScroll();
            return;
        }
        RenderBody();
        GuidebookFindMatch match = _find.Matches[_find.Current];
        Callable.From(() => ScrollToMatch(match)).CallDeferred();
    }

    private void RedrawKeepingScroll()
    {
        if (_shown == null || !_marked && (_find == null || _find.Matches.Count == 0))
            return; // nothing marked before or now: the page is as it should be
        double at = _body.GetVScrollBar().Value;
        RenderBody();
        Callable.From(() => _body.GetVScrollBar().Value = at).CallDeferred();
    }

    /// <summary>
    /// Scrolls so the match is a third of the way down the page: its paragraph's place, and in a paragraph of many lines (a table is one) as
    /// far into it as the match is into its text.
    /// </summary>
    private void ScrollToMatch(GuidebookFindMatch match)
    {
        if (_find == null || match.Block >= _blockParagraphs.Count)
            return;
        (int inBlock, double fraction) = _find.Place(match);
        int count = _body.GetParagraphCount();
        int paragraph = Math.Min(count - 1, _blockParagraphs[match.Block] + inBlock);
        float top = _body.GetParagraphOffset(paragraph);
        float bottom = paragraph + 1 < count ? _body.GetParagraphOffset(paragraph + 1) : _body.GetContentHeight();
        float y = top + (float)fraction * Math.Max(0, bottom - top);
        _body.GetVScrollBar().Value = Math.Max(0, y - _body.Size.Y / 3);
    }

    // the label's paragraph at the top of the view
    private int TopParagraph()
    {
        int count = _body.GetParagraphCount();
        if (count <= 1)
            return 0;
        double at = _body.GetVScrollBar().Value;
        int low = 0, high = count - 1;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (_body.GetParagraphOffset(mid) <= at + 1)
                low = mid;
            else
                high = mid - 1;
        }
        return low;
    }

    // the block at the top of the view (a new query starts from there)
    private int TopBlock()
    {
        int top = TopParagraph(), block = 0;
        for (int b = 0; b < _blockParagraphs.Count && _blockParagraphs[b] <= top; b++)
            block = b;
        return block;
    }

    // ---- the text size

    private void ApplyTextSize()
    {
        foreach (string name in new[] { "normal_font_size", "bold_font_size", "italics_font_size", "bold_italics_font_size", "mono_font_size" })
            _body.AddThemeFontSizeOverride(name, _options.Guidebook.Scaled(15));
    }

    private void SetTextSize(int percent)
    {
        if (percent < 0 || percent == _options.Guidebook.TextSizePercent)
            return;
        _options.Guidebook.TextSizePercent = percent;
        _textSizeDue = Time.GetTicksMsec() + TextSizeDelayMsec;
    }

    // ---- bookmarks

    private Button BuildStar()
    {
        _star = new Button { Text = "☆", Flat = true, FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        _star.AddThemeFontSizeOverride("font_size", 26);
        _star.Pressed += ToggleBookmark;
        return _star;
    }

    private void UpdateStar()
    {
        bool marked = _nav != null && _nav.Page >= 0 && _options.Guidebook.IsBookmarked(_data.Index.Pages[_nav.Page].Title);
        _star.Text = marked ? "★" : "☆";
        _star.TooltipText = marked ? "Remove the bookmark" : "Bookmark this page";
        _star.AddThemeColorOverride("font_color", marked ? _look.Accent : _look.Dim);
        _star.AddThemeColorOverride("font_hover_color", _look.Accent);
    }

    private void ToggleBookmark()
    {
        if (_nav == null || _nav.Page < 0)
            return;
        _options.Guidebook.Toggle(_data.Index.Pages[_nav.Page].Title);
        _save?.Invoke();
        BuildTree();
        HighlightInTree();
        UpdateStar();
    }

    // the "Bookmarks" group atop the contents, only when there are some (a bookmark of a page the guidebook no longer has is kept, not shown)
    private void AddBookmarks(TreeItem root)
    {
        var pages = _options.Guidebook.Bookmarks.Select(t => _nav?.FindPage(t) ?? -1).Where(p => p >= 0).ToList();
        if (pages.Count == 0)
            return;
        TreeItem header = _tree.CreateItem(root);
        header.SetText(0, "Bookmarks");
        header.SetSuffix(0, pages.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        header.SetSelectable(0, false);
        header.SetCustomFont(0, MenuStyle.TitleFont);
        header.SetCustomFontSize(0, 17);
        header.SetMetadata(0, -1);
        header.SetCustomColor(0, _look.Ink);
        foreach (int page in pages)
        {
            TreeItem item = _tree.CreateItem(header);
            item.SetText(0, _data.Index.Pages[page].Title);
            item.SetMetadata(0, page);
        }
    }

    // ---- the place the window was left at

    private void SaveLastPlace()
    {
        if (_data == null || _nav == null || _nav.Page < 0)
            return;
        _options.Guidebook.LastPage = _data.Index.Pages[_nav.Page].Title;
        _options.Guidebook.LastLine = TopParagraph();
        _save?.Invoke();
    }

    // ---- a picture shown larger

    private void OnMeta(string meta)
    {
        if (meta != null && meta.StartsWith(GuidebookImages.PictureLink, StringComparison.Ordinal))
            ShowPicture(meta.Substring(GuidebookImages.PictureLink.Length));
        else
            Follow(meta);
    }

    private void BuildPictureView()
    {
        _pictureView = new Control { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        _pictureView.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right })
                ClosePicture();
        };
        _pictureView.AddChild(new ColorRect { Color = new Color(0.02f, 0.03f, 0.05f, 0.82f), MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1 });
        _picture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
        _pictureView.AddChild(_picture);
        _pictureCaption = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        _pictureCaption.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _pictureCaption.AddThemeFontSizeOverride("font_size", 13);
        _pictureView.AddChild(_pictureCaption);
        AddChild(_pictureView);
        _pictureView.Resized += PlacePicture;
    }

    private bool PictureOpen => _pictureView?.Visible == true;

    /// <summary>
    /// A page's picture (its [img] path) over the window, as large as fits nine tenths of it (GuidebookImages.ViewSize: pixel art by whole
    /// numbers and sharp, photos and large pictures smooth, a picture larger than the window made smaller); it fits again when the window resizes.
    /// </summary>
    private void ShowPicture(string path)
    {
        string file = GuidebookImages.FileOf(_wiki.Folder, path);
        if (file == null || !File.Exists(file))
            return;
        Image image = Image.LoadFromFile(file);
        if (image == null || image.IsEmpty())
            return;
        _picture.Texture = ImageTexture.CreateFromImage(image);
        _picturePhoto = file.EndsWith(".webp", StringComparison.OrdinalIgnoreCase); // the download keeps photos and screenshots as WebP
        _pictureCaption.Text = $"{Path.GetFileNameWithoutExtension(file).Replace('_', ' ')}  ·  {image.GetWidth()} × {image.GetHeight()}  ·  click or Esc to close";
        _pictureCaption.AddThemeColorOverride("font_color", _look.Dim);
        _pictureView.Visible = true;
        PlacePicture();
    }

    private void PlacePicture()
    {
        if (_picture.Texture is not Texture2D texture)
            return;
        Vector2 room = _pictureView.Size * 0.9f - new Vector2(0, 40); // the caption's line below it
        (int w, int h, bool smooth) = GuidebookImages.ViewSize(texture.GetWidth(), texture.GetHeight(), (int)room.X, (int)room.Y, _picturePhoto);
        _picture.TextureFilter = smooth ? TextureFilterEnum.Linear : TextureFilterEnum.Nearest;
        var size = new Vector2(w, h);
        _picture.Size = size;
        _picture.Position = ((_pictureView.Size - size) / 2f - new Vector2(0, 12)).Floor();
        _pictureCaption.Size = new Vector2(_pictureView.Size.X, 20);
        _pictureCaption.Position = new Vector2(0, _picture.Position.Y + _picture.Size.Y + 10);
    }

    private void ClosePicture()
    {
        if (!PictureOpen)
            return;
        _pictureView.Visible = false;
        _picture.Texture = null;
    }

    // ---- each frame: the find bar's marks and the text size, once their keys pause

    private void StepReading()
    {
        ulong now = Time.GetTicksMsec();
        if (_findDue != 0 && now >= _findDue)
        {
            _findDue = 0;
            RenderFind();
        }
        if (_textSizeDue != 0 && now >= _textSizeDue)
        {
            _textSizeDue = 0;
            _save?.Invoke();
            if (_shown == null)
            {
                ApplyTextSize();
                return;
            }
            int top = TopParagraph();
            ApplyTextSize();
            RenderBody();
            Callable.From(() => _body.ScrollToParagraph(Math.Min(top, Math.Max(0, _body.GetParagraphCount() - 1)))).CallDeferred();
        }
    }

    /// <summary>
    /// The window's own keys and buttons besides Esc, Ctrl+K and Ctrl+F: Alt+Left and Alt+Right and the mouse's side buttons over the window go
    /// back and forward; Ctrl with the wheel over the page, or with =, - or 0, changes the text size. True when it took the event.
    /// </summary>
    private bool ReadingInput(InputEvent e)
    {
        if (_overlay.Visible || _nav == null)
            return false;
        if (e is InputEventMouseButton { Pressed: true } click)
        {
            if (click.ButtonIndex is MouseButton.Xbutton1 or MouseButton.Xbutton2 && GetGlobalRect().HasPoint(click.GlobalPosition))
            {
                if (click.ButtonIndex == MouseButton.Xbutton1)
                    GoBack();
                else
                    GoForward();
                return true;
            }
            if (click.CtrlPressed && click.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && _body.GetGlobalRect().HasPoint(click.GlobalPosition))
            {
                SetTextSize(GuidebookOptions.TextSizeAfter(_options.Guidebook.TextSizePercent, click.ButtonIndex == MouseButton.WheelUp ? 1 : -1));
                return true;
            }
            return false;
        }
        if (e is not InputEventKey { Pressed: true } key)
            return false;
        if (key.AltPressed && !key.CtrlPressed && !key.Echo && key.PhysicalKeycode is Key.Left or Key.Right)
        {
            if (key.PhysicalKeycode == Key.Left)
                GoBack();
            else
                GoForward();
            return true;
        }
        if ((key.CtrlPressed || key.MetaPressed) && !key.AltPressed && GuidebookOptions.TextSizeAfterKey(key.PhysicalKeycode.ToString(), _options.Guidebook.TextSizePercent) is int size and >= 0)
        {
            SetTextSize(size);
            return true;
        }
        return false;
    }
}
