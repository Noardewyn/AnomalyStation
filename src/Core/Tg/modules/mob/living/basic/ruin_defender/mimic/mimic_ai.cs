// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/ruin_defender/mimic/mimic_ai.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Only the animatable-objects target source of this file (the controllers are generated).

/// Gathers nearby items and structures that can be animated, excluding the animatable blacklist.
// tg: code/modules/mob/living/basic/ruin_defender/mimic/mimic_ai.dm:63
public partial class datum_target_source_animatable_objects : datum_target_source
{
    // tg: code/modules/mob/living/basic/ruin_defender/mimic/mimic_ai.dm:65
    public override object collect_candidates(mob_living pawn = null, datum_ai_controller controller = null, object range = null)
    {
        DmList candidates = Dm.list();
        foreach (obj candidate in Dm.each<obj>(oview(range, pawn)))
        {
            if (!isitem(candidate) && !isstructure(candidate))
                continue;
            if (Dm.truthy(is_type_in_typecache(candidate, GLOB.animatable_blacklist)))
                continue;
            if (pawn.see_invisible < candidate.invisibility)
                continue;
            Dm.append(ref candidates, candidate);
        }
        return candidates;
    }
}
