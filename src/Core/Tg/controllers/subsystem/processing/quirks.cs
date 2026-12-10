// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/processing/quirks.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class datum_controller_global_vars
{
    // Shifted to glob so they are generated at world start instead of risking players doing preference stuff before the subsystem inits
    // tg: code/controllers/subsystem/processing/quirks.dm:6  GLOBAL_LIST_INIT_TYPED(quirk_blacklist, /list/datum/quirk, list(...))
    public DmList quirk_blacklist;

    // tg: code/controllers/subsystem/processing/quirks.dm:6  (GLOBAL_MANAGED(quirk_blacklist, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalquirk_blacklist()
    {
        quirk_blacklist = Dm.list(
            Dm.list(typeof(datum_quirk_item_quirk_blindness), typeof(datum_quirk_item_quirk_nearsighted)),
            Dm.list(typeof(datum_quirk_item_quirk_blindness), typeof(datum_quirk_item_quirk_scarred_eye)),
            Dm.list(typeof(datum_quirk_item_quirk_blindness), typeof(datum_quirk_item_quirk_fluoride_stare)),
            Dm.list(typeof(datum_quirk_item_quirk_blindness), typeof(datum_quirk_touchy)),
            Dm.list(typeof(datum_quirk_jolly), typeof(datum_quirk_depression), typeof(datum_quirk_hypersensitive)),
            Dm.list(typeof(datum_quirk_no_taste), typeof(datum_quirk_vegetarian), typeof(datum_quirk_deviant_tastes), typeof(datum_quirk_gamer)),
            Dm.list(typeof(datum_quirk_pineapple_liker), typeof(datum_quirk_pineapple_hater), typeof(datum_quirk_gamer)),
            Dm.list(typeof(datum_quirk_alcohol_tolerance), typeof(datum_quirk_light_drinker)),
            Dm.list(typeof(datum_quirk_item_quirk_clown_enjoyer), typeof(datum_quirk_item_quirk_mime_fan)),
            Dm.list(typeof(datum_quirk_prosthetic_limb), typeof(datum_quirk_quadruple_amputee), typeof(datum_quirk_body_purist)),
            Dm.list(typeof(datum_quirk_transhumanist), typeof(datum_quirk_body_purist)),
            Dm.list(typeof(datum_quirk_prosthetic_organ), typeof(datum_quirk_tin_man), typeof(datum_quirk_body_purist)),
            Dm.list(typeof(datum_quirk_quadruple_amputee), typeof(datum_quirk_paraplegic), typeof(datum_quirk_hemiplegic)),
            Dm.list(typeof(datum_quirk_quadruple_amputee), typeof(datum_quirk_frail)),
            Dm.list(typeof(datum_quirk_social_anxiety), typeof(datum_quirk_mute)),
            Dm.list(typeof(datum_quirk_mute), typeof(datum_quirk_softspoken)),
            Dm.list(typeof(datum_quirk_bilingual), typeof(datum_quirk_foreigner), typeof(datum_quirk_csl)),
            Dm.list(typeof(datum_quirk_spacer_born), typeof(datum_quirk_settler)),
            Dm.list(typeof(datum_quirk_photophobia), typeof(datum_quirk_nyctophobia)),
            Dm.list(typeof(datum_quirk_settler), typeof(datum_quirk_freerunning)),
            Dm.list(typeof(datum_quirk_numb), typeof(datum_quirk_selfaware)),
            Dm.list(typeof(datum_quirk_empath), typeof(datum_quirk_evil)),
            Dm.list(typeof(datum_quirk_keen_nose), typeof(datum_quirk_item_quirk_anosmia)));
        Dm.append(ref gvars_datum_init_order, "quirk_blacklist");
    }

    // tg: code/controllers/subsystem/processing/quirks.dm:32  GLOBAL_LIST_INIT(quirk_string_blacklist, generate_quirk_string_blacklist())
    public DmList quirk_string_blacklist;

    // tg: code/controllers/subsystem/processing/quirks.dm:32  (GLOBAL_MANAGED(quirk_string_blacklist, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalquirk_string_blacklist()
    {
        quirk_string_blacklist = generate_quirk_string_blacklist();
        Dm.append(ref gvars_datum_init_order, "quirk_string_blacklist");
    }
}

public static partial class GlobalProcs
{
    // tg: code/controllers/subsystem/processing/quirks.dm:34
    public static DmList generate_quirk_string_blacklist()
    {
        DmList string_blacklist = Dm.list();
        foreach (DmList blacklist in Dm.each<DmList>(GLOB.quirk_blacklist))
        {
            DmList string_list = Dm.list();
            foreach (Type typepath in Dm.each<Type>(blacklist))
                Dm.append(ref string_list, Dm.initial(typepath, (datum_quirk p) => p.name));
            Dm.append(ref string_blacklist, Dm.list(string_list));
        }
        return string_blacklist;
    }
}

//Used to process and handle roundstart quirks
// - Quirk strings are used for faster checking in code
// - Quirk datums are stored and hold different effects, as well as being a vector for applying trait string
// tg: code/controllers/subsystem/processing/quirks.dm:47 PROCESSING_SUBSYSTEM_DEF(quirks)
public partial class datum_controller_subsystem_processing_quirks : datum_controller_subsystem_processing
{
    private const float RANDOM_QUIRK_BONUS = 3;
    private const float MINIMUM_RANDOM_QUIRKS = 3;

    // The New() that PROCESSING_SUBSYSTEM_DEF(quirks) defines (__DEFINES/MC.dm:116-119), with NEW_SS_GLOBAL(SSquirks)
    // (__DEFINES/MC.dm:29) expanded inline (it reads src).
    // tg: code/controllers/subsystem/processing/quirks.dm:47
    public override async DmTask New(params object[] __extra)
    {
        if (SSquirks != this)
        {
            if (SSquirks is datum_controller_subsystem_processing_quirks)
            {
                Recover();
                qdel(SSquirks);
            }
            SSquirks = this;
        }
        PreInit();
    }

    // The fire() that PROCESSING_SUBSYSTEM_DEF(quirks) defines (__DEFINES/MC.dm:120): ..() /*just so it shows up on the profiler*/
    // tg: code/controllers/subsystem/processing/quirks.dm:47
    [DmParams()]
    public override async DmTask fire(float? resumed = null, params object[] __extra)
    {
        await base.fire(resumed, __extra); /*just so it shows up on the profiler*/
    }

    // tg: code/controllers/subsystem/processing/quirks.dm:64
    public override DmTask<object> Initialize(params object[] __extra)
    {
        points_enabled = !Dm.truthy(config.Get(typeof(datum_config_entry_flag_disable_quirk_points))) ? TRUE : FALSE; // CONFIG_GET(flag/disable_quirk_points)
        max_positive_quirks = config.Get(typeof(datum_config_entry_number_max_positive_quirks)); // CONFIG_GET(number/max_positive_quirks)
        default_quirk_points = config.Get(typeof(datum_config_entry_number_default_quirk_points)); // CONFIG_GET(number/default_quirk_points)
        get_quirks();
        return DmTask<object>.FromResult(SS_INIT_SUCCESS);
    }

    /// Returns the list of possible quirks
    // tg: code/controllers/subsystem/processing/quirks.dm:72
    public virtual DmList get_quirks()
    {
        if (!Dm.truthy(quirks.len))
            SetupQuirks();

        return quirks;
    }

    // tg: code/controllers/subsystem/processing/quirks.dm:79
    public virtual void SetupQuirks()
    {
        // Sort by Positive, Negative, Neutral; and then by name
        DmList quirk_list = sort_list(valid_subtypesof(typeof(datum_quirk)) as DmList, "/proc/" + nameof(cmp_quirk_asc)) as DmList;

        foreach (Type type in Dm.each<Type>(quirk_list))
        {
            // PORT: a quirk whose own procs are not translated yet (an inert type, D112) is left out, as the reagents' list
            // leaves out the inert reagents: it would add its trait and none of its effects. It joins when it is ported.
            if (InertSeam.IsInertType(type))
                continue;
            Type quirk_type = type;

            quirk_prototypes[type] = Dm.@new(type);
            quirks[Dm.initial(quirk_type, (datum_quirk p) => p.name)] = quirk_type;
            quirk_points[Dm.initial(quirk_type, (datum_quirk p) => p.name)] = Dm.initial(quirk_type, (datum_quirk p) => p.value);

            float hardcore_value = Dm.initial(quirk_type, (datum_quirk p) => p.hardcore_value);

            if (!Dm.truthy(hardcore_value))
                continue;
            hardcore_quirks[quirk_type] = Dm.num(hardcore_quirks[quirk_type]) + hardcore_value;
        }
    }

    // tg: code/controllers/subsystem/processing/quirks.dm:97
    public virtual async DmTask AssignQuirks(mob_living user = null, client applied_client = null)
    {
        bool badquirk = false;
        foreach (object quirk_name in Dm.each(applied_client.prefs.all_quirks))
        {
            object quirk_type = quirks[quirk_name];
            if (ispath(quirk_type))
            {
                if (Dm.truthy(await user.add_quirk((Type)quirk_type, override_client: applied_client, announce: FALSE)))
                    SSblackbox.record_feedback("tally", "quirks_taken", 1, Dm.text("[]", quirk_name));
            }
            else
            {
                stack_trace(Dm.text("Invalid quirk \"[]\" in client [] preferences", quirk_name, applied_client.ckey), "code/controllers/subsystem/processing/quirks.dm", 105);
                Dm.remove(ref applied_client.prefs.all_quirks, quirk_name);
                badquirk = true;
            }
        }
        if (badquirk)
            applied_client.prefs.save_character();
    }

    /*
     *Randomises the quirks for a specified mob
     */
    // tg: code/controllers/subsystem/processing/quirks.dm:115
    public virtual async DmTask randomise_quirks(mob_living user = null)
    {
        float bonus_quirks = max(LAZYLEN(user.quirks) + rand(-RANDOM_QUIRK_BONUS, RANDOM_QUIRK_BONUS), MINIMUM_RANDOM_QUIRKS);
        float added_quirk_count = 0; //How many we've added
        DmList quirks_to_add = Dm.list(); //Quirks we're adding
        float good_count = 0;
        float score = 0; //What point score we're at (null in tg: the same in every sum and comparison below)
        ///Cached list of possible quirks
        DmList possible_quirks = quirks.Copy();

        if (Dm.num(max_positive_quirks) < 0)
            max_positive_quirks = 6;

        //Create a random list of stuff to start with
        while (bonus_quirks > added_quirk_count)
        {
            object quirk = pick(possible_quirks); //quirk is a string
            if (Dm.@in(quirk, GLOB.quirk_blacklist)) //prevent blacklisted
            {
                Dm.remove(ref possible_quirks, quirk);
                continue;
            }
            if (Dm.num(quirk_points[quirk]) > 0)
                good_count++;
            score += Dm.num(quirk_points[quirk]);
            Dm.append(ref quirks_to_add, quirk);
            Dm.remove(ref possible_quirks, quirk);
            added_quirk_count++;
        }

        //But lets make sure we're balanced
        while (score > 0)
        {
            if (!Dm.truthy(length(possible_quirks)))//Lets not get stuck
                break;
            object quirk = pick(quirks);
            if (Dm.@in(quirk, GLOB.quirk_blacklist)) //prevent blacklisted
            {
                Dm.remove(ref possible_quirks, quirk);
                continue;
            }
            // tg's `!quirk_points[quirk] < 0` is `(!quirk_points[quirk]) < 0`: never true, so any quirk passes here
            if ((Dm.truthy(quirk_points[quirk]) ? 0 : 1) < 0)//negative only
            {
                Dm.remove(ref possible_quirks, quirk);
                continue;
            }
            good_count++;
            score += Dm.num(quirk_points[quirk]);
            Dm.append(ref quirks_to_add, quirk);
        }

        //And have benefits too
        if (Dm.num(max_positive_quirks) > 0)
        {
            while (score < 0 && good_count <= Dm.num(max_positive_quirks))
            {
                if (!Dm.truthy(length(possible_quirks)))//Lets not get stuck
                    break;
                object quirk = pick(quirks);
                if (Dm.@in(quirk, GLOB.quirk_blacklist)) //prevent blacklisted
                {
                    Dm.remove(ref possible_quirks, quirk);
                    continue;
                }
                if (!(Dm.num(quirk_points[quirk]) > 0)) //positive only
                {
                    Dm.remove(ref possible_quirks, quirk);
                    continue;
                }
                good_count++;
                score += Dm.num(quirk_points[quirk]);
                Dm.append(ref quirks_to_add, quirk);
            }
        }

        foreach (datum_quirk quirk in Dm.each<datum_quirk>(user.quirks))
        {
            if (Dm.@in(quirk.name, quirks_to_add)) //Don't delete ones we keep
            {
                Dm.remove(ref quirks_to_add, quirk.name); //Already there, no need to add.
                continue;
            }
            user.remove_quirk(quirk.type); //these quirks are objects
        }

        foreach (object quirk in Dm.each(quirks_to_add))
            await user.add_quirk(quirks[quirk] as Type); //these are typepaths converted from string
    }

    /// Takes a list of quirk names and returns a new list of quirks that would
    /// be valid.
    /// If no changes need to be made, will return the same list.
    /// Expects all quirk names to be unique, but makes no other expectations.
    // tg: code/controllers/subsystem/processing/quirks.dm:183
    public virtual DmList filter_invalid_quirks(DmList quirks)
    {
        DmList new_quirks = Dm.list();
        DmList positive_quirks = Dm.list();
        float balance = -Dm.num(default_quirk_points);

        DmList all_quirks = get_quirks();

        foreach (object quirk_name in Dm.each(quirks))
        {
            object quirk = all_quirks[quirk_name];
            if (quirk == null)
                continue;

            bool blacklisted = false;

            foreach (DmList blacklist in Dm.each<DmList>(GLOB.quirk_blacklist))
            {
                if (!Dm.@in(quirk, blacklist))
                    continue;

                // tg compares the blacklist's typepaths with new_quirks' names here, so no pair is ever found
                foreach (object other_quirk in Dm.each(blacklist))
                {
                    if (Dm.@in(other_quirk, new_quirks))
                    {
                        blacklisted = true;
                        break;
                    }
                }

                if (blacklisted)
                    break;
            }

            if (blacklisted)
                continue;

            float value = Dm.initial((Type)quirk, (datum_quirk p) => p.value) ?? 0;
            if (value > 0)
            {
                if (Dm.num(max_positive_quirks) >= 0 && positive_quirks.len == Dm.num(max_positive_quirks))
                    continue;

                positive_quirks[quirk_name] = value;
            }

            balance += value;
            Dm.append(ref new_quirks, quirk_name);
        }

        if (Dm.truthy(points_enabled) && balance > 0)
        {
            float balance_left_to_remove = balance;

            foreach (object positive_quirk in Dm.each(positive_quirks))
            {
                float value = Dm.num(positive_quirks[positive_quirk]);
                balance_left_to_remove -= value;
                Dm.remove(ref new_quirks, positive_quirk);

                if (balance_left_to_remove <= 0)
                    break;
            }
        }

        // It is guaranteed that if no quirks are invalid, you can simply check through `==`
        if (new_quirks.len == quirks.len)
            return quirks;

        return new_quirks;
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/processing/quirks.dm:47  PROCESSING_SUBSYSTEM_DEF(quirks): GLOBAL_REAL(SSquirks, /datum/controller/subsystem/processing/quirks)
    internal datum_controller_subsystem_processing_quirks SSquirks;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_processing_quirks SSquirks => ref TgState.Current.SSquirks;
}
