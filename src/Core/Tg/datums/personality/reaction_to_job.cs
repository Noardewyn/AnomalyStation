// Translated from tgstation (snapshot 1d99bd7f): code/datums/personality/reaction_to_job.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the department personalities' moodlet while in their departments' work areas. The var blocks are generated
// (D111).

// tg: code/datums/personality/reaction_to_job.dm:1
public partial class datum_personality_department : datum_personality
{
    // tg: code/datums/personality/reaction_to_job.dm:6
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        RegisterSignals(who, Dm.list(COMSIG_MOB_MIND_TRANSFERRED_INTO, COMSIG_MOB_MIND_SET_ROLE), nameof(update_effect));
        // Unfortunate side effect here in that IC job changes, IE HoP are missed
        Waiting.NoSleep(who.apply_status_effect(typeof(datum_status_effect_moodlet_in_area), typeof(datum_mood_event_enjoying_department_area),
            Dm.bitand(applicable_areas, who.mind?.get_work_areas())));
    }

    // tg: code/datums/personality/reaction_to_job.dm:12
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        UnregisterSignal(who, Dm.list(COMSIG_MOB_MIND_TRANSFERRED_INTO, COMSIG_MOB_MIND_SET_ROLE));
        who.remove_status_effect(typeof(datum_status_effect_moodlet_in_area), typeof(datum_mood_event_enjoying_department_area));
    }

    /// Signal handler to update our status effect when our job changes
    // tg: code/datums/personality/reaction_to_job.dm:18
    [SignalHandler]
    public virtual void update_effect(mob_living source = null, params object[] __extra)
    {
        source.remove_status_effect(typeof(datum_status_effect_moodlet_in_area), typeof(datum_mood_event_enjoying_department_area));
        Waiting.NoSleep(source.apply_status_effect(typeof(datum_status_effect_moodlet_in_area), typeof(datum_mood_event_enjoying_department_area),
            Dm.bitand(applicable_areas, source.mind.get_work_areas())));
    }
}
