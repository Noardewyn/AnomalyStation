using System.Linq;
using System.Text.RegularExpressions;

namespace Anomaly.Client.Shared.Speech;

// D319: the chat translator, opt-in. Another player's words in a chat line (a say or radio line's quote, an OOC line's message) are
// translated on the client into the language the player picked, by Hy-MT3 (D363) downloaded like the speech models, told how to translate
// the station's jargon. The line shows the translation, the original line under it a little smaller. Engine-free: no Godot API here (it
// is compiled into tests/Anomaly.Server.Tests too).
public static class ChatTranslation
{
    /// <summary>
    /// Tencent's Hy-MT3 1.8B (Apache-2.0), a model made only for translation, in llama.cpp's GGUF at 4 bits: 102 languages, each straight
    /// into another, and terms it is told how to translate.
    /// </summary>
    public static readonly SpeechModel Model = new("hy-mt3-1.8b", "Hy-MT3 1.8B by Tencent, Apache-2.0 (translation)",
        "https://huggingface.co/tencent/Hy-MT3-1.8B-GGUF/resolve/02969629feae5b30a9c084179517a5de188f8862/", new[]
        {
            new SpeechModelFile("Hy-MT3-1.8B-Q4_K_M.gguf", "bae6e591103654ff43ef0de7d1492f6e6df1f955505f6bb2cc52e86fc399a942", 1348432160),
            new SpeechModelFile("LICENSE.txt", "7a3099d9e85efe74232548b47874c3fafe71c96c", 9673),
        });

    /// <summary>The model files of the translator before Hy-MT3, deleted from the user folder when found.</summary>
    public static bool IsObsoleteFolder(string folder) => folder.StartsWith("opus-mt-", StringComparison.Ordinal);

    /// <summary>The languages chat can be translated into: every speech language (Hy-MT3 has them all).</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> Targets = SpeechLanguages.All;

    public static bool IsTarget(string code) => Targets.Any(t => t.Code == code);

    private static readonly IReadOnlyList<string> Codes = SpeechLanguages.All.Select(l => l.Code).ToList();

    /// <summary><paramref name="text"/> has letters and is not in <paramref name="target"/> already.</summary>
    public static bool NeedsTranslation(string text, string target) => SpeechLanguages.Detect(text, Codes) is string source && source != target;

    /// <summary>
    /// The request to the model, in Hy-MT3's own templates: the glossary's terms found in <paramref name="text"/> with how to translate
    /// them, then the text and the language to put it into.
    /// </summary>
    public static string Prompt(string text, string target)
    {
        string name = Targets.First(t => t.Code == target).Name;
        List<string> terms = TermsIn(text, target);
        string reference = terms.Count == 0 ? "" : "Reference the following translations:\n" + string.Join('\n', terms) + "\n\n";
        return reference + $"Translate the following text into {name}. Note that you must ONLY output the translated result without any additional explanation:\n\n{text}";
    }

    /// <summary>The glossary's lines for the words of <paramref name="text"/>: "word translates to term", the term in the target language.</summary>
    public static List<string> TermsIn(string text, string target)
    {
        var lines = new List<string>();
        foreach (Match word in WordPattern.Matches(text))
        {
            string lower = word.Value.ToLowerInvariant();
            foreach (Term term in Glossary)
            {
                if (!term.Words.Any(w => w.EndsWith('*') ? lower.StartsWith(w[..^1], StringComparison.Ordinal) : lower == w))
                    continue;
                string translation = target == "ru" ? term.Ru : term.En;
                string line = $"{word.Value} translates to {translation}";
                if (!string.Equals(word.Value, translation, StringComparison.OrdinalIgnoreCase) && !lines.Contains(line, StringComparer.OrdinalIgnoreCase))
                    lines.Add(line);
                break;
            }
        }
        return lines;
    }

    private static readonly Regex WordPattern = new(@"[\p{L}&]+", RegexOptions.CultureInvariant);

    /// <summary>A station term: its English and Russian names and the words players write for it (a trailing * takes any ending).</summary>
    private sealed record Term(string En, string Ru, params string[] Words);

    // SS13's jargon, which a general translator reads as other words ("СБ" as "SB", "maint" as nothing). Languages other than Russian
    // get the English name: the station's places and jobs are English in the game.
    private static readonly Term[] Glossary =
    {
        new("Security", "СБ", "сб", "сбшник*", "sec", "secoff*", "security"),
        new("Head of Security", "глава службы безопасности", "гсб", "hos"),
        new("Head of Personnel", "глава персонала", "хоп", "hop", "гп"),
        new("Chief Medical Officer", "главврач", "гв", "главврач*", "cmo"),
        new("Chief Engineer", "старший инженер", "си", "ce"),
        new("Research Director", "директор исследований", "рд", "rd"),
        new("Quartermaster", "квартирмейстер", "км", "qm"),
        new("Captain", "капитан", "кэп*", "cap", "capt"),
        new("maintenance tunnels", "техтоннели", "техтоннел*", "техи", "техах", "техам", "техами", "техов", "maint*"),
        new("Medbay", "медбей", "медбе*", "medbay"),
        new("Cargo", "карго", "карго", "cargo"),
        new("Brig", "бриг", "бриг*", "brig"),
        new("Research and Development", "РнД", "рнд", "rnd", "r&d"),
        new("Engineering", "инженерный отдел", "инжа", "инженерк*", "engi", "engie"),
        new("ID card", "ID-карта", "айди*", "id", "ids"),
        new("AI", "ИИ", "ии", "ai"),
        new("cyborg", "борг", "борг*", "borg*"),
        new("supermatter", "суперматерия", "см", "суперматери*", "sm", "supermatter"),
        new("emitter", "эмиттер", "эмиттер*", "emitter*"),
        new("jumpsuit", "комбинезон", "комбез*", "jumpsuit*"),
        new("Syndicate", "Синдикат", "синди*", "syndie*", "syndi"),
        new("traitor", "предатель", "трейтор*", "предател*", "traitor*", "tator*"),
        new("changeling", "генокрад", "генокрад*", "ling", "lings", "changeling*"),
        new("nuclear operatives", "ядерные оперативники", "нюк*", "nukie*", "nukeop*", "nukeops"),
        new("greytide", "грейтайд", "грейтайд*", "greytide*", "tider*"),
        new("assistant", "ассистент", "ассистент*", "assistant*", "asst"),
        new("the clown", "клоун", "клоун*", "clown*"),
    };

    /// <summary>Two texts with the same letters and digits, case aside (a translation that changed nothing is not shown).</summary>
    public static bool Same(string a, string b) => Letters(a) == Letters(b);

    /// <summary>
    /// <paramref name="quote"/> is one of the player's own lines: its letters are in one they <paramref name="sent"/> (which still holds the
    /// say prefix: ";", ":h", "#").
    /// </summary>
    public static bool Mine(string quote, IEnumerable<string> sent)
    {
        string heard = Letters(quote);
        return heard.Length > 0 && sent.Any(s => Letters(s).Contains(heard, StringComparison.Ordinal));
    }

    private static string Letters(string text) => new(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>
    /// The words a player wrote in a chat line of <paramref name="type"/>: a local, radio or dead chat line's quote (tg's say_quote:
    /// <c>Name says, "words"</c>) or an OOC line's message (<c>OOC: Key: words</c>).
    /// </summary>
    public static bool TryWords(string type, string plain, out int start, out int length)
    {
        start = length = 0;
        if (string.IsNullOrEmpty(plain))
            return false;
        if (type is ChatLog.TypeLocalChat or ChatLog.TypeRadio or ChatLog.TypeDeadChat)
        {
            int open = plain.IndexOf('"'), close = plain.LastIndexOf('"');
            if (open < 0 || close <= open + 1)
                return false;
            (start, length) = (open + 1, close - open - 1);
            return true;
        }
        if (type == ChatLog.TypeOoc)
        {
            int prefix = plain.IndexOf(": ", StringComparison.Ordinal);
            int key = prefix < 0 ? -1 : plain.IndexOf(": ", prefix + 2, StringComparison.Ordinal);
            if (key < 0 || key + 2 >= plain.Length)
                return false;
            (start, length) = (key + 2, plain.Length - key - 2);
            return true;
        }
        return false;
    }

    /// <summary>
    /// The words in a runechat's maptext (tg's chatmessage: <c>&lt;span style='color: …'&gt;&lt;span class='center …'&gt;words&lt;/span&gt;&lt;/span&gt;</c>,
    /// the words HTML with tg's emphasis tags in them); an emote's is not taken. The pictures in front of the words (the language icon,
    /// <see cref="RunechatModel.PicturesOf"/>) are not words: they stay in front of the translation.
    /// </summary>
    public static bool TryMaptextWords(string maptext, out int start, out int length)
    {
        start = length = 0;
        int classes = maptext?.IndexOf("class='center", StringComparison.Ordinal) ?? -1;
        int open = classes < 0 ? -1 : maptext.IndexOf('>', classes);
        if (open < 0 || maptext.AsSpan(classes, open - classes).Contains("emote", StringComparison.Ordinal))
            return false;
        int close = maptext.IndexOf("</span>", open, StringComparison.Ordinal);
        if (close <= open + 1)
            return false;
        while (open + 1 < close && maptext.AsSpan(open + 1).StartsWith("<img", StringComparison.OrdinalIgnoreCase) && maptext.IndexOf('>', open + 1) is int end and > 0 && end < close)
            open = end;
        if (close <= open + 1)
            return false;
        (start, length) = (open + 1, close - open - 1);
        return true;
    }

    /// <summary>How big and how opaque the original line under a translation is drawn (the owner, 2026-11-05: set apart from the translation).</summary>
    public const float OriginalScale = 0.7f, OriginalAlpha = 0.55f;

    /// <summary>A style of the original line: smaller and fainter.</summary>
    public static ChatStyle Faded(ChatStyle style) =>
        style with { Scale = style.Scale * OriginalScale, Rgba = (style.Rgba & 0xFFFFFF00) | (uint)MathF.Round((style.Rgba & 0xFF) * OriginalAlpha) };

    /// <summary>
    /// The translated line: <paramref name="plain"/> with its words (<paramref name="start"/>, <paramref name="length"/>) replaced by
    /// <paramref name="translated"/>, its styles and links moved to fit (a link in the words is gone), then on the next line the original,
    /// in its styles <see cref="Faded"/> and without links.
    /// </summary>
    public static (string Plain, List<ChatSpan> Spans, List<ChatLink> Links) Compose(string plain, IReadOnlyList<ChatSpan> spans,
        IReadOnlyList<ChatLink> links, int start, int length, string translated)
    {
        int end = start + length, delta = translated.Length - length;
        string main = plain[..start] + translated + plain[end..];
        // an edge before the words stays, one after them moves by the change in length, one inside them goes to their start or new end
        int Move(int at, bool opening) => at <= start ? at : at >= end ? at + delta : opening ? start : start + translated.Length;
        var styled = new List<ChatSpan>();
        foreach (ChatSpan span in spans ?? Array.Empty<ChatSpan>())
        {
            int from = Move(span.Start, true), to = Move(span.Start + span.Length, false);
            if (to > from)
                styled.Add(span with { Start = from, Length = to - from });
        }
        var linked = (links ?? Array.Empty<ChatLink>()).Where(l => l.Start + l.Length <= start || l.Start >= end)
            .Select(l => l.Start >= end ? l with { Start = l.Start + delta } : l).ToList();
        int origin = main.Length + 1;
        int at = 0;
        foreach (ChatSpan span in (spans ?? Array.Empty<ChatSpan>()).OrderBy(s => s.Start))
        {
            if (span.Start > at)
                styled.Add(new ChatSpan(origin + at, span.Start - at, Faded(ChatStyles.Base)));
            styled.Add(new ChatSpan(origin + span.Start, span.Length, Faded(span.Style)));
            at = Math.Max(at, span.Start + span.Length);
        }
        if (at < plain.Length)
            styled.Add(new ChatSpan(origin + at, plain.Length - at, Faded(ChatStyles.Base)));
        return (main + "\n" + plain, styled, linked);
    }
}
