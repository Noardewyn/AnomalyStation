using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// tg's word filter and message of the day (configuration.dm, chat_filter.dm): the configuration loads config/word_filter.toml (or the
/// legacy in_character_filter.txt) into the IC, PDA and OOC regexes, which name the blocked word and its reason; the PDA censor swaps a
/// blocked word for a grawlix; the MOTD joins the files the MOTD entries name (motd.txt when none does).
/// </summary>
public class ChatFilterTests
{
    private const string TgWordFilter = """
        # tg's config/word_filter.toml
        [shared]
        "blockedinshared" = "This message is not allowed anywhere, please use a different weird test phrase."
        [ic]
        "BlockedInIC" = "This message is not allowed IC, please use a different weird test phrase."
        [ic_outside_pda]
        "<(0_0<)" = "Kirby dancing is strictly prohibited on this server."
        [soft_shared]
        "testsoftblocks" = "You risk being banned if this term is used improperly."
        [soft_ic]
        "testsofterblocks" = "This term is commonly considered OOC, only use it with context."
        [soft_ic_outside_pda]
        "testsoftestblocks" = "Stop saying debug phrases ICly."
        """;

    private static BootPieces Boot(ulong seed, params (string Name, string Text)[] files)
    {
        var w = new BootPieces(seed, notTranslatedThrows: false); // log_config and DelayedMessageAdmins reach the logging and the timer
        foreach ((string name, string text) in files)
            w.Files.WriteText("config/" + name, text);
        w.LoadConfig();
        return w;
    }

    [Fact]
    public void The_word_filter_toml_fills_each_filter_with_its_words_and_reasons()
    {
        using BootPieces w = Boot(19100, ("word_filter.toml", TgWordFilter));

        DmList ic = is_ic_filtered("You are BLOCKEDINIC, friend");
        Assert.Equal("blockedinic", ic[CHAT_FILTER_INDEX_WORD]); // the keys are lowered, the match is case-blind
        Assert.Equal("This message is not allowed IC, please use a different weird test phrase.", ic[CHAT_FILTER_INDEX_REASON]);
        Assert.Null(is_ooc_filtered("You are blockedinic, friend")); // IC words are fine in OOC
        Assert.Equal("blockedinshared", is_ooc_filtered("well blockedinshared")[CHAT_FILTER_INDEX_WORD]);
        Assert.Null(is_ic_filtered("ablockedinic is a longer word"));

        // the emoticon is split on whitespace, not on word bounds; the PDA allows it
        Assert.Equal("Kirby dancing is strictly prohibited on this server.", is_ic_filtered("look <(0_0<) here")[CHAT_FILTER_INDEX_REASON]);
        Assert.Null(is_ic_filtered_for_pdas("look <(0_0<) here"));
        Assert.Equal("Stop saying debug phrases ICly.", is_soft_ic_filtered("testsoftestblocks")[CHAT_FILTER_INDEX_REASON]);
        Assert.Null(is_soft_ic_filtered_for_pdas("testsoftestblocks"));
        Assert.Equal("testsoftblocks", is_soft_ooc_filtered("so testsoftblocks")[CHAT_FILTER_INDEX_WORD]);
        Assert.Contains(w.Log, l => l.Contains("Loading config file word_filter.toml...", StringComparison.Ordinal));
    }

    [Fact]
    public void Without_a_filter_file_nothing_is_filtered_and_the_legacy_file_filters_outside_the_PDA()
    {
        using (BootPieces none = Boot(19101))
        {
            Assert.Null(datum_controller_configuration.ic_filter_regex);
            Assert.Null(is_ic_filtered("blockedinic"));
            Assert.Null(is_soft_ooc_filtered("testsoftblocks"));
        }

        using BootPieces w = Boot(19102, ("in_character_filter.txt", "# a comment line\nheck\n\ndarn\n"));
        DmList result = is_ic_filtered("oh heck");
        Assert.Equal("heck", result[CHAT_FILTER_INDEX_WORD]);
        Assert.Equal("No reason available", result[CHAT_FILTER_INDEX_REASON]);
        Assert.Null(is_ic_filtered("a comment line"));
        Assert.Null(is_ic_filtered_for_pdas("oh heck")); // the older filter didn't apply to PDA
        Assert.Null(is_ooc_filtered("darn"));
    }

    [Fact]
    public void A_filter_of_emoticons_alone_blocks_only_its_emoticons()
    {
        using BootPieces w = Boot(19103, ("word_filter.toml", "[shared]\n\":)\" = \"No smiling.\"\n"));
        Assert.Null(is_ooc_filtered("a plain message"));
        Assert.Equal(":)", is_ooc_filtered("hello :) there")[CHAT_FILTER_INDEX_WORD]);
    }

    [Fact]
    public void The_PDA_censor_swaps_a_blocked_word_for_a_grawlix_of_its_length()
    {
        using BootPieces w = Boot(19104, ("word_filter.toml", TgWordFilter));
        string censored = (string)censor_ic_filter_for_pdas("hey blockedinic <(0_0<) ok");
        Assert.StartsWith("hey ", censored, StringComparison.Ordinal);
        Assert.EndsWith(" <(0_0<) ok", censored, StringComparison.Ordinal);
        Assert.Equal("hey blockedinic <(0_0<) ok".Length, censored.Length);
        Assert.DoesNotContain("blockedinic", censored, StringComparison.Ordinal);
    }

    [Fact]
    public void The_MOTD_joins_the_files_its_entries_name_or_reads_motd_txt()
    {
        using (BootPieces w = Boot(19105, ("motd.txt", "<h1>Welcome</h1>")))
            Assert.Equal("<h1>Welcome</h1><br>", config.motd);

        using (BootPieces w = Boot(19106, ("config.txt", "MOTD news.txt\nMOTD rules.txt\nMOTD gone.txt"), ("news.txt", "News"), ("rules.txt", "Rules"), ("motd.txt", "unread")))
        {
            Assert.Equal("News\nRules<br>", config.motd);
            Assert.Contains(w.Log, l => l.Contains("MOTD file gone.txt didn't exist", StringComparison.Ordinal));
        }

        using (BootPieces w = Boot(19107))
            Assert.Equal("", config.motd);
    }
}
