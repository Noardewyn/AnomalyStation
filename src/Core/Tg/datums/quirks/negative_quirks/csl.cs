// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/csl.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/csl.dm:1
public partial class datum_quirk_csl : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/csl.dm:15
    public override DmTask add(client client_source = null)
    {
        quirk_holder.remove_language(typeof(datum_language_common), UNDERSTOOD_LANGUAGE, LANGUAGE_SPECIES);
        quirk_holder.remove_language(typeof(datum_language_common), UNDERSTOOD_LANGUAGE, LANGUAGE_ATOM);
        if (length(quirk_holder.get_understood_languages()) < 1)
            quirk_holder.grant_language(typeof(datum_language_uncommon), Dm.bitor(SPOKEN_LANGUAGE, UNDERSTOOD_LANGUAGE), LANGUAGE_QUIRK);

        // text2num("75%") is 75: BYOND reads the number at the start of the text
        float? strength = text2num(client_source?.prefs?.read_preference(typeof(datum_preference_choiced_csl_strength)));
        quirk_holder.grant_partial_language(typeof(datum_language_common), strength is float s && s != 0 ? s : 90, Dm.str(type));
        RegisterSignal(quirk_holder, COMSIG_SPECIES_GAIN, nameof(reremove_common));
        RegisterSignal(quirk_holder, COMSIG_MOB_SAY, nameof(translate_parts));
        native_language = get_native_language();
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/csl.dm:26
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, COMSIG_SPECIES_GAIN);
        UnregisterSignal(quirk_holder, COMSIG_MOB_SAY);

        if (QDELING(quirk_holder))
            return DmTask.CompletedTask;

        quirk_holder.remove_partial_language(typeof(datum_language_common), Dm.str(type));
        quirk_holder.remove_language(typeof(datum_language_uncommon), Dm.bitor(SPOKEN_LANGUAGE, UNDERSTOOD_LANGUAGE), LANGUAGE_QUIRK);
        var carbon_quirk_holder = quirk_holder as mob_living_carbon;
        if (carbon_quirk_holder != null && carbon_quirk_holder.dna.species != null)
        {
            // only give back common if they're a species that should speak it
            var species_holder = GLOB.prototype_language_holders[((datum_species)carbon_quirk_holder.dna.species).species_language_holder] as datum_language_holder;
            if (Dm.truthy(LAZYACCESS(species_holder.spoken_languages, typeof(datum_language_common))))
                quirk_holder.grant_language(typeof(datum_language_common), UNDERSTOOD_LANGUAGE, LANGUAGE_SPECIES);
        }
        else
            quirk_holder.grant_language(typeof(datum_language_common), UNDERSTOOD_LANGUAGE, LANGUAGE_ATOM);
        return DmTask.CompletedTask;
    }

    /// Gets our native language from our list of spoken languages
    // tg: code/datums/quirks/negative_quirks/csl.dm:45
    public virtual object get_native_language()
    {
        DmList language_pool = quirk_holder.get_language_holder()?.spoken_languages?.Copy();
        if (length(language_pool) == 0)
            return null; // no languages to pick from at all?

        // Don't want this
        Dm.remove(ref language_pool, typeof(datum_language_common));
        // If we have native languages set, prefer them
        DmList prioritized_language_pool = null;
        var tongue = quirk_holder.get_organ_by_type(typeof(obj_item_organ_tongue)) as obj_item_organ_tongue;
        if (length(tongue?.languages_native) > 0)
            prioritized_language_pool = (DmList)Dm.bitand(language_pool, tongue.languages_native);

        if (length(language_pool) < 1)
            return null; // guess we couldn't find one

        return length(prioritized_language_pool) > 0 ? prioritized_language_pool[1] : language_pool[1];
    }

    // Every time we change species we need to re-remove common from our list
    // tg: code/datums/quirks/negative_quirks/csl.dm:64
    public virtual void reremove_common(params object[] __extra)
    {
        quirk_holder.remove_language(typeof(datum_language_common), UNDERSTOOD_LANGUAGE, LANGUAGE_SPECIES);
        native_language = get_native_language();
    }

    // At low sanity we translate everything to our native language
    // tg: code/datums/quirks/negative_quirks/csl.dm:70
    public virtual void translate_parts(datum source = null, DmList say_args = null)
    {
        if (Dm.truthy(say_args[SPEECH_FORCED]) || native_language == null || quirk_holder.mob_mood?.sanity > 75)
            return;
        // force speak language, add mutual bonuses so everyone else can understand
        say_args[SPEECH_LANGUAGE] = native_language;
        var mods = (DmList)say_args[SPEECH_MODS];
        if (!Dm.truthy(mods[LANGUAGE_MUTUAL_BONUS]))
            mods[LANGUAGE_MUTUAL_BONUS] = Dm.list();
        var bonus = (DmList)mods[LANGUAGE_MUTUAL_BONUS];
        bonus[native_language] = Dm.max(round(8 * MathF.Sqrt(Dm.num(quirk_holder.mob_mood?.sanity)), 5), bonus[native_language]);
    }
}
