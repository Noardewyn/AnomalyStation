// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/structures/resource.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the resource blob, which gives its overmind a point when pulsed, with its glow flick. The var blocks are
// generated (D111).

// tg: code/modules/antagonists/blob/structures/resource.dm:1
public partial class obj_structure_blob_special_resource : obj_structure_blob_special
{
    // tg: code/modules/antagonists/blob/structures/resource.dm:15
    public override object scannerreport()
    {
        return I18n.T("Gradually supplies the blob with resources, increasing the rate of expansion.");
    }

    // tg: code/modules/antagonists/blob/structures/resource.dm:18
    public override void creation_action()
    {
        if (overmind != null)
            Dm.append(ref overmind.resource_blobs, this);
    }

    // tg: code/modules/antagonists/blob/structures/resource.dm:22
    public override object Destroy(float? force = null)
    {
        if (overmind != null)
            Dm.remove(ref overmind.resource_blobs, this);
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/blob/structures/resource.dm:27
    public override async DmTask<object> Be_Pulsed()
    {
        object dot = await base.Be_Pulsed();
        if (resource_delay > world.time)
            return dot;
        flick("blob_resource_glow", this);
        if (overmind != null)
        {
            overmind.add_points(BLOB_RESOURCE_GATHER_AMOUNT);
            balloon_alert(overmind, I18n.T("+[] resource\\s", BLOB_RESOURCE_GATHER_AMOUNT));
            resource_delay = world.time + BLOB_RESOURCE_GATHER_DELAY + overmind.resource_blobs.len * BLOB_RESOURCE_GATHER_ADDED_DELAY; //4 seconds plus a quarter second for each resource blob the overmind has
        }
        else
            resource_delay = world.time + BLOB_RESOURCE_GATHER_DELAY;
        return dot;
    }
}
