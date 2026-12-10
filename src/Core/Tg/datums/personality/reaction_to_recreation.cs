// Translated from tgstation (snapshot 1d99bd7f): code/datums/personality/reaction_to_recreation.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the lazy's and the diligent's moodlets in the recreation areas, and the diligent's at work. The var blocks are
// generated (D111).

// tg: code/datums/personality/reaction_to_recreation.dm:7
public partial class datum_personality_slacking : datum_personality
{
    // tg: code/datums/personality/reaction_to_recreation.dm:21
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        Waiting.NoSleep(who.apply_status_effect(typeof(datum_status_effect_moodlet_in_area), mood_event_type, slacker_areas,
            Dm.@new<datum_callback>(this, nameof(is_slacking))));
    }

    // tg: code/datums/personality/reaction_to_recreation.dm:25
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        who.remove_status_effect(typeof(datum_status_effect_moodlet_in_area), mood_event_type);
    }

    /// Callback for the moodlet_in_area status effect to determine if we're slacking off
    // tg: code/datums/personality/reaction_to_recreation.dm:30
    public virtual bool is_slacking(mob_living who = null, area new_area = null)
    {
        if (!istype(new_area, typeof(area_station_service)))
            return true;
        // Service workers don't slack in service
        if (Dm.truthy(Dm.bitand(who.mind?.assigned_role.departments_bitflags, DEPARTMENT_BITFLAG_SERVICE)))
            return false;
        return true;
    }
}

// tg: code/datums/personality/reaction_to_recreation.dm:47
public partial class datum_personality_slacking_diligent : datum_personality_slacking
{
    // tg: code/datums/personality/reaction_to_recreation.dm:56
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        RegisterSignals(who, Dm.list(COMSIG_MOB_MIND_TRANSFERRED_INTO, COMSIG_MOB_MIND_SET_ROLE), nameof(update_effect));
        // Unfortunate side effect here in that IC job changes, IE HoP are missed
        Waiting.NoSleep(who.apply_status_effect(typeof(datum_status_effect_moodlet_in_area), typeof(datum_mood_event_working_diligent),
            who.mind?.get_work_areas()));
    }

    // tg: code/datums/personality/reaction_to_recreation.dm:62
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        UnregisterSignal(who, Dm.list(COMSIG_MOB_MIND_TRANSFERRED_INTO, COMSIG_MOB_MIND_SET_ROLE));
        who.remove_status_effect(typeof(datum_status_effect_moodlet_in_area), typeof(datum_mood_event_working_diligent));
    }

    /// Signal handler to update our status effect when our job changes
    // tg: code/datums/personality/reaction_to_recreation.dm:68
    [SignalHandler]
    public virtual void update_effect(mob_living source = null, params object[] __extra)
    {
        source.remove_status_effect(typeof(datum_status_effect_moodlet_in_area), typeof(datum_mood_event_working_diligent));
        Waiting.NoSleep(source.apply_status_effect(typeof(datum_status_effect_moodlet_in_area), typeof(datum_mood_event_working_diligent),
            source.mind.get_work_areas()));
    }
}
