using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared.Maptext;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// chat.md section 7.3. Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// A port of tgui-panel's text highlighting: settings/types.ts (HighlightSetting), settings/atoms.ts (defaultHighlightSetting),
// settings/use-highlights.ts (add, update, remove), settings/constants.ts (WARN_AFTER_HIGHLIGHT_AMT), settings/TextHighlight.tsx
// (HIGHLIGHT_SOUND_OPTIONS, extractRegex) and chat/renderer.tsx (setHighlight, setJob, setCharacter, matchesFilters, and processBatch's
// highlight pass with isRadioChannelName, splitRadioChannelLabel, isSelfActionMessage and the sound's cooldown). Beyond tg, Starlight's
// automatic name and job entry (Content.Client/UserInterface/Systems/Chat/ChatUIController.Highlighting.cs, the name's parts, and
// Resources/Locale/en-US/chat/highlights.ftl, the job words, here keyed by tg's job titles).
// tg highlights each text node of a message's DOM; the chat here is a line's plain text in styled runs (HtmlText), so a match is found in the
// line's plain text and drawn as runs of its own over the line's styles (Apply): a match may run across a style or a link, and no player's
// word ever reaches markup (the window and the chat lines draw runs, not BBCode).
// Original copyright and license: tgui-panel, Aleksej Komarov 2020 and tgstation contributors, MIT (tgui/packages/tgui-panel). See
// ../tgstation/LICENSE. The automatic entry: Space Station 14 (Space Wizards Federation, MIT) as carried by Starlight
// (https://github.com/ss14Starlight/space-station-14; MIT, partly the Starlight License, which asks for this attribution); see CREDITS.md.

/// <summary>tg's <c>HighlightSetting</c> (settings/types.ts): one entry of the chat's text highlights.</summary>
public sealed class HighlightSetting
{
    /// <summary>tg's <c>defaultHighlightSetting.highlightColor</c>.</summary>
    public const string DefaultColor = "#ffdd44";

    /// <summary>tg's comma-separated words; <c>/.../</c> is a regular expression (<c>highlightText</c>).</summary>
    public string Text { get; set; } = "";

    /// <summary>tg's <c>highlightColor</c>: a CSS colour (#rgb, #rrggbb or a name).</summary>
    public string Color { get; set; } = DefaultColor;

    /// <summary>tg's <c>highlightWholeMessage</c> (on by default).</summary>
    public bool WholeMessage { get; set; } = true;

    /// <summary>tg's <c>matchWord</c> ("Exact"): whole words only; a regular expression overrides it.</summary>
    public bool MatchWord { get; set; }

    /// <summary>tg's <c>matchCase</c>.</summary>
    public bool MatchCase { get; set; }

    /// <summary>tg's <c>enabled</c>.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>tg's <c>playSound</c>.</summary>
    public bool PlaySound { get; set; }

    /// <summary>tg's <c>soundFile</c>: one of <see cref="ChatHighlightOptions.Sounds"/>.</summary>
    public string SoundFile { get; set; } = ChatHighlightOptions.DefaultSound;

    /// <summary>tg's <c>soundVolume</c>, 0 to 100 per cent (tg's 0 to 1; 0.5 by default).</summary>
    public int SoundVolumePercent { get; set; } = 50;

    /// <summary>tg's <c>jobFilter</c>: comma-separated job titles the setting is limited to; empty: every job.</summary>
    public string JobFilter { get; set; } = "";

    /// <summary>tg's <c>characterFilter</c>: the character names the setting is limited to; empty: every character.</summary>
    public List<string> CharacterFilter { get; set; } = new();

    /// <summary>Whether this is tg's default setting as made (no words, the default colour and options).</summary>
    public bool IsDefault => Text.Length == 0 && Color == DefaultColor && WholeMessage && !MatchWord && !MatchCase && Enabled && !PlaySound
        && SoundFile == ChatHighlightOptions.DefaultSound && SoundVolumePercent == 50 && JobFilter.Length == 0 && CharacterFilter.Count == 0;

    /// <summary>tg's TextHighlight.tsx <c>extractRegex</c> over the whole text: true when the text is a /.../ that does not compile (the box is drawn red).</summary>
    public bool RegexInvalid
    {
        get
        {
            string text = Text ?? "";
            if (text.Length < 2 || text[0] != '/' || text[^1] != '/')
                return false;
            string expr = text.Substring(1, text.Length - 2);
            if (ChatHighlighter.OneCharacter.IsMatch(expr))
                return false;
            return ChatHighlighter.Compile("(" + expr + ")", false) == null;
        }
    }
}

/// <summary>
/// The chat's text highlights in the options file (<see cref="PlayOptions.Highlights"/>), as <c>highlight.NAME=VALUE</c> lines: tg's settings
/// (<c>highlight.N.text</c>, <c>.color</c>, <c>.flags</c>, <c>.sound</c>, <c>.volume</c>, <c>.jobs</c>, <c>.characters</c>, N from 1) and the automatic
/// name and job entry (<c>highlight.auto</c>, <c>highlight.auto_color</c>). The defaults (tg's one empty setting, the automatic entry on in its
/// colour) write no line.
/// </summary>
public sealed class ChatHighlightOptions
{
    /// <summary>tg's <c>WARN_AFTER_HIGHLIGHT_AMT</c>: from this many settings the panel warns of the cost.</summary>
    public const int WarnAfter = 10;

    /// <summary>The most settings kept (tg has no cap; each one is a regular expression run over every line).</summary>
    public const int MaxSettings = 32;

    /// <summary>The most characters of a setting's words.</summary>
    public const int MaxTextChars = 1024;

    /// <summary>The most characters of a setting's job filter.</summary>
    public const int MaxJobFilterChars = 256;

    /// <summary>The most names in a setting's character filter, and the most characters of each (tg's MAX_NAME_LEN is 42).</summary>
    public const int MaxCharacters = 16, MaxCharacterChars = 64;

    /// <summary>The automatic entry's colour by default (Starlight's).</summary>
    public const string DefaultAutoColor = "#17FFC1";

    /// <summary>tg's default highlight sound.</summary>
    public const string DefaultSound = "sound/misc/highlight_sounds/Beep.ogg";

    /// <summary>tg's <c>HIGHLIGHT_SOUND_OPTIONS</c> (TextHighlight.tsx): the label and the file of each sound a setting may play.</summary>
    public static readonly (string Label, string File)[] Sounds =
    {
        ("Beep", DefaultSound),
        ("Pillow Hit", "sound/items/pillow/pillow_hit.ogg"),
        ("Coin Flip", "sound/items/coinflip.ogg"),
        ("Pen Click", "sound/items/pen_click.ogg"),
        ("Rattling Keys", "sound/items/rattling_keys.ogg"),
        ("Honk!", "sound/items/bikehorn.ogg"),
    };

    /// <summary>tg's settings, in order; tg keeps at least its default one (use-highlights.ts removeHighlight).</summary>
    public List<HighlightSetting> Settings { get; } = new() { new HighlightSetting() };

    /// <summary>The automatic name and job entry is on (<c>highlight.auto</c>).</summary>
    public bool Auto { get; set; } = true;

    /// <summary>The automatic entry's colour (<c>highlight.auto_color</c>).</summary>
    public string AutoColor { get; set; } = DefaultAutoColor;

    /// <summary>tg's addHighlight: a default setting at the end; false when <see cref="MaxSettings"/> are kept.</summary>
    public bool Add()
    {
        if (Settings.Count >= MaxSettings)
            return false;
        Settings.Add(new HighlightSetting());
        return true;
    }

    /// <summary>tg's removeHighlight: the setting goes; the last one leaves tg's default setting in its place.</summary>
    public void Remove(HighlightSetting setting)
    {
        Settings.Remove(setting);
        if (Settings.Count == 0)
            Settings.Add(new HighlightSetting());
    }

    /// <summary>A setting's words as kept: no line breaks, at most <see cref="MaxTextChars"/>.</summary>
    public static string CleanText(string text, int max = MaxTextChars)
    {
        string flat = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
        return flat.Length > max ? flat.Substring(0, max) : flat;
    }

    /// <summary>A character filter's name as kept: no line breaks or bars (the file's separator), at most <see cref="MaxCharacterChars"/>; null when empty.</summary>
    public static string CleanName(string name)
    {
        string flat = CleanText(name, MaxCharacterChars).Replace('|', ' ').Trim();
        return flat.Length == 0 ? null : flat;
    }

    public void AppendTo(StringBuilder sb)
    {
        var c = CultureInfo.InvariantCulture;
        if (!Auto)
            sb.Append("highlight.auto=off\n");
        if (AutoColor != DefaultAutoColor)
            sb.Append("highlight.auto_color=").Append(AutoColor).Append('\n');
        if (Settings.Count == 1 && Settings[0].IsDefault)
            return;
        for (int i = 0; i < Settings.Count; i++)
        {
            HighlightSetting s = Settings[i];
            string key = "highlight." + (i + 1).ToString(c) + ".";
            sb.Append(key).Append("text=").Append(s.Text).Append('\n');
            sb.Append(key).Append("color=").Append(s.Color).Append('\n');
            var flags = new List<string>();
            if (s.Enabled) flags.Add("enabled");
            if (s.WholeMessage) flags.Add("whole");
            if (s.MatchWord) flags.Add("word");
            if (s.MatchCase) flags.Add("case");
            if (s.PlaySound) flags.Add("sound");
            sb.Append(key).Append("flags=").Append(string.Join(',', flags)).Append('\n');
            sb.Append(key).Append("sound=").Append(s.SoundFile).Append('\n');
            sb.Append(key).Append("volume=").Append(s.SoundVolumePercent.ToString(c)).Append('\n');
            sb.Append(key).Append("jobs=").Append(s.JobFilter).Append('\n');
            sb.Append(key).Append("characters=").Append(string.Join('|', s.CharacterFilter)).Append('\n');
        }
    }

    /// <summary>Sets one option by its name after <c>highlight.</c>; false with the problem when the name or value is wrong (the line is skipped).</summary>
    public bool TrySet(string name, string value, out string problem)
    {
        problem = null;
        value ??= "";
        switch (name)
        {
            case "auto" when value is "on" or "off":
                Auto = value == "on";
                return true;
            case "auto":
                problem = "expected on or off";
                return false;
            case "auto_color" when MaptextMarkup.TryColor(value, out _):
                AutoColor = value;
                return true;
            case "auto_color":
                problem = "expected a colour (#rrggbb)";
                return false;
        }
        int dot = name.IndexOf('.');
        if (dot <= 0 || !int.TryParse(name.AsSpan(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out int index) || index < 1 || index > MaxSettings)
        {
            problem = "unknown option";
            return false;
        }
        HighlightSetting probe = new();
        if (!TrySetField(probe, name.Substring(dot + 1), value, out problem))
            return false;
        while (Settings.Count < index)
            Settings.Add(new HighlightSetting());
        return TrySetField(Settings[index - 1], name.Substring(dot + 1), value, out problem);
    }

    private static bool TrySetField(HighlightSetting s, string field, string value, out string problem)
    {
        problem = null;
        switch (field)
        {
            case "text":
                if (value.Length > MaxTextChars)
                {
                    problem = "the words are over " + MaxTextChars + " characters";
                    return false;
                }
                s.Text = value;
                return true;
            case "color":
                if (!MaptextMarkup.TryColor(value, out _))
                {
                    problem = "expected a colour (#rrggbb)";
                    return false;
                }
                s.Color = value;
                return true;
            case "flags":
            {
                string[] words = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (words.Any(w => w is not ("enabled" or "whole" or "word" or "case" or "sound")))
                {
                    problem = "expected flags from enabled, whole, word, case and sound";
                    return false;
                }
                s.Enabled = words.Contains("enabled");
                s.WholeMessage = words.Contains("whole");
                s.MatchWord = words.Contains("word");
                s.MatchCase = words.Contains("case");
                s.PlaySound = words.Contains("sound");
                return true;
            }
            case "sound":
                if (!Sounds.Any(x => x.File == value))
                {
                    problem = "expected one of tg's highlight sounds";
                    return false;
                }
                s.SoundFile = value;
                return true;
            case "volume":
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int volume) || volume > 100)
                {
                    problem = "expected 0 to 100";
                    return false;
                }
                s.SoundVolumePercent = volume;
                return true;
            case "jobs":
                if (value.Length > MaxJobFilterChars)
                {
                    problem = "the jobs are over " + MaxJobFilterChars + " characters";
                    return false;
                }
                s.JobFilter = value;
                return true;
            case "characters":
            {
                List<string> names = value.Split('|').Select(CleanName).Where(n => n != null).Distinct().ToList();
                if (names.Count > MaxCharacters)
                {
                    problem = "more than " + MaxCharacters + " characters";
                    return false;
                }
                s.CharacterFilter = names;
                return true;
            }
        }
        problem = "unknown option";
        return false;
    }
}

/// <summary>A highlighted run of a line's plain text, <see cref="Length"/> characters from <see cref="Start"/>, in the colour <see cref="Rgba"/>.</summary>
public readonly record struct HighlightMark(int Start, int Length, uint Rgba);

/// <summary>What the highlights found in one line: the marks (a later one over an earlier one), the whole line's colour (0: none) and the sound to play (null: none).</summary>
public sealed class ChatHighlight
{
    public IReadOnlyList<HighlightMark> Marks { get; init; } = Array.Empty<HighlightMark>();

    /// <summary>tg's <c>ChatMessage--highlighted</c>: the line's colour (its faint background and its left bar), 0 for none.</summary>
    public uint Whole { get; init; }

    /// <summary>The sound of the first setting that matched and plays one (tg's once per message), null for none; never for the player's own action.</summary>
    public string Sound { get; init; }

    /// <summary>The sound's volume, 0 to 100 (tg's <c>.sound volume=</c>).</summary>
    public int Volume { get; init; }
}

/// <summary>
/// tg's chat renderer's highlight parsers (setHighlight) for the player's job and character (setJob, setCharacter: tg's "player/set",
/// protocol 105), with the automatic name and job entry: <see cref="Match"/> finds a line's highlights; <see cref="Apply"/> draws them over the line's styles.
/// </summary>
public sealed class ChatHighlighter
{
    /// <summary>tg's safety check in regexParseNode: a parser with more matches in a line than this (kept or not, empty ones too) highlights none of them.</summary>
    public const int MaxMatches = 9999;

    /// <summary>
    /// How long all the settings together may match one line (<see cref="Match"/>): past it the rest of the line's matching is skipped and what the
    /// settings that finished found is kept, so a runaway expression (a player's own, run over a line any other player can write) never stalls the
    /// chat for long. The setting it cuts off highlights nothing: it never reached tg's <see cref="MaxMatches"/> check, and tg highlights all of a
    /// setting's matches or none, so a flood of matches stays unhighlighted however busy the machine is.
    /// </summary>
    public static readonly TimeSpan LineBudget = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// How long one search of a regular expression may run (running out ends the line's matching). The clock is read after every search, whatever it
    /// found, so matching a line takes at most about <see cref="LineBudget"/> plus this.
    /// </summary>
    public static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(20);

    /// <summary>How long tg's "Apply now" may highlight the kept lines again (<see cref="ChatLog.Rehighlight"/>, newest first; older ones keep what they had).</summary>
    public static readonly TimeSpan RehighlightBudget = TimeSpan.FromMilliseconds(500);

    /// <summary>tg's highlight sound cooldown (renderer.tsx HIGHLIGHT_SOUND_COOLDOWN_SECONDS).</summary>
    public const double SoundCooldownSeconds = 3;

    // tg's text highlight: the text in its colour on a 15 % background of it (Chat.scss .Chat__highlight), the whole message 8 % with a bar
    internal const uint MarkBackAlpha = 0x26, WholeBackAlpha = 0x14;

    internal static readonly Regex OneCharacter = new(@"^(\[.*\]|\\.|.)$", RegexOptions.CultureInvariant);
    private static readonly Regex Allowed = new(@"^[a-zа-яё0-9_\-$/^\[\s\]\\]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex RadioChannelLabel = new(@"^\[[^\]]+\]\s*", RegexOptions.CultureInvariant);
    private static readonly Regex SelfAction = new(@"^\s*You\b", RegexOptions.CultureInvariant);

    private sealed record Parser(bool Enabled, Regex Regex, uint Rgba, bool Whole, bool Sound, string SoundFile, int Volume, string[] Jobs, string[] Characters, bool SaidOnly);

    private readonly List<Parser> _parsers = new();
    private readonly string _job, _character;
    private double _lastSoundAt = double.NegativeInfinity;

    /// <summary>The automatic entry's words as the settings show them (quoted: whole words only), empty when it is off or has none.</summary>
    public IReadOnlyList<string> AutoWords { get; }

    /// <summary>The parsers of <paramref name="options"/> for the player's <paramref name="info"/> (tg's player/set; null: no job, no character).</summary>
    public ChatHighlighter(ChatHighlightOptions options, PlayerInfoMessage info)
    {
        _job = string.IsNullOrWhiteSpace(info?.Job) ? null : info.Job.Trim().ToLowerInvariant();
        _character = string.IsNullOrWhiteSpace(info?.Character) ? null : info.Character.Trim().ToLowerInvariant();
        foreach (HighlightSetting setting in options?.Settings ?? new List<HighlightSetting>())
        {
            if (Build(setting) is Parser parser)
                _parsers.Add(parser);
        }
        List<(string Word, bool Whole)> auto = options?.Auto == true ? AutoHighlight.Words(info?.Character, info?.Job) : new();
        AutoWords = auto.Select(w => w.Whole ? "\"" + w.Word + "\"" : w.Word).ToList();
        if (auto.Count > 0)
        {
            // Space Station 14's: the longest first, so "Security" is taken before "Sec"
            string pattern = string.Join('|', auto.OrderByDescending(w => w.Word.Length)
                .Select(w => w.Whole ? @"(?<!\w)" + Regex.Escape(w.Word) + @"(?!\w)" : Regex.Escape(w.Word)));
            MaptextMarkup.TryColor(options.AutoColor, out uint colour);
            _parsers.Add(new Parser(true, Compile("(" + pattern + ")", false), colour, false, false, null, 0, Array.Empty<string>(), Array.Empty<string>(), true));
        }
    }

    /// <summary>A pattern compiled for a line (case-insensitive unless <paramref name="matchCase"/>, bounded by <see cref="MatchTimeout"/>), null when it does not compile.</summary>
    internal static Regex Compile(string pattern, bool matchCase)
    {
        try
        {
            return new Regex(pattern, (matchCase ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant, MatchTimeout);
        }
        catch (ArgumentException)
        {
            return null; // tg: "We just reset it if it's invalid."
        }
    }

    // tg: chat/renderer.tsx setHighlight, for one setting (null: nothing to match)
    private static Parser Build(HighlightSetting setting)
    {
        string[] lines = (setting.Text ?? "").Split(',').Select(s => s.Trim())
            .Where(s => s.Length > 1 && (Allowed.IsMatch(s) || (s[0] == '/' && s[^1] == '/'))).ToArray();
        if (lines.Length == 0)
            return null;
        var expressions = new List<string>();
        var words = new List<string>();
        foreach (string line in lines)
        {
            if (line[0] == '/' && line[^1] == '/')
            {
                string expr = line.Substring(1, line.Length - 2);
                if (!OneCharacter.IsMatch(expr))
                    expressions.Add(expr);
            }
            else
                words.Add(Regex.Escape(line)); // tg: "We're not going to let regex characters fuck up our RegEx operation."
        }
        // tg: a regular expression overrides the whole-word option; the words are matched with it
        string pattern = expressions.Count > 0
            ? "(" + string.Join('|', expressions.Concat(words)) + ")"
            : words.Count > 0 ? (setting.MatchWord ? @"\b" : "") + "(" + string.Join('|', words) + ")" + (setting.MatchWord ? @"\b" : "") : null;
        if (pattern == null)
            return null;
        MaptextMarkup.TryColor(setting.Color, out uint colour);
        string[] jobs = (setting.JobFilter ?? "").Split(',').Select(s => s.Trim().ToLowerInvariant()).Where(s => s.Length > 0).ToArray();
        string[] characters = (setting.CharacterFilter ?? new List<string>()).Select(s => (s ?? "").Trim().ToLowerInvariant()).ToArray();
        return new Parser(setting.Enabled, Compile(pattern, setting.MatchCase), colour, setting.WholeMessage, setting.PlaySound,
            string.IsNullOrEmpty(setting.SoundFile) ? ChatHighlightOptions.DefaultSound : setting.SoundFile, Math.Clamp(setting.SoundVolumePercent, 0, 100), jobs, characters, false);
    }

    // tg: chat/renderer.tsx matchesFilters
    private bool MatchesFilters(Parser parser) =>
        (parser.Jobs.Length == 0 || (_job != null && parser.Jobs.Contains(_job)))
        && (parser.Characters.Length == 0 || (_character != null && parser.Characters.Contains(_character)));

    /// <summary>
    /// tg's highlight pass of a new line (<paramref name="plain"/>, from <paramref name="html"/>) at <paramref name="now"/> seconds, or null when nothing
    /// matched. A radio channel's label in the speaker's name is never highlighted (tg's isRadioChannelName); the automatic entry matches only
    /// inside what is said (tg's <c>message</c> element), never the speaker's name. The sound is that of the first matching setting that plays one,
    /// once per line, not for the player's own action ("You put on your helmet.", tg's isSelfActionMessage), and at most once in
    /// <see cref="SoundCooldownSeconds"/>; <paramref name="quiet"/> (a line highlighted again) plays none.
    /// </summary>
    public ChatHighlight Match(string plain, string html, double now = 0, bool quiet = false)
    {
        if (string.IsNullOrEmpty(plain) || _parsers.Count == 0)
            return null;
        LineRegions regions = LineRegions.Of(plain, html);
        var marks = new List<HighlightMark>();
        uint whole = 0;
        string sound = null;
        int volume = 0;
        bool sounded = false, outOfTime = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (Parser parser in _parsers)
        {
            if (outOfTime || clock.Elapsed >= LineBudget)
                break;
            if (!parser.Enabled || parser.Regex == null || !MatchesFilters(parser))
                continue;
            int before = marks.Count, found = 0;
            try
            {
                for (System.Text.RegularExpressions.Match m = parser.Regex.Match(plain); m.Success; m = m.NextMatch())
                {
                    // every match counts against tg's cap and the line's budget, kept or not (an empty one, a label's, one outside what is said)
                    if (++found > MaxMatches)
                    {
                        marks.RemoveRange(before, marks.Count - before); // tg: "Safety check to prevent permanent client crashing"
                        break;
                    }
                    int end = m.Index + m.Length;
                    if (m.Length > 0 && !regions.InLabel(m.Index, end) && !(parser.SaidOnly && (m.Index < regions.SaidStart || end > regions.SaidEnd)))
                        marks.Add(new HighlightMark(m.Index, m.Length, parser.Rgba));
                    if (clock.Elapsed >= LineBudget)
                    {
                        outOfTime = true;
                        break;
                    }
                }
            }
            catch (RegexMatchTimeoutException)
            {
                outOfTime = true; // a search ran out of its time: the line's matching ends
            }
            if (outOfTime)
                marks.RemoveRange(before, marks.Count - before); // cut off before tg's count was known: this setting highlights nothing (LineBudget)
            if (marks.Count == before)
                continue;
            if (parser.Whole)
                whole = parser.Rgba;
            // tg: plays a sound once per message if enabled
            if (parser.Sound && !sounded)
            {
                sounded = true;
                if (!quiet && !SelfAction.IsMatch(plain) && now - _lastSoundAt >= SoundCooldownSeconds)
                {
                    _lastSoundAt = now;
                    sound = parser.SoundFile;
                    volume = parser.Volume;
                }
            }
        }
        return marks.Count == 0 ? null : new ChatHighlight { Marks = marks, Whole = whole, Sound = sound, Volume = volume };
    }

    /// <summary>
    /// The runs of a line of <paramref name="length"/> characters in its <paramref name="spans"/>' styles with <paramref name="highlight"/>'s marks over
    /// them: a marked character takes its mark's colour on a faint background of it (a later mark over an earlier one), the others keep their style.
    /// The runs cover the line, in order, without gaps or overlaps.
    /// </summary>
    public static List<ChatSpan> Apply(IReadOnlyList<ChatSpan> spans, int length, ChatHighlight highlight)
    {
        var styles = new ChatStyle[length];
        Array.Fill(styles, ChatStyles.Base);
        foreach (ChatSpan span in spans ?? Array.Empty<ChatSpan>())
        {
            int from = Math.Clamp(span.Start, 0, length), to = Math.Clamp(span.Start + span.Length, 0, length);
            for (int i = from; i < to; i++)
                styles[i] = span.Style;
        }
        foreach (HighlightMark mark in highlight?.Marks ?? Array.Empty<HighlightMark>())
        {
            int from = Math.Clamp(mark.Start, 0, length), to = Math.Clamp(mark.Start + mark.Length, 0, length);
            uint back = (mark.Rgba & 0xFFFFFF00) | MarkBackAlpha;
            for (int i = from; i < to; i++)
                styles[i] = styles[i] with { Rgba = mark.Rgba | 0xFF, Bg = back };
        }
        var runs = new List<ChatSpan>();
        int start = 0;
        for (int i = 1; i <= length; i++)
        {
            if (i < length && styles[i] == styles[start])
                continue;
            runs.Add(new ChatSpan(start, i - start, styles[start]));
            start = i;
        }
        return runs;
    }

    /// <summary>Whether a style's background is a highlighted word's (<see cref="Apply"/>'s), not one of tg's chat sheet.</summary>
    public static bool IsMarkBack(uint bg) => bg != 0 && (bg & 0xFF) == MarkBackAlpha;

    /// <summary>The faint background of a highlighted whole line in <paramref name="rgba"/> (tg's 8 %).</summary>
    public static uint WholeBack(uint rgba) => (rgba & 0xFFFFFF00) | WholeBackAlpha;

    /// <summary>
    /// Where a line's speaker and words are in its plain text, from tg's HTML (say.dm compose_message: <c>&lt;span class='name'&gt;</c>, whose text
    /// starts with a radio message's "[Channel] " label, and <c>&lt;span class='message'&gt;</c>, what is said): the label's range (empty: none), the
    /// range the automatic entry may match in (what is said; empty for a line with nothing said), and on a translated line (D319: the translation,
    /// then the original under it) the label's range in the original's copy. A translated line keeps its labels, which come before the words, but
    /// what is said is not known there (empty).
    /// </summary>
    public readonly record struct LineRegions(int LabelStart, int LabelEnd, int SaidStart, int SaidEnd, int CopyLabelStart = 0, int CopyLabelEnd = 0)
    {
        // the range of private-use characters the markers are taken from; HtmlText's own marks are below it (E000, E001, E100 to F0FF)
        private const char MarkFirst = '\uF100', MarkLast = '\uF8FF';

        /// <summary>Whether <paramref name="start"/> to <paramref name="end"/> touches a radio label.</summary>
        public bool InLabel(int start, int end) =>
            (start < LabelEnd && end > LabelStart) || (start < CopyLabelEnd && end > CopyLabelStart);

        public static LineRegions Of(string plain, string html)
        {
            var none = new LineRegions(0, 0, 0, 0);
            if (string.IsNullOrEmpty(plain) || string.IsNullOrEmpty(html))
                return none;
            (int Start, int End)? name = ElementContent(html, "name"), said = ElementContent(html, "message");
            if (name == null && said == null)
                return none;
            // the HTML's own plain text, and four markers none of the line's characters is (what a player says may hold any character)
            string original = HtmlText.ToPlain(html, new List<ChatLink>(), new List<ChatSpan>());
            var taken = new bool[MarkLast - MarkFirst + 1];
            foreach (string s in new[] { html, original })
            {
                foreach (char ch in s)
                {
                    if (ch >= MarkFirst && ch <= MarkLast)
                        taken[ch - MarkFirst] = true;
                }
            }
            var marks = new char[4];
            for (int i = 0, found = 0; found < 4; i++)
            {
                if (i == taken.Length)
                    return none;
                if (!taken[i])
                    marks[found++] = (char)(MarkFirst + i);
            }
            // the HTML with a marker at each end of the two elements' contents, made plain as the line was: where they land is where the elements are
            var inserts = new List<(int At, char Mark)>();
            if (name is (int ns, int ne))
                inserts.AddRange(new[] { (ns, marks[0]), (ne, marks[1]) });
            if (said is (int ss, int se))
                inserts.AddRange(new[] { (ss, marks[2]), (se, marks[3]) });
            var marked = new StringBuilder(html);
            foreach ((int at, char mark) in inserts.OrderByDescending(x => x.At))
                marked.Insert(at, mark);
            string withMarks = HtmlText.ToPlain(marked.ToString(), new List<ChatLink>(), new List<ChatSpan>());
            var text = new StringBuilder(withMarks.Length);
            int nameStart = -1, nameEnd = -1, saidStart = -1, saidEnd = -1;
            foreach (char ch in withMarks)
            {
                if (ch == marks[0]) nameStart = text.Length;
                else if (ch == marks[1]) nameEnd = text.Length;
                else if (ch == marks[2]) saidStart = text.Length;
                else if (ch == marks[3]) saidEnd = text.Length;
                else text.Append(ch);
            }
            if (text.ToString() != original)
                return none;
            int labelStart = 0, labelEnd = 0;
            if (nameStart >= 0)
            {
                if (nameEnd < nameStart)
                    nameEnd = original.Length;
                System.Text.RegularExpressions.Match label = RadioChannelLabel.Match(original, nameStart, nameEnd - nameStart);
                if (label.Success && label.Index == nameStart)
                    (labelStart, labelEnd) = (label.Index, label.Index + label.Length);
            }
            if (plain == original)
                return saidStart >= 0 ? new LineRegions(labelStart, labelEnd, saidStart, saidEnd < saidStart ? plain.Length : saidEnd) : new LineRegions(labelStart, labelEnd, 0, 0);
            // a translated line (ChatTranslation.Compose): its text up to the label as the original's, and the original after a line break at its end
            if (labelEnd == 0)
                return none;
            bool head = plain.Length >= labelEnd && string.CompareOrdinal(plain, 0, original, 0, labelEnd) == 0;
            int copy = plain.Length - original.Length;
            bool tail = copy > 0 && plain[copy - 1] == '\n' && string.CompareOrdinal(plain, copy, original, 0, original.Length) == 0;
            return new LineRegions(head ? labelStart : 0, head ? labelEnd : 0, 0, 0, tail ? copy + labelStart : 0, tail ? copy + labelEnd : 0);
        }

        private static readonly Regex OpenTag = new(@"<([a-zA-Z][a-zA-Z0-9]*)\b([^>]*)>", RegexOptions.CultureInvariant);
        private static readonly Regex ClassAttribute = new(@"\bclass\s*=\s*(?:'([^']*)'|""([^""]*)""|([^\s>]+))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // the content of the first element whose class list holds cls: from after its opening tag to before its closing one (or the end)
        private static (int Start, int End)? ElementContent(string html, string cls)
        {
            for (System.Text.RegularExpressions.Match open = OpenTag.Match(html); open.Success; open = open.NextMatch())
            {
                System.Text.RegularExpressions.Match attribute = ClassAttribute.Match(open.Groups[2].Value);
                if (!attribute.Success)
                    continue;
                string classes = attribute.Groups[1].Success ? attribute.Groups[1].Value : attribute.Groups[2].Success ? attribute.Groups[2].Value : attribute.Groups[3].Value;
                if (!classes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(cls, StringComparer.OrdinalIgnoreCase) || open.Value.EndsWith("/>", StringComparison.Ordinal))
                    continue;
                string tag = open.Groups[1].Value;
                int start = open.Index + open.Length;
                var same = new Regex(@"<(/?)" + tag + @"\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                int depth = 1;
                for (System.Text.RegularExpressions.Match t = same.Match(html, start); t.Success; t = t.NextMatch())
                {
                    if (t.Groups[1].Length > 0)
                    {
                        if (--depth == 0)
                            return (start, t.Index);
                    }
                    else if (!t.Value.EndsWith("/>", StringComparison.Ordinal))
                        depth++;
                }
                return (start, html.Length);
            }
            return null;
        }
    }
}

/// <summary>
/// Starlight's "Name &amp; Job" highlights (ChatUIController.Highlighting.cs OnCharacterUpdated, highlights.ftl): the character's name and its
/// parts, and the job's words. A name part is matched as a whole word, a job word in quotes too, the rest anywhere in a word.
/// </summary>
public static class AutoHighlight
{
    /// <summary>Starlight's MinNamePartHighlightLength.</summary>
    public const int MinNamePart = 2;

    // Starlight's IgnoredNameParts
    private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase) { "the", "of", "and", "a", "an", "in", "on", "at", "to", "for", "with" };

    private static readonly Regex Parentheses = new(@"\s*\(.*?\)\s*", RegexOptions.CultureInvariant);

    /// <summary>
    /// The words of the job titled <paramref name="title"/> (tg's job titles; Starlight's highlights.ftl, adapted): quoted words are whole words,
    /// the others match inside a word too.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> JobWords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        // Command
        ["Captain"] = "Captain, \"Cap\", Bridge, \"Command\"",
        ["Head of Personnel"] = "Head of Personnel, \"HoP\", Service, Bridge, \"Command\"",
        ["Head of Security"] = "Head of Security, \"HoS\", Armory, Security, \"Sec\", Bridge, \"Command\"",
        ["Chief Engineer"] = "Chief Engineer, \"CE\", Engineering, Engineer, \"Engi\", Bridge, \"Command\"",
        ["Research Director"] = "Research Director, \"RD\", Science, \"Sci\", \"RnD\", \"R&D\", Bridge, \"Command\"",
        ["Chief Medical Officer"] = "Chief Medical Officer, \"CMO\", Medbay, Medical, \"Med\", Bridge, \"Command\"",
        ["Quartermaster"] = "Quartermaster, \"QM\", Cargo, Supply, Bridge, \"Command\"",
        ["Bridge Assistant"] = "Bridge Assistant, Bridge, \"Command\"",
        // Security
        ["Veteran Security Advisor"] = "Veteran Security Advisor, Veteran, Advisor, Security, \"Sec\"",
        ["Warden"] = "Warden, \"Ward\", Brig, Jail, \"Prison\", Armory, Security, \"Sec\"",
        ["Detective"] = "Detective, \"Det\", Armory, Security, \"Sec\"",
        ["Security Officer"] = "Security Officer, Secoff, Officer, Armory, Security, \"Sec\"",
        ["Security Officer (Medical)"] = "Security Officer, Secoff, Officer, Armory, Security, \"Sec\", Medbay, Medical, \"Med\"",
        ["Security Officer (Engineering)"] = "Security Officer, Secoff, Officer, Armory, Security, \"Sec\", Engineering, \"Engi\"",
        ["Security Officer (Science)"] = "Security Officer, Secoff, Officer, Armory, Security, \"Sec\", Science, \"Sci\"",
        ["Security Officer (Cargo)"] = "Security Officer, Secoff, Officer, Armory, Security, \"Sec\", \"Cargo\", Supply",
        // Cargo
        ["Cargo Technician"] = "Cargo Technician, Cargo Tech, \"Cargo\", Supply",
        ["Shaft Miner"] = "Shaft Miner, Miner, Mining, \"Cargo\", Supply",
        ["Bitrunner"] = "Bitrunner, Bitrunning, \"Cargo\", Supply",
        ["Cargo Gorilla"] = "Gorilla, \"Cargo\", Supply",
        // Engineering
        ["Atmospheric Technician"] = "Atmospheric Technician, Atmos Tech, Atmospheric, Engineering, \"Atmos\", \"Engi\"",
        ["Station Engineer"] = "Station Engineer, Engineering, Engineer, \"Engi\"",
        // Medical
        ["Chemist"] = "Chemist, Chemistry, \"Chem\", Medbay, Medical, \"Med\"",
        ["Medical Doctor"] = "Medical Doctor, Doctor, \"Doc\", Medbay, Medical, \"Med\"",
        ["Paramedic"] = "Paramedic, \"Para\", \"Medic\", Medbay, Medical, \"Med\"",
        ["Coroner"] = "Coroner, Morgue, Medbay, Medical, \"Med\"",
        // Science
        ["Scientist"] = "Scientist, Science, \"Sci\", \"RnD\", \"R&D\"",
        ["Roboticist"] = "Roboticist, Robotics, \"Robo\", Science, \"Sci\", \"RnD\", \"R&D\"",
        ["Geneticist"] = "Geneticist, Genetics, Science, \"Sci\", \"RnD\", \"R&D\"",
        // Service
        ["Bartender"] = "Bartender, Barkeeper, Barkeep, \"Bar\", Service, \"Serv\"",
        ["Botanist"] = "Botanist, Botany, Hydroponics, Service, \"Serv\"",
        ["Chaplain"] = "Chaplain, \"Chap\", Chapel, Service, \"Serv\", Priest, Priestess",
        ["Cook"] = "Cook, Chef, Kitchen, Service, \"Serv\"",
        ["Chef"] = "Chef, Cook, Kitchen, Service, \"Serv\"",
        ["Clown"] = "Clown, Theatre, Theater, Service, \"Serv\"",
        ["Janitor"] = "Janitor, \"Jani\", Service, \"Serv\"",
        ["Lawyer"] = "Lawyer, Attorney, \"Law\", Service, \"Serv\"",
        ["Curator"] = "Curator, Librarian, Library, Service, \"Serv\"",
        ["Mime"] = "Mime, Theatre, Theater, Service, \"Serv\"",
        ["Psychologist"] = "Psychologist, Psychology, Shrink, \"Psych\", Medbay, Medical, \"Med\"",
        // Civilian
        ["Assistant"] = "Assistant, Greytider, Graytider, \"Tider\", \"Tide\"",
        ["Prisoner"] = "Prisoner, Brig, \"Prison\"",
        // Silicon
        ["AI"] = "Station AI, Silicon, \"AI\", \"sAI\"",
        ["Cyborg"] = "Cyborg, Silicon, Borg, Robotics, \"Robot\"",
        ["Personal AI"] = "Personal AI, \"pAI\"",
    };

    /// <summary>
    /// Starlight's name parts of <paramref name="name"/>: the name without anything in parentheses, then, with a single comma, its two halves;
    /// else, with spaces, its words; else, with hyphens, its first and last parts; parts under <see cref="MinNamePart"/> letters, all digits or
    /// stopwords left out.
    /// </summary>
    public static List<string> NameParts(string name)
    {
        var parts = new List<string>();
        string clean = Parentheses.Replace(name ?? "", "").Trim();
        if (clean.Length < MinNamePart)
            return parts;
        parts.Add(clean);
        void AddPart(string part)
        {
            string trimmed = part.Trim().Trim('"');
            if (trimmed.Length >= MinNamePart && !trimmed.All(char.IsDigit) && !Stopwords.Contains(trimmed) && !parts.Contains(trimmed))
                parts.Add(trimmed);
        }
        if (clean.Count(c => c == ',') == 1)
        {
            string[] halves = clean.Split(',');
            AddPart(halves[0]);
            AddPart(halves[1]);
        }
        else if (clean.Contains(' ') && !clean.Contains(','))
        {
            foreach (string part in clean.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                AddPart(part);
        }
        else if (clean.Contains('-'))
        {
            string[] split = clean.Split('-', StringSplitOptions.RemoveEmptyEntries);
            if (split.Length > 0)
            {
                AddPart(split[0]);
                if (split.Length > 1)
                    AddPart(split[^1]);
            }
        }
        return parts;
    }

    /// <summary>The automatic entry's words: the name's parts (whole words), then the job's (<see cref="JobWords"/>), no word twice.</summary>
    public static List<(string Word, bool Whole)> Words(string name, string job)
    {
        var words = new List<(string Word, bool Whole)>();
        foreach (string part in NameParts(name))
            words.Add((part, true));
        if (job != null && JobWords.TryGetValue(job.Trim(), out string list))
        {
            foreach (string raw in list.Split(','))
            {
                string word = raw.Trim();
                bool quoted = word.Length > 2 && word[0] == '"' && word[^1] == '"';
                word = quoted ? word.Substring(1, word.Length - 2) : word;
                if (word.Length > 0 && !words.Any(w => string.Equals(w.Word, word, StringComparison.OrdinalIgnoreCase)))
                    words.Add((word, quoted));
            }
        }
        return words;
    }
}
