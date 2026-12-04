// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/structures/node.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the blob node, which pulses, grows and reinforces around itself. The var blocks are generated (D111).

// tg: code/modules/antagonists/blob/structures/node.dm:1
public partial class obj_structure_blob_special_node : obj_structure_blob_special
{
    // tg: code/modules/antagonists/blob/structures/node.dm:22
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        Dm.append(ref GLOB.blob_nodes, this);
        START_PROCESSING(SSobj, this);
        return base.Initialize(mapload, __extra);
    }

    // tg: code/modules/antagonists/blob/structures/node.dm:27
    public override object scannerreport()
    {
        return I18n.T("Gradually expands and sustains nearby blob spores and blobbernauts.");
    }

    // tg: code/modules/antagonists/blob/structures/node.dm:30
    [DmParams()]
    public override async DmTask<object> update_icon(float? updates = null, params object[] __extra)
    {
        object dot = await base.update_icon(updates, __extra);
        color = null;
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/node.dm:34
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        mutable_appearance blob_overlay = mutable_appearance(Dm.resource("icons/mob/nonhuman-player/blob.dmi"), "blob") as mutable_appearance;
        if (overmind != null)
        {
            blob_overlay.color = overmind.blobstrain.color;
            area A = get_area(this) as area;
            if (!Dm.truthy(Dm.bitand(A.area_flags, BLOBS_ALLOWED)))
                blob_overlay.color = BlendRGB(overmind.blobstrain.color, COLOR_WHITE, 0.5f); //lighten it to indicate an off-station blob
        }
        Dm.append(ref dot, blob_overlay);
        Dm.append(ref dot, mutable_appearance(Dm.resource("icons/mob/nonhuman-player/blob.dmi"), "blob_node_overlay"));
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/node.dm:45
    public override void creation_action()
    {
        if (overmind != null)
            Dm.append(ref overmind.node_blobs, this);
    }

    // tg: code/modules/antagonists/blob/structures/node.dm:49
    public override object Destroy(float? force = null)
    {
        Dm.remove(ref GLOB.blob_nodes, this);
        STOP_PROCESSING(SSobj, this);
        if (overmind != null)
            Dm.remove(ref overmind.node_blobs, this);
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/blob/structures/node.dm:56
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        return Waiting.WaitforFalse(process__body(seconds_per_tick), null); // the slot's set waitfor = FALSE (processing.dm:48)
    }

    private async DmTask<object> process__body(object seconds_per_tick)
    {
        if (overmind != null)
        {
            await pulse_area(overmind, claim_range, pulse_range, expand_range);
            reinforce_area(seconds_per_tick);
        }
        return null;
    }
}
