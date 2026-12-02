// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/server.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (D358, the admin tools campaign): Set Admin Notice. The file's other verbs come in the campaign's slices.

// tg: code/modules/admin/verbs/server.dm:230  ADMIN_VERB(set_admin_notice, R_SERVER, "Set Admin Notice", "Set an announcement that appears to everyone who joins the server. Only lasts this round.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_set_admin_notice : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // DEVIATION(DV340): input(...) as message|null is tgui's multiline text prompt
        object new_admin_notice = await tgui_input_text(
            user,
            "Set a public notice for this round. Everyone who joins the server will see it.\n(Leaving it blank will delete the current notice):",
            "Set Notice",
            GLOB.admin_notice,
            multiline: TRUE,
            encode: FALSE); // as message is raw text: admins may put HTML in the notice
        if (new_admin_notice == null)
            return;
        if (Dm.eq(new_admin_notice, GLOB.admin_notice))
            return;
        if (Dm.eq(new_admin_notice, ""))
        {
            message_admins(Dm.text("[] removed the admin notice.", key_name(user)));
            log_admin(Dm.text("[] removed the admin notice:\n[]", key_name(user), GLOB.admin_notice));
        }
        else
        {
            message_admins(Dm.text("[] set the admin notice.", key_name(user)));
            log_admin(Dm.text("[] set the admin notice:\n[]", key_name(user), new_admin_notice));
            to_chat(world, span_adminnotice(Dm.text("<b>Admin Notice:</b>\n \t []", new_admin_notice)), confidential: TRUE);
        }
        // BLACKBOX_LOG_ADMIN_VERB("Set Admin Notice"): the blackbox (not translated)
        GLOB.admin_notice = new_admin_notice;
    }
}
