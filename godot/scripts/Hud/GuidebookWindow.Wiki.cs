using System.Globalization;
using Godot;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Client.Hud;

/// <summary>
/// The guidebook's "/tg/station wiki" panel and a page's own Download (docs/ai/specs/guidebook.md, "Downloading"), drawn from
/// <see cref="GuidebookWiki.Panel"/> and <see cref="GuidebookWiki.PageView"/>: under the contents, "Get guides from the wiki" in the accent
/// colour downloads the list of guides and every guide's text; while it runs, a progress bar and Cancel; an error in the panel itself; once
/// downloaded, how many guides, "Update the guides" and "Delete the wiki" (pressed twice). A page whose pictures are not downloaded yet shows a
/// line and "Download pictures" above its text, then its progress ("Downloading 12 of 30 pictures") and Cancel. The downloads run on the thread pool (<see cref="GuidebookWiki"/>)
/// and are only polled here.
/// </summary>
public partial class GuidebookWindow
{
    private GuidebookWiki _wiki;
    private PanelContainer _wikiPanel;
    private Label _wikiTitle, _wikiText, _wikiNote;
    private ProgressBar _wikiBar;
    private Button _wikiButton, _wikiDelete;
    private PanelContainer _pagePanel;
    private Label _pageText, _pageNote;
    private ProgressBar _pageBar;
    private Button _pageButton;

    private Control BuildWikiPanel()
    {
        _wiki = new GuidebookWiki(ShotRoot() ?? ProjectSettings.GlobalizePath(GuidebookWiki.CacheFolder), ToPicture);
        _wikiPanel = new PanelContainer();
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        _wikiPanel.AddChild(column);
        _wikiTitle = new Label { Text = "/tg/station wiki" };
        _wikiTitle.AddThemeFontOverride("font", MenuStyle.TitleFont);
        _wikiTitle.AddThemeFontSizeOverride("font_size", 17);
        column.AddChild(_wikiTitle);
        _wikiText = WikiLabel();
        column.AddChild(_wikiText);
        _wikiBar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8), Visible = false, MinValue = 0, MaxValue = 1 };
        column.AddChild(_wikiBar);
        _wikiNote = WikiLabel();
        _wikiNote.Visible = false;
        column.AddChild(_wikiNote);
        _wikiButton = new Button { FocusMode = FocusModeEnum.None };
        _wikiButton.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _wikiButton.AddThemeFontSizeOverride("font_size", 13);
        _wikiButton.Pressed += () =>
        {
            if (_wiki.Downloading)
                _wiki.Cancel();
            else if (_wiki.StartDownload(DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))
                GD.Print($"[anomaly] guidebook: listing {GuidebookWikiPages.Titles.Length} pages from {WikiClient.Host} into {_wiki.Root}");
            UpdateWikiPanel();
        };
        column.AddChild(_wikiButton);
        _wikiDelete = new Button { FocusMode = FocusModeEnum.None, Flat = true, Visible = false };
        _wikiDelete.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _wikiDelete.AddThemeFontSizeOverride("font_size", 12);
        _wikiDelete.Pressed += () =>
        {
            if (_wiki.PressDelete())
            {
                GD.Print($"[anomaly] guidebook: deleted the downloaded wiki at {_wiki.Folder}");
                StartLoading(); // the game's own pages only
            }
            else if (_wiki.Note != null && _wiki.NoteIsError)
                GD.PrintErr($"[anomaly] guidebook: {_wiki.Note}");
            UpdateWikiPanel();
        };
        column.AddChild(_wikiDelete);
        return _wikiPanel;
    }

    /// <summary>The box above a page whose text or pictures are not downloaded yet: a line, its progress bar, a note and Download.</summary>
    private Control BuildPagePanel()
    {
        _pagePanel = new PanelContainer { Visible = false };
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        _pagePanel.AddChild(column);
        _pageText = WikiLabel(0);
        column.AddChild(_pageText);
        _pageBar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8), Visible = false, MinValue = 0, MaxValue = 1 };
        column.AddChild(_pageBar);
        _pageNote = WikiLabel(0);
        _pageNote.Visible = false;
        column.AddChild(_pageNote);
        _pageButton = new Button { FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _pageButton.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        _pageButton.AddThemeFontSizeOverride("font_size", 15);
        _pageButton.Pressed += () =>
        {
            string title = _shownTitle;
            if (_wiki.DownloadingPage == title)
                _wiki.Cancel();
            else if (title != null && _wiki.StartPageDownload(title))
                GD.Print($"[anomaly] guidebook: downloading \"{title}\" from {WikiClient.Host}");
            UpdatePagePanel();
            UpdateWikiPanel();
        };
        column.AddChild(_pageButton);
        return _pagePanel;
    }

    private static Label WikiLabel(float width = SideWidth - 24)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(width, 0) };
        label.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        label.AddThemeFontSizeOverride("font_size", 12);
        return label;
    }

    private void StyleWikiPanel()
    {
        _wikiPanel.AddThemeStyleboxOverride("panel", Box(_look.Window, _look.Line, 1, 10, radius: 4));
        _wikiTitle.AddThemeColorOverride("font_color", _look.Ink);
        _wikiText.AddThemeColorOverride("font_color", _look.Dim);
        _pagePanel.AddThemeStyleboxOverride("panel", Box(_look.Window.Lightened(0.03f), _look.Accent with { A = 0.6f }, 1, 14, radius: 6));
        _pageText.AddThemeColorOverride("font_color", _look.Ink);
        UpdateWikiPanel();
        UpdatePagePanel();
    }

    // the button to press stands out: filled with the theme's accent, its text in the window's colour; otherwise the theme's own button
    private void StyleButton(Button button, bool highlight)
    {
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled" })
        {
            if (!highlight)
            {
                button.RemoveThemeStyleboxOverride(state);
                continue;
            }
            Color fill = state switch { "hover" => _look.Accent.Lightened(0.15f), "pressed" => _look.Accent.Darkened(0.15f), "disabled" => _look.Accent with { A = 0.4f }, _ => _look.Accent };
            StyleBoxFlat box = Box(fill, fill, 0, 8, radius: 4);
            box.ContentMarginLeft = box.ContentMarginRight = 14;
            button.AddThemeStyleboxOverride(state, box);
        }
        foreach (string color in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_disabled_color" })
        {
            if (highlight)
                button.AddThemeColorOverride(color, _look.Window);
            else
                button.RemoveThemeColorOverride(color);
        }
    }

    /// <summary>The panel as <see cref="GuidebookWiki.Panel"/> says (called on a change and each frame of a download).</summary>
    private void UpdateWikiPanel()
    {
        if (_wikiPanel == null)
            return;
        WikiPanelView view = _wiki.Panel(_data);
        if (_wikiText.Text != view.Text)
            _wikiText.Text = view.Text;
        _wikiText.Visible = view.Text.Length > 0;
        StyleButton(_wikiButton, view.Highlight);
        _wikiBar.Visible = view.ShowBar;
        _wikiBar.Value = view.Fill;
        _wikiButton.Text = view.Button;
        _wikiButton.Disabled = !view.ButtonEnabled;
        _wikiNote.Visible = view.Note != null;
        _wikiNote.Text = view.Note ?? "";
        _wikiNote.AddThemeColorOverride("font_color", view.NoteIsError ? _look.Accent : _look.Dim);
        _wikiDelete.Visible = view.Delete != null;
        _wikiDelete.Text = view.Delete ?? "";
        _wikiDelete.AddThemeColorOverride("font_color", _wiki.ConfirmingDelete ? _look.Accent : _look.Dim);
    }

    /// <summary>The box above the shown page as <see cref="GuidebookWiki.PageView"/> says; hidden for a page downloaded with its pictures.</summary>
    private void UpdatePagePanel()
    {
        if (_pagePanel == null)
            return;
        bool missing = _shownTitle != null && _shown != null && (_shown.NotDownloaded || _shown.MissingPictures > 0);
        _pagePanel.Visible = missing;
        if (!missing)
            return;
        WikiPanelView view = _wiki.PageView(_shownTitle, _shown);
        if (_pageText.Text != view.Text)
            _pageText.Text = view.Text;
        _pageBar.Visible = view.ShowBar;
        _pageBar.Value = view.Fill;
        _pageButton.Text = view.Button;
        _pageButton.Disabled = !view.ButtonEnabled;
        StyleButton(_pageButton, view.Highlight);
        _pageNote.Visible = view.Note != null;
        _pageNote.Text = view.Note ?? "";
        _pageNote.AddThemeColorOverride("font_color", view.NoteIsError ? _look.Accent : _look.Dim);
    }

    private void StepDownload()
    {
        WikiDownloadStep step = _wiki.StepDownload();
        switch (step)
        {
            case WikiDownloadStep.Idle:
                return;
            case WikiDownloadStep.Cancelled:
                GD.Print("[anomaly] guidebook: download cancelled");
                break;
            case WikiDownloadStep.Failed:
                GD.PrintErr($"[anomaly] guidebook: {_wiki.Note ?? _wiki.PageNote?.Text}");
                break;
            case WikiDownloadStep.Finished:
                GD.Print($"[anomaly] guidebook: {_wiki.LastResult}");
                StartLoading(); // the new contents or page, then the panel says so
                break;
        }
        UpdateWikiPanel();
        UpdatePagePanel();
    }

    /// <summary>
    /// A downloaded picture made into the guidebook's file (on the download's thread; Godot's Image is safe there): its header checked first
    /// (<see cref="WikiPictures.Sniff"/>), a GIF's first frame, scaled to at most 1,024 on its long side, and encoded again so no downloaded
    /// bytes are kept: sprites and GIFs as PNG, photos and screenshots (JPEG, WebP) as lossy WebP at quality 0.8. Null when it is not a picture.
    /// </summary>
    internal static WikiPicture ToPicture(byte[] bytes)
    {
        if (WikiPictures.Sniff(bytes) is not (WikiPictureKind kind, _, _))
            return null;
        Image image;
        if (kind == WikiPictureKind.Gif)
        {
            (int w, int h, byte[] rgba) = WikiPictures.GifFirstFrame(bytes);
            image = Image.CreateFromData(w, h, false, Image.Format.Rgba8, rgba);
        }
        else
        {
            image = new Image();
            Error error = kind switch
            {
                WikiPictureKind.Png => image.LoadPngFromBuffer(bytes),
                WikiPictureKind.Jpeg => image.LoadJpgFromBuffer(bytes),
                _ => image.LoadWebpFromBuffer(bytes),
            };
            if (error != Error.Ok)
                return null;
        }
        if (image == null || image.IsEmpty())
            return null;
        (int tw, int th) = GuidebookBuilder.TargetSize(image.GetWidth(), image.GetHeight());
        if (tw != image.GetWidth() || th != image.GetHeight())
            image.Resize(tw, th, Image.Interpolation.Lanczos);
        bool photo = kind is WikiPictureKind.Jpeg or WikiPictureKind.Webp;
        byte[] output = photo ? image.SaveWebpToBuffer(true, 0.8f) : image.SavePngToBuffer();
        return output == null || output.Length == 0 ? null : new WikiPicture(output, photo ? ".webp" : ".png", image.GetWidth(), image.GetHeight());
    }
}
