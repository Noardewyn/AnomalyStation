// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/adminsay.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// get_admin_say (adminsay.dm:37) is BYOND's say-box hotkey (rules 13): the console's admin-verb cmd_admin_say TEXT stands for it.

// tg: code/modules/admin/verbs/adminsay.dm:1  ADMIN_VERB(cmd_admin_say, R_NONE, "ASay", "Send a message to other admins", ADMIN_CATEGORY_MAIN)
//  VERB_ARG(message, VERB_ARG_TYPE_TEXT, VERB_ARG_SOURCE_INPUT)
public partial class datum_admin_verb_cmd_admin_say : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_say), "/datum/admin_verb/cmd_admin_say/proc/__avd_do_verb", "message", VERB_ARG_TYPE_TEXT, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object message = structured_args?["message"];
        message = emoji_parse(copytext_char(message, 1, MAX_MESSAGE_LEN));
        if (!Dm.truthy(message))
            return;

        if (Dm.truthy(Dm.findtext(message, "@")) || Dm.truthy(Dm.findtext(message, "#")))
        {
            DmList link_results = check_asay_links(message);
            if (Dm.truthy(Dm.length(link_results)))
            {
                message = link_results[ASAY_LINK_NEW_MESSAGE_INDEX];
                link_results[ASAY_LINK_NEW_MESSAGE_INDEX] = null;
                DmList pinged_admin_clients = link_results[ASAY_LINK_PINGED_ADMINS_INDEX] as DmList;
                foreach (object iter_ckey in Dm.each(pinged_admin_clients))
                {
                    var iter_admin_client = pinged_admin_clients[iter_ckey] as client;
                    if (iter_admin_client?.holder == null)
                        continue;
                    window_flash(iter_admin_client);
                    Dm.output_to(iter_admin_client.mob, sound("sound/misc/asay_ping.ogg")); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
                }
            }
        }

        user.mob.log_talk(message, LOG_ASAY);
        message = keywords_lookup(message);
        object asay_color = user.prefs.read_preference(typeof(datum_preference_color_asay_color));
        string custom_asay_color = (Dm.truthy(config.Get(typeof(datum_config_entry_flag_allow_admin_asaycolor))) && Dm.truthy(asay_color)) ? Dm.text("<font color=[]>", asay_color) : Dm.text("<font color='[]'>", DEFAULT_ASAY_COLOR);
        message = Dm.text("[]</span>[]", span_adminsay(Dm.text("[] <EM>[]</EM> []: []<span class='message linkify'>[]", span_prefix("ADMIN:"), key_name_admin(user), ADMIN_FLW(user.mob), custom_asay_color, message)), Dm.truthy(custom_asay_color) ? "</font>" : null);
        foreach (object item in Dm.each(GLOB.admins))
        {
            var admin = (client)item;
            to_chat(admin,
                type: MESSAGE_TYPE_ADMINCHAT,
                html: message,
                avoid_highlighting: admin == user ? TRUE : FALSE,
                confidential: TRUE);
        }

        // BLACKBOX_LOG_ADMIN_VERB("Asay"): the blackbox (not translated)
    }
}
