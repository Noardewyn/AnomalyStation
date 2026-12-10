// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/dead/new_player/preferences_setup.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The character's randomisation, the hardcore random setup, the highest priority job and the preview appearance.

public partial class datum_preferences : datum
{
    /// Fully randomizes everything in the character.
    // tg: code/modules/mob/dead/new_player/preferences_setup.dm:2
    public virtual void randomise_appearance_prefs(object randomize_flags = null)
    {
        randomize_flags ??= ALL;
        string tree_key = Dm.text("character[]", default_slot);
        if (!Dm.@in(tree_key, savefile.get_entry()))
            savefile.set_entry(tree_key, Dm.list());
        foreach (datum_preference preference in Dm.each<datum_preference>(get_preferences_in_priority_order()))
        {
            if (!Dm.truthy(preference.included_in_randomization_flags(randomize_flags)))
                continue;

            if (Dm.truthy(preference.is_randomizable()))
                write_preference(preference, preference.create_random_value(this));
        }
    }

    /// Randomizes the character according to preferences.
    // tg: code/modules/mob/dead/new_player/preferences_setup.dm:14
    public virtual void apply_character_randomization_prefs(object antag_override = null)
    {
        antag_override ??= FALSE;
        object random_body = read_preference(typeof(datum_preference_choiced_random_body));
        if (Dm.eq(random_body, RANDOM_ANTAG_ONLY))
        {
            if (!Dm.truthy(antag_override))
                return;
        }
        else if (Dm.eq(random_body, RANDOM_DISABLED))
            return;

        foreach (datum_preference preference in Dm.each<datum_preference>(get_preferences_in_priority_order()))
        {
            if (Dm.truthy(should_randomize(preference, antag_override)))
                write_preference(preference, preference.create_random_value(this));
        }
    }

    ///Setup the random hardcore quirks and give the character the new score prize.
    // tg: code/modules/mob/dead/new_player/preferences_setup.dm:28
    public virtual async DmTask hardcore_random_setup(mob_living_carbon_human character = null)
    {
        float next_hardcore_score = select_hardcore_quirks((character.dna.species as datum_species).type);
        character.hardcore_survival_score = (float)Math.Pow(next_hardcore_score, 1.2); //30 points would be about 60 score
        log_game(Dm.text("[] started hardcore random with [], for a score of [].", character, english_list(all_quirks), next_hardcore_score));

        //Add a sixpack because honestly
        var chest = character.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart_chest;
        await chest.add_bodypart_overlay(Dm.@new<datum_bodypart_overlay_simple_sixpack>());
    }

    /**
     * Goes through all quirks that can be used in hardcore mode and select some based on a random budget.
     * Returns the new value to be gained with this setup, plus the previously earned score.
     **/
    // tg: code/modules/mob/dead/new_player/preferences_setup.dm:41
    public virtual float select_hardcore_quirks(object species = null)
    {
        float dot = 0;

        float quirk_budget = rand(8, 35);

        all_quirks = Dm.list(); //empty it out

        DmList available_hardcore_quirks = SSquirks.hardcore_quirks.Copy();

        while (quirk_budget > 0)
        {
            foreach (object quirk in Dm.each(available_hardcore_quirks)) //Remove from available quirks if its too expensive.
            {
                var quirk_prototype = SSquirks.quirk_prototypes[quirk] as datum_quirk;
                if (Dm.num(available_hardcore_quirks[quirk]) > quirk_budget || !Dm.truthy(quirk_prototype.is_species_appropriate(species)))
                    Dm.remove(ref available_hardcore_quirks, quirk);
            }

            if (!Dm.truthy(available_hardcore_quirks.len))
                break;

            var picked_quirk = pick(available_hardcore_quirks) as Type;

            bool picked_quirk_blacklisted = false;
            foreach (object bl in Dm.each(GLOB.quirk_blacklist)) //Check if the quirk is blacklisted with our current quirks. quirk_blacklist is a list of lists.
            {
                var blacklist = bl as DmList;
                if (!Dm.@in(picked_quirk, blacklist))
                    continue;
                foreach (object quirk_name in Dm.each(all_quirks)) //Go through all the quirks we've already selected to see if theres a blacklist match
                {
                    object selected_quirk = SSquirks.quirks[quirk_name];
                    if (Dm.@in(selected_quirk, blacklist) && !Dm.eq(selected_quirk, picked_quirk)) //two quirks have lined up in the list of the list of quirks that conflict with each other, so return (see quirks.dm for more details)
                    {
                        picked_quirk_blacklisted = true;
                        break;
                    }
                }
                if (picked_quirk_blacklisted)
                    break;
            }

            if (picked_quirk_blacklisted)
            {
                Dm.remove(ref available_hardcore_quirks, picked_quirk);
                continue;
            }

            Dm.append(ref all_quirks, Dm.initial(picked_quirk, (datum_quirk p) => p.name));
            quirk_budget -= Dm.num(available_hardcore_quirks[picked_quirk]);
            dot += Dm.num(available_hardcore_quirks[picked_quirk]);
            Dm.remove(ref available_hardcore_quirks, picked_quirk);
        }
        return dot;
    }

    /// Returns what job is marked as highest
    // tg: code/modules/mob/dead/new_player/preferences_setup.dm:83
    public virtual datum_job get_highest_priority_job()
    {
        datum_job preview_job = null;
        float highest_pref = 0;

        foreach (object job in Dm.each(job_preferences))
        {
            object priority = job_preferences[job];
            if (Dm.gt(priority, highest_pref))
            {
                preview_job = SSjob.get_job(job) as datum_job;
                highest_pref = Dm.num(priority);
            }
        }

        return preview_job;
    }

    // tg: code/modules/mob/dead/new_player/preferences_setup.dm:95
    public virtual async DmTask<object> render_new_preview_appearance(mob_living_carbon_human_dummy mannequin = null, object show_job_clothes = null)
    {
        show_job_clothes ??= TRUE;
        datum_job no_job = SSjob.get_job_type(typeof(datum_job_unassigned)) as datum_job;
        datum_job preview_job = get_highest_priority_job() ?? no_job;

        if (preview_job != null)
        {
            // Silicons only need a very basic preview since there is no customization for them.
            if (preview_job is datum_job_ai)
            {
                // image('icons/mob/silicon/ai.dmi', icon_state = resolve_ai_icon(read_preference(/datum/preference/choiced/ai_core_display)), dir = SOUTH):
                // GAP(P2), resolve_ai_icon and the ai_core_display preference are not translated (the silicons are closed, D274): tg's default core
                return Dm.image(icon: Dm.resource("icons/mob/silicon/ai.dmi"), icon_state: "ai", dir: SOUTH);
            }
            if (preview_job is datum_job_cyborg)
                return Dm.image(icon: Dm.resource("icons/mob/silicon/robots.dmi"), icon_state: "robot", dir: SOUTH);
        }

        // Set up the dummy for its photoshoot
        apply_prefs_to(mannequin, TRUE);

        // DEVIATION(DV215): in the round the Job Clothes checkbox shows what the character wears now, copied onto the mannequin
        mob_living_carbon_human wearer = parent?.mob as mob_living_carbon_human;
        mannequin.job = preview_job.title;
        await mannequin.dress_up_as_job(
            equipping: Dm.truthy(show_job_clothes) && wearer == null ? preview_job : no_job,
            visual_only: TRUE,
            player_client: parent,
            consistent: TRUE);
        if (Dm.truthy(show_job_clothes) && wearer != null)
        {
            // shortcut: a fresh item of each worn type, so a worn item's own state (its colours, a rolled jumpsuit) is not copied
            foreach (obj_item worn in Dm.each<obj_item>(wearer.get_equipped_items()))
                await mannequin.equip_to_slot_or_del(await SSwardrobe.provide_type(worn.type, mannequin) as obj_item, wearer.get_slot_by_item(worn), TRUE, indirect_action: TRUE);
        }

        // Apply visual quirks
        // Yes we do it every time because it needs to be done after job gear
        if (Dm.truthy(SSquirks?.initialized))
        {
            // And yes we need to clean all the quirk datums every time
            mannequin.cleanse_quirk_datums();
            foreach (object quirk_name in Dm.each(all_quirks))
            {
                var quirk_type = SSquirks.quirks[quirk_name] as Type;
                if (quirk_type == null || !Dm.truthy(Dm.bitand(Dm.initial(quirk_type, (datum_quirk p) => p.quirk_flags), QUIRK_CHANGES_APPEARANCE)))
                    continue;
                await mannequin.add_quirk(quirk_type, parent, announce: FALSE);
            }
        }

        // Height is applied universally once to save on filters
        // mannequin.apply_height(mannequin, ENTIRE_BODY): the port's apply_height takes an image; this is its ENTIRE_BODY branch on the mob.
        // It also clears a former height's filters from the reused mannequin (a dwarf's preview, then a human's: DV931).
        mannequin.apply_height_filter_to_self();
        return mannequin.appearance;
    }
}
