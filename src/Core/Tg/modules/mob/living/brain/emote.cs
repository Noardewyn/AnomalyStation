// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/brain/emote.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The brain mob's emotes: a brain in a processor (an MMI or a positronic brain) sounds an alarm, blinks its lights and the rest.
// The var blocks are generated.

// tg: code/modules/mob/living/brain/emote.dm:1
public partial class datum_emote_brain : datum_emote
{
    // tg: code/modules/mob/living/brain/emote.dm:7
    public override async DmTask<object> can_run_emote(mob user = null, float? status_check = null, float? intentional = null, object @params = null)
    {
        status_check ??= TRUE;
        object dot = await base.can_run_emote(user, status_check, intentional, @params);
        mob_living_brain B = user as mob_living_brain;
        if (B == null || !(B.container != null && istype(B.container, typeof(obj_item_brain_processor))))
            return FALSE;
        return dot;
    }
}
