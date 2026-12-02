// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/fantasy/affix.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the base of the fantasy affixes (prefixes.cs, suffixes.cs). The var block is generated. apply and remove
// are async because an affix adds and removes components, which may sleep.

// tg: code/datums/components/fantasy/affix.dm:1
public partial class datum_fantasy_affix : datum
{
    /// For those occasional affixes which only make sense in certain circumstances
    // tg: code/datums/components/fantasy/affix.dm:9
    public virtual object validate(obj_item attached = null)
    {
        return TRUE;
    }

    // tg: code/datums/components/fantasy/affix.dm:12
    public virtual async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        return newName;
    }

    // tg: code/datums/components/fantasy/affix.dm:15
    public virtual async DmTask remove(datum_component_fantasy comp = null)
    {
    }
}
