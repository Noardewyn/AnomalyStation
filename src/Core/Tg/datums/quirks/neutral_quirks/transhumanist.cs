// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/transhumanist.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/neutral_quirks/transhumanist.dm:16
public partial class datum_quirk_transhumanist : datum_quirk
{
    // tg: code/datums/quirks/neutral_quirks/transhumanist.dm:1-14
    private const string MOOD_CATEGORY_TRANSHUMANIST_PEOPLE = "transhumanist_people";
    private const string MOOD_CATEGORY_TRANSHUMANIST_BODYPART = "transhumanist_bodypart";
    // The number of silicons minus the number of organics determines the level
    private const float TRANSHUMANIST_LEVEL_ECSTATIC = 4;
    private const float TRANSHUMANIST_LEVEL_HAPPY = 1;
    private const float TRANSHUMANIST_LEVEL_NEUTRAL = 0;
    private const float TRANSHUMANIST_LEVEL_UNHAPPY = -2;
    private const float TRANSHUMANIST_LEVEL_ANGRY = -5;

    private const int BODYPART_SCORE_ORGANIC = 1;
    private const int BODYPART_SCORE_SILICON = 2;
    private const int BODYPART_SCORE_OTHER_BODYTYPES = 3;
    private const int BODYPART_SCORE_OVERALL = 4;

    // tg: code/datums/quirks/neutral_quirks/transhumanist.dm:35
    public override DmTask add(client client_source = null)
    {
        RegisterSignal(quirk_holder, COMSIG_CARBON_POST_ATTACH_LIMB, nameof(calculate_bodypart_score));
        RegisterSignal(quirk_holder, COMSIG_CARBON_POST_REMOVE_LIMB, nameof(calculate_bodypart_score));
        RegisterSignal(quirk_holder, COMSIG_CARBON_GAIN_ORGAN, nameof(calculate_bodypart_score));
        RegisterSignal(quirk_holder, COMSIG_CARBON_LOSE_ORGAN, nameof(calculate_bodypart_score));
        calculate_bodypart_score();
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/transhumanist.dm:42
    public override async DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, Dm.list(
            COMSIG_CARBON_POST_ATTACH_LIMB,
            COMSIG_CARBON_POST_REMOVE_LIMB,
            COMSIG_CARBON_GAIN_ORGAN,
            COMSIG_CARBON_LOSE_ORGAN));
        if (old_part == null)
        {
            quirk_holder.clear_mood_event(MOOD_CATEGORY_TRANSHUMANIST_BODYPART);
            quirk_holder.clear_mood_event(MOOD_CATEGORY_TRANSHUMANIST_PEOPLE);
            return;
        }

        if (QDELETED(quirk_holder)) // We don't ever want to be adding organs to qdeleting mobs
        {
            QDEL_NULL(ref old_part);
            return;
        }

        var human_holder = quirk_holder as mob_living_carbon_human;
        if (isbodypart(old_part))
        {
            var old_bodypart = (obj_item_bodypart)old_part;
            await human_holder.del_and_replace_bodypart(old_bodypart, special: TRUE);
            old_bodypart = null;
        }
        else if (isorgan(old_part))
        {
            var old_organ = (obj_item_organ)old_part;
            // tg takes the tongue slot here whatever the part was, so a quirk that swapped the eyes moves the tongue to
            // nullspace (kept as tg has it)
            old_part = human_holder.get_organ_slot(ORGAN_SLOT_TONGUE) as obj_item;
            await old_organ.Insert(quirk_holder as mob_living_carbon, special: TRUE);
            await old_part.moveToNullspace();
            STOP_PROCESSING(SSobj, old_part);
            old_organ = null;
            old_part = null;
        }

        quirk_holder.clear_mood_event(MOOD_CATEGORY_TRANSHUMANIST_BODYPART);
        quirk_holder.clear_mood_event(MOOD_CATEGORY_TRANSHUMANIST_PEOPLE);
    }

    // tg's alist(BODYPART_SCORE_ORGANIC = ..., ...) is keyed by the numbers 1-4, so a list read by those indices holds the same
    // tg: code/datums/quirks/neutral_quirks/transhumanist.dm:75
    public virtual DmList get_bodypart_score(mob_living_carbon target = null, float? limbs_only = null)
    {
        limbs_only ??= FALSE;
        float organic_bodytypes = 0;
        float silicon_bodytypes = 0;
        bool other_bodytypes = false;
        foreach (obj_item_bodypart part in Dm.each<obj_item_bodypart>(target.get_bodyparts()))
        {
            if (Dm.truthy(Dm.bitand(part.bodytype, BODYTYPE_ROBOTIC)))
                silicon_bodytypes += 1;
            else if (Dm.truthy(Dm.bitand(part.bodytype, BODYTYPE_ORGANIC)))
                organic_bodytypes += 0.1f;
            else
                other_bodytypes = true;
        }

        if (!Dm.truthy(limbs_only))
        {
            foreach (obj_item_organ organ in Dm.each<obj_item_organ>(target.organs))
            {
                if (Dm.truthy(Dm.bitand(organ.organ_flags, ORGAN_ROBOTIC)))
                    silicon_bodytypes += 0.25f;
                else if (Dm.truthy(Dm.bitand(organ.organ_flags, ORGAN_ORGANIC)))
                    organic_bodytypes += 0.02f;
            }
        }

        return Dm.list(
            organic_bodytypes,
            silicon_bodytypes,
            other_bodytypes ? TRUE : FALSE,
            silicon_bodytypes - organic_bodytypes);
    }

    // tg: code/datums/quirks/neutral_quirks/transhumanist.dm:102
    [SignalHandler]
    public virtual void calculate_bodypart_score()
    {
        DmList score = get_bodypart_score(quirk_holder as mob_living_carbon);
        float organic_bodytypes = Dm.num(score[BODYPART_SCORE_ORGANIC]);
        float silicon_bodytypes = Dm.num(score[BODYPART_SCORE_SILICON]);
        object other_bodytypes = score[BODYPART_SCORE_OTHER_BODYTYPES];

        if (!Dm.truthy(other_bodytypes))
        {
            if (organic_bodytypes <= 0.02f)
            {
                Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_BODYPART, typeof(datum_mood_event_completely_robotic)));
                return;
            }
            else if (silicon_bodytypes == 0)
            {
                Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_BODYPART, typeof(datum_mood_event_completely_organic)));
                return;
            }
        }
        else if (silicon_bodytypes == 0 && organic_bodytypes == 0)
        {
            quirk_holder.clear_mood_event(MOOD_CATEGORY_TRANSHUMANIST_BODYPART);
            return;
        }

        float bodypart_score = Dm.num(score[BODYPART_SCORE_OVERALL]);
        if (bodypart_score >= 3)
            Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_BODYPART, typeof(datum_mood_event_very_robotic)));
        else if (bodypart_score >= 0 && bodypart_score <= 3)
            Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_BODYPART, typeof(datum_mood_event_balanced_robotic)));
        else if (bodypart_score <= 0)
            Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_BODYPART, typeof(datum_mood_event_very_organic)));
    }

    // tg: code/datums/quirks/neutral_quirks/transhumanist.dm:133
    public override async DmTask add_unique(client client_source = null)
    {
        object part_type = GLOB.part_choice_transhuman[client_source?.prefs?.read_preference(typeof(datum_preference_choiced_trans_prosthetic))];
        if (part_type == null) //Client gone or they chose a random part
            part_type = GLOB.part_choice_transhuman[pick(GLOB.part_choice_transhuman)];

        if (Dm.truthy(quirk_holder.has_quirk(typeof(datum_quirk_prosthetic_limb))))
        {
            object shit_limb = GLOB.prosthetic_limb_choice[client_source?.prefs?.read_preference(typeof(datum_preference_choiced_prosthetic))];
            object part_part = part_type;
            if (ispath(shit_limb, typeof(obj_item_bodypart)) && ispath(part_part, typeof(obj_item_bodypart)))
            {
                // dumbass already has a part in the same spot so let's just let the shoddy trait do its thing instead
                if (Dm.eq(Dm.initial((Type)shit_limb, (obj_item_bodypart p) => p.body_zone), Dm.initial((Type)part_part, (obj_item_bodypart p) => p.body_zone)))
                    return;
            }
        }

        var human_holder = quirk_holder as mob_living_carbon_human;
        var new_part = Dm.@new((Type)part_type) as obj_item;
        if (isbodypart(new_part))
        {
            var new_bodypart = (obj_item_bodypart)new_part;
            slot_string = new_bodypart.plaintext_zone;
            old_part = await human_holder.return_and_replace_bodypart(new_bodypart, special: TRUE) as obj_item;
        }
        else if (isorgan(new_part))
        {
            var new_organ = (obj_item_organ)new_part;
            old_part = human_holder.get_organ_slot(new_organ.slot) as obj_item;
            await new_organ.Insert(human_holder, special: TRUE);
            await old_part.moveToNullspace();
            STOP_PROCESSING(SSobj, old_part);
            slot_string = new_organ.name;
        }
    }

    // tg: code/datums/quirks/neutral_quirks/transhumanist.dm:160
    public override DmTask post_add()
    {
        if (!Dm.truthy(slot_string))
            return DmTask.CompletedTask;
        if (isbodypart(old_part))
            to_chat(quirk_holder, span_bolddanger(I18n.T("Your [] has been replaced with a robotic limb. You need to use a welding tool and cables to repair it, instead of sutures and regenerative meshes.", slot_string)));
        else if (Dm.eq(old_part.name, "eyes"))
            to_chat(quirk_holder, span_bolddanger(I18n.T("You replaced your eyes with flashlights, not cameras. You can't see a thing!")));
        else if (isorgan(old_part))
            to_chat(quirk_holder, span_bolddanger(I18n.T("Your [] brings you one step closer to silicon perfection, but you feel you're not quite there yet.", slot_string)));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/transhumanist.dm:170
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        int organics_nearby = 0;
        int silicons_nearby = 0;

        // Only cares about things that are nearby
        DmList mobs = get_hearers_in_LOS(3, quirk_holder);

        foreach (mob_living target in Dm.each<mob_living>(mobs))
        {
            if (!isturf(target.loc) || target == quirk_holder || Dm.num(target.alpha) <= 128 || Dm.num(target.invisibility) > Dm.num(quirk_holder.see_invisible))
                continue;

            if (iscarbon(target))
            {
                DmList score = get_bodypart_score((mob_living_carbon)target, limbs_only: TRUE);
                // For an average human, they'll need 2 augmented limbs to not get counted as an organic nor a silicon.
                // If some monstrosity has 20-30 organic limbs, they'll likely need more.
                if (Dm.num(score[BODYPART_SCORE_OVERALL]) < 1)
                    organics_nearby += 1;
                else if (Dm.num(score[BODYPART_SCORE_ORGANIC]) == 0)
                    silicons_nearby += 1;
            }
            else if (Dm.truthy(Dm.bitand(target.mob_biotypes, MOB_ORGANIC)))
                organics_nearby += 1;
            else if (Dm.truthy(Dm.bitand(target.mob_biotypes, MOB_ROBOTIC)) && !Dm.eq(target.stat, DEAD)) // Dead silicons don't count, they're basically just machinery
                silicons_nearby += 1;
        }

        float mood_result = silicons_nearby - organics_nearby;

        // tg's switch, its ranges tried in order
        if (mood_result >= TRANSHUMANIST_LEVEL_ECSTATIC)
            Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_PEOPLE, typeof(datum_mood_event_surrounded_by_silicon)));
        else if (mood_result >= TRANSHUMANIST_LEVEL_HAPPY && mood_result <= TRANSHUMANIST_LEVEL_ECSTATIC)
            Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_PEOPLE, typeof(datum_mood_event_around_many_silicon)));
        else if (mood_result >= TRANSHUMANIST_LEVEL_NEUTRAL + 0.01f && mood_result <= TRANSHUMANIST_LEVEL_HAPPY)
            Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_PEOPLE, typeof(datum_mood_event_around_silicon)));
        else if (mood_result == TRANSHUMANIST_LEVEL_NEUTRAL)
            quirk_holder.clear_mood_event(MOOD_CATEGORY_TRANSHUMANIST_PEOPLE);
        else if (mood_result >= TRANSHUMANIST_LEVEL_UNHAPPY && mood_result <= TRANSHUMANIST_LEVEL_NEUTRAL - 0.01f)
            Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_PEOPLE, typeof(datum_mood_event_around_organic)));
        else if (mood_result >= TRANSHUMANIST_LEVEL_ANGRY && mood_result <= TRANSHUMANIST_LEVEL_UNHAPPY)
            Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_PEOPLE, typeof(datum_mood_event_around_many_organic)));
        else if (mood_result <= TRANSHUMANIST_LEVEL_ANGRY)
            Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_TRANSHUMANIST_PEOPLE, typeof(datum_mood_event_surrounded_by_organic)));
        return null;
    }
}
