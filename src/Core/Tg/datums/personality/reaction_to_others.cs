// Translated from tgstation (snapshot 1d99bd7f): code/datums/personality/reaction_to_others.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the aloof personality's bad touch; the others are data only (read where they happen, HAS_PERSONALITY). The var
// blocks are generated (D111).

// tg: code/datums/personality/reaction_to_others.dm:33
public partial class datum_personality_aloof : datum_personality
{
    // tg: code/datums/personality/reaction_to_others.dm:40
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        RegisterSignals(who, Dm.list(COMSIG_LIVING_GET_PULLED, COMSIG_CARBON_HELP_ACT), nameof(uncomfortable_touch));
    }

    // tg: code/datums/personality/reaction_to_others.dm:44
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        UnregisterSignal(who, Dm.list(COMSIG_LIVING_GET_PULLED, COMSIG_CARBON_HELP_ACT));
    }

    /// Causes a negative moodlet to our quirk holder on signal
    // tg: code/datums/personality/reaction_to_others.dm:49
    [SignalHandler]
    public virtual void uncomfortable_touch(mob_living source = null, params object[] __extra)
    {
        if (Dm.eq(source.stat, DEAD))
            return;
        Dm.@new<obj_effect_temp_visual_annoyed>(source.loc);
        if (source.mob_mood.sanity <= SANITY_NEUTRAL)
            Waiting.NoSleep(source.add_mood_event("bad_touch", typeof(datum_mood_event_very_bad_touch)));
        else
            Waiting.NoSleep(source.add_mood_event("bad_touch", typeof(datum_mood_event_bad_touch)));
    }
}
