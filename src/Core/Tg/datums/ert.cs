// Translated from tgstation (snapshot 1d99bd7f): code/datums/ert.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the response team datums. The var blocks and the subtypes' var overrides are generated. The Summon ERT verb that
// reads these datums is the admin tools' part and is not ported here.

// tg: code/datums/ert.dm:3
public partial class datum_ert : datum
{
    // tg: code/datums/ert.dm:35
    public override async DmTask New(params object[] __extra)
    {
        if (!Dm.truthy(polldesc))
            polldesc = Dm.text("a Code [] Nanotrasen Emergency Response Team", code);
    }
}

// tg: code/datums/ert.dm:67
public partial class datum_ert_centcom_official : datum_ert
{
    // tg: code/datums/ert.dm:77
    public override async DmTask New(params object[] __extra)
    {
        mission = Dm.text("Conduct a routine performance review of [] and its Captain.", station_name());
    }
}
