// Translated from tgstation (snapshot 1d99bd7f): code/datums/numbered_display.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: one entry of a storage's numbered view (a storage with numerical stacking shows one sample of each kind of
// thing with how many it holds). The var block is generated (D111).

//Used in storage.
// tg: code/datums/numbered_display.dm:2
public partial class datum_numbered_display : datum
{
    // tg: code/datums/numbered_display.dm:6
    [DmParams("sample", "_number")]
    public override async DmTask New(params object[] __extra)
    {
        object sample = Dm.arg(__extra, 0);
        object _number = Dm.arg(__extra, 1) ?? 1;
        if (sample is not obj_item)
            qdel(this);
        sample_object = sample as obj_item;
        number = _number;
        await DmTask.CompletedTask;
    }
}
