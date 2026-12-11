// Translated from tgstation (snapshot 1d99bd7f): code/modules/unit_tests/chat_filter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.UnitTests;

/// Tests the sanity of the chat filter, ensuring it properly blocks words and gives the reason
// tg: code/modules/unit_tests/chat_filter.dm:9 (/datum/unit_test/chat_filter_sanity; class named by rules 2.3)
public sealed class datum_unit_test_chat_filter_sanity : TgUnitTest
{
    private const string BLOCKED_IC = "This message is not allowed IC, please use a different weird test phrase.";
    private const string BLOCKED_IC_OUTSIDE_PDA = "Kirby dancing is strictly prohibited on this server.";
    private const string BLOCKED_SHARED = "This message is not allowed anywhere, please use a different weird test phrase.";
    private const string SOFT_BLOCKED_IC = "This term is commonly considered OOC, only use it with context.";
    private const string SOFT_BLOCKED_IC_OUTSIDE_PDA = "Stop saying debug phrases ICly.";
    private const string SOFT_BLOCKED_SHARED = "You risk being banned if this term is used improperly.";

    // tg: code/modules/unit_tests/chat_filter.dm:11
    public override async DmTask Run()
    {
        // Update the chat filters to only have test phrases, just in case the toml is different
        datum_controller_configuration.shared_filter_reasons = Dm.list(Dm.kv("blockedinshared", BLOCKED_SHARED));
        datum_controller_configuration.ic_filter_reasons = Dm.list(Dm.kv("blockedinic", BLOCKED_IC));
        datum_controller_configuration.ic_outside_pda_filter_reasons = Dm.list(Dm.kv("<(0_0<)", BLOCKED_IC_OUTSIDE_PDA));
        datum_controller_configuration.soft_shared_filter_reasons = Dm.list(Dm.kv("testsoftblocks", SOFT_BLOCKED_SHARED));
        datum_controller_configuration.soft_ic_filter_reasons = Dm.list(Dm.kv("testsofterblocks", SOFT_BLOCKED_IC));
        datum_controller_configuration.soft_ic_outside_pda_filter_reasons = Dm.list(Dm.kv("testsoftestblocks", SOFT_BLOCKED_IC_OUTSIDE_PDA));
        config ??= Dm.@new<datum_controller_configuration>(); // tg's world always has its configuration; the harness world has none
        config.update_chat_filter_regexes();

        test_filter(
            "this message is blockedinic, AND has a comma (which needs word bounds)",
            "blockedinic",
            BLOCKED_IC,
            BLOCKED_IC,
            null);

        test_filter(
            "these words have filtered words in them: ablockedinic blockedinicbbbb aablockedinicbb",
            null,
            null,
            null,
            null);

        test_filter(
            "<(0_0<) <(0_0)> (>0_0)> KIRBY DANCE!!!",
            "<(0_0<)",
            BLOCKED_IC_OUTSIDE_PDA,
            null,
            null);

        test_filter(
            "This message is blockedinshared, meaning it's banned EVERYWHERE",
            "blockedinshared",
            BLOCKED_SHARED,
            BLOCKED_SHARED,
            BLOCKED_SHARED);

        test_filter(
            " This message has a space at the beginning, a  double space, and a space at the end, but it's fine! ",
            null,
            null,
            null,
            null);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/unit_tests/chat_filter.dm:62
    private void test_filter(
        object message,
        object blocked_word,
        object ic_filter_result,
        object pda_filter_result,
        object ooc_filter_result,
        object soft_ic_filter_result = null,
        object soft_pda_filter_result = null,
        object soft_ooc_filter_result = null)
    {
        DmList ic_filter = is_ic_filtered(message);
        DmList pda_filter = is_ic_filtered_for_pdas(message);
        DmList ooc_filter = is_ooc_filtered(message);
        DmList soft_ic_filter = is_soft_ic_filtered(message);
        DmList soft_pda_filter = is_soft_ic_filtered_for_pdas(message);
        DmList soft_ooc_filter = is_soft_ooc_filtered(message);

        test_filter_result("IC", message, ic_filter, ic_filter_result, blocked_word);
        test_filter_result("PDA", message, pda_filter, pda_filter_result, blocked_word);
        test_filter_result("OOC", message, ooc_filter, ooc_filter_result, blocked_word);
        test_filter_result("Soft_IC", message, soft_ic_filter, soft_ic_filter_result, blocked_word);
        test_filter_result("Soft_PDA", message, soft_pda_filter, soft_pda_filter_result, blocked_word);
        test_filter_result("Soft_OOC", message, soft_ooc_filter, soft_ooc_filter_result, blocked_word);
    }

    // tg: code/modules/unit_tests/chat_filter.dm:86
    private void test_filter_result(
        object filter_type,
        object message,
        DmList outcome,
        object expected_reason,
        object expected_blocked_word)
    {
        if (outcome == null && expected_reason == null)
            return;

        TEST_ASSERT_NOTNULL(outcome,
            Dm.text("[] was not blocked on the [] filter when it was expected to", message, filter_type));

        TEST_ASSERT_NOTNULL(expected_reason,
            Dm.text("[] was blocked on the [] filter when it wasn't expected to: []", message, filter_type, Dm.json_encode(outcome)));

        TEST_ASSERT_EQUAL(outcome[CHAT_FILTER_INDEX_WORD], expected_blocked_word,
            Dm.text("[] was blocked on the [] filter, but for a different word: \"[]\" (instead of [])", message, filter_type, outcome[CHAT_FILTER_INDEX_WORD], expected_blocked_word));

        TEST_ASSERT_EQUAL(outcome[CHAT_FILTER_INDEX_REASON], expected_reason,
            Dm.text("[] was blocked on the [] filter, but for a different reason: \"[]\" (instead of [])", message, filter_type, outcome[CHAT_FILTER_INDEX_REASON], expected_reason));
    }
}
