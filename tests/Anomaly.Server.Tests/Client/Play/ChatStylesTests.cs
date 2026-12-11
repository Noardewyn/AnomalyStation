using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// M9 (the owner, 2026-10-23): tg's chat lines in tg's dark chat colours in the feed: the style sheet (chat-dark.scss) and the reading of tg's
/// spans, fonts, inline styles and tags into runs of the plain text.
/// </summary>
public class ChatStylesTests
{
    private static (string Text, List<ChatSpan> Spans) Read(string html, List<ChatLink> links = null)
    {
        var spans = new List<ChatSpan>();
        string text = HtmlText.ToPlain(html, links, spans);
        return (text, spans);
    }

    private static ChatStyle At(List<ChatSpan> spans, int index) => spans.Single(s => index >= s.Start && index < s.Start + s.Length).Style;

    [Fact]
    public void TheSheetIsTgsDarkChat()
    {
        Assert.Equal(0xB3CCE6FFu, ChatStyles.Base.Rgba); // hsl(210, 50%, 80%)
        Assert.Equal(new ChatStyle(ChatStyles.Hsl(0, 73.6, 44.5), false, true), ChatStyles.Apply(ChatStyles.Base, "warning"));
        Assert.Equal(new ChatStyle(ChatStyles.Hsl(227, 87.7, 68), false, false), ChatStyles.Apply(ChatStyles.Base, "notice"));
        Assert.Equal(new ChatStyle(ChatStyles.Hsl(47.9, 100, 40), true, false, ChatStyles.OocScale), ChatStyles.Apply(ChatStyles.Base, "ooc")); // larger than tg (DV598)
        Assert.Equal(ChatStyles.Hsl(202, 83.6, 64.1), ChatStyles.Apply(ChatStyles.Base, "medradio").Rgba);
        Assert.Equal(0xFF0000FFu, ChatStyles.Hsl(0, 100, 50));
        // two classes: the later rule of the sheet wins (".bolddanger" comes after ".danger")
        Assert.Equal(new ChatStyle(ChatStyles.Hsl(0, 73.6, 44.5), true, false), ChatStyles.Apply(ChatStyles.Base, "bolddanger danger"));
        Assert.Equal(ChatStyles.Base, ChatStyles.Apply(ChatStyles.Base, "say message unknownclass"));
    }

    [Fact]
    public void TheMotdHidesItsCommentsAndKeepsItsColour()
    {
        (string text, List<ChatSpan> spans) = Read("<div class=\"motd\"><!-- a note > for the host --><h1>Welcome</h1><i>Have fun</i><!-- unclosed");
        Assert.Equal("Welcome\nHave fun", text);
        Assert.Equal(ChatStyles.Hsl(213.6, 37.9, 74.1), At(spans, text.IndexOf("Have", StringComparison.Ordinal)).Rgba); // chat-dark.scss .motd
    }

    [Fact]
    public void ASaidLineIsTheChatColourWithTheNameBold()
    {
        (string text, List<ChatSpan> spans) = Read("<span class='game say'><span class='name'>Bob</span> <span class='message'>says, \"hi\"</span></span>");
        Assert.Equal("Bob says, \"hi\"", text);
        Assert.Equal(ChatStyles.Base with { Bold = true }, At(spans, 0));
        Assert.Equal(ChatStyles.Base, At(spans, 5));
        Assert.Equal(text.Length, spans.Sum(s => s.Length)); // the runs cover the text
    }

    [Fact]
    public void WarningsNoticesFontsAndInlineColoursEachKeepTheirRun()
    {
        (string text, List<ChatSpan> spans) = Read("<span class='warning'>You can't!</span> <span class='notice'>Ok.</span> <font color='#ff0000'>Red</font> <span style='color: #00FF00; font-weight: bold'>Green</span> <em>Em</em> plain");
        Assert.Equal("You can't! Ok. Red Green Em plain", text);
        Assert.Equal(ChatStyles.Apply(ChatStyles.Base, "warning"), At(spans, 0));
        Assert.Equal(ChatStyles.Apply(ChatStyles.Base, "notice"), At(spans, text.IndexOf("Ok", StringComparison.Ordinal)));
        Assert.Equal(0xFF0000FFu, At(spans, text.IndexOf("Red", StringComparison.Ordinal)).Rgba);
        Assert.Equal(new ChatStyle(0x00FF00FFu, true, false), At(spans, text.IndexOf("Green", StringComparison.Ordinal)));
        Assert.Equal(ChatStyles.Base with { Bold = true }, At(spans, text.IndexOf("Em", StringComparison.Ordinal)));
        Assert.Equal(ChatStyles.Base, At(spans, text.IndexOf("plain", StringComparison.Ordinal)));
    }

    [Fact]
    public void LinksBreaksAndTrimmingKeepTheStyles()
    {
        var links = new List<ChatLink>();
        (string text, List<ChatSpan> spans) = Read("<span class='danger'>  Hit!<br><br><br>  </span><span class='radio'>[Common] <a href='byond://?src=1'>Bob</a></span>", links);
        Assert.Equal("Hit!\n[Common] Bob", text); // consecutive breaks are one
        Assert.Equal(ChatStyles.Apply(ChatStyles.Base, "danger"), At(spans, 0));
        Assert.Equal(ChatStyles.Apply(ChatStyles.Base, "radio"), At(spans, text.IndexOf("[Common]", StringComparison.Ordinal)));
        Assert.Equal(new ChatLink(text.IndexOf("Bob", StringComparison.Ordinal), 3, "byond://?src=1"), Assert.Single(links));
        Assert.Equal(text.Length, spans.Sum(s => s.Length));
    }

    [Fact]
    public void TheFeedKeepsALinesRuns()
    {
        var feed = new ChatFeed();
        (string text, List<ChatSpan> spans) = Read("<span class='notice'>You wave.</span>");
        feed.Add(text, 0, null, spans);
        ChatLine line = Assert.Single(feed.Visible(1));
        Assert.Equal(ChatStyles.Apply(ChatStyles.Base, "notice"), line.StyleAt(3));
        Assert.Equal(ChatStyles.Base, new ChatLine("x", 1).StyleAt(0));
    }

    [Fact]
    public void AnAnnouncementIsTgsStripedBox()
    {
        // priority_announce's markup (__HELPERS/priority_announce.dm): the box, the header (title and subheader) and the text
        (string text, List<ChatSpan> spans) = Read("<div class='chat_alert_default'><span class='announcement_header'><span class='major_announcement_title'>Central Command Update</span>"
            + "<span class='subheader_announcement_text'>Test Alert</span></span><span class='major_announcement_text'>All clear.</span></div>");
        Assert.Equal("Central Command Update\nTest Alert\nAll clear.", text); // the parts are blocks
        ChatStyle title = At(spans, 0), sub = At(spans, text.IndexOf("Test", StringComparison.Ordinal)), body = At(spans, text.IndexOf("All", StringComparison.Ordinal));
        Assert.Equal(1.75f, title.Scale);
        Assert.Equal(ChatStyles.Hsl(192.4, 100, 60), title.Rgba); // the default box's header colour
        Assert.Equal(ChatStyles.Hsl(336.1, 100, 66.1), sub.Rgba);
        Assert.True(sub.Bold && body.Bold);
        Assert.Equal(ChatStyles.Hsl(198.6, 100, 6.4), body.Bg); // the stripes 5 % darker
        Assert.Equal("red", ChatStyles.Apply(ChatStyles.Base, "chat_alert_red").Alert);
        Assert.Equal(ChatStyles.Hsl(0, 0, 12.5), ChatStyles.Apply(ChatStyles.Base, "minor_announcement_text").Bg); // outside a box
    }

    [Fact]
    public void Classes_take_the_sheets_sizes_fonts_backgrounds_glows_and_animations()
    {
        // chat-dark.scss: a font-size is a share of the parent's; .big inside .userdanger is both
        (string text, List<ChatSpan> spans) = Read("<span class='userdanger'>A<span class='big'>B</span></span> <span class='clown'>C</span> <span class='mansus'>D</span> <span class='hypnophrase'>E</span> <span class='drone'>F</span>");
        Assert.Equal(1.85f, At(spans, text.IndexOf('A')).Scale, 3);
        Assert.Equal(1.85f * 1.85f, At(spans, text.IndexOf('B')).Scale, 3);
        Assert.Equal(("Comic Sans MS", 1.6f, true), (At(spans, text.IndexOf('C')).Font, At(spans, text.IndexOf('C')).Scale, At(spans, text.IndexOf('C')).Bold));
        Assert.Equal(0x0D9B00FFu, At(spans, text.IndexOf('D')).Glow);
        Assert.Equal(ChatStyles.Hypnocolor, At(spans, text.IndexOf('E')).Effect);
        Assert.Equal(ChatStyles.Hsl(287, 62, 36), At(spans, text.IndexOf('F')).Bg);
        Assert.Equal("Georgia", At(Read("<h2>T</h2>").Spans, 0).Font); // the chat's headings
    }

    [Fact]
    public void Hidden_text_is_dropped_and_a_margin_is_em_spaces_that_survive_the_lines_trim()
    {
        Assert.Equal("ab", Read("a<span class='hidden'>secret</span>b").Text);
        // a scanner's readout (irradiated.dm: <span class='alert ml-1'>)
        Assert.Equal("Scan\n\u2003Rads", Read("Scan<br><span class='alert ml-1'>Rads</span>").Text);
    }

    [Fact]
    public void A_drawn_picture_is_one_object_character_in_a_style_that_carries_its_source()
    {
        // icon2html's <img class=' icon icon-STATE' src='iconops:...'>
        (string text, List<ChatSpan> spans) = Read("<img class=' icon icon-toolbox' src='iconops:icons/obj/storage/toolbox.dmi|red|1|106,2,1,1'> That's a toolbox. <img src='http://x/y.png'>");
        Assert.Equal("\uFFFC That's a toolbox.", text); // a picture the client cannot draw is dropped, as before
        ChatStyle picture = At(spans, 0);
        Assert.Equal(("iconops:icons/obj/storage/toolbox.dmi|red|1|106,2,1,1", true), (picture.Image, picture.IconSized));
        Assert.Null(At(spans, 2).Image);
        Assert.Equal(2.5f, At(Read("<img class='bigicon icon' src='iconops:a|b|1'>").Spans, 0).Scale); // the poll's picture
    }

    [Fact]
    public void Centred_classes_centre_their_block()
    {
        var blocks = new List<HtmlBlock>();
        HtmlText.ToPlain("<div class='memo'>Memo</div>", null, new List<ChatSpan>(), blocks);
        Assert.Contains(blocks, b => b.Align == HtmlAlign.Center && b.Length > 0);
    }

    [Fact]
    public void Animations_run_their_keyframes_and_upside_down_text_reads_backwards()
    {
        Assert.Equal(ChatStyles.Hsl(0, 90.8, 66.1), ChatStyles.AnimatedColor(ChatStyles.Phobia, 0));
        Assert.Equal(ChatStyles.Hsl(0, 100, 43.3), ChatStyles.AnimatedColor(ChatStyles.Phobia, 0.375));
        Assert.Equal(ChatStyles.Hsl(191.9, 83.4, 71.6), ChatStyles.AnimatedColor(ChatStyles.Hypnocolor, 1.5)); // the end, then back
        Assert.Equal(ChatStyles.Hsl(0, 0, 12.5), ChatStyles.AnimatedColor(ChatStyles.Hypnocolor, 3.0));
        Assert.Equal("¡ᴉɥ", ChatStyles.TurnUpsideDown("hi!"));
    }

    [Fact]
    public void A_tooltip_span_carries_its_text_and_a_linkify_element_links_its_web_addresses()
    {
        var links = new List<ChatLink>();
        var spans = new List<ChatSpan>();
        // tg's span_tooltip (the voice's hint) and an OOC message's linkify
        string plain = HtmlText.ToPlain("<span data-component=\"Tooltip\" data-content=\"His voice sounds masculine.\" class=\"tooltip\">Bob</span> says "
            + "<span class='message linkify'>see https://tgstation13.org/wiki and www.example.com too</span> not http://outside.org", links, spans);
        ChatSpan bob = spans.Single(s => s.Style.Tip != null);
        Assert.Equal("His voice sounds masculine.", bob.Style.Tip);
        Assert.Equal("Bob", plain.Substring(bob.Start, bob.Length));
        Assert.Equal(new[] { "https://tgstation13.org/wiki", "http://www.example.com" }, links.Select(l => l.Href)); // the text outside .linkify stays plain
        Assert.Equal("www.example.com", plain.Substring(links[1].Start, links[1].Length));
        Assert.True(HtmlText.IsWebLink(links[0].Href));
        Assert.False(HtmlText.IsWebLink("byond://?src=1"));
    }
}
