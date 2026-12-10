// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/bilingual.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/bilingual.dm:1
public partial class datum_quirk_bilingual : datum_quirk
{
    // tg: code/datums/quirks/positive_quirks/bilingual.dm:19
    public override DmTask add(client client_source = null)
    {
        object wanted_language = client_source?.prefs.read_preference(typeof(datum_preference_choiced_language));
        object language_type = null;
        if (Dm.eq(wanted_language, "Random"))
            language_type = pick(GLOB.uncommon_roundstart_languages);
        else if (Dm.truthy(wanted_language))
            language_type = GLOB.language_types_by_name[wanted_language];
        if (!Dm.truthy(language_type) || Dm.truthy(quirk_holder.has_language(language_type)))
        {
            language_type = typeof(datum_language_uncommon);
            if (Dm.truthy(quirk_holder.has_language(language_type)))
            {
                to_chat(quirk_holder, span_boldnotice(I18n.T("You are already familiar with the quirk in your preferences, so you did not learn one.")));
                return DmTask.CompletedTask;
            }
            to_chat(quirk_holder, span_boldnotice(I18n.T("You are already familiar with the quirk in your preferences, so you learned Galactic Uncommon instead.")));
        }
        object speakable = client_source?.prefs.read_preference(typeof(datum_preference_toggle_language_speakable));
        object language_skill = client_source?.prefs.read_preference(typeof(datum_preference_choiced_language_skill)) is var skill && Dm.truthy(skill) ? skill : "100%";
        if (speakable == null || Dm.truthy(speakable))
            quirk_holder.grant_language(language_type, Dm.bitor(SPOKEN_LANGUAGE, UNDERSTOOD_LANGUAGE), source: LANGUAGE_QUIRK);
        else if (Dm.eq(language_skill, "100%"))
            quirk_holder.grant_language(language_type, UNDERSTOOD_LANGUAGE, source: LANGUAGE_QUIRK);
        else
            quirk_holder.grant_partial_language(language_type, text2num(language_skill), source: LANGUAGE_QUIRK);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/positive_quirks/bilingual.dm:42
    public override DmTask remove(params object[] __extra)
    {
        if (QDELING(quirk_holder))
            return DmTask.CompletedTask;
        quirk_holder.remove_all_languages(source: LANGUAGE_QUIRK);
        quirk_holder.remove_all_partial_languages(source: LANGUAGE_QUIRK);
        return DmTask.CompletedTask;
    }
}
