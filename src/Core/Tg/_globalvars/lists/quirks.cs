// Translated from tgstation (snapshot 1d99bd7f): code/_globalvars/lists/quirks.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the lists the neutral and positive quirks read (the transhumanist's parts, the chipped quirk's chips, the spacer's
// heights) and the prosthetic limb choices the transhumanist checks; the negative quirks' lists (the glasses, the hemiplegic's
// side, the addictions, the prosthetic organ, the paraplegic, the scarred eye) come with those quirks.

public partial class datum_controller_global_vars
{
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
