// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/admin_verbs.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (D358, the admin tools campaign): add_admin_verbs and remove_admin_verbs. The file's ADMIN_VERBs come in the campaign's
// slices (docs/ai/specs/admin.md). control_freak is BYOND's skin and macro lock (rules 13).

public partial class client
{
    // tg: code/modules/admin/admin_verbs.dm:4
    public virtual void add_admin_verbs()
    {
        // control_freak = CONTROL_FREAK_SKIN | CONTROL_FREAK_MACROS: BYOND's skin (rules 13)
        SSadmin_verbs?.assosciate_admin(this);
    }

    // tg: code/modules/admin/admin_verbs.dm:8
    public virtual void remove_admin_verbs()
    {
        // control_freak = initial(control_freak): BYOND's skin (rules 13)
        SSadmin_verbs?.deassosciate_admin(this);
    }
}

// tg: code/modules/admin/admin_verbs.dm:540  ADMIN_VERB(deadmin, R_NONE, "DeAdmin", "Shed your admin powers.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_deadmin : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.deactivate();
        to_chat(user, span_interface("You are now a normal player."));
        log_admin(Dm.text("[] deadminned themselves.", key_name(user)));
        message_admins(Dm.text("[] deadminned themselves.", key_name_admin(user)));
        // BLACKBOX_LOG_ADMIN_VERB("Deadmin"): the blackbox (not translated)
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/admin_verbs.dm:121  ADMIN_VERB(check_antagonists, R_ADMIN, "Check Antagonists", ...)
public partial class datum_admin_verb_check_antagonists : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.check_antagonists();
        log_admin(Dm.text("[] checked antagonists.", key_name(user)));
        if (!isobserver(user.mob) && Dm.truthy(SSticker.HasRoundStarted()))
            message_admins(Dm.text("[] checked antagonists.", key_name_admin(user)));
        // BLACKBOX_LOG_ADMIN_VERB("Check Antagonists"): the blackbox (not translated)
    }
}
