// Translated from tgstation (snapshot 1d99bd7f): code/_globalvars/lists/quirks.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

public partial class datum_controller_global_vars
{
    ///Types of glasses that can be selected at character selection with the Nearsighted quirk
    // tg: code/_globalvars/lists/quirks.dm:4  GLOBAL_LIST_INIT(nearsighted_glasses, list(...))
    public DmList nearsighted_glasses;

    // tg: code/_globalvars/lists/quirks.dm:4  (GLOBAL_MANAGED(nearsighted_glasses, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalnearsighted_glasses()
    {
        nearsighted_glasses = Dm.list(
            Dm.kv("Regular", typeof(obj_item_clothing_glasses_regular)),
            Dm.kv("Circle", typeof(obj_item_clothing_glasses_regular_circle)),
            Dm.kv("Hipster", typeof(obj_item_clothing_glasses_regular_hipster)),
            Dm.kv("Thin", typeof(obj_item_clothing_glasses_regular_thin)),
            Dm.kv("Jamjar", typeof(obj_item_clothing_glasses_regular_jamjar)),
            Dm.kv("Binoclard", typeof(obj_item_clothing_glasses_regular_kim)));
        Dm.append(ref gvars_datum_init_order, "nearsighted_glasses");
    }

    /// Options for the prosthetic limb quirk to choose from
    // tg: code/_globalvars/lists/quirks.dm:14  GLOBAL_LIST_INIT(prosthetic_limb_choice, list(...))
    public DmList prosthetic_limb_choice;

    // tg: code/_globalvars/lists/quirks.dm:14  (GLOBAL_MANAGED(prosthetic_limb_choice, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalprosthetic_limb_choice()
    {
        prosthetic_limb_choice = Dm.list(
            Dm.kv("Left Arm", typeof(obj_item_bodypart_arm_left_robot_surplus)),
            Dm.kv("Right Arm", typeof(obj_item_bodypart_arm_right_robot_surplus)),
            Dm.kv("Left Leg", typeof(obj_item_bodypart_leg_left_robot_surplus)),
            Dm.kv("Right Leg", typeof(obj_item_bodypart_leg_right_robot_surplus)));
        Dm.append(ref gvars_datum_init_order, "prosthetic_limb_choice");
    }

    /// Transhumanist quirk
    // tg: code/_globalvars/lists/quirks.dm:23  GLOBAL_LIST_INIT(part_choice_transhuman, list(...))
    public DmList part_choice_transhuman;

    // tg: code/_globalvars/lists/quirks.dm:23  (GLOBAL_MANAGED(part_choice_transhuman, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalpart_choice_transhuman()
    {
        part_choice_transhuman = Dm.list(
            Dm.kv("Left Arm", typeof(obj_item_bodypart_arm_left_robot)),
            Dm.kv("Right Arm", typeof(obj_item_bodypart_arm_right_robot)),
            Dm.kv("Left Leg", typeof(obj_item_bodypart_leg_left_robot)),
            Dm.kv("Right Leg", typeof(obj_item_bodypart_leg_right_robot)),
            Dm.kv("Robotic Voice Box", typeof(obj_item_organ_tongue_robot)),
            Dm.kv("Flashlights for Eyes", typeof(obj_item_organ_eyes_robotic_flashlight)));
        Dm.append(ref gvars_datum_init_order, "part_choice_transhuman");
    }

    ///Hemiplegic Quirk
    // tg: code/_globalvars/lists/quirks.dm:33  GLOBAL_LIST_INIT(side_choice_hemiplegic, list(...))
    public DmList side_choice_hemiplegic;

    // tg: code/_globalvars/lists/quirks.dm:33  (GLOBAL_MANAGED(side_choice_hemiplegic, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalside_choice_hemiplegic()
    {
        side_choice_hemiplegic = Dm.list(
            Dm.kv("Left Side", typeof(datum_brain_trauma_severe_paralysis_hemiplegic_left)),
            Dm.kv("Right Side", typeof(datum_brain_trauma_severe_paralysis_hemiplegic_right)));
        Dm.append(ref gvars_datum_init_order, "side_choice_hemiplegic");
    }

    ///Options for the Junkie quirk to choose from
    // tg: code/_globalvars/lists/quirks.dm:39  GLOBAL_LIST_INIT(possible_junkie_addictions, setup_junkie_addictions(list(...)))
    public DmList possible_junkie_addictions;

    // tg: code/_globalvars/lists/quirks.dm:39  (GLOBAL_MANAGED(possible_junkie_addictions, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalpossible_junkie_addictions()
    {
        possible_junkie_addictions = setup_junkie_addictions(Dm.list(
            typeof(datum_reagent_drug_blastoff),
            typeof(datum_reagent_drug_krokodil),
            typeof(datum_reagent_medicine_morphine),
            typeof(datum_reagent_drug_happiness),
            typeof(datum_reagent_drug_methamphetamine)));
        Dm.append(ref gvars_datum_init_order, "possible_junkie_addictions");
    }

    ///Options for the Smoker quirk to choose from
    // tg: code/_globalvars/lists/quirks.dm:48  GLOBAL_LIST_INIT(possible_smoker_addictions, setup_smoker_addictions(list(...)))
    public DmList possible_smoker_addictions;

    // tg: code/_globalvars/lists/quirks.dm:48  (GLOBAL_MANAGED(possible_smoker_addictions, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalpossible_smoker_addictions()
    {
        possible_smoker_addictions = setup_smoker_addictions(Dm.list(
            typeof(obj_item_storage_fancy_cigarettes),
            typeof(obj_item_storage_fancy_cigarettes_cigpack_midori),
            typeof(obj_item_storage_fancy_cigarettes_cigpack_uplift),
            typeof(obj_item_storage_fancy_cigarettes_cigpack_robust),
            typeof(obj_item_storage_fancy_cigarettes_cigpack_robustgold),
            typeof(obj_item_storage_fancy_cigarettes_cigpack_carp),
            typeof(obj_item_storage_fancy_cigarettes_cigars),
            typeof(obj_item_storage_fancy_cigarettes_cigars_cohiba),
            typeof(obj_item_storage_fancy_cigarettes_cigars_havana)));
        Dm.append(ref gvars_datum_init_order, "possible_smoker_addictions");
    }

    ///Options for the Alcoholic quirk to choose from
    // tg: code/_globalvars/lists/quirks.dm:61  GLOBAL_LIST_INIT(possible_alcoholic_addictions, list(...))
    public DmList possible_alcoholic_addictions;

    // tg: code/_globalvars/lists/quirks.dm:61  (GLOBAL_MANAGED(possible_alcoholic_addictions, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalpossible_alcoholic_addictions()
    {
        possible_alcoholic_addictions = Dm.list(
            Dm.kv("Beekhof Blauw Curaçao", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_curacao)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_curacao)))),
            Dm.kv("Buckin' Bronco's Applejack", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_applejack)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_applejack)))),
            Dm.kv("Voltaic Yellow Wine", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_wine_voltaic)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_wine_voltaic)))),
            Dm.kv("Caccavo Guaranteed Quality Tequila", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_tequila)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_tequila)))),
            Dm.kv("Captain Pete's Cuban Spiced Rum", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_rum)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_rum)))),
            Dm.kv("Chateau De Baton Premium Cognac", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_cognac)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_cognac)))),
            Dm.kv("Doublebeard's Bearded Special Wine", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_wine)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_wine)))),
            Dm.kv("Extra-strong Absinthe", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_absinthe)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_absinthe)))),
            Dm.kv("Goldeneye Vermouth", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_vermouth)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_vermouth)))),
            Dm.kv("Griffeater Gin", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_gin)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_gin)))),
            Dm.kv("Jian Hard Cider", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_hcider)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_hcider)))),
            Dm.kv("Luini Amaretto", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_amaretto)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_amaretto)))),
            Dm.kv("Magm-Ale", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_ale)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_ale)))),
            Dm.kv("Phillipes Well-aged Grappa", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_grappa)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_grappa)))),
            Dm.kv("Pride Of The Union Navy-Strength Rum", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_navy_rum)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_navy_rum)))),
            Dm.kv("Rabid Bear Malt Liquor", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_maltliquor)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_beer_maltliquor)))),
            Dm.kv("Robert Robust's Coffee Liqueur", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_kahlua)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_kahlua)))),
            Dm.kv("Ryo's Traditional Sake ", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_sake)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_sake)))),
            Dm.kv("Space Beer", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_beer)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_beer)))),
            Dm.kv("Tunguska Triple Distilled", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_vodka)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_vodka)))),
            Dm.kv("Uncle Git's Special Reserve", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_whiskey)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_whiskey)))),
            Dm.kv("Breezy Shoals Coconut Rum", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_coconut_rum)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_coconut_rum)))),
            Dm.kv("Moonlabor Yūyake", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_yuyake)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_yuyake)))),
            Dm.kv("Shu-Kouba Straight Shochu", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_shochu)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_shochu)))),
            Dm.kv("Camillo Aperitivo Rosso", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_aperitivo)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_aperitivo)))),
            Dm.kv("Dalmazia Originale Maraschino Liqueur", Dm.list(Dm.kv("bottlepath", typeof(obj_item_reagent_containers_cup_glass_bottle_maraschino)), Dm.kv("reagent", typeof(datum_reagent_consumable_ethanol_maraschino)))));
        Dm.append(ref gvars_datum_init_order, "possible_alcoholic_addictions");
    }

    ///Options for Prosthetic Organ
    // tg: code/_globalvars/lists/quirks.dm:91  GLOBAL_LIST_INIT(organ_choice, list(...))
    public DmList organ_choice;

    // tg: code/_globalvars/lists/quirks.dm:91  (GLOBAL_MANAGED(organ_choice, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalorgan_choice()
    {
        organ_choice = Dm.list(
            Dm.kv("Heart", ORGAN_SLOT_HEART),
            Dm.kv("Lungs", ORGAN_SLOT_LUNGS),
            Dm.kv("Liver", ORGAN_SLOT_LIVER),
            Dm.kv("Stomach", ORGAN_SLOT_STOMACH));
        Dm.append(ref gvars_datum_init_order, "organ_choice");
    }

    ///Paraplegic Quirk
    // tg: code/_globalvars/lists/quirks.dm:99  GLOBAL_LIST_INIT(paraplegic_choice, list(...))
    public DmList paraplegic_choice;

    // tg: code/_globalvars/lists/quirks.dm:99  (GLOBAL_MANAGED(paraplegic_choice, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalparaplegic_choice()
    {
        paraplegic_choice = Dm.list(
            Dm.kv("Default", FALSE),
            Dm.kv("Amputee", TRUE));
        Dm.append(ref gvars_datum_init_order, "paraplegic_choice");
    }

    ///Scarred Eye Quirk
    // tg: code/_globalvars/lists/quirks.dm:105  GLOBAL_LIST_INIT(scarred_eye_choice, list(...))
    public DmList scarred_eye_choice;

    // tg: code/_globalvars/lists/quirks.dm:105  (GLOBAL_MANAGED(scarred_eye_choice, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalscarred_eye_choice()
    {
        scarred_eye_choice = Dm.list(
            "Random",
            "Left Eye",
            "Right Eye",
            "Double");
        Dm.append(ref gvars_datum_init_order, "scarred_eye_choice");
    }

    /// chipped Quirk
    // tg: code/_globalvars/lists/quirks.dm:113  GLOBAL_LIST_INIT(quirk_chipped_choice, list(...))
    public DmList quirk_chipped_choice;

    // tg: code/_globalvars/lists/quirks.dm:113  (GLOBAL_MANAGED(quirk_chipped_choice, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalquirk_chipped_choice()
    {
        quirk_chipped_choice = Dm.list(
            Dm.kv("Basketsoft 3000", typeof(obj_item_skillchip_basketweaving)),
            Dm.kv("WINE", typeof(obj_item_skillchip_wine_taster)),
            Dm.kv("Hedge 3", typeof(obj_item_skillchip_bonsai)),
            Dm.kv("Skillchip adapter", typeof(obj_item_skillchip_useless_adapter)),
            Dm.kv("N16H7M4R3", typeof(obj_item_skillchip_light_remover)),
            Dm.kv("3NTR41LS", typeof(obj_item_skillchip_entrails_reader)),
            Dm.kv("GENUINE ID Appraisal Now!", typeof(obj_item_skillchip_appraiser)),
            Dm.kv("Le S48R4G3", typeof(obj_item_skillchip_sabrage)),
            Dm.kv("Integrated Intuitive Thinking and Judging", typeof(obj_item_skillchip_intj)),
            Dm.kv("\"Space Station 13: The Musical\"", typeof(obj_item_skillchip_musical)),
            Dm.kv("Mast-Angl-Er", typeof(obj_item_skillchip_master_angler)),
            Dm.kv("Kommand", typeof(obj_item_skillchip_big_pointer)));
        Dm.append(ref gvars_datum_init_order, "quirk_chipped_choice");
    }

    /// Spacer quirk
    // tg: code/_globalvars/lists/quirks.dm:129  GLOBAL_LIST_INIT(spacer_height_choices, list(...))
    public DmList spacer_height_choices;

    // tg: code/_globalvars/lists/quirks.dm:129  (GLOBAL_MANAGED(spacer_height_choices, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalspacer_height_choices()
    {
        spacer_height_choices = Dm.list(
            Dm.kv("Extra Tall", HUMAN_HEIGHT_TALLEST),
            Dm.kv("Tall", HUMAN_HEIGHT_TALLER));
        Dm.append(ref gvars_datum_init_order, "spacer_height_choices");
    }
}
