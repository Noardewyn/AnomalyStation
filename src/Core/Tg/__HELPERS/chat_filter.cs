// Translated from tgstation (snapshot 1d99bd7f): code/__HELPERS/chat_filter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file, with the macros of code/__DEFINES/chat_filter.dm. The regexes are built from config/word_filter.toml (or the legacy
// in_character_filter.txt) by the configuration's LoadChatFilter; without either file they stay null and nothing is filtered.

public static partial class GlobalProcs
{
    // tg: code/__HELPERS/chat_filter.dm:3  #define GET_MATCHED_GROUP(regex) (LOWER_TEXT(regex.group[2] || regex.match))
    // [2] is the group index of the blocked term when it is not using word bounds.
    private static string GET_MATCHED_GROUP(regex filter) => LOWER_TEXT(Dm.truthy(filter.group?[2]) ? filter.group[2] : filter.match);

    // tg: code/__DEFINES/chat_filter.dm:8  #define REPORT_CHAT_FILTER_TO_USER(user, filter_result)
    /// Given a chat filter result, will send a to_chat to the user telling them about why their message was blocked
    public static void REPORT_CHAT_FILTER_TO_USER(object user, DmList filter_result)
        => to_chat(user, span_warning(I18n.T("The word <b>[]</b> is prohibited: []", html_encode(filter_result[CHAT_FILTER_INDEX_WORD]), html_encode(filter_result[CHAT_FILTER_INDEX_REASON]))));

    // tg: code/__DEFINES/chat_filter.dm:12  #define CAN_BYPASS_FILTER(user) (!isnull(user?.client?.holder))
    /// Given a user, returns TRUE if they are allowed to bypass the filter.
    public static bool CAN_BYPASS_FILTER(mob user) => user?.client?.holder != null;

    /// Given a text, will return what word is on the IC filter, with the reason.
    /// Returns null if the message is OK.
    // tg: code/__HELPERS/chat_filter.dm:7
    public static DmList is_ic_filtered(object message = null)
    {
        regex filter = datum_controller_configuration.ic_filter_regex;
        if (Dm.truthy(filter?.Find(message)))
        {
            string matched_group = GET_MATCHED_GROUP(filter);
            return Dm.list(
                matched_group,
                FirstReason(matched_group, datum_controller_configuration.ic_filter_reasons, datum_controller_configuration.ic_outside_pda_filter_reasons, datum_controller_configuration.shared_filter_reasons));
        }

        return null;
    }

    /// Given a text, will return what word is on the soft IC filter, with the reason.
    /// Returns null if the message is OK.
    // tg: code/__HELPERS/chat_filter.dm:19
    public static DmList is_soft_ic_filtered(object message = null)
    {
        regex filter = datum_controller_configuration.soft_ic_filter_regex;
        if (Dm.truthy(filter?.Find(message)))
        {
            string matched_group = GET_MATCHED_GROUP(filter);
            return Dm.list(
                matched_group,
                FirstReason(matched_group, datum_controller_configuration.soft_ic_filter_reasons, datum_controller_configuration.soft_ic_outside_pda_filter_reasons, datum_controller_configuration.soft_shared_filter_reasons));
        }

        return null;
    }

    /// Given a text, will return what word is on the OOC filter, with the reason.
    /// Returns null if the message is OK.
    // tg: code/__HELPERS/chat_filter.dm:31
    public static DmList is_ooc_filtered(object message = null)
    {
        regex filter = datum_controller_configuration.ooc_filter_regex;
        if (Dm.truthy(filter?.Find(message)))
        {
            string matched_group = GET_MATCHED_GROUP(filter);
            return Dm.list(matched_group, datum_controller_configuration.shared_filter_reasons[matched_group]);
        }

        return null;
    }

    /// Given a text, will return that word is on the soft OOC filter, with the reason.
    /// Returns null if the message is OK.
    // tg: code/__HELPERS/chat_filter.dm:40
    public static DmList is_soft_ooc_filtered(object message = null)
    {
        regex filter = datum_controller_configuration.soft_ooc_filter_regex;
        if (Dm.truthy(filter?.Find(message)))
        {
            string matched_group = GET_MATCHED_GROUP(filter);
            return Dm.list(matched_group, datum_controller_configuration.soft_shared_filter_reasons[matched_group]);
        }

        return null;
    }

    /// Checks a PDA message against the IC/Soft IC filter. Returns TRUE if the message should be sent.
    /// Notifies the user passed in arguments if the message matched either filter.
    // tg: code/__HELPERS/chat_filter.dm:49
    public static async DmTask<object> check_pda_message_against_filter(object message = null, mob user = null)
    {
        DmList filter_result = CAN_BYPASS_FILTER(user) ? null : is_ic_filtered_for_pdas(message);
        if (filter_result != null)
        {
            REPORT_CHAT_FILTER_TO_USER(user, filter_result);
            return FALSE;
        }

        DmList soft_filter_result = CAN_BYPASS_FILTER(user) ? null : is_soft_ic_filtered_for_pdas(message);
        if (soft_filter_result != null)
        {
            if (!Dm.eq(await tgui_alert(user, I18n.T("Your message contains \"[]\". \"[]\", Are you sure you want to send it?", soft_filter_result[CHAT_FILTER_INDEX_WORD], soft_filter_result[CHAT_FILTER_INDEX_REASON]), I18n.T("Soft Blocked Word"), Dm.list("Yes", "No")), "Yes"))
                return FALSE;
            message_admins(Dm.text("[] has passed the soft filter for \"[]\" they may be using a disallowed term in PDA messages. Message: \"[]\"", ADMIN_LOOKUPFLW(user), soft_filter_result[CHAT_FILTER_INDEX_WORD], message));
            log_admin_private(Dm.text("[] has passed the soft filter for \"[]\" they may be using a disallowed term in PDA messages. Message: \"[]\"", key_name(user), soft_filter_result[CHAT_FILTER_INDEX_WORD], message));
        }

        return TRUE;
    }

    /// Given a text, will return what word is on the IC filter, ignoring words allowed on the PDA, with the reason.
    /// Returns null if the message is OK.
    // tg: code/__HELPERS/chat_filter.dm:66
    public static DmList is_ic_filtered_for_pdas(object message = null)
    {
        regex filter = datum_controller_configuration.ic_outside_pda_filter_regex;
        if (Dm.truthy(filter?.Find(message)))
        {
            string matched_group = GET_MATCHED_GROUP(filter);
            return Dm.list(
                matched_group,
                FirstReason(matched_group, datum_controller_configuration.ic_filter_reasons, datum_controller_configuration.shared_filter_reasons));
        }

        return null;
    }

    /// Given a text, will return what word is on the soft IC filter, ignoring words allowed on the PDA, with the reason.
    /// Returns null if the message is OK.
    // tg: code/__HELPERS/chat_filter.dm:78
    public static DmList is_soft_ic_filtered_for_pdas(object message = null)
    {
        regex filter = datum_controller_configuration.soft_ic_outside_pda_filter_regex;
        if (Dm.truthy(filter?.Find(message)))
        {
            string matched_group = GET_MATCHED_GROUP(filter);
            return Dm.list(
                matched_group,
                FirstReason(matched_group, datum_controller_configuration.soft_ic_filter_reasons, datum_controller_configuration.soft_shared_filter_reasons));
        }

        return null;
    }

    ///Given a pda message, will replace any match in the message with grawlixs.
    // tg: code/__HELPERS/chat_filter.dm:89
    public static object censor_ic_filter_for_pdas(object message = null)
    {
        if (datum_controller_configuration.ic_outside_pda_filter_regex != null)
            message = datum_controller_configuration.ic_outside_pda_filter_regex.Replace(message, "/proc/" + nameof(grawlix));
        if (datum_controller_configuration.soft_ic_outside_pda_filter_regex != null)
            message = datum_controller_configuration.soft_ic_outside_pda_filter_regex.Replace(message, "/proc/" + nameof(grawlix));
        return message;
    }

    /// Logs to the filter log with the given message, match, and scope
    // tg: code/__HELPERS/chat_filter.dm:97
    public static void log_filter(object scope = null, object message = null, DmList filter_result = null)
    {
        log_filter_raw(Dm.text("[] filter:\n\tMessage: []\n\tFilter match: []", scope, message, filter_result[CHAT_FILTER_INDEX_WORD]));
    }

    // tg's `a[word] || b[word] || c[word]`: the first list with a reason for the word
    private static object FirstReason(string word, params DmList[] reasons)
    {
        object reason = null;
        foreach (DmList list in reasons)
        {
            reason = list?[word];
            if (Dm.truthy(reason))
                break;
        }
        return reason;
    }
}
