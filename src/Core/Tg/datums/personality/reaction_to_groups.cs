// Translated from tgstation (snapshot 1d99bd7f): code/datums/personality/reaction_to_groups.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the paranoid personality's tick; introvert and extrovert are data only (their traits). The var blocks are
// generated (D111).

// tg: code/datums/personality/reaction_to_groups.dm:19
public partial class datum_personality_paranoid : datum_personality
{
    // tg: code/datums/personality/reaction_to_groups.dm:28
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        who.clear_mood_event("paranoia_personality");
    }

    // tg: code/datums/personality/reaction_to_groups.dm:32
    public override object on_tick(mob_living subject, object seconds_per_tick)
    {
        var nearby_people = Dm.list();
        foreach (mob_living_carbon_human nearby in Dm.each<mob_living_carbon_human>(view(subject, 5)))
        {
            if (nearby == subject || !is_dangerous_mob(subject, nearby))
                continue;
            nearby_people.Add(nearby);
        }
        switch (nearby_people.Count)
        {
            case 0:
                Waiting.NoSleep(subject.add_mood_event("paranoia_personality", typeof(datum_mood_event_paranoid_alone)));
                break;
            case 1:
                Waiting.NoSleep(subject.add_mood_event("paranoia_personality", typeof(datum_mood_event_paranoid_one_on_one)));
                break;
            case >= 2 and <= 6: // 6 people is roughly the size of the larger jobs like meddoc or secoff
                Waiting.NoSleep(subject.add_mood_event("paranoia_personality", typeof(datum_mood_event_paranoid_small_group)));
                break;
            default:
                Waiting.NoSleep(subject.add_mood_event("paranoia_personality", typeof(datum_mood_event_paranoid_large_group)));
                break;
        }
        return null;
    }

    // tg: code/datums/personality/reaction_to_groups.dm:49
    public virtual bool is_dangerous_mob(mob_living subject, mob_living_carbon_human target)
    {
        if (IS_UNCONSCIOUS(target))
            return false;
        if (Dm.num(target.invisibility) > Dm.num(subject.see_invisible) || Dm.num(target.alpha) < 20)
            return false;
        // things that are threatening: other players
        // things that are also threatening: monkeys
        return true;
    }
}
