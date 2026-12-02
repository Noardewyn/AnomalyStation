// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/special_verbs.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (D358, the admin tools campaign): Readmin, the console's readmin command. show_verbs (Adminverbs - Show) is BYOND's verb
// panel (rules 13); admin_2fa_verify is tg's database 2FA (not ported).

public partial class client
{
    // tg: code/modules/admin/verbs/special_verbs.dm:13  GAME_VERB_PROC_DESC(/client, readmin, "Readmin", "Regain your admin powers.", "Admin")
    public virtual void readmin()
    {
        var A = GLOB.deadmins[ckey] as datum_admins;

        if (A == null)
        {
            A = GLOB.admin_datums[ckey] as datum_admins;
            if (A == null)
            {
                string msg = " is trying to readmin but they have no deadmin entry";
                message_admins(Dm.text("[][]", key_name_admin(this), msg));
                log_admin_private(Dm.text("[][]", key_name(this), msg));
                return;
            }
        }

        A.associate(this);

        if (holder == null)
            return; //This can happen if an admin attempts to vv themself into somebody elses's deadmin datum by getting ref via brute force

        to_chat(this, span_interface("You are now an admin."), confidential: TRUE);
        message_admins(Dm.text("[] re-adminned themselves.", this));
        log_admin(Dm.text("[] re-adminned themselves.", this));
        // BLACKBOX_LOG_ADMIN_VERB("Readmin"): the blackbox (not translated)
    }
}
