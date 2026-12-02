// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/diagnostics.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (D358, the admin tools campaign): Reload Admins. The file's other verbs come in the campaign's slices.

// tg: code/modules/admin/verbs/diagnostics.dm:66  ADMIN_VERB(reload_admins, R_NONE, "Reload Admins", "Reloads all admins from the database.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_reload_admins : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object confirm = await tgui_alert(user, "Are you sure you want to reload all admins?", "Confirm", Dm.list("Yes", "No"));
        if (!Dm.eq(confirm, "Yes"))
            return;

        load_admins();
        // BLACKBOX_LOG_ADMIN_VERB("Reload All Admins"): the blackbox (not translated)
        message_admins(Dm.text("[] manually reloaded admins", key_name_admin(user)));
    }
}
