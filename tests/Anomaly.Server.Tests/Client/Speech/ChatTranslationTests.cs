using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Speech;

namespace Anomaly.Server.Tests.Client.Speech;

/// <summary>D319: the chat translator's engine-free half: what is translated, the prompt, the words of a line and the translated line.</summary>
public class ChatTranslationTests
{
    [Fact]
    public void ALineNeedsTranslationOnlyOutOfAnotherLanguage()
    {
        Assert.False(ChatTranslation.NeedsTranslation("Привет, как дела?", "ru"));
        Assert.True(ChatTranslation.NeedsTranslation("Hello, how are you?", "ru"));
        Assert.True(ChatTranslation.NeedsTranslation("Привет, как дела?", "en"));
        Assert.True(ChatTranslation.NeedsTranslation("Bonjour, où est la cuisine ?", "ru"));
        Assert.False(ChatTranslation.NeedsTranslation("!!! ...", "ru"));
    }

    [Fact]
    public void ThePromptTellsHowToTranslateTheStationsJargon()
    {
        Assert.Equal(new[] { "СБ translates to Security", "комбезе translates to jumpsuit" },
            ChatTranslation.TermsIn("СБ, арестуйте этого в оранжевом комбезе!", "en"));
        Assert.Equal(new[] { "sec translates to СБ", "maint translates to техтоннели" }, ChatTranslation.TermsIn("sec, he's in maint, SEC!", "ru"));
        // a line's own term needs no line, nor a word that only starts like a whole-word term
        Assert.Empty(ChatTranslation.TermsIn("The Medbay is on fire", "en"));
        Assert.Empty(ChatTranslation.TermsIn("ice cream for those", "ru"));
        Assert.Equal(new[] { "техах translates to maintenance tunnels" }, ChatTranslation.TermsIn("он в техах, у тех дверей", "en"));
        // a language without its own names takes the station's English ones
        Assert.Equal(new[] { "медбее translates to Medbay" }, ChatTranslation.TermsIn("в медбее пожар", "de"));

        string prompt = ChatTranslation.Prompt("кто спер мою айдишку", "en");
        Assert.StartsWith("Reference the following translations:\nайдишку translates to ID card\n\nTranslate the following text into English.", prompt);
        Assert.EndsWith("\n\nкто спер мою айдишку", prompt);
        Assert.StartsWith("Translate the following text into Russian.", ChatTranslation.Prompt("hello there", "ru"));
    }

    [Fact]
    public void TheTranslatorIsOneModelForEveryTarget()
    {
        Assert.Equal(SpeechLanguages.All, ChatTranslation.Targets);
        Assert.Equal(2, ChatTranslation.Model.Files.Count);
        Assert.All(ChatTranslation.Model.Files, f => Assert.Matches("^([0-9a-f]{40}|[0-9a-f]{64})$", f.Sha256));
        Assert.StartsWith("https://huggingface.co/", ChatTranslation.Model.BaseUrl);
        Assert.True(ChatTranslation.IsObsoleteFolder("opus-mt-tc-big-en-zle"));
        Assert.False(ChatTranslation.IsObsoleteFolder(ChatTranslation.Model.Folder));
    }

    [Theory]
    [InlineData(ChatLog.TypeLocalChat, "Bob says, \"Привет всем\"", "Привет всем")]
    [InlineData(ChatLog.TypeRadio, "[Common] Bob asks, \"Где капитан?\"", "Где капитан?")]
    [InlineData(ChatLog.TypeOoc, "OOC: bob: hi all: ready?", "hi all: ready?")]
    [InlineData(ChatLog.TypeLocalChat, "Bob waves.", null)]
    [InlineData(ChatLog.TypeCombat, "Bob hits you, \"ow\"", null)]
    public void TheWordsOfALineAreFound(string type, string plain, string words)
    {
        bool found = ChatTranslation.TryWords(type, plain, out int start, out int length);
        Assert.Equal(words != null, found);
        if (found)
            Assert.Equal(words, plain.Substring(start, length));
    }

    [Theory]
    [InlineData("<span class='maptext'><span style='color: #fff'><span class='center '>Привет, <i>друг</i></span></span></span>", "Привет, <i>друг</i>")]
    [InlineData("<span class='maptext'><span style='color: #fff'><span class='center yell'>Help!!</span></span></span>", "Help!!")]
    [InlineData("<span class='maptext'><span style='color: #fff'><span class='center emote italics'>waves.</span></span></span>", null)]
    [InlineData("<span class='maptext'>hi</span>", null)]
    [InlineData("<span class='maptext'><span style='color: #fff'><span class='center '><img class='icon' src='iconops:icons/ui/chat/language.dmi|lizard|1|103,1,1,s,9,9'>Hss</span></span></span>", "Hss")]
    public void TheWordsOverTheHeadAreFound(string maptext, string words)
    {
        bool found = ChatTranslation.TryMaptextWords(maptext, out int start, out int length);
        Assert.Equal(words != null, found);
        if (found)
            Assert.Equal(words, maptext.Substring(start, length));
    }

    [Fact]
    public void OwnLinesAndUnchangedTranslationsAreKnown()
    {
        Assert.True(ChatTranslation.Mine("Hello there", new[] { ";hello there" }));
        Assert.False(ChatTranslation.Mine("Hello there", new[] { "bye" }));
        Assert.True(ChatTranslation.Same("Hello, there!", "hello there"));
    }

    [Fact]
    public void TheTranslationStandsOverTheOriginal()
    {
        // "Bob says, "Привет" [link]": the name bold, the words in a span, a link after them
        string plain = "Bob says, \"Привет\" (look)";
        var bold = new ChatStyle(0xFFFFFFFF, true, false);
        var spans = new[] { new ChatSpan(0, 3, bold), new ChatSpan(11, 6, ChatStyles.Base with { Italic = true }) };
        var links = new[] { new ChatLink(20, 4, "?look") };
        var (text, styled, linked) = ChatTranslation.Compose(plain, spans, links, 11, 6, "Hello there");
        Assert.Equal("Bob says, \"Hello there\" (look)\n" + plain, text);
        Assert.Contains(new ChatSpan(0, 3, bold), styled);
        Assert.Contains(new ChatSpan(11, 11, ChatStyles.Base with { Italic = true }), styled);
        Assert.Equal(new[] { new ChatLink(25, 4, "?look") }, linked);
        // the original: every character in a span at the smaller size, none over another
        int origin = text.IndexOf('\n') + 1;
        List<ChatSpan> under = styled.Where(sp => sp.Start >= origin).OrderBy(sp => sp.Start).ToList();
        Assert.All(under, sp => Assert.Equal(ChatTranslation.OriginalScale, sp.Style.Scale));
        Assert.Equal(0xFFFFFF8Cu, under[0].Style.Rgba); // the bold name, faded to 55 %
        Assert.All(under, sp => Assert.True((sp.Style.Rgba & 0xFF) < 0xFF));
        Assert.Equal(plain.Length, under.Sum(sp => sp.Length));
        Assert.Equal(Enumerable.Range(0, under.Count - 1).Select(i => under[i].Start + under[i].Length), under.Skip(1).Select(sp => sp.Start));
    }

    [Fact]
    public void TheTranslationOptionsAreKept()
    {
        var options = new PlayOptions { ChatTranslation = true, ChatTranslationLanguage = "ru" };
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse(options.ToText(), errors);
        Assert.Empty(errors);
        Assert.True(read.ChatTranslation);
        Assert.Equal("ru", read.ChatTranslationLanguage);
        PlayOptions.Parse("chat_translation_language=xx\n", errors);
        Assert.Single(errors);
    }

    [Fact]
    public void ATranslatedLineIsRedrawnInTheLogAndTheFeed()
    {
        var log = new ChatLog();
        ChatEntry entry = log.Add(ChatLog.TypeLocalChat, "<span class='say'>Bob says, \"Привет\"</span>", 0);
        log.TakeChanges();
        log.Retext(entry, "Bob says, \"Hello\"\nBob says, \"Привет\"", null, null);
        Assert.Equal(0, log.TakeChanges());
        Assert.Null(log.Add(ChatLog.TypeLocalChat, "<span class='say'>Bob says, \"Привет\"</span>", 1)); // a repeat counts on the line
        var feed = new ChatFeed();
        ChatFeed.Line line = feed.Add("Bob says, \"Привет\"", 0);
        feed.Retext(line, "Bob says, \"Hello\"", null, null);
        Assert.Equal("Bob says, \"Hello\"", feed.Visible(1).Single().Text);
    }
}
