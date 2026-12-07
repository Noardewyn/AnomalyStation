// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/curse_of_babel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Strikes the target with a lightning bolt
// tg: code/modules/admin/smites/curse_of_babel.dm:2
public partial class datum_smite_curse_of_babel : datum_smite
{
    // tg: code/modules/admin/smites/curse_of_babel.dm:7
    public override async DmTask<object> configure(client user = null)
    {
        duration = Dm.mul(await tgui_input_number(user, "How many minutes would you like this effect to last?", "Time", 1, 60, -1, round_value: FALSE), MINUTES);
        return null;
    }

    // tg: code/modules/admin/smites/curse_of_babel.dm:10
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        if (!iscarbon(target))
        {
            to_chat(user, span_warning("This must be used on a carbon mob."), confidential: TRUE);
            return;
        }

        await target.apply_status_effect(typeof(datum_status_effect_tower_of_babel), duration);
        to_chat(target, span_userdanger("The gods have punished you for your sins!"), confidential: TRUE);
    }
}
