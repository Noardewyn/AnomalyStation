// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/panicbunker.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the two verbs set the config's panic bunker flags; the database they need is the host's (admin_sql). The checks that hold a
// new player at connection (IsBanned.dm:35, client_procs.dm:700) are not translated, so the flags change nothing for a connecting client. BYOND's input() as
// num and as text are tgui's prompts (DV340); the number and the message are raw, as input() takes them.

// tg: code/modules/admin/verbs/panicbunker.dm:1  ADMIN_VERB(panic_bunker, R_SERVER, "Toggle Panic Bunker", "Toggles the panic bunker for the server.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_panic_bunker : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (admin_sql() == null) // !CONFIG_GET(flag/sql_enabled): the flag is whether the host has a database (DV1066)
        {
            to_chat(user, span_adminnotice("The Database is not enabled!"), confidential: TRUE);
            return;
        }

        float new_pb = Dm.truthy(config.Get(typeof(datum_config_entry_flag_panic_bunker))) ? FALSE : TRUE;
        bool interview = Dm.truthy(config.Get(typeof(datum_config_entry_flag_panic_bunker_interview)));
        object time_rec = 0;
        object message = "";
        if (Dm.truthy(new_pb))
        {
            time_rec = await tgui_input_number(user, "How many living minutes should they need to play? 0 to disable.", "Shit's fucked isn't it", config.Get(typeof(datum_config_entry_number_panic_bunker_living)), 1000000000, 0, round_value: FALSE);
            if (time_rec == null)
                return;
            message = await tgui_input_text(user, "What should they see when they log in?", "MMM", config.Get(typeof(datum_config_entry_string_panic_bunker_message)), encode: FALSE);
            if (message == null)
                return;
            message = replacetext(message, "%minutes%", time_rec);
            await config.Set(typeof(datum_config_entry_number_panic_bunker_living), time_rec);
            await config.Set(typeof(datum_config_entry_string_panic_bunker_message), message);

            object interview_sys = await tgui_alert(user, "Should the interview system be enabled? (Allows players to connect under the hour limit and force them to be manually approved to play)", "Enable interviews?", Dm.list("Enable", "Disable"));
            interview = Dm.eq(interview_sys, "Enable");
            await config.Set(typeof(datum_config_entry_flag_panic_bunker_interview), interview ? TRUE : FALSE);
        }
        await config.Set(typeof(datum_config_entry_flag_panic_bunker), new_pb);
        log_admin(Dm.text("[] has toggled the Panic Bunker, it is now [].", key_name(user), Dm.truthy(new_pb) ? Dm.text("on and set to [] with a message of []. The interview system is []", time_rec, message, interview ? "enabled" : "disabled") : "off"));
        message_admins(Dm.text("[] has toggled the Panic Bunker, it is now [].", key_name_admin(user), Dm.truthy(new_pb) ? Dm.text("enabled with a living minutes requirement of []. The interview system is []", time_rec, interview ? "enabled" : "disabled") : "disabled"));
        if (Dm.truthy(new_pb) && admin_sql() == null) // !SSdbcore.Connect(): the host's database is the connection
            message_admins("The Database is not connected! Panic bunker will not work until the connection is reestablished.");
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Toggle Panic Bunker", Dm.truthy(new_pb) ? "Enabled" : "Disabled")); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
    }
}

// tg: code/modules/admin/verbs/panicbunker.dm:31  ADMIN_VERB(toggle_interviews, R_SERVER, "Toggle PB Interviews", "Toggle whether new players will be interviewed or blocked from connecting.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_toggle_interviews : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_panic_bunker))))
            to_chat(user, span_adminnotice("NOTE: The panic bunker is not enabled, so this change will not effect anything until it is enabled."), confidential: TRUE);
        float new_interview = Dm.truthy(config.Get(typeof(datum_config_entry_flag_panic_bunker_interview))) ? FALSE : TRUE;
        await config.Set(typeof(datum_config_entry_flag_panic_bunker_interview), new_interview);
        log_admin(Dm.text("[] has toggled the Panic Bunker's interview system, it is now [].", key_name(user), Dm.truthy(new_interview) ? "enabled" : "disabled"));
        message_admins(Dm.text("[] has toggled the Panic Bunker's interview system, it is now [].", key_name(user), Dm.truthy(new_interview) ? "enabled" : "disabled"));
    }
}
