// Translated from tgstation (snapshot 1d99bd7f): code/datums/personality/reaction_generic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the mood power and length personalities change the mob's mood modifiers; whimsical and snob are data only
// (their reactions are read where they happen, HAS_PERSONALITY and TRAIT_SNOB). The var blocks are generated (D111).

// tg: code/datums/personality/reaction_generic.dm:2
public partial class datum_personality_apathetic : datum_personality
{
    // tg: code/datums/personality/reaction_generic.dm:8
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.mood_modifier -= 0.2f;
    }

    // tg: code/datums/personality/reaction_generic.dm:12
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.mood_modifier += 0.2f;
    }
}

// tg: code/datums/personality/reaction_generic.dm:17
public partial class datum_personality_sensitive : datum_personality
{
    // tg: code/datums/personality/reaction_generic.dm:23
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.mood_modifier += 0.2f;
    }

    // tg: code/datums/personality/reaction_generic.dm:27
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.mood_modifier -= 0.2f;
    }
}

// tg: code/datums/personality/reaction_generic.dm:32
public partial class datum_personality_resilient : datum_personality
{
    // tg: code/datums/personality/reaction_generic.dm:38
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.negative_moodlet_length_modifier -= 0.2f;
    }

    // tg: code/datums/personality/reaction_generic.dm:42
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.negative_moodlet_length_modifier += 0.2f;
    }
}

// tg: code/datums/personality/reaction_generic.dm:47
public partial class datum_personality_brooding : datum_personality
{
    // tg: code/datums/personality/reaction_generic.dm:53
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.negative_moodlet_length_modifier += 0.2f;
    }

    // tg: code/datums/personality/reaction_generic.dm:57
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.negative_moodlet_length_modifier -= 0.2f;
    }
}

// tg: code/datums/personality/reaction_generic.dm:62
public partial class datum_personality_hopeful : datum_personality
{
    // tg: code/datums/personality/reaction_generic.dm:68
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.positive_moodlet_length_modifier += 0.2f;
    }

    // tg: code/datums/personality/reaction_generic.dm:72
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.positive_moodlet_length_modifier -= 0.2f;
    }
}

// tg: code/datums/personality/reaction_generic.dm:77
public partial class datum_personality_pessimistic : datum_personality
{
    // tg: code/datums/personality/reaction_generic.dm:83
    public override void apply_to_mob(mob_living who)
    {
        base.apply_to_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.positive_moodlet_length_modifier -= 0.2f;
    }

    // tg: code/datums/personality/reaction_generic.dm:87
    public override void remove_from_mob(mob_living who)
    {
        base.remove_from_mob(who);
        if (who.mob_mood != null)
            who.mob_mood.positive_moodlet_length_modifier += 0.2f;
    }
}
