// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/fake_bwoink.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Sends the target a fake adminhelp sound
// tg: code/modules/admin/smites/fake_bwoink.dm:2
public partial class datum_smite_fake_bwoink : datum_smite
{
    // tg: code/modules/admin/smites/fake_bwoink.dm:5
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        Dm.output_to(target, Dm.resource("sound/effects/adminhelp.ogg")); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
    }
}
