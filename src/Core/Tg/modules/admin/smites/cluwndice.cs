// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/cluwndice.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Makes the target's blood a beautiful rainbow
// tg: code/modules/admin/smites/cluwndice.dm:2
public partial class datum_smite_clownify_blood : datum_smite
{
    // tg: code/modules/admin/smites/cluwndice.dm:6
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);

        if (!iscarbon(target))
        {
            to_chat(user, span_warning("This must be used on a carbon mob."), confidential: TRUE);
            return;
        }

        mob_living_carbon carbon_target = target as mob_living_carbon;
        carbon_target.set_blood_type(typeof(datum_blood_type_clown));
        Dm.output_to(carbon_target, Dm.resource("sound/items/bikehorn.ogg")); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
    }
}
