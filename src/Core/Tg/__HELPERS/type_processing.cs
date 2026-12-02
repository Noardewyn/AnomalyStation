// Translated from tgstation (snapshot 1d99bd7f): code/__HELPERS/type_processing.dm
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
    /// Longer paths should come after shorter ones
    // tg: code/__HELPERS/type_processing.dm:2  GLOBAL_LIST_INIT(fancy_type_replacements, list(...))
    public DmList fancy_type_replacements;

    // tg: code/__HELPERS/type_processing.dm:2  (GLOBAL_MANAGED(fancy_type_replacements, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalfancy_type_replacements()
    {
        fancy_type_replacements = Dm.list(
            Dm.kv(typeof(datum), "DATUM"),
            Dm.kv(typeof(area), "AREA"),
            Dm.kv(typeof(atom_movable), "MOVABLE"),
            Dm.kv(typeof(obj), "OBJ"),
            Dm.kv(typeof(turf), "TURF"),
            Dm.kv(typeof(turf_closed), "CLOSED"),
            Dm.kv(typeof(turf_open), "OPEN"),
            Dm.kv(typeof(mob), "MOB"),
            Dm.kv(typeof(mob_living), "LIVING"),
            Dm.kv(typeof(mob_living_carbon), "CARBON"),
            Dm.kv(typeof(mob_living_carbon_human), "HUMANOID"),
            Dm.kv(typeof(mob_living_simple_animal), "SIMPLE"),
            Dm.kv(typeof(mob_living_basic), "BASIC"),
            Dm.kv(typeof(mob_living_silicon), "SILICON"),
            Dm.kv(typeof(mob_living_silicon_robot), "CYBORG"),
            Dm.kv(typeof(obj_item), "ITEM"),
            Dm.kv(typeof(obj_item_mecha_parts_mecha_equipment), "MECHA_EQUIP"),
            Dm.kv(typeof(obj_item_mecha_parts_mecha_equipment_weapon), "MECHA_WEAPON"),
            Dm.kv(typeof(obj_item_organ), "ORGAN"),
            Dm.kv(typeof(obj_item_mod_control), "MODSUIT"),
            Dm.kv(typeof(obj_item_mod_module), "MODSUIT_MOD"),
            Dm.kv(typeof(obj_item_ammo_box), "AMMOBOX"),
            Dm.kv(typeof(obj_item_ammo_box_magazine), "AMMOBOX_MAGAZINE"),
            Dm.kv(typeof(obj_item_ammo_box_speedloader), "AMMOBOX_SPEEDLOADER"),
            Dm.kv(typeof(obj_item_gun), "GUN"),
            Dm.kv(typeof(obj_item_gun_magic), "GUN_MAGIC"),
            Dm.kv(typeof(obj_item_gun_energy), "GUN_ENERGY"),
            Dm.kv(typeof(obj_item_gun_energy_laser), "GUN_LASER"),
            Dm.kv(typeof(obj_item_gun_ballistic), "GUN_BALLISTIC"),
            Dm.kv(typeof(obj_item_gun_ballistic_automatic), "GUN_AUTOMATIC"),
            Dm.kv(typeof(obj_item_gun_ballistic_revolver), "GUN_REVOLVER"),
            Dm.kv(typeof(obj_item_gun_ballistic_rifle), "GUN_RIFLE"),
            Dm.kv(typeof(obj_item_gun_ballistic_shotgun), "GUN_SHOTGUN"),
            Dm.kv(typeof(obj_item_stack_sheet), "SHEET"),
            Dm.kv(typeof(obj_item_stack_sheet_mineral), "MINERAL_SHEET"),
            Dm.kv(typeof(obj_item_stack_ore), "ORE"),
            Dm.kv(typeof(obj_item_ai_module), "AI_MODULE"),
            Dm.kv(typeof(obj_item_ai_module_law), "AI_LAW_MODULE"),
            Dm.kv(typeof(obj_item_circuitboard), "CIRCUITBOARD"),
            Dm.kv(typeof(obj_item_circuitboard_machine), "MACHINE_BOARD"),
            Dm.kv(typeof(obj_item_circuitboard_computer), "COMPUTER_BOARD"),
            Dm.kv(typeof(obj_item_reagent_containers), "REAGENT_CONTAINERS"),
            Dm.kv(typeof(obj_item_reagent_containers_applicator_pill), "PILL"),
            Dm.kv(typeof(obj_item_reagent_containers_applicator_patch), "MEDPATCH"),
            Dm.kv(typeof(obj_item_reagent_containers_hypospray_medipen), "MEDIPEN"),
            Dm.kv(typeof(obj_item_reagent_containers_cup_glass), "DRINK"),
            Dm.kv(typeof(obj_item_food), "FOOD"),
            Dm.kv(typeof(obj_item_bodypart), "BODYPART"),
            Dm.kv(typeof(obj_effect_decal_cleanable), "CLEANABLE"),
            Dm.kv(typeof(obj_item_radio_headset), "HEADSET"),
            Dm.kv(typeof(obj_item_clothing), "CLOTHING"),
            Dm.kv(typeof(obj_item_clothing_accessory), "ACCESSORY"),
            Dm.kv(typeof(obj_item_clothing_mask_gas), "GASMASK"),
            Dm.kv(typeof(obj_item_clothing_mask), "MASK"),
            Dm.kv(typeof(obj_item_clothing_gloves), "GLOVES"),
            Dm.kv(typeof(obj_item_clothing_shoes), "SHOES"),
            Dm.kv(typeof(obj_item_clothing_under_plasmaman), "PLASMAMAN_SUIT"),
            Dm.kv(typeof(obj_item_clothing_under), "JUMPSUIT"),
            Dm.kv(typeof(obj_item_clothing_suit_armor), "ARMOR"),
            Dm.kv(typeof(obj_item_clothing_suit), "SUIT"),
            Dm.kv(typeof(obj_item_clothing_head_helmet), "HELMET"),
            Dm.kv(typeof(obj_item_clothing_head), "HEAD"),
            Dm.kv(typeof(obj_item_clothing_neck), "NECK"),
            Dm.kv(typeof(obj_item_storage_backpack), "BACKPACK"),
            Dm.kv(typeof(obj_item_storage_belt), "BELT"),
            Dm.kv(typeof(obj_item_storage_pill_bottle), "PILL_BOTTLE"),
            Dm.kv(typeof(obj_item_book_manual), "MANUAL"),
            Dm.kv(typeof(obj_structure), "STRUCTURE"),
            Dm.kv(typeof(obj_structure_closet), "CLOSET"),
            Dm.kv(typeof(obj_structure_closet_crate), "CRATE"),
            Dm.kv(typeof(obj_structure_closet_crate_secure), "LOCKED_CRATE"),
            Dm.kv(typeof(obj_structure_closet_secure_closet), "LOCKED_CLOSET"),
            Dm.kv(typeof(obj_machinery), "MACHINERY"),
            Dm.kv(typeof(obj_machinery_atmospherics), "ATMOS_MECH"),
            Dm.kv(typeof(obj_machinery_portable_atmospherics), "PORT_ATMOS"),
            Dm.kv(typeof(obj_machinery_door), "DOOR"),
            Dm.kv(typeof(obj_machinery_door_airlock), "AIRLOCK"),
            Dm.kv(typeof(obj_machinery_rnd_production), "RND_FABRICATOR"),
            Dm.kv(typeof(obj_machinery_computer), "COMPUTER"),
            Dm.kv(typeof(obj_machinery_computer_camera_advanced_shuttle_docker), "DOCKING_COMPUTER"),
            Dm.kv(typeof(obj_machinery_vending), "VENDING"),
            Dm.kv(typeof(obj_machinery_vending_wardrobe), "JOBDROBE"),
            Dm.kv(typeof(obj_effect), "EFFECT"),
            Dm.kv(typeof(obj_projectile), "PROJECTILE"));
        Dm.append(ref gvars_datum_init_order, "fancy_type_replacements");
    }
}

public sealed partial class TgState
{
    // tg: code/__HELPERS/type_processing.dm:96  make_types_fancy's var/static/list/types_to_replacement
    internal DmList make_types_fancy__types_to_replacement;
    // tg: code/__HELPERS/type_processing.dm:97  make_types_fancy's var/static/list/replacement_to_text
    internal DmList make_types_fancy__replacement_to_text;
    // tg: code/__HELPERS/type_processing.dm:121  get_fancy_list_of_atom_types's var/static/list/pre_generated_list
    internal DmList get_fancy_list_of_atom_types__pre_generated_list;
    // tg: code/__HELPERS/type_processing.dm:128  get_fancy_list_of_datum_types's var/static/list/pre_generated_list
    internal DmList get_fancy_list_of_datum_types__pre_generated_list;
}

public static partial class GlobalProcs
{
    private static ref DmList make_types_fancy__types_to_replacement => ref TgState.Current.make_types_fancy__types_to_replacement;
    private static ref DmList make_types_fancy__replacement_to_text => ref TgState.Current.make_types_fancy__replacement_to_text;
    private static ref DmList get_fancy_list_of_atom_types__pre_generated_list => ref TgState.Current.get_fancy_list_of_atom_types__pre_generated_list;
    private static ref DmList get_fancy_list_of_datum_types__pre_generated_list => ref TgState.Current.get_fancy_list_of_datum_types__pre_generated_list;

    // tg: code/__HELPERS/type_processing.dm:93
    public static object make_types_fancy(object types = null)
    {
        if (ispath(types))
            types = Dm.list(types);
        if (!Dm.truthy(make_types_fancy__types_to_replacement))
        {
            // ignore_root_path so we can draw the root normally
            DmList fancy_type_cache = GLOB.fancy_type_replacements;
            DmList local_replacements_1 = zebra_typecacheof(fancy_type_cache, ignore_root_path: TRUE) as DmList;
            DmList local_texts_1 = Dm.list();
            foreach (object key in Dm.each(fancy_type_cache))
                local_texts_1[fancy_type_cache[key]] = Dm.text("[]", key);
            make_types_fancy__types_to_replacement = local_replacements_1;
            make_types_fancy__replacement_to_text = local_texts_1;
        }

        DmList dot = Dm.list();
        DmList local_replacements = make_types_fancy__types_to_replacement;
        DmList local_texts = make_types_fancy__replacement_to_text;
        foreach (object type in Dm.each(types))
        {
            object replace_with = local_replacements[type];
            if (!Dm.truthy(replace_with))
            {
                dot[Dm.text("[]", type)] = type;
                continue;
            }
            object cut_out = local_texts[replace_with];
            // + 1 to account for /
            dot[Dm.add(replace_with, copytext(Dm.text("[]", type), length(cut_out) + 1))] = type;
        }
        return dot;
    }

    // tg: code/__HELPERS/type_processing.dm:120
    public static object get_fancy_list_of_atom_types()
    {
        if (!Dm.truthy(get_fancy_list_of_atom_types__pre_generated_list)) //init
            get_fancy_list_of_atom_types__pre_generated_list = make_types_fancy(typesof(typeof(atom))) as DmList;
        return get_fancy_list_of_atom_types__pre_generated_list;
    }

    // tg: code/__HELPERS/type_processing.dm:127
    public static object get_fancy_list_of_datum_types()
    {
        if (!Dm.truthy(get_fancy_list_of_datum_types__pre_generated_list)) //init
            get_fancy_list_of_datum_types__pre_generated_list = make_types_fancy(sort_list(Dm.sub(typesof(typeof(datum)), typesof(typeof(atom))) as DmList)) as DmList;
        return get_fancy_list_of_datum_types__pre_generated_list;
    }

    // tg: code/__HELPERS/type_processing.dm:134
    public static object filter_fancy_list(DmList L = null, object filter = null)
    {
        DmList matches = Dm.list();
        float end_len = -1;
        DmList endcheck = splittext(filter, "!");
        if (length(endcheck) > 1)
        {
            filter = endcheck[1];
            end_len = length_char(filter);
        }
        bool endtype = Dm.eq(copytext(filter, length(filter), length(filter) + 1), "*");
        if (endtype)
            filter = splittext(filter, "*")[1];

        foreach (object key in Dm.each(L))
        {
            object value = L[key];
            if (Dm.truthy(findtext(Dm.text("[]", key), filter, -end_len)))
            {
                if (endtype)
                {
                    DmList split_filter = splittext(Dm.text("[]", key), filter);
                    if (!Dm.truthy(findtext(split_filter[length(split_filter)], "/")))
                    {
                        if (Dm.truthy(value))
                            matches[key] = value;
                        else
                            Dm.append(matches, key);
                        continue;
                    }
                }
                else
                {
                    if (Dm.truthy(value))
                        matches[key] = value;
                    else
                        Dm.append(matches, key);
                    continue;
                }
            }

            if (Dm.truthy(value) && Dm.truthy(findtext(Dm.text("[]", value), filter, -end_len)))
            {
                if (endtype)
                {
                    DmList split_filter = splittext(Dm.text("[]", value), filter);
                    if (Dm.truthy(findtext(split_filter[length(split_filter)], "/")))
                        continue;
                }
                matches[key] = value;
            }
        }

        return matches;
    }

    // tg: code/__HELPERS/type_processing.dm:172
    public static object return_typenames(object type = null)
    {
        return splittext(Dm.text("[]", type), "/");
    }
}
