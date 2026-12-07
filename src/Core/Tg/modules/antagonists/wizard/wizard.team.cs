// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/wizard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/wizard.dm:4
public partial class datum_antagonist_wizard : datum_antagonist
{
    public virtual void create_wiz_team()
    {
        wiz_team = Dm.@new<datum_team_wizard>(owner);
        wiz_team.name = Dm.text("[] team", owner.current.real_name);
        wiz_team.master_wizard = this;
    }
}
