// Translated from tgstation (snapshot 1d99bd7f): code/datums/status_effects/buffs/xray.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_status_effect_temporary_xray : datum_status_effect
{
    // tg: code/datums/status_effects/buffs/xray.dm:11
    public override DmTask<object> on_apply(params object[] __extra)
    {
        ADD_TRAIT(owner, TRAIT_XRAY_VISION, TRAIT_STATUS_EFFECT(id));
        return DmTask<object>.FromResult(TRUE);
    }

    // tg: code/datums/status_effects/buffs/xray.dm:15
    public override DmTask<object> on_remove()
    {
        REMOVE_TRAIT(owner, TRAIT_XRAY_VISION, TRAIT_STATUS_EFFECT(id));
        return DmTask<object>.FromResult(null);
    }
}

public partial class datum_status_effect_temporary_xray_eldritch : datum_status_effect_temporary_xray
{
    // tg: code/datums/status_effects/buffs/xray.dm:22
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        var result = await base.on_apply(__extra);
        Dm.output_to(owner, sound(Dm.resource("sound/effects/hallucinations/i_see_you1.ogg")));
        return result;
    }
}
