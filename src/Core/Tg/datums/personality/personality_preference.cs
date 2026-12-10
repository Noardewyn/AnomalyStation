// Translated from tgstation (snapshot 1d99bd7f): code/datums/personality/personality_preference.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the character's personalities, a list of savefile keys. The var block is generated (D111).

// tg: code/datums/personality/personality_preference.dm:1
public partial class datum_preference_personality : datum_preference
{
    // tg: code/datums/personality/personality_preference.dm:8
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        if (isdummy(target) || !ishuman(target) || target.mob_mood == null)
            return;
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_roundstart_traits))))
            return;
        foreach (object personality_key in Dm.each(value as DmList))
        {
            var personality = (datum_personality)SSpersonalities.personalities_by_key[personality_key];
            personality.apply_to_mob(target);
        }
    }

    // tg: code/datums/personality/personality_preference.dm:17
    public override object is_valid(object value = null, datum_preferences preferences = null)
    {
        return Dm.num(islist(value) || value == null);
    }

    // tg: code/datums/personality/personality_preference.dm:20
    public override object deserialize(object input = null, datum_preferences preferences = null)
    {
        if (!Dm.truthy(LAZYLEN(input as DmList)))
            return null;

        if (!Dm.truthy(SSpersonalities.initialized))
            SSpersonalities.init_personalities();

        DmList input_sanitized = null;
        foreach (object personality_key in Dm.each(input as DmList))
        {
            if (SSpersonalities.personalities_by_key[personality_key] is not datum_personality personality)
                continue;
            if (SSpersonalities.is_incompatible(input_sanitized, personality.type))
                continue;
            if (LAZYLEN(input_sanitized) >= Dm.num(config.Get(typeof(datum_config_entry_number_max_personalities))))
                break;
            LAZYADD(ref input_sanitized, personality_key);
        }

        return input_sanitized;
    }

    // tg: code/datums/personality/personality_preference.dm:39
    public override object create_default_value()
    {
        return null;
    }

    // tg: code/datums/personality/personality_preference.dm:42
    public override object create_random_value(datum_preferences preferences = null)
    {
        DmList random_personalities = null;
        foreach (Type personality_type in Dm.each<Type>(SSpersonalities.select_random_personalities()))
            LAZYADD(ref random_personalities, Dm.initial(personality_type, (datum_personality p) => p.savefile_key));
        return random_personalities;
    }
}
