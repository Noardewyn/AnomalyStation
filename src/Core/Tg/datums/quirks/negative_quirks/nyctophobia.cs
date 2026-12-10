// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/nyctophobia.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/nyctophobia.dm:1
public partial class datum_quirk_nyctophobia : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/nyctophobia.dm:14
    public override async DmTask add(client client_source = null)
    {
        await quirk_holder.AddComponentFrom(type, typeof(datum_component_fearful), Dm.list(typeof(datum_terror_handler_simple_source_nyctophobia)));
    }

    // tg: code/datums/quirks/negative_quirks/nyctophobia.dm:17
    public override DmTask remove(params object[] __extra)
    {
        quirk_holder.RemoveComponentSource(type, typeof(datum_component_fearful));
        return DmTask.CompletedTask;
    }
}
