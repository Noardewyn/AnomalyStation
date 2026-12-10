// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/poor_aim.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/poor_aim.dm:1
public partial class datum_quirk_poor_aim : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/poor_aim.dm:10
    public override DmTask add(client client_source = null)
    {
        RegisterSignal(quirk_holder, COMSIG_MOB_FIRED_GUN, nameof(on_mob_fired_gun));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/poor_aim.dm:13
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, COMSIG_MOB_FIRED_GUN);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/poor_aim.dm:16
    [SignalHandler]
    public virtual void on_mob_fired_gun(mob user = null, obj_item_gun gun_fired = null, object target = null, object @params = null, object zone_override = null, DmList bonus_spread_values = null)
    {
        bonus_spread_values[MIN_BONUS_SPREAD_INDEX] = Dm.num(bonus_spread_values[MIN_BONUS_SPREAD_INDEX]) + 10;
        bonus_spread_values[MAX_BONUS_SPREAD_INDEX] = Dm.num(bonus_spread_values[MAX_BONUS_SPREAD_INDEX]) + 35;
    }
}
