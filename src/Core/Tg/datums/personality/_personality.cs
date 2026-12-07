// Translated from tgstation (snapshot 1d99bd7f): code/datums/personality/_personality.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/personality/_personality.dm:15
public partial class datum_personality : datum
{
    // tg: code/datums/personality/_personality.dm:38
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (Dm.truthy(processes))
        {
            SSpersonalities.processing_personalities[this] = Dm.list();
            START_PROCESSING(SSpersonalities, this);
        }
    }

    // tg: code/datums/personality/_personality.dm:44
    public override object Destroy(float? force = null)
    {
        if (Dm.truthy(force))
        {
            STOP_PROCESSING(SSpersonalities, this);
            SSpersonalities.processing_personalities.Remove(this);
            SSpersonalities.personalities_by_type.Remove(type);
            SSpersonalities.personalities_by_key.Remove(savefile_key);
            return base.Destroy(force);
        }
        stack_trace("qdel called on a personality singleton!", "code/datums/personality/_personality.dm", 52);
        return QDEL_HINT_LETMELIVE;
    }

    // tg: code/datums/personality/_personality.dm:63
    public virtual void apply_to_mob(mob_living who)
    {
        if (Dm.truthy(personality_trait))
            ADD_TRAIT(who, personality_trait, PERSONALITY_TRAIT);
        LAZYSET(ref who.personalities, type, TRUE);
        if (Dm.truthy(processes))
            ((DmList)SSpersonalities.processing_personalities[this]).Add(who);
    }

    // tg: code/datums/personality/_personality.dm:77
    public virtual void remove_from_mob(mob_living who)
    {
        if (Dm.truthy(personality_trait))
            REMOVE_TRAIT(who, personality_trait, PERSONALITY_TRAIT);
        LAZYREMOVE(ref who.personalities, type);
        if (Dm.truthy(processes))
            ((DmList)SSpersonalities.processing_personalities[this]).Remove(who);
    }

    // tg: code/datums/personality/_personality.dm:84
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        foreach (var subject in Dm.each<mob_living>(SSpersonalities.processing_personalities[this]))
        {
            if (IS_UNCONSCIOUS(subject) || HAS_TRAIT(subject, TRAIT_NO_TRANSFORM))
                continue;
            if (!Dm.eq(on_tick(subject, seconds_per_tick), PROCESS_KILL))
                continue;
            stack_trace(Dm.text("Personality [] processed but did not override on_tick().", type), "code/datums/personality/_personality.dm", 92);
            SSpersonalities.processing_personalities.Remove(this);
            return PROCESS_KILL;
        }
        return null;
    }

    // tg: code/datums/personality/_personality.dm:99
    public virtual object on_tick(mob_living subject, object seconds_per_tick) => PROCESS_KILL;
}
