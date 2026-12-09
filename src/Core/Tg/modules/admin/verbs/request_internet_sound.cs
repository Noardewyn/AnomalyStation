// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/request_internet_sound.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but the blackbox tally. The request is an address a player typed, shown to the admins as a link (span_linkify) and
// played only when an admin presses PLAY (web_sound).

public partial class mob : atom_movable
{
    // tg: code/modules/admin/verbs/request_internet_sound.dm:1  GAME_VERB(/mob, request_internet_sound, "Request Internet Sound", "OOC"): the body
    public virtual async DmTask __gvb_request_internet_sound(DmList structured_args = null)
    {
        mob user = usr ?? this; // the proc waits for the player's answers: usr is read once
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_request_internet_sound))))
        {
            to_chat(user, span_danger("This server has disabled internet sound requests."), confidential: TRUE);
            return;
        }

        string allowed = Dm.str(config.Get(typeof(datum_config_entry_string_request_internet_allowed)));
        object request_url = await tgui_input_text(user, Dm.text("Please input a URL. Supported sources: [].", replacetext(replacetext(allowed, "\\", ""), ",", ", ")), "Request Intenet sound");
        if (!Dm.truthy(request_url))
            return;

        // DEVIATION(DV1070): tg matches the sites anywhere in the text, so "http://10.0.0.1/?youtube.com/watch?v=" passes; here a site must follow the
        // scheme and the host's own labels at the start (the address is then handed to yt-dlp)
        regex allowed_regex = Dm.regex("^https?://(?:[a-z0-9-]+[.])*(?:" + replacetext(allowed, ",", "|") + ")", "i");
        if (!Dm.truthy(allowed_regex.Find(request_url)))
        {
            to_chat(user, span_danger(Dm.text("Invalid URL. Please use a URL from one of the following sites: []", replacetext(allowed, "\\", " "))), confidential: TRUE);
            return;
        }

        object credit = await tgui_alert(user, Dm.text("Credit yourself for requesting this song? (will show up as [])", user.ckey), "Credit Yourself?", Dm.list("No", "Yes", "Cancel"));

        if (Dm.eq(credit, "Cancel") || credit == null)
            return;

        else if (Dm.eq(credit, "Yes"))
            credit = Dm.text("[] requested this track.", user.ckey);
        else
            credit = null;

        log_internet_request(Dm.text("[]/([]): []", key, name, request_url));
        if (user.client != null)
        {
            if (Dm.truthy(Dm.bitand(user.client.prefs.muted, MUTE_INTERNET_REQUEST)))
            {
                to_chat(user, span_danger("You cannot request music at this time. (muted)."), confidential: TRUE);
                return;
            }
            if (Dm.truthy(user.client.handle_spam_prevention(request_url, MUTE_INTERNET_REQUEST)))
                return;
        }

        GLOB.requests.music_request(user.client, request_url);
        to_chat(user, span_info(Dm.text("You requested [] to be played.", span_linkify(html_encode(request_url)))), confidential: TRUE);

        DmList admin_message = Dm.list();
        admin_message.Add(Dm.text("[] [] has requested the following to be played:<br>", ADMIN_FULLMONTY(this), ADMIN_SC(this)));
        admin_message.Add(Dm.text("[] []", span_linkify(html_encode(request_url)), ADMIN_PLAY_INTERNET(request_url, credit)));

        foreach (client admin_client in Dm.each<client>(GLOB.admins))
        {
            if (Dm.truthy(Dm.bitand(get_chat_toggles(admin_client), CHAT_PRAYER)))
                to_chat(admin_client, fieldset_block("Internet sound requested", jointext(admin_message, ""), "boxed_message"), type: MESSAGE_TYPE_PRAYER, confidential: TRUE);
        }

        // SSblackbox.record_feedback("tally", "music_request", 1, "Music Request"): the blackbox (not translated)
    }

    // tg: code/modules/admin/verbs/request_internet_sound.dm:1  the verb proc (as pray's): a detached call of the body; a caller without a
    // client does nothing
    public virtual void request_internet_sound(params object[] __extra)
    {
        mob resolved_caller = usr ?? this;
        if (resolved_caller.client == null)
            return;
        Waiting.Detach(__gvb_request_internet_sound(Dm.list()));
    }
}
