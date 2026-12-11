// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/trader/trader_data.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a trader's wares, wants and lines; Mr. Bones' are data. The var blocks are generated.

///Used to contain the traders initial wares, and speech
// tg: code/modules/mob/living/basic/trader/trader_data.dm:2
public partial class datum_trader_data : datum
{
    /**
     * Depending on the passed parameter/override, returns a randomly picked string out of a list
     *
     * Do note when overriding this argument, you will need to ensure pick(the list) doesn't get supplied with a list of zero length
     * Arguments:
     * * say_text - (String) a define that matches the key of a entry in say_phrases
     */
    // tg: code/modules/mob/living/basic/trader/trader_data.dm:80
    public virtual object return_trader_phrase(object say_text = null)
    {
        if (!Dm.truthy(length(say_phrases[say_text])))
            return null;
        return pick(say_phrases[say_text]);
    }
}
