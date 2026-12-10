// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/drunk_healing.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/drunk_healing.dm:1
public partial class datum_quirk_drunkhealing : datum_quirk
{
    // tg: code/datums/quirks/positive_quirks/drunk_healing.dm:12
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        float spt = Dm.num(seconds_per_tick);
        float need_mob_update = FALSE;
        float drunk = Dm.num(quirk_holder.get_drunk_amount());
        // tg's switch, its ranges tried in order
        if (drunk >= 6 && drunk <= 40)
        {
            need_mob_update += Dm.num(Waiting.NoSleep(quirk_holder.adjust_brute_loss(-0.1f * spt, updating_health: FALSE, required_bodytype: BODYTYPE_ORGANIC)));
            need_mob_update += Dm.num(Waiting.NoSleep(quirk_holder.adjust_fire_loss(-0.05f * spt, updating_health: FALSE, required_bodytype: BODYTYPE_ORGANIC)));
        }
        else if (drunk >= 41 && drunk <= 60)
        {
            need_mob_update += Dm.num(Waiting.NoSleep(quirk_holder.adjust_brute_loss(-0.4f * spt, updating_health: FALSE, required_bodytype: BODYTYPE_ORGANIC)));
            need_mob_update += Dm.num(Waiting.NoSleep(quirk_holder.adjust_fire_loss(-0.2f * spt, updating_health: FALSE, required_bodytype: BODYTYPE_ORGANIC)));
        }
        else if (drunk >= 61)
        {
            need_mob_update += Dm.num(Waiting.NoSleep(quirk_holder.adjust_brute_loss(-0.8f * spt, updating_health: FALSE, required_bodytype: BODYTYPE_ORGANIC)));
            need_mob_update += Dm.num(Waiting.NoSleep(quirk_holder.adjust_fire_loss(-0.4f * spt, updating_health: FALSE, required_bodytype: BODYTYPE_ORGANIC)));
        }
        if (Dm.truthy(need_mob_update))
            Waiting.NoSleep(quirk_holder.updatehealth());
        return null;
    }
}
