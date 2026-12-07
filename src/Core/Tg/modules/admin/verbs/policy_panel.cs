// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/policy_panel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The policy is the server's policy.json (the configuration loads it, config.policy).

// tg: code/modules/admin/verbs/policy_panel.dm:1  ADMIN_VERB(policy_panel, R_ADMIN, "Policy Panel", "View all policy the server has set.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_policy_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (!Dm.truthy(length(config?.policy)))
        {
            await tgui_alert(user.mob, "Policy hasn't loaded yet (or the server has none set).", "Policy Panel", Dm.list("OK"));
            return;
        }

        var tgui = Dm.@new<datum_policy_panel>();
        await tgui.ui_interact(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("Policy Panel"): the blackbox (not translated)
    }
}

// Very simple panel that reports all the policy the server has set.
// tg: code/modules/admin/verbs/policy_panel.dm:11
public partial class datum_policy_panel : datum
{
    // tg: code/modules/admin/verbs/policy_panel.dm:14
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "Policypanel");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/policy_panel.dm:19
    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // tg: code/modules/admin/verbs/policy_panel.dm:22
    public override void ui_close(mob user = null)
    {
        qdel(this);
    }

    // tg: code/modules/admin/verbs/policy_panel.dm:25
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        data["policy"] = config.policy;
        return data;
    }
}
