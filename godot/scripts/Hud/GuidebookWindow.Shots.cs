using System.Diagnostics;
using Godot;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Client.Hud;

/// <summary>
/// The guidebook's scripted shots (docs/ai/specs/guidebook.md, "Shots"), read once when the window is built:
/// <c>ANOMALY_SHOT_GUIDEBOOK=Title[#Anchor]</c> opens the window at that page once it has loaded; <c>ANOMALY_SHOT_GUIDEBOOK_ROOT=DIR</c> reads
/// the downloaded wiki from DIR/wiki instead of the user data folder (a converted copy to compare); <c>ANOMALY_SHOT_GUIDEBOOK_FIND=TEXT</c>
/// opens the find bar with that text and <c>ANOMALY_SHOT_GUIDEBOOK_FIND_NEXT=N</c> presses Enter N times; <c>ANOMALY_SHOT_GUIDEBOOK_PICTURE=N</c>
/// shows the page's Nth clickable picture (1 is the first) larger. Bookmarks and the text size come from <c>--option guidebook.NAME=VALUE</c>.
/// The page's build and layout times are printed. Nothing is downloaded: a shot only reads what is on disk.
/// </summary>
public partial class GuidebookWindow
{
    private string _shotPage;

    private static string ShotRoot()
    {
        string root = System.Environment.GetEnvironmentVariable("ANOMALY_SHOT_GUIDEBOOK_ROOT");
        return string.IsNullOrWhiteSpace(root) ? null : root;
    }

    private void ShotSetup()
    {
        _shotPage = System.Environment.GetEnvironmentVariable("ANOMALY_SHOT_GUIDEBOOK");
        if (string.IsNullOrWhiteSpace(_shotPage))
        {
            _shotPage = null;
            return;
        }
        Callable.From(Open).CallDeferred();
    }

    // once the pages are loaded: the shot's page, its find text and its picture
    private void ShotLoaded()
    {
        if (_shotPage == null)
            return;
        string meta = GuidebookData.LinkPrefix + _shotPage;
        _shotPage = null;
        var watch = Stopwatch.StartNew();
        Follow(meta);
        long built = watch.ElapsedMilliseconds;
        _body.GetContentHeight(); // the layout, to time it
        GD.Print($"[anomaly] guidebook shot: opened {meta}: built in {built} ms, laid out in {watch.ElapsedMilliseconds - built} ms");

        string find = System.Environment.GetEnvironmentVariable("ANOMALY_SHOT_GUIDEBOOK_FIND");
        if (!string.IsNullOrEmpty(find))
        {
            watch.Restart();
            OpenFind(find);
            _body.GetContentHeight();
            GD.Print($"[anomaly] guidebook shot: find \"{find}\": {_find.Status}, marked and laid out in {watch.ElapsedMilliseconds} ms");
            _ = int.TryParse(System.Environment.GetEnvironmentVariable("ANOMALY_SHOT_GUIDEBOOK_FIND_NEXT"), out int steps);
            for (int i = 0; i < steps; i++)
            {
                watch.Restart();
                FindStep(1);
                RenderFind(); // at once, not when the steps pause
                _findDue = 0;
                _body.GetContentHeight();
                GD.Print($"[anomaly] guidebook shot: next: {_find.Status}, marked and laid out in {watch.ElapsedMilliseconds} ms");
            }
        }
        if (int.TryParse(System.Environment.GetEnvironmentVariable("ANOMALY_SHOT_GUIDEBOOK_PICTURE"), out int nth) && nth > 0)
        {
            int at = -1;
            string text = string.Concat(_blocks);
            for (int i = 0; i < nth; i++)
                at = text.IndexOf("[url=" + GuidebookImages.PictureLink, at + 1, StringComparison.Ordinal);
            if (at >= 0)
            {
                int from = at + 5 + GuidebookImages.PictureLink.Length;
                Callable.From(() => ShowPicture(text.Substring(from, text.IndexOf(']', from) - from))).CallDeferred();
            }
        }
    }
}
