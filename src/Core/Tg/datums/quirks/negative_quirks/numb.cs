// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/numb.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/numb.dm:1
public partial class datum_quirk_numb : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/numb.dm:13
    public override async DmTask add(client client_source = null)
    {
        await quirk_holder.apply_status_effect(typeof(datum_status_effect_grouped_screwy_hud_fake_healthy), type);
        quirk_holder.add_traits(Dm.list(TRAIT_ANALGESIA, TRAIT_NO_DAMAGE_OVERLAY), QUIRK_TRAIT);
    }

    // tg: code/datums/quirks/negative_quirks/numb.dm:17
    public override DmTask remove(params object[] __extra)
    {
        quirk_holder.remove_status_effect(typeof(datum_status_effect_grouped_screwy_hud_fake_healthy), type);
        quirk_holder.remove_traits(Dm.list(TRAIT_ANALGESIA, TRAIT_NO_DAMAGE_OVERLAY), QUIRK_TRAIT);
        return DmTask.CompletedTask;
    }
}
