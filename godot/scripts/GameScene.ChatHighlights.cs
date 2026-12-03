using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Client;

// chat.md 7.3: tg's text highlights (Shared/Play/ChatHighlights). Each new chat line is highlighted once, for the chat window's log (and the
// say bar's chat lines, which draw the log) and for the chat lines over the view; the sound of a matching setting plays with it. The
// highlighter is made again when the options change or the server sends another player info (protocol 105); like tg, a change applies to new
// lines, and the settings' "Apply now" highlights the kept ones again.
public partial class GameScene
{
    private ChatHighlighter _highlighter;
    private PlayerInfoMessage _highlighterInfo;

    private ChatHighlighter Highlighter
    {
        get
        {
            PlayerInfoMessage info = _feed?.PlayerInfo;
            if (_highlighter == null || !ReferenceEquals(info, _highlighterInfo))
            {
                _highlighter = new ChatHighlighter(_options.Highlights, info);
                _highlighterInfo = info;
            }
            return _highlighter;
        }
    }

    // the settings changed: the next line is highlighted by them
    private void ForgetHighlighter() => _highlighter = null;

    /// <summary>A new line's highlights; the sound plays unless <paramref name="quiet"/> (a repeat counted on an earlier line, as tg plays none for it).</summary>
    private ChatHighlight HighlightNew(string plain, string html, bool quiet)
    {
        ChatHighlight highlight = Highlighter.Match(plain, html, App.NowSeconds, quiet);
        if (highlight?.Sound != null)
            _sound?.PlayOwn(highlight.Sound, highlight.Volume, vary: false); // tg: .sound 'file' volume=N
        return highlight;
    }

    // tg's "Apply now" (chatRenderer.rebuildChat): the kept lines highlighted again, newest first within a budget, without sounds
    private void RehighlightChat() => _chatLog?.Rehighlight(entry => Highlighter.Match(entry.Plain, entry.Html, quiet: true), ChatHighlighter.RehighlightBudget);
}
