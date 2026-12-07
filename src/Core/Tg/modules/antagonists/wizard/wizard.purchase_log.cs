// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/wizard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/wizard.dm:2
public partial class datum_controller_global_vars
{
    public DmList wizard_spellbook_purchases_by_key;

    public virtual void InitGlobalwizard_spellbook_purchases_by_key()
    {
        wizard_spellbook_purchases_by_key = Dm.list();
        Dm.append(ref gvars_datum_init_order, "wizard_spellbook_purchases_by_key");
    }
}
