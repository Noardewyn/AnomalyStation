// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only the broken television (the meta central domain's), which shows its cracked screen. Hilbert's hotel itself, its
// sphere, rooms and their keepers are not ported. The var blocks are generated.

// tg: code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm:752
public partial class obj_structure_showcase_machinery_tv_broken : obj_structure_showcase_machinery_tv
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm:756
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        add_overlay("television_broken");
        return dot;
    }
}
