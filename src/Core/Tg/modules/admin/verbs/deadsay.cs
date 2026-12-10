// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/deadsay.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// get_dead_say (deadsay.dm:27) is the deadsay keybinding's prompt; the console's admin-verb dsay TEXT also runs the verb.

// tg: code/modules/admin/verbs/deadsay.dm:2  ADMIN_VERB(dsay, R_NONE, "DSay", "Speak to the dead.", ADMIN_CATEGORY_GAME)
//  VERB_ARG(message, VERB_ARG_TYPE_TEXT, VERB_ARG_SOURCE_INPUT)
public partial class datum_admin_verb_dsay : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_dsay), "/datum/admin_verb/dsay/proc/__avd_do_verb", "message", VERB_ARG_TYPE_TEXT, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object message = structured_args?["message"];
        if (Dm.truthy(Dm.bitand(user.prefs.muted, MUTE_DEADCHAT)))
        {
            to_chat(user, span_danger("You cannot send DSAY messages (muted)."), confidential: TRUE);
            return;
        }

        if (Dm.truthy(user.handle_spam_prevention(message, MUTE_DEADCHAT)))
            return;

        message = copytext_char(message, 1, MAX_MESSAGE_LEN);
        user.mob.log_talk(message, LOG_DSAY);

        if (!Dm.truthy(message))
            return;
        object rank_name = user.holder.rank_names();
        object admin_name = user.key;
        if (Dm.truthy(user.holder.fakekey))
        {
            rank_name = pick(strings("admin_nicknames.json", "ranks", "config"));
            admin_name = pick(strings("admin_nicknames.json", "names", "config"));
        }
        string name_and_rank = Dm.text("[] ([])", span_tooltip(Dm.str(rank_name), "STAFF"), admin_name);

        deadchat_broadcast(Dm.text("[] [] says, <span class='message'>\"[]\"</span>", span_prefix("DEAD:"), name_and_rank, emoji_parse(message)));

        // BLACKBOX_LOG_ADMIN_VERB("Dsay"): the blackbox (not translated)
        await DmTask.CompletedTask;
    }
}

public partial class client : datum
{
    // tg: code/modules/admin/verbs/deadsay.dm:27
    public virtual async DmTask get_dead_say()
    {
        // DEVIATION(DV1320): BYOND's input() text prompt is the port's tgui text input (the input() shim has no window)
        object msg = await tgui_input_text(this, null, "dsay \"text\"");
        if (msg == null)
            return;
        await SSadmin_verbs.dynamic_invoke_verb(this, typeof(datum_admin_verb_dsay), msg);
    }
}
