// Translated from tgstation (snapshot 1d99bd7f): code/__HELPERS/announcements.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public static partial class GlobalProcs
{
    /**
     * Sends a div formatted chat box announcement
     *
     * Arguments
     * * text - required, the text to announce
     * * title - optional, the title of the announcement.
     * * players - optional, a list of all players to send the message to. defaults to the entire world
     * * play_sound - if TRUE, play a sound with the announcement (based on player option)
     * * sound_override - optional, override the default announcement sound
     * * sender_override - optional, modifies the sender of the announcement
     * * encode_title - if TRUE, the title will be HTML encoded (escaped)
     * * encode_text - if TRUE, the text will be HTML encoded (escaped)
     */
    // tg: code/__HELPERS/announcements.dm:23
    public static void send_ooc_announcement(object text = null, object title = null, object players = null, object play_sound = null, object sound_override = null, object sender_override = null, object encode_title = null, object encode_text = null)
    {
        title ??= "";
        play_sound ??= TRUE;
        sound_override ??= Dm.resource("sound/misc/bloop.ogg");
        sender_override ??= "Server Admin Announcement";
        encode_title ??= TRUE;
        encode_text ??= FALSE;
        if (text == null)
            return;

        DmList announcement_strings = Dm.list();

        if (Dm.truthy(encode_title) && Dm.truthy(title) && Dm.length(title) > 0)
        {
            title = html_encode(title);
            if (Dm.truthy(encode_text))
            {
                text = html_encode(text);
                if (!Dm.truthy(Dm.length(text)))
                    return;
            }
        }

        announcement_strings.Add(span_major_announcement_title(Dm.str(sender_override)));
        announcement_strings.Add(span_subheader_announcement_text(Dm.str(title)));
        announcement_strings.Add(span_ooc_announcement_text(Dm.str(text)));
        string finalized_announcement = create_ooc_announcement_div(jointext(announcement_strings, ""));

        if (islist(players))
        {
            foreach (mob target in Dm.each<mob>(players))
            {
                to_chat(target, finalized_announcement);
                if (Dm.truthy(play_sound) && Dm.truthy(target.client?.prefs.read_preference(typeof(datum_preference_toggle_sound_announcements))))
                    Dm.output_to(target, sound(sound_override)); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
            }
        }
        else
        {
            to_chat(world, finalized_announcement);

            if (!Dm.truthy(play_sound))
                return;

            foreach (mob player in Dm.each<mob>(GLOB.player_list))
            {
                if (Dm.truthy(player.client?.prefs.read_preference(typeof(datum_preference_toggle_sound_announcements))))
                    Dm.output_to(player, sound(sound_override)); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
            }
        }
    }

    /**
     * Inserts a span styled message into an alert box div
     *
     * Arguments
     * * message - required, the message contents
     * * color - optional, set a div color other than default
     */
    // tg: code/__HELPERS/announcements.dm:77
    public static string create_announcement_div(object message = null, object color = null)
    {
        color ??= "default";
        return Dm.text("<div class='chat_alert_[]'>[]</div>", color, message);
    }

    /**
     * Inserts a span styled message into an OOC alert style div
     *
     * Arguments
     * * message - required, the message contents
     */
    // tg: code/__HELPERS/announcements.dm:83
    public static string create_ooc_announcement_div(object message = null)
    {
        return Dm.text("<div class='ooc_alert'>[]</div>", message);
    }
}
