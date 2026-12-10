// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/monochromatic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/neutral_quirks/monochromatic.dm:1
public partial class datum_quirk_monochromatic : datum_quirk
{
    // tg: code/datums/quirks/neutral_quirks/monochromatic.dm:14
    public override DmTask add(client client_source = null)
    {
        quirk_holder.add_client_colour(typeof(datum_client_colour_monochrome), QUIRK_TRAIT);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/monochromatic.dm:17
    public override DmTask post_add()
    {
        if (istype(quirk_holder.mind.assigned_role, typeof(datum_job_detective))) // is_detective_job
        {
            to_chat(quirk_holder, span_bolddanger(I18n.T("Mmm. Nothing's ever clear on this station. It's all shades of gray...")));
            quirk_holder.playsound_local(quirk_holder, Dm.resource("sound/ambience/security/ambidet1.ogg"), 50, FALSE);
        }
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/monochromatic.dm:22
    public override DmTask remove(params object[] __extra)
    {
        quirk_holder.remove_client_colour(QUIRK_TRAIT);
        return DmTask.CompletedTask;
    }
}
