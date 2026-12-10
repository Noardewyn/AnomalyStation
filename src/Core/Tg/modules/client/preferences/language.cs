// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/language.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the bilingual quirk's three preferences (the language, whether it is spoken, how well it is understood) and
// the CSL quirk's strength. The var blocks are generated.

// tg: code/modules/client/preferences/language.dm:1
public partial class datum_preference_choiced_language : datum_preference_choiced
{
    // tg: code/modules/client/preferences/language.dm:8
    public override object create_default_value()
    {
        return "Random";
    }

    // tg: code/modules/client/preferences/language.dm:11
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;
        return Dm.@in(Dm.initial(typeof(datum_quirk_bilingual), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/language.dm:17
    public override object icon_for(object value = null)
    {
        var lang = GLOB.language_types_by_name[value] as Type;
        if (lang != null)
        {
            // uni_icon: the port's /icon (universal_icon.cs)
            var lang_icon = Dm.icon(Dm.initial(lang, (datum_language p) => p.icon), Dm.initial(lang, (datum_language p) => p.icon_state));
            lang_icon.Scale(32, 32);
            return lang_icon;
        }
        var unknown = Dm.icon(Dm.resource("icons/ui/chat/language.dmi"), "unknown");
        unknown.Scale(32, 32);
        return unknown;
    }

    // tg: code/modules/client/preferences/language.dm:28
    public override DmList init_possible_values()
    {
        DmList values = Dm.list();

        if (!Dm.truthy(length(GLOB.uncommon_roundstart_languages)))
            generate_selectable_species_and_languages();

        Dm.append(ref values, "Random");

        //we add uncommon as it's foreigner-only.
        Dm.append(ref values, Dm.initial(typeof(datum_language_uncommon), (datum_language p) => p.name));

        foreach (Type language_type in Dm.each<Type>(GLOB.uncommon_roundstart_languages))
        {
            object language_name = Dm.initial(language_type, (datum_language p) => p.name);
            if (Dm.@in(language_name, values))
                continue;
            Dm.append(ref values, language_name);
        }

        return values;
    }

    // tg: code/modules/client/preferences/language.dm:45
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}

// tg: code/modules/client/preferences/language.dm:48
public partial class datum_preference_toggle_language_speakable : datum_preference_toggle
{
    // tg: code/modules/client/preferences/language.dm:56
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;
        return Dm.@in(Dm.initial(typeof(datum_quirk_bilingual), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/language.dm:62
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}

// tg: code/modules/client/preferences/language.dm:65
public partial class datum_preference_choiced_language_skill : datum_preference_choiced
{
    // tg: code/modules/client/preferences/language.dm:72
    public override object create_default_value()
    {
        return "100%";
    }

    // tg: code/modules/client/preferences/language.dm:75
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;
        if (Dm.truthy(preferences.read_preference(typeof(datum_preference_toggle_language_speakable))))
            return FALSE;
        return Dm.@in(Dm.initial(typeof(datum_quirk_bilingual), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/language.dm:83
    public override DmList init_possible_values()
    {
        return Dm.list("100%", "75%", "50%", "33%", "25%", "10%");
    }

    // tg: code/modules/client/preferences/language.dm:86
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}

// tg: code/modules/client/preferences/language.dm:89
public partial class datum_preference_choiced_csl_strength : datum_preference_choiced
{
    // tg: code/modules/client/preferences/language.dm:96
    public override object create_default_value()
    {
        return init_possible_values()[1];
    }

    // tg: code/modules/client/preferences/language.dm:99
    public override object is_accessible(datum_preferences preferences = null)
    {
        return Dm.truthy(base.is_accessible(preferences)) && Dm.@in(Dm.initial(typeof(datum_quirk_csl), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/language.dm:102
    public override DmList init_possible_values()
    {
        return Dm.list("75%", "50%", "25%");
    }

    // tg: code/modules/client/preferences/language.dm:105
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}
