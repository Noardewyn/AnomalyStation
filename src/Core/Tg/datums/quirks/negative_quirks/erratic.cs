// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/erratic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/erratic.dm:1
public partial class datum_quirk_erratic : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/erratic.dm:20
    public override DmTask add(client client_source = null)
    {
        base_personalities = LAZYCOPY(quirk_holder.personalities);
        randomize_cooldown = world.time + rand(5, 10) * MINUTES; // COOLDOWN_START
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/erratic.dm:24
    public override DmTask remove(params object[] __extra)
    {
        replace_personalities(base_personalities);
        if (!QDELING(quirk_holder))
            announce_personality_change();
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/erratic.dm:29
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (!(world.time >= randomize_cooldown)) // COOLDOWN_FINISHED
            return null;
        if (HAS_TRAIT(quirk_holder, TRAIT_FEARLESS) || IS_UNCONSCIOUS(quirk_holder))
            return null;

        randomize_cooldown = world.time + rand(6, 12) * MINUTES; // COOLDOWN_START
        randomize_personalities();
        return null;
    }

    // tg: code/datums/quirks/negative_quirks/erratic.dm:38
    public virtual void randomize_personalities()
    {
        random_index += 1;
        if (random_index % 2 == 0)
        {
            random_index = 0;
            replace_personalities(base_personalities);
            to_chat(quirk_holder, span_notice(I18n.T("You feel... normal.")));
            announce_personality_change();
            return;
        }

        float max = Dm.num(config.Get(typeof(datum_config_entry_number_max_personalities)));
        DmList new_personality = prob(1) ? Dm.list() : SSpersonalities.select_random_personalities(max - 2, max + 1);
        replace_personalities(new_personality);
        to_chat(quirk_holder, span_notice(I18n.T("You feel... different.")));
        announce_personality_change();
    }

    // tg: code/datums/quirks/negative_quirks/erratic.dm:52
    public virtual void replace_personalities(DmList new_personalities)
    {
        quirk_holder.clear_personalities();
        Waiting.NoSleep(quirk_holder.add_personalities(new_personalities));
    }

    // tg: code/datums/quirks/negative_quirks/erratic.dm:56
    public virtual void announce_personality_change()
    {
        var new_personality = Dm.list();
        foreach (Type personality_type in Dm.each<Type>(quirk_holder.personalities))
            new_personality.Add(Dm.initial(personality_type, (datum_personality p) => p.name));
        to_chat(quirk_holder, span_green(I18n.T("Your personality is now: [].", english_list(new_personality))));
    }
}
