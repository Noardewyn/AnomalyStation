// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/invincible.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/invincible.dm:11
public partial class datum_round_event_wizard_invincible : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/invincible.dm:11
    public override async DmTask<object> start()
    {
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.alive_mob_list))
        {
            await ((datum_reagents)human.reagents).add_reagent(typeof(datum_reagent_medicine_adminordrazine), 40);
            to_chat(human, span_notice(I18n.T("You feel invincible, nothing can hurt you!")));
        }
        return null;
    }
}
