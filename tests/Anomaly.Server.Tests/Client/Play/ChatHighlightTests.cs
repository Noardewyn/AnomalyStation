using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Speech;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>chat.md 7.3: tg's chat text highlights (renderer.tsx setHighlight and its highlight pass) and the automatic name and job entry.</summary>
public class ChatHighlightTests
{
    private const uint Yellow = 0xFFDD44FF, Teal = 0x17FFC1FF;

    // tg's say line (say.dm compose_message), as the port's server writes it
    private static string Say(string speaker, string words, string radio = null) =>
        $"<span class='{(radio != null ? "comradio" : "game say")}' ><span class='name'>{(radio != null ? "[" + radio + "] " : "")}<span class='tooltip_subtle' title='a voice'>{speaker}</span></span> <span class='message'>says, \"{words}\"</span></span>";

    private static ChatHighlighter Highlighter(PlayerInfoMessage info = null, bool auto = false, params HighlightSetting[] settings)
    {
        var options = new ChatHighlightOptions { Auto = auto };
        options.Settings.Clear();
        options.Settings.AddRange(settings);
        return new ChatHighlighter(options, info);
    }

    private static List<string> Marked(string plain, ChatHighlight highlight) =>
        highlight == null ? new List<string>() : highlight.Marks.Select(m => plain.Substring(m.Start, m.Length)).ToList();

    private static (string Plain, ChatHighlight Highlight) Run(ChatHighlighter h, string html)
    {
        string plain = HtmlText.ToPlain(html, new List<ChatLink>(), new List<ChatSpan>());
        return (plain, h.Match(plain, html));
    }

    // The processor time this thread has used, in milliseconds. The budgets bound the matching's work; a wall clock also counts the time a busy
    // machine (the whole suite in parallel) keeps the thread waiting, which no budget can stop, so the tight bounds are checked on this clock.
    private static long CpuMs()
    {
        if (OperatingSystem.IsWindows())
        {
            GetThreadTimes(GetCurrentThread(), out _, out _, out long kernel, out long user);
            return (kernel + user) / TimeSpan.TicksPerMillisecond; // 100 ns units
        }
        if (!_noThreadClock)
        {
            try
            {
                if (clock_gettime(OperatingSystem.IsMacOS() ? 16 : 3, out TimeSpec t) == 0) // CLOCK_THREAD_CPUTIME_ID
                    return t.Seconds * 1000 + t.Nanoseconds / 1_000_000;
                _noThreadClock = true; // the call failed: its zeroed time would pass any bound
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
            {
                _noThreadClock = true;
            }
        }
        return Fallback.ElapsedMilliseconds; // no thread clock in this libc: the wall clock, which is never less than the processor time
    }

    private static bool _noThreadClock;
    private static readonly System.Diagnostics.Stopwatch Fallback = System.Diagnostics.Stopwatch.StartNew();

    // Wall time at least ten times the processor time bound, and 2 s: a loaded run's stall (1.5 s seen with the whole suite in parallel) passes,
    // a matcher that never stops (a runaway expression without its timeout runs for minutes) does not.
    private static long WallBound(long cpuMs) => Math.Max(10 * cpuMs, 2000);

    // Runs the matching and checks both bounds: its own work (processor time) and how long the chat waits for it (wall time).
    private static T Bounded<T>(Func<T> run, long cpuMs, long wallMs, string what)
    {
        long cpu = CpuMs();
        var wall = System.Diagnostics.Stopwatch.StartNew();
        T result = run();
        long used = CpuMs() - cpu, waited = wall.ElapsedMilliseconds;
        Assert.True(used < cpuMs, what + ": " + used + " ms of processor time, over " + cpuMs);
        Assert.True(waited < wallMs, what + ": " + waited + " ms of wall time, over " + wallMs);
        return result;
    }

    private struct TimeSpec
    {
        public long Seconds, Nanoseconds;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetThreadTimes(IntPtr thread, out long creation, out long exit, out long kernel, out long user);

    [DllImport("libc")]
    private static extern int clock_gettime(int clock, out TimeSpec time);

    [Fact]
    public void WordsAreCommaSeparatedTrimmedAndCaseInsensitiveByDefault()
    {
        ChatHighlighter h = Highlighter(null, false, new HighlightSetting { Text = " engine , SINGULO ,x" });
        (string plain, ChatHighlight found) = Run(h, Say("Bob", "The Engine is down, the singulo is loose, engineers!"));
        Assert.Equal(new[] { "Engine", "singulo", "engine" }, Marked(plain, found)); // "x" is one character: tg drops it
        Assert.All(found.Marks, m => Assert.Equal(Yellow, m.Rgba));
        Assert.Equal(Yellow, found.Whole); // tg's default setting highlights the whole message
        Assert.Null(h.Match("nothing here", "nothing here"));
    }

    [Fact]
    public void ExactMatchesWholeWordsAndCaseMatchesCase()
    {
        ChatHighlighter exact = Highlighter(null, false, new HighlightSetting { Text = "engine", MatchWord = true, WholeMessage = false });
        (string plain, ChatHighlight found) = Run(exact, Say("Bob", "engineers fix the engine"));
        Assert.Equal(new[] { "engine" }, Marked(plain, found));
        Assert.Equal(plain.LastIndexOf("engine"), found.Marks[0].Start);
        Assert.Equal(0u, found.Whole);

        ChatHighlighter cased = Highlighter(null, false, new HighlightSetting { Text = "Engine", MatchCase = true });
        (plain, found) = Run(cased, Say("Bob", "engine Engine ENGINE"));
        Assert.Equal(new[] { "Engine" }, Marked(plain, found));
    }

    [Fact]
    public void ARegexMatchesAndOverridesExactAndABrokenOneMatchesNothing()
    {
        ChatHighlighter h = Highlighter(null, false, new HighlightSetting { Text = "/eng\\w+r/", MatchWord = true });
        (string plain, ChatHighlight found) = Run(h, Say("Bob", "call an engineer"));
        Assert.Equal(new[] { "engineer" }, Marked(plain, found));

        var broken = new HighlightSetting { Text = "/eng(ine/" };
        Assert.True(broken.RegexInvalid);
        Assert.False(new HighlightSetting { Text = "/eng(ine)/" }.RegexInvalid);
        Assert.Null(Highlighter(null, false, broken).Match("engine", "engine"));
        Assert.Null(Highlighter(null, false, new HighlightSetting { Text = "/e/" }).Match("engine", "engine")); // tg: a one-character regex is dropped
    }

    [Fact]
    public void ADisabledSettingAndOneFilteredToAnotherJobOrCharacterDoNotMatch()
    {
        var info = new PlayerInfoMessage { Job = "Captain", Character = "Alice Smith", Characters = new[] { "Alice Smith", "Bob Jones" } };
        Assert.Null(Highlighter(info, false, new HighlightSetting { Text = "disk", Enabled = false }).Match("the disk", "the disk"));
        Assert.NotNull(Highlighter(info, false, new HighlightSetting { Text = "disk", JobFilter = " captain , Head of Personnel" }).Match("the disk", "the disk"));
        Assert.Null(Highlighter(info, false, new HighlightSetting { Text = "disk", JobFilter = "Clown" }).Match("the disk", "the disk"));
        Assert.Null(Highlighter(null, false, new HighlightSetting { Text = "disk", JobFilter = "Captain" }).Match("the disk", "the disk")); // no job yet
        Assert.NotNull(Highlighter(info, false, new HighlightSetting { Text = "disk", CharacterFilter = { "alice smith" } }).Match("the disk", "the disk"));
        Assert.Null(Highlighter(info, false, new HighlightSetting { Text = "disk", CharacterFilter = { "Bob Jones" } }).Match("the disk", "the disk"));
    }

    [Fact]
    public void ARadioChannelsLabelIsNeverHighlightedButTheRestIs()
    {
        ChatHighlighter h = Highlighter(null, false, new HighlightSetting { Text = "common, bob" });
        (string plain, ChatHighlight found) = Run(h, Say("Bob", "common sense", radio: "Common"));
        Assert.StartsWith("[Common] Bob says", plain);
        Assert.Equal(new[] { "Bob", "common" }, Marked(plain, found));
        Assert.DoesNotContain(found.Marks, m => m.Start < "[Common] ".Length);
        // a label as a regex is skipped too
        (plain, found) = Run(Highlighter(null, false, new HighlightSetting { Text = "/\\[Common\\]/" }), Say("Bob", "hi", radio: "Common"));
        Assert.Null(found);
    }

    [Fact]
    public void TheSoundPlaysOncePerLineNotForTheOwnActionAndWithTgsCooldown()
    {
        var sounding = new HighlightSetting { Text = "helmet", PlaySound = true, SoundFile = ChatHighlightOptions.Sounds[2].File, SoundVolumePercent = 30 };
        var second = new HighlightSetting { Text = "helmet", PlaySound = true };
        ChatHighlighter h = Highlighter(null, false, sounding, second);
        ChatHighlight own = h.Match("You put on your helmet.", "<span class='notice'>You put on your helmet.</span>", now: 100);
        Assert.Equal(2, own.Marks.Count); // the own action is highlighted, silently
        Assert.Null(own.Sound);
        ChatHighlight theirs = h.Match("Bob puts on his helmet.", "Bob puts on his helmet.", now: 101);
        Assert.Equal("sound/items/coinflip.ogg", theirs.Sound); // the first matching setting's, once
        Assert.Equal(30, theirs.Volume);
        Assert.Null(h.Match("Bob drops his helmet.", "Bob drops his helmet.", now: 102).Sound); // within tg's 3 seconds
        Assert.NotNull(h.Match("Bob drops his helmet.", "Bob drops his helmet.", now: 104.5).Sound);
        Assert.Null(h.Match("Bob drops his helmet.", "Bob drops his helmet.", now: 200, quiet: true).Sound); // a line highlighted again
    }

    [Fact]
    public void TheNamesPartsSplitAsStarlightSplitsThem()
    {
        Assert.Equal(new[] { "Alice Smith", "Alice", "Smith" }, AutoHighlight.NameParts("Alice Smith"));
        Assert.Equal(new[] { "Bird, Testdev Pack", "Bird", "Testdev Pack" }, AutoHighlight.NameParts("Bird, Testdev Pack")); // one comma: two halves
        Assert.Equal(new[] { "Eats-The-Food", "Eats", "Food" }, AutoHighlight.NameParts("Eats-The-Food")); // hyphens: the first and the last
        Assert.Equal(new[] { "Jack of the Woods", "Jack", "Woods" }, AutoHighlight.NameParts("Jack of the Woods")); // stopwords out
        Assert.Equal(new[] { "J Doe 42", "Doe" }, AutoHighlight.NameParts("J Doe 42")); // under two letters and digits out
        Assert.Equal(new[] { "R2-D2", "R2", "D2" }, AutoHighlight.NameParts("R2-D2")); // two letters are enough
        Assert.Equal(new[] { "NT-341", "NT" }, AutoHighlight.NameParts("NT-341 (Si-8545)")); // what is in parentheses goes
        Assert.Empty(AutoHighlight.NameParts("Q"));
        Assert.Empty(AutoHighlight.NameParts(null));
    }

    [Fact]
    public void TheJobsWordsComeFromTheTableQuotedOnesAsWholeWords()
    {
        List<(string Word, bool Whole)> words = AutoHighlight.Words("Alice Smith", "Captain");
        Assert.Equal(new[] { ("Alice Smith", true), ("Alice", true), ("Smith", true), ("Captain", false), ("Cap", true), ("Bridge", false), ("Command", true) }, words);
        Assert.Contains(("Sec", true), AutoHighlight.Words(null, "Security Officer"));
        Assert.Empty(AutoHighlight.Words(null, "Space Pirate")); // no table row, no name
        Assert.All(new[] { "Assistant", "Captain", "Head of Personnel", "Head of Security", "Chief Engineer", "Research Director", "Chief Medical Officer", "Quartermaster",
            "Station Engineer", "Atmospheric Technician", "Medical Doctor", "Paramedic", "Chemist", "Scientist", "Roboticist", "Warden", "Detective", "Security Officer",
            "Cargo Technician", "Shaft Miner", "Bartender", "Botanist", "Cook", "Janitor", "Clown", "Mime", "Curator", "Lawyer", "Chaplain", "Psychologist", "AI", "Cyborg" },
            title => Assert.True(AutoHighlight.JobWords.ContainsKey(title), title)); // tg's station jobs (jobs.dm)
    }

    [Fact]
    public void TheAutomaticEntryMatchesOnlyWhatIsSaidNotTheSpeakersOwnName()
    {
        var options = new ChatHighlightOptions();
        var info = new PlayerInfoMessage { Job = "Captain", Character = "Alice Smith" };
        var h = new ChatHighlighter(options, info);
        Assert.Contains("\"Alice\"", h.AutoWords);
        Assert.Contains("Bridge", h.AutoWords);
        (string plain, ChatHighlight found) = Run(h, Say("Alice Smith", "hello"));
        Assert.Null(found); // her own name as the speaker
        (plain, found) = Run(h, Say("Bob", "Alice, captain wants you at the bridge. Capable? Alicer"));
        Assert.Equal(new[] { "Alice", "captain", "bridge" }, Marked(plain, found)); // "Capable" and "Alicer" are not whole words
        Assert.All(found.Marks, m => Assert.Equal(Teal, m.Rgba));
        Assert.Equal(0u, found.Whole);
        (plain, found) = Run(h, Say("Alice Smith", "the captain", radio: "Command"));
        Assert.Equal(new[] { "captain" }, Marked(plain, found)); // not the "[Command]" label nor her name

        // nothing said: a line without tg's message element (the job's welcome, an emote) is left alone
        Assert.Null(h.Match("You are the Captain.", "<div class='boxed_message'><span class='notice'>You are the <span class='name'>Captain</span>.</span></div>"));
        Assert.Null(h.Match("Alice Smith waves at the captain.", "<b>Alice Smith</b> waves at the captain."));

        options.Auto = false;
        Assert.Null(new ChatHighlighter(options, info).Match(plain, Say("Alice Smith", "the captain", radio: "Command")));
        Assert.Empty(new ChatHighlighter(options, info).AutoWords);
    }

    [Fact]
    public void HighlightingNeverBreaksTheLinesMarkup()
    {
        // words with markup characters are the player's text, never markup: '[' and ']' match literally, '=' is not one of tg's word characters
        ChatHighlighter h = Highlighter(null, false, new HighlightSetting { Text = "[b], a=b, ]x[", WholeMessage = false });
        string plain = "say [b]bold[/b] and a=b and ]x[";
        ChatHighlight found = h.Match(plain, plain);
        Assert.Equal(new[] { "[b]", "]x[" }, Marked(plain, found));

        // a regex across an element: the bold name and the plain words after it, drawn as runs over the line's own styles
        string html = "<span class='game say'><b>Alice</b> says hi to <a href='byond://?src=1'>Bob</a></span>";
        var links = new List<ChatLink>();
        var spans = new List<ChatSpan>();
        plain = HtmlText.ToPlain(html, links, spans);
        ChatHighlight across = Highlighter(null, false, new HighlightSetting { Text = "/ice says h/", WholeMessage = false }).Match(plain, html);
        Assert.Equal(new[] { "ice says h" }, Marked(plain, across));
        List<ChatSpan> runs = ChatHighlighter.Apply(spans, plain.Length, across);
        Assert.Equal(0, runs[0].Start);
        for (int i = 1; i < runs.Count; i++)
            Assert.Equal(runs[i - 1].Start + runs[i - 1].Length, runs[i].Start); // no gap, no overlap
        Assert.Equal(plain.Length, runs[^1].Start + runs[^1].Length);
        ChatStyle StyleAt(int index) => runs.First(r => index >= r.Start && index < r.Start + r.Length).Style;
        ChatStyle bold = spans.First(s => plain.Substring(s.Start, s.Length) == "Alice").Style;
        Assert.Equal(bold, StyleAt(0)); // "Al" keeps its bold style
        Assert.True(StyleAt(2).Bold); // "ice": still bold, in the highlight's colour
        Assert.Equal(Yellow, StyleAt(2).Rgba);
        Assert.True(ChatHighlighter.IsMarkBack(StyleAt(2).Bg));
        Assert.False(StyleAt(plain.IndexOf("says")).Bold); // "says h": plain, highlighted
        Assert.Equal(Yellow, StyleAt(plain.IndexOf("says")).Rgba);
        Assert.False(ChatHighlighter.IsMarkBack(StyleAt(plain.IndexOf("i to")).Bg)); // after the match: the line's own style
        Assert.Equal("Bob", plain.Substring(links[0].Start, links[0].Length)); // the link is untouched
    }

    [Fact]
    public void ARunawayRegexOrAFloodOfMatchesHighlightsNothing()
    {
        ChatHighlighter flood = Highlighter(null, false, new HighlightSetting { Text = "/a|b/", WholeMessage = false });
        Assert.Null(flood.Match(new string('a', ChatHighlighter.MaxMatches + 1), "x")); // tg's 9999 safety check
        Assert.Equal(100, flood.Match(new string('a', 100), "x").Marks.Count);
        // the "x" at the end would match, but the expression backtracks without end on the a's first: the timeout stops it, not the chat
        ChatHighlighter runaway = Highlighter(null, false, new HighlightSetting { Text = "/x|(a+)+b/" });
        Assert.Null(Bounded(() => runaway.Match(new string('a', 5000) + "c x", "x"), 5000, 5000, "runaway")); // the wall bound as it always was
        Assert.NotNull(runaway.Match("c x", "x"));
        // a setting cut off (here by a search's timeout on the x's) keeps none of the z's it found first: it never reached tg's count check, so a
        // flood that a busy machine cuts off early is not half highlighted either
        ChatHighlighter cut = Highlighter(null, false, new HighlightSetting { Text = "/z|(x+x+)+y/", WholeMessage = false });
        Assert.Null(cut.Match("z z z " + new string('x', 40) + " z", "x"));
        Assert.Equal(3, cut.Match("z z z", "x").Marks.Count);
    }

    [Fact]
    public void TheSettingsAreBoundedAndTgKeepsItsDefaultOne()
    {
        var options = new ChatHighlightOptions();
        Assert.Single(options.Settings);
        Assert.True(options.Settings[0].IsDefault);
        while (options.Add()) { }
        Assert.Equal(ChatHighlightOptions.MaxSettings, options.Settings.Count);
        foreach (HighlightSetting s in options.Settings.ToList())
            options.Remove(s);
        Assert.Single(options.Settings); // tg's removeHighlight keeps the default setting
        Assert.Equal(ChatHighlightOptions.MaxTextChars, ChatHighlightOptions.CleanText(new string('w', 5000)).Length);
        Assert.Equal("a b", ChatHighlightOptions.CleanText("a\nb"));
        Assert.Null(ChatHighlightOptions.CleanName(" | "));
    }

    [Fact]
    public void TheHighlightsAreSavedAndReadBackAndBadLinesAreSkipped()
    {
        var options = new PlayOptions();
        Assert.DoesNotContain("highlight.", options.ToText()); // the defaults write no line
        ChatHighlightOptions h = options.Highlights;
        h.Auto = false;
        h.AutoColor = "#00ff00";
        h.Settings[0].Text = "captain, /disk+/";
        h.Settings[0].Color = "#ff0000";
        h.Settings[0].MatchCase = true;
        h.Add();
        h.Settings[1].Text = "honk, a=b";
        h.Settings[1].WholeMessage = false;
        h.Settings[1].Enabled = false;
        h.Settings[1].PlaySound = true;
        h.Settings[1].SoundFile = "sound/items/bikehorn.ogg";
        h.Settings[1].SoundVolumePercent = 75;
        h.Settings[1].JobFilter = "Clown, Mime";
        h.Settings[1].CharacterFilter.AddRange(new[] { "Bird, Testdev Pack", "Honk Honkerson" });
        var errors = new List<string>();
        PlayOptions back = PlayOptions.Parse(options.ToText(), errors);
        Assert.Empty(errors);
        Assert.Equal(options.ToText(), back.ToText());
        ChatHighlightOptions read = back.Highlights;
        Assert.False(read.Auto);
        Assert.Equal("#00ff00", read.AutoColor);
        Assert.Equal(2, read.Settings.Count);
        Assert.Equal(("captain, /disk+/", "#ff0000", true, true, true), (read.Settings[0].Text, read.Settings[0].Color, read.Settings[0].MatchCase, read.Settings[0].Enabled, read.Settings[0].WholeMessage));
        HighlightSetting second = read.Settings[1];
        Assert.Equal(("honk, a=b", false, false, true, "sound/items/bikehorn.ogg", 75, "Clown, Mime"),
            (second.Text, second.WholeMessage, second.Enabled, second.PlaySound, second.SoundFile, second.SoundVolumePercent, second.JobFilter));
        Assert.Equal(new[] { "Bird, Testdev Pack", "Honk Honkerson" }, second.CharacterFilter);

        // bad values: the line is skipped with its problem, the rest of the file is kept
        PlayOptions bad = PlayOptions.Parse("highlight.1.text=ok\nhighlight.1.color=notacolour\nhighlight.1.volume=101\nhighlight.1.sound=sound/evil.ogg\n"
            + "highlight.1.flags=enabled,boom\nhighlight.99.text=x\nhighlight.0.text=x\nhighlight.auto=maybe\nhighlight.2.text=" + new string('w', ChatHighlightOptions.MaxTextChars + 1)
            + "\nhighlight.1.characters=" + string.Join('|', Enumerable.Range(0, ChatHighlightOptions.MaxCharacters + 1).Select(i => "N" + i)) + "\n", errors);
        Assert.Equal(9, errors.Count);
        Assert.Single(bad.Highlights.Settings); // a refused line adds no setting
        Assert.Equal("ok", bad.Highlights.Settings[0].Text);
        Assert.Equal(HighlightSetting.DefaultColor, bad.Highlights.Settings[0].Color);
        Assert.Equal(50, bad.Highlights.Settings[0].SoundVolumePercent);
        Assert.Empty(bad.Highlights.Settings[0].CharacterFilter);
        Assert.True(bad.Highlights.Auto);
    }

    // the translator's line (D319): the translation, then the original under it; its radio labels stay unhighlighted
    [Fact]
    public void ATranslatedRadioLineNeverHighlightsItsLabel()
    {
        string html = Say("Bob", "hello there", radio: "Security");
        var links = new List<ChatLink>();
        var spans = new List<ChatSpan>();
        string plain = HtmlText.ToPlain(html, links, spans);
        ChatHighlighter label = Highlighter(null, false, new HighlightSetting { Text = "Security", WholeMessage = false });
        Assert.Null(label.Match(plain.Replace("hello there", "privet tam"), html)); // the words replaced, the label where it was
        (string translated, _, _) = ChatTranslation.Compose(plain, spans, links, plain.IndexOf("hello there"), "hello there".Length, "privet tam");
        Assert.Contains("\n[Security] Bob", translated); // the original's copy under the translation
        Assert.Null(label.Match(translated, html));
        Assert.Null(Highlighter(null, false, new HighlightSetting { Text = "Security" }).Match(translated, html)); // nor the whole line
        ChatHighlight words = Highlighter(null, false, new HighlightSetting { Text = "Security, privet, hello", WholeMessage = false }).Match(translated, html);
        Assert.Equal(new[] { "privet", "hello" }, Marked(translated, words)); // the words still are, in the translation and in the original
    }

    // the markers that find the speaker and the words in a line can never be characters of the line: a player cannot write them
    [Fact]
    public void WhatAPlayerSaysCannotSwitchOffTheLabelSkipOrTheAutomaticEntry()
    {
        ChatHighlighter label = Highlighter(null, false, new HighlightSetting { Text = "Security", WholeMessage = false });
        foreach (string trick in new[] { "hi \uF8F0\uF8F1 there", "hi \uF100\uF101\uF102\uF103 there", "hi &#xF100;&#xF101;&#xF102;&#xF103; there" })
        {
            (string plain, ChatHighlight found) = Run(label, Say("Bob", trick, radio: "Security"));
            Assert.Null(found);
        }
        var auto = new ChatHighlighter(new ChatHighlightOptions(), new PlayerInfoMessage { Character = "Alice Smith", Job = "Captain" });
        foreach (string trick in new[] { "Alice come here \uF8F2\uF8F3", "Alice come here \uF100\uF101\uF102\uF103", "Alice come here &#xF102;&#xF103;" })
        {
            (string plain, ChatHighlight found) = Run(auto, Say("Bob", trick));
            Assert.Equal(new[] { "Alice" }, Marked(plain, found));
        }
    }

    // a runaway expression is bounded per line across all the settings (ChatHighlighter.LineBudget), not per search
    [Fact]
    public void ARunawayExpressionStopsWithinTheLinesBudget()
    {
        // under 1024 characters, as any player can say: each search of the first expression runs a while over a run of x before it finds the next z
        string runs = string.Concat(Enumerable.Repeat(new string('x', 24) + " z ", 37));
        string bang = new string('a', 40) + "!";
        Assert.True(runs.Length < 1024);
        HighlightSetting[] Many(string text, int n) => Enumerable.Range(0, n).Select(_ => new HighlightSetting { Text = text }).ToArray();
        foreach ((HighlightSetting[] settings, string line, int bound) in new[]
        {
            (Many("/(x+x+)+y|z/", 1), runs, 500),
            (Many("/(x+x+)+y|z/", ChatHighlightOptions.MaxSettings), runs, 1000),
            (Many("/(a+)+$/", ChatHighlightOptions.MaxSettings), bang, 1000),
        })
        {
            ChatHighlighter h = Highlighter(null, false, settings);
            h.Match("warm up", "warm up");
            Bounded(() => h.Match(line, line), bound, WallBound(bound), settings.Length + " x " + settings[0].Text);
        }
        // what was found before the budget ran out is kept
        ChatHighlighter mixed = Highlighter(null, false, new HighlightSetting { Text = "hello", WholeMessage = false }, new HighlightSetting { Text = "/(a+)+$/" });
        string greeting = "hello " + bang;
        Assert.Equal(new[] { "hello" }, Marked(greeting, mixed.Match(greeting, greeting)));
    }

    // tg's "Apply now" over every kept line: newest first, within its budget, so the chat never freezes for seconds
    [Fact]
    public void ApplyNowStopsWithinItsBudgetNewestLinesFirst()
    {
        var log = new ChatLog();
        for (int i = 0; i < 200; i++)
            log.Add(ChatLog.TypeLocalChat, "<span class='game say'>line " + i + "</span>", i * 10);
        var marked = new ChatHighlight { Marks = new[] { new HighlightMark(0, 4, 0xFFDD44FF) } };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int done = log.Rehighlight(entry =>
        {
            System.Threading.Thread.Sleep(10); // a slow line
            return marked;
        }, TimeSpan.FromMilliseconds(100));
        // wall time only (the slow line sleeps, which uses no processor time); done below proves it stopped after a few lines' budget
        Assert.True(clock.ElapsedMilliseconds < WallBound(100), clock.ElapsedMilliseconds + " ms");
        Assert.InRange(done, 1, 50);
        Assert.Same(marked, log.Visible[^1].Highlight); // the newest first
        Assert.Null(log.Visible[0].Highlight); // the oldest keep what they had
        Assert.Equal(200, log.Rehighlight(_ => marked, TimeSpan.FromSeconds(30))); // a quick pass takes them all
        Assert.Equal(TimeSpan.FromMilliseconds(500), ChatHighlighter.RehighlightBudget);
    }

    // matches that are not kept (empty ones, a label's, outside what is said) count against the line's budget too
    [Fact]
    public void SkippedMatchesCountAgainstTheLinesBudget()
    {
        long bound = 3 * (long)(ChatHighlighter.LineBudget + ChatHighlighter.MatchTimeout).TotalMilliseconds;
        // each search runs a while over a run of x and ends in an empty match before the z, which is never kept
        ChatHighlighter h = Highlighter(null, false, new HighlightSetting { Text = "/(x+x+)+y|(?=z)/" });
        h.Match("warm up", "warm up");
        var lines = new List<string>();
        foreach (int n in new[] { 21, 22, 23 })
        {
            string words = string.Concat(Enumerable.Repeat(new string('x', n) + "z", 1012 / (n + 1)));
            string html = Say("Bob", words);
            lines.Add(html);
            string plain = HtmlText.ToPlain(html, new List<ChatLink>(), new List<ChatSpan>());
            Assert.Null(Bounded(() => h.Match(plain, html), bound, WallBound(bound), "x" + n));
        }

        // tg's "Apply now" over 50 such lines stays near its budget: it ends at most one line's bound past it
        var log = new ChatLog();
        for (int i = 0; i < 50; i++)
            log.Add(ChatLog.TypeLocalChat, lines[i % 3], i * 10);
        TimeSpan budget = TimeSpan.FromMilliseconds(100);
        long applyBound = (long)budget.TotalMilliseconds + bound;
        Bounded(() => log.Rehighlight(entry => h.Match(entry.Plain, entry.Html, quiet: true), budget), applyBound, WallBound(applyBound), "apply now");

        // a pattern that matches everywhere, all empty, ends at the match cap
        ChatHighlighter empty = Highlighter(null, false, new HighlightSetting { Text = "/x*?/" });
        string spaces = new string(' ', 8000);
        Assert.Null(Bounded(() => empty.Match(spaces, spaces), bound, WallBound(bound), "empty matches"));
    }
}
