// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/signer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/signer.dm:1
public partial class datum_quirk_item_quirk_signer : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/positive_quirks/signer.dm:10
    public override async DmTask add(client client_source = null)
    {
        await quirk_holder.AddComponent(typeof(datum_component_sign_language));
    }

    // tg: code/datums/quirks/positive_quirks/signer.dm:13
    public override async DmTask add_unique(client client_source = null)
    {
        Type gloves_type = typeof(obj_item_clothing_gloves_radio);
        if (isplasmaman(quirk_holder))
            gloves_type = typeof(obj_item_clothing_gloves_color_plasmaman_radio);
        await give_item_to_holder(gloves_type, Dm.list(LOCATION_GLOVES, LOCATION_HANDS));
    }

    // tg: code/datums/quirks/positive_quirks/signer.dm:19
    public override DmTask remove(params object[] __extra)
    {
        qdel(quirk_holder.GetComponent(typeof(datum_component_sign_language)));
        return DmTask.CompletedTask;
    }
}
