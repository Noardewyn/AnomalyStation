// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/addict.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks and the constant data are generated, except the alcoholic's class: the generated var block
// types favorite_alcohol as a reagent, where it holds a reagent's type path.

// tg: code/datums/quirks/negative_quirks/addict.dm:1
public partial class datum_quirk_item_quirk_addict : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/addict.dm:19
    public override async DmTask add(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;

        if (reagent_type == null)
            reagent_type = (Type)GLOB.possible_junkie_addictions[pick(GLOB.possible_junkie_addictions)];

        reagent_instance = (datum_reagent)Dm.@new(reagent_type);

        foreach (object addiction in Dm.each(reagent_instance.addiction_types))
            human_holder.last_mind?.add_addiction_points(addiction, 1000);
        await DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:30
    public override async DmTask add_unique(client client_source = null)
    {
        var current_turf = get_turf(quirk_holder);

        if (drug_container_type == null)
            drug_container_type = typeof(obj_item_storage_pill_bottle);

        var drug_instance = (obj_item)Dm.@new(drug_container_type, current_turf);
        if (drug_instance is obj_item_storage_pill_bottle)
        {
            string pill_state = "pill" + Dm.str(rand(1, 20));
            for (int i = 1; i <= 7; i++)
            {
                var pill = Dm.@new<obj_item_reagent_containers_applicator_pill>(drug_instance);
                pill.icon_state = pill_state;
                await ((datum_reagents)pill.reagents).add_reagent(reagent_type, 3);
            }
        }

        await give_item_to_holder(
            drug_instance,
            Dm.list(
                LOCATION_LPOCKET,
                LOCATION_RPOCKET,
                LOCATION_BACKPACK,
                LOCATION_HANDS),
            flavour_text: drug_flavour_text);

        if (accessory_type != null)
        {
            await give_item_to_holder(
                accessory_type,
                Dm.list(
                    LOCATION_LPOCKET,
                    LOCATION_RPOCKET,
                    LOCATION_BACKPACK,
                    LOCATION_HANDS));
        }
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:66
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (!(world.time >= next_process)) // COOLDOWN_FINISHED
            return null;
        next_process = world.time + process_interval; // COOLDOWN_START
        var human_holder = quirk_holder as mob_living_carbon_human;
        bool deleted = QDELETED(reagent_instance);
        bool missing_addiction = false;
        foreach (object addiction_type in Dm.each(reagent_instance?.addiction_types))
        {
            if (!Dm.truthy(LAZYACCESS(human_holder.last_mind?.active_addictions, addiction_type)))
                missing_addiction = true;
        }
        if (deleted || missing_addiction)
        {
            if (deleted)
                reagent_instance = (datum_reagent)Dm.@new(reagent_type);
            to_chat(quirk_holder, span_danger(I18n.T("You thought you kicked it, but you feel like you're falling back onto bad habits..")));
            foreach (object addiction in Dm.each(reagent_instance.addiction_types))
                human_holder.last_mind?.add_addiction_points(addiction, 1000); ///Max that shit out
        }
        return null;
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:105
    public override async DmTask remove(params object[] __extra)
    {
        if (!QDELETED(quirk_holder) && reagent_instance != null)
        {
            foreach (object addiction_type in Dm.each(GLOB.addictions))
                quirk_holder.mind.remove_addiction_points(addiction_type, MAX_ADDICTION_POINTS);
        }
        await DmTask.CompletedTask;
    }
}

// tg: code/datums/quirks/negative_quirks/addict.dm:83
public partial class datum_quirk_item_quirk_addict_junkie : datum_quirk_item_quirk_addict
{
    // tg: code/datums/quirks/negative_quirks/addict.dm:98
    public override async DmTask<object> add_to_holder(mob_living new_holder = null, float? quirk_transfer = null, client client_source = null, float? unique = null, float? announce = null)
    {
        quirk_transfer ??= FALSE;
        unique ??= TRUE;
        announce ??= TRUE;
        if (!Dm.truthy(quirk_transfer))
        {
            object addiction = client_source?.prefs.read_preference(typeof(datum_preference_choiced_junkie));
            if (Dm.truthy(addiction) && !Dm.eq(addiction, "Random"))
                reagent_type = (Type)GLOB.possible_junkie_addictions[addiction];
        }
        return await base.add_to_holder(new_holder, quirk_transfer, client_source, unique, announce);
    }
}

// tg: code/datums/quirks/negative_quirks/addict.dm:110
public partial class datum_quirk_item_quirk_addict_smoker : datum_quirk_item_quirk_addict
{
    // tg: code/datums/quirks/negative_quirks/addict.dm:134
    public override async DmTask New(params object[] __extra)
    {
        drug_container_type = (Type)GLOB.possible_smoker_addictions[pick(GLOB.possible_smoker_addictions)];
        await base.New(__extra);
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:138
    public override async DmTask add_unique(client client_source = null)
    {
        object addiction = client_source?.prefs.read_preference(typeof(datum_preference_choiced_smoker));
        if (Dm.truthy(addiction) && !Dm.eq(addiction, "Random"))
            drug_container_type = (Type)GLOB.possible_smoker_addictions[addiction];
        await base.add_unique(client_source);
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:144
    public override async DmTask post_add()
    {
        await base.post_add();
        quirk_holder.add_mob_memory(typeof(datum_memory_key_quirk_smoker), Dm.named("protagonist", quirk_holder), Dm.named("preferred_brand", Dm.initial(drug_container_type, (atom p) => p.name)));
        // smoker lungs have 25% less health and healing
        var carbon_holder = quirk_holder as mob_living_carbon;
        Type smoker_lungs = null;
        var old_lungs = carbon_holder.get_organ_slot(ORGAN_SLOT_LUNGS) as obj_item_organ_lungs;
        if (old_lungs != null && Dm.truthy(IS_ORGANIC_ORGAN(old_lungs)))
            smoker_lungs = ((datum_species)carbon_holder.dna.species).smoker_lungs;
        if (smoker_lungs != null)
        {
            var new_lungs = (obj_item_organ_lungs)Dm.@new(smoker_lungs);
            await new_lungs.Insert(carbon_holder, special: TRUE, movement_flags: DELETE_IF_REPLACED);
        }
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:157
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        object dot = base.process(seconds_per_tick);
        var human_holder = quirk_holder as mob_living_carbon_human;
        var mask_item = human_holder.get_item_by_slot(ITEM_SLOT_MASK) as obj_item;
        if (mask_item is obj_item_cigarette)
        {
            var spawn_type = Dm.initial(drug_container_type, (obj_item_storage_fancy p) => p.spawn_type) as Type;
            if (spawn_type != null && istype(mask_item, spawn_type))
                quirk_holder.clear_mood_event("wrong_cigs");
            else
                Waiting.NoSleep(quirk_holder.add_mood_event("wrong_cigs", typeof(datum_mood_event_wrong_brand)));
        }
        return dot;
    }
}

// tg: code/datums/quirks/negative_quirks/addict.dm:168
public partial class datum_quirk_item_quirk_addict_alcoholic : datum_quirk_item_quirk_addict
{
    /// Cached typepath of the owner's favorite alcohol reagent
    public Type favorite_alcohol; // tg: code/datums/quirks/negative_quirks/addict.dm:186

    // tg: code/datums/quirks/negative_quirks/addict.dm:169
    public datum_quirk_item_quirk_addict_alcoholic()
    {
        name = "Alcoholic";
        desc = "You just can't live without alcohol. Your liver is a machine that turns ethanol into acetaldehyde.";
        icon = "fa-wine-glass";
        value = -4;
        gain_text = "<span class='danger'>You really need a drink.</span>";
        lose_text = "<span class='notice'>Alcohol doesn't seem nearly as enticing anymore.</span>";
        medical_record_text = "Patient is an alcoholic.";
        reagent_type = typeof(datum_reagent_consumable_ethanol);
        drug_container_type = typeof(obj_item_reagent_containers_cup_glass_bottle_whiskey);
        mob_trait = "heavy_drinker";
        hardcore_value = 1;
        drug_flavour_text = "Make sure you get your favorite type of drink when you run out.";
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:181
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        mail_goodies = Dm.list(typeof(obj_effect_spawner_random_food_or_drink_booze), typeof(obj_item_book_bible_booze)); // tg: code/datums/quirks/negative_quirks/addict.dm:181
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:192
    public override async DmTask New(params object[] __extra)
    {
        object random_alcohol = pick(GLOB.possible_alcoholic_addictions);
        drug_container_type = (Type)((DmList)GLOB.possible_alcoholic_addictions[random_alcohol])["bottlepath"];
        favorite_alcohol = (Type)((DmList)GLOB.possible_alcoholic_addictions[random_alcohol])["reagent"];
        await base.New(__extra);
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:198
    public override async DmTask add_unique(client client_source = null)
    {
        object addiction = client_source?.prefs.read_preference(typeof(datum_preference_choiced_alcoholic));
        if (Dm.truthy(addiction) && !Dm.eq(addiction, "Random"))
        {
            drug_container_type = (Type)((DmList)GLOB.possible_alcoholic_addictions[addiction])["bottlepath"];
            favorite_alcohol = (Type)((DmList)GLOB.possible_alcoholic_addictions[addiction])["reagent"];
        }
        await base.add_unique(client_source);
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:205
    public override async DmTask post_add()
    {
        await base.post_add();
        RegisterSignal(quirk_holder, COMSIG_MOB_REAGENT_TICK, nameof(check_brandy));
        Type brandy_container = drug_container_type;
        if (brandy_container == null)
        {
            stack_trace("Alcoholic quirk added while the GLOB.possible_alcoholic_addictions is (somehow) not initialized!", "code/datums/quirks/negative_quirks/addict.dm", 210);
            qdel(Dm.@new(drug_container_type));
        }

        quirk_holder.add_mob_memory(typeof(datum_memory_key_quirk_alcoholic), Dm.named("protagonist", quirk_holder), Dm.named("preferred_brandy", Dm.initial(favorite_alcohol, (datum_reagent p) => p.name)));
        // alcoholic livers have 25% less health and healing
        var alcohol_liver = quirk_holder.get_organ_slot(ORGAN_SLOT_LIVER) as obj_item_organ_liver;
        if (alcohol_liver != null && Dm.truthy(IS_ORGANIC_ORGAN(alcohol_liver))) // robotic livers aren't affected
        {
            alcohol_liver.maxHealth = alcohol_liver.maxHealth * 0.75f;
            alcohol_liver.healing_factor = alcohol_liver.healing_factor * 0.75f;
        }
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:221
    public override async DmTask remove(params object[] __extra)
    {
        // tg bug kept: no ..(), so the addict's remove never takes the alcohol addiction's points away
        UnregisterSignal(quirk_holder, COMSIG_MOB_REAGENT_TICK);
        await DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/addict.dm:224
    public virtual object check_brandy(mob source = null, datum_reagent booze = null, object seconds_per_tick = null, object metabolization_rate = null)
    {
        //we don't care if it is not alcohol
        if (booze is not datum_reagent_consumable_ethanol)
            return null;

        if (favorite_alcohol != null && istype(booze, favorite_alcohol))
            quirk_holder.clear_mood_event("wrong_alcohol");
        else
            Waiting.NoSleep(quirk_holder.add_mood_event("wrong_alcohol", typeof(datum_mood_event_wrong_brandy)));
        return null;
    }
}
