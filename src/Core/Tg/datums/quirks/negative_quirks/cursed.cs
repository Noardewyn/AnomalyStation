// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/cursed.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/cursed.dm:1
public partial class datum_quirk_cursed : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/cursed.dm:12
    public override async DmTask add(client client_source = null)
    {
        await quirk_holder.AddComponent(
            typeof(datum_component_omen),
            Dm.named("incidents_left", INFINITY),
            Dm.named("luck_mod", 0.3f),
            Dm.named("damage_mod", 0.25f),
            Dm.named("bless_fixable", FALSE),
            Dm.named("on_death", Dm.@new<datum_callback>(this, nameof(on_death))));
    }

    // tg: code/datums/quirks/negative_quirks/cursed.dm:22
    public virtual async DmTask on_death(datum_component_omen omen = null)
    {
        var cursed = omen.parent as mob_living;
        if (!iscarbon(cursed))
        {
            await cursed.gib(DROP_ALL_REMAINS);
            return;
        }

        // Don't explode if buckled to a stasis bed
        if (cursed.buckled is obj_machinery_stasis)
            return;

        await omen.death_explode(cursed);
        await cursed.spread_bodyparts();
        await cursed.spawn_gibs();
    }
}
