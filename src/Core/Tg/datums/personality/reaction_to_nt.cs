// Translated from tgstation (snapshot 1d99bd7f): code/datums/personality/reaction_to_nt.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the loyalist's and the disillusioned's moodlet while they see Nanotrasen's signs and logo posters. The var
// blocks are generated (D111).

// tg: code/datums/personality/reaction_to_nt.dm:1
public partial class datum_personality_nt : datum_personality
{
    // tg: code/datums/personality/reaction_to_nt.dm:7
    public virtual bool can_see_nt_propaganda(mob_living subject)
    {
        foreach (obj_structure_sign nearby in Dm.each<obj_structure_sign>(view(subject, 5)))
        {
            if (istype(nearby, typeof(obj_structure_sign_nanotrasen)))
                return true;
            if (istype(nearby, typeof(obj_structure_sign_poster_official_nanotrasen_logo)))
                return true;
        }
        return false;
    }

    // tg: code/datums/personality/reaction_to_nt.dm:16
    public override object on_tick(mob_living subject, object seconds_per_tick)
    {
        if (can_see_nt_propaganda(subject))
            Waiting.NoSleep(subject.add_mood_event("nt_personality", mood_event_type));
        else
            subject.clear_mood_event("nt_personality");
        return null;
    }

    // tg: code/datums/personality/reaction_to_nt.dm:22
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        who.clear_mood_event("nt_personality");
    }
}
