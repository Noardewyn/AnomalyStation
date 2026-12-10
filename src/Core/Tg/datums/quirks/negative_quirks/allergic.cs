// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/allergic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: GLOB.allergy_reagent_blacklist (the chemical allergy mutation, mutations/body.dm:815, subtracts it too) and the
// medicine allergy quirk; the quirk's var block is generated.

// tg: code/datums/quirks/negative_quirks/allergic.dm:2 (interleaved types, rules 1.9)
public partial class datum_controller_global_vars
{
    /// List of medicine reagents that we generally always want to be usable for a mob
    // tg: code/datums/quirks/negative_quirks/allergic.dm:2  GLOBAL_LIST_INIT(allergy_reagent_blacklist, typecacheof(list(...)))
    public DmList allergy_reagent_blacklist;

    // tg: code/datums/quirks/negative_quirks/allergic.dm:2  (GLOBAL_MANAGED(allergy_reagent_blacklist, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalallergy_reagent_blacklist()
    {
        allergy_reagent_blacklist = typecacheof(Dm.list(
            typeof(datum_reagent_medicine_adminordrazine),
            typeof(datum_reagent_medicine_albuterol),
            typeof(datum_reagent_medicine_changelingadrenaline),
            typeof(datum_reagent_medicine_changelinghaste),
            typeof(datum_reagent_medicine_coagulant_banana_peel),
            typeof(datum_reagent_medicine_coagulant_seraka_extract),
            typeof(datum_reagent_medicine_cordiolis_hepatico),
            typeof(datum_reagent_medicine_diphenhydramine),
            typeof(datum_reagent_medicine_epinephrine),
            typeof(datum_reagent_medicine_insulin),
            typeof(datum_reagent_medicine_muscle_stimulant),
            typeof(datum_reagent_medicine_oculine_flumpuline),
            typeof(datum_reagent_medicine_omnizine_godblood),
            typeof(datum_reagent_medicine_omnizine_protozine),
            typeof(datum_reagent_medicine_regen_jelly),
            typeof(datum_reagent_medicine_salglu_solution),
            typeof(datum_reagent_medicine_sansufentanyl),
            typeof(datum_reagent_medicine_strange_reagent),
            typeof(datum_reagent_medicine_synaphydramine),
            typeof(datum_reagent_medicine_synaptizine_synaptizinevirusfood),
            typeof(datum_reagent_medicine_syndicate_nanites))) as DmList;
        Dm.append(ref gvars_datum_init_order, "allergy_reagent_blacklist");
    }
}

// tg: code/datums/quirks/negative_quirks/allergic.dm:26
public partial class datum_quirk_item_quirk_allergic : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/allergic.dm:41
    public override DmTask add(client client_source = null)
    {
        var chem_list = Dm.sub(valid_subtypesof(typeof(datum_reagent_medicine)), GLOB.allergy_reagent_blacklist) as DmList;
        var allergy_chem_names = Dm.list();
        for (int i = 0; i <= 5; i++)
        {
            var chem_type = pick_n_take(chem_list);
            Dm.append(ref allergies, chem_type);
            Dm.append(ref allergy_chem_names, Dm.initial(chem_type, (datum_reagent r) => r.name));
        }

        allergy_string = jointext(allergy_chem_names, ", ");
        name = I18n.T("Extreme [] Allergies", allergy_string);
        medical_record_text = I18n.T("Patient's immune system responds violently to []", allergy_string);
        RegisterSignal(quirk_holder, COMSIG_MOB_REAGENT_TICK, nameof(block_metab));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/allergic.dm:55
    public override async DmTask add_unique(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        var dogtag = Dm.@new<obj_item_clothing_accessory_dogtag_allergy>(get_turf(human_holder), allergy_string);

        await give_item_to_holder(dogtag, Dm.list(LOCATION_BACKPACK, LOCATION_HANDS), flavour_text: I18n.T("Make sure medical staff can see this..."), notify_player: TRUE);
    }

    // tg: code/datums/quirks/negative_quirks/allergic.dm:61
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, COMSIG_MOB_REAGENT_TICK);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/allergic.dm:64
    public override async DmTask post_add()
    {
        quirk_holder.add_mob_memory(typeof(datum_memory_key_quirk_allergy), Dm.named("allergy_string", allergy_string));
        to_chat(quirk_holder, span_boldnotice(I18n.T("You are allergic to <i>[]</i> - make sure not to consume any of these!", allergy_string)));
        await DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/allergic.dm:68
    [SignalHandler]
    public virtual object block_metab(mob_living_carbon source = null, datum_reagent chem = null, object seconds_per_tick = null, object metabolization_ratio = null)
    {
        if (!Dm.truthy(is_type_in_list(chem, allergies)))
            return NONE;
        // Having epinephrine stops metabolization of an allergen, but doesn't remove it from the system
        if (Dm.truthy(((datum_reagents)source.reagents).has_reagent(typeof(datum_reagent_medicine_epinephrine))))
            return COMSIG_MOB_STOP_REAGENT_METABOLISM;
        // Otherwise the allergen causes a ton of damage though otherwise processes normally
        Waiting.NoSleep(source.apply_damage(3 * Dm.num(seconds_per_tick), TOX));
        Waiting.NoSleep(((datum_reagents)source.reagents).add_reagent(typeof(datum_reagent_toxin_histamine), 3 * Dm.num(seconds_per_tick)));
        if (SPT_PROB(10, seconds_per_tick))
        {
            Waiting.NoSleep(source.vomit(VOMIT_CATEGORY_DEFAULT));
            Waiting.NoSleep(source.adjust_organ_loss(pick(ORGAN_SLOT_BRAIN, ORGAN_SLOT_APPENDIX, ORGAN_SLOT_LUNGS, ORGAN_SLOT_HEART, ORGAN_SLOT_LIVER, ORGAN_SLOT_STOMACH), 10));
        }
        return NONE;
    }
}
