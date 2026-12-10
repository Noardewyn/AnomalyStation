// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/magic_servant/servant.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The magic servant: a ghost the servant summon brought in, whose one objective is to serve the summoner.

// tg: code/modules/antagonists/magic_servant/servant.dm:1
public partial class datum_antagonist_magic_servant : datum_antagonist
{
    // tg: code/modules/antagonists/magic_servant/servant.dm:7
    public virtual void setup_master(mob M = null)
    {
        var O = Dm.@new<datum_objective>(I18n.T("Serve [].", M.real_name));
        O.owner = owner;
        Dm.combine(ref objectives, O);
    }

    // tg: code/modules/antagonists/magic_servant/servant.dm:12
    public override async DmTask greet()
    {
        await base.greet();
        await owner.announce_objectives();
    }
}
