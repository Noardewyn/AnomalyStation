using System.Globalization;
using Godot;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Client.Hud;

/// <summary>
/// The guidebook's "/tg/station wiki" panel (docs/ai/specs/guidebook.md, "Downloading"), drawn from <see cref="GuidebookWiki.Panel"/>: under the
/// contents, it says the wiki's pages are downloaded from the wiki only when asked and that this sends the player's IP address to that site,
/// with "Download the wiki"; while downloading, a progress bar ("Downloading 120 of 324 pages") and Cancel; an error in the panel itself;
/// once downloaded, the day and "Download again". The download runs on the thread pool (<see cref="GuidebookWiki"/>) and is only polled here.
/// </summary>
public partial class GuidebookWindow
{
    private GuidebookWiki _wiki;
    private PanelContainer _wikiPanel;
    private Label _wikiTitle, _wikiText, _wikiNote;
    private ProgressBar _wikiBar;
    private Button _wikiButton;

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
                GD.Print($"[anomaly] guidebook: downloading {GuidebookWikiPages.Titles.Length} pages from {WikiClient.Host} into {_wiki.Root}");
            UpdateWikiPanel();
        };
        column.AddChild(_wikiButton);
        return _wikiPanel;
    }

    private static Label WikiLabel()
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(SideWidth - 24, 0) };
        label.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        label.AddThemeFontSizeOverride("font_size", 12);
        return label;
    }

    private void StyleWikiPanel()
    {
        _wikiPanel.AddThemeStyleboxOverride("panel", Box(_look.Window, _look.Line, 1, 10, radius: 4));
        _wikiTitle.AddThemeColorOverride("font_color", _look.Ink);
        _wikiText.AddThemeColorOverride("font_color", _look.Dim);
        UpdateWikiPanel();
    }

    /// <summary>The panel as <see cref="GuidebookWiki.Panel"/> says (called on a change and each frame of a download).</summary>
    private void UpdateWikiPanel()
    {
        if (_wikiPanel == null)
            return;
        WikiPanelView view = _wiki.Panel(_data);
        if (_wikiText.Text != view.Text)
            _wikiText.Text = view.Text;
        _wikiBar.Visible = view.ShowBar;
        _wikiBar.Value = view.Fill;
        _wikiButton.Text = view.Button;
        _wikiButton.Disabled = !view.ButtonEnabled;
        _wikiNote.Visible = view.Note != null;
        _wikiNote.Text = view.Note ?? "";
        _wikiNote.AddThemeColorOverride("font_color", view.NoteIsError ? _look.Accent : _look.Dim);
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
                GD.PrintErr($"[anomaly] guidebook: {_wiki.Note}");
                break;
            case WikiDownloadStep.Finished:
                WikiDownloadResult result = _wiki.LastResult;
                GD.Print($"[anomaly] guidebook: downloaded {result.Pages} pages and {result.Pictures} pictures ({result.SkippedPages.Count} pages and "
                    + $"{result.SkippedPictures} pictures left out)");
                foreach (string page in result.SkippedPages)
                    GD.Print($"[anomaly] guidebook: not downloaded: {page}");
                StartLoading(); // the new pages, then the panel says so
                break;
        }
        UpdateWikiPanel();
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
