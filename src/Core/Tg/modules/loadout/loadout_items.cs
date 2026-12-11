// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/loadout_items.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the global lists of the loadout's categories and items, and the loadout item datum. The var block is generated
// (D111) but for the category, a datum (the converter would type it a typepath).

public partial class datum_controller_global_vars
{
    /// Global list of ALL loadout datums instantiated.
    /// Loadout datums are created by loadout categories.
    // tg: code/modules/loadout/loadout_items.dm:3  GLOBAL_LIST_EMPTY(all_loadout_datums)
    public DmList all_loadout_datums;

    // tg: code/modules/loadout/loadout_items.dm:3  (GLOBAL_MANAGED(all_loadout_datums, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalall_loadout_datums()
    {
        all_loadout_datums = Dm.list();
        Dm.append(ref gvars_datum_init_order, "all_loadout_datums");
    }

    /// Global list of all loadout categories
    /// Doesn't really NEED to be a global but we need to init this early for preferences,
    /// as the categories instantiate all the loadout datums
    // tg: code/modules/loadout/loadout_items.dm:8  GLOBAL_LIST_INIT(all_loadout_categories, init_loadout_categories())
    public DmList all_loadout_categories;

    // tg: code/modules/loadout/loadout_items.dm:8  (GLOBAL_MANAGED(all_loadout_categories, init_loadout_categories()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalall_loadout_categories()
    {
        all_loadout_categories = init_loadout_categories();
        Dm.append(ref gvars_datum_init_order, "all_loadout_categories");
    }
}

public static partial class GlobalProcs
{
    /// Inits the global list of loadout category singletons
    /// Also inits loadout item singletons
    // tg: code/modules/loadout/loadout_items.dm:12
    public static DmList init_loadout_categories()
    {
        DmList loadout_categories = Dm.list();
        foreach (Type category_type in Dm.each<Type>(subtypesof(typeof(datum_loadout_category))))
            loadout_categories.Add(Dm.@new(category_type));

        sortTim(loadout_categories, "/proc/" + nameof(cmp_loadout_categories));
        return loadout_categories;
    }

    // tg: code/modules/loadout/loadout_items.dm:20
    public static object cmp_loadout_categories(object A = null, object B = null)
    {
        // A::tab_order: the categories' own initial values
        object a_order = Dm.initial(((datum)A).type, (datum_loadout_category p) => p.tab_order);
        object b_order = Dm.initial(((datum)B).type, (datum_loadout_category p) => p.tab_order);
        if (Dm.eq(a_order, b_order))
            return cmp_text_asc(Dm.initial(((datum)A).type, (datum_loadout_category p) => p.category_name), Dm.initial(((datum)B).type, (datum_loadout_category p) => p.category_name));
        return cmp_numeric_asc(a_order, b_order);
    }
}

/**
 * # Loadout item datum
 *
 * Singleton that holds all the information about each loadout items, and how to equip them.
 */
// tg: code/modules/loadout/loadout_items.dm:34
public partial class datum_loadout_item : datum
{
    /// The category of the loadout item. Set automatically in New
    // tg: code/modules/loadout/loadout_items.dm:36
    public datum_loadout_category category;

    // tg: code/modules/loadout/loadout_items.dm:34
    public datum_loadout_item()
    {
        abstract_type = typeof(datum_loadout_item);
    }

    // tg: code/modules/loadout/loadout_items.dm:64
    [DmParams("category")]
    public override async DmTask New(params object[] __extra)
    {
        category = Dm.arg(__extra, 0) as datum_loadout_category;

        if (!Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_BLOCK_GREYSCALING)) && Dm.truthy(is_greyscale_item()))
            loadout_flags = Dm.bitor(loadout_flags, LOADOUT_FLAG_GREYSCALING_ALLOWED);

        if (Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_JOB_GREYSCALING)))
        {
            DmList default_colors = SSgreyscale?.ParseColorString(Dm.initial(item_path, (atom p) => p.greyscale_colors)) as DmList;
            DmList final_palette = LAZYLISTDUPLICATE(job_greyscale_palettes);
            float colors_count = Dm.length(default_colors);
            if (colors_count == 1)
                LAZYOR(ref final_palette, default_one_color_job_palette());
            else if (colors_count >= 2)
                stack_trace(Dm.text("[] color job palettes are not implemented yet, please do so.", colors_count), "code/modules/loadout/loadout_items.dm", 76);
            job_greyscale_palettes = final_palette;
        }

        if (name == null)
            name = Dm.initial(item_path, (atom p) => p.name);

        if (ui_icon == null && ui_icon_state == null)
        {
            object icon_preview = Dm.initial(item_path, (obj p) => p.icon_preview);
            ui_icon = Dm.truthy(icon_preview) ? icon_preview : Dm.initial(item_path, (atom p) => p.icon);
            object icon_state_preview = Dm.initial(item_path, (obj p) => p.icon_state_preview);
            ui_icon_state = Dm.truthy(icon_state_preview) ? icon_state_preview : Dm.initial(item_path, (atom p) => p.icon_state);
        }
        await DmTask.CompletedTask;
    }

    // tg: code/modules/loadout/loadout_items.dm:85
    public override object Destroy(float? force = null)
    {
        if (!Dm.truthy(force))
        {
            stack_trace(Dm.text("QDEL called on loadout item []. This shouldn't ever happen. (Use FORCE if necessary.)", type), "code/modules/loadout/loadout_items.dm", 87);
            return QDEL_HINT_LETMELIVE;
        }

        GLOB.all_loadout_datums.Remove(item_path);
        return base.Destroy(force);
    }

    /// Checks if the item is capable of being recolored / is a GAGS item.
    // tg: code/modules/loadout/loadout_items.dm:94
    public virtual object is_greyscale_item()
    {
        if (!Dm.truthy(Dm.bitand(Dm.initial(item_path, (atom p) => p.flags_1), IS_PLAYER_COLORABLE_1)))
            return FALSE;
        if (!Dm.truthy(Dm.initial(item_path, (atom p) => p.greyscale_config)) || !Dm.truthy(Dm.initial(item_path, (atom p) => p.greyscale_colors)))
            return FALSE;
        return TRUE;
    }

    /**
     * Takes in an action from a loadout manager and applies it
     *
     * Useful for subtypes of loadout items with unique actions
     *
     * Return TRUE to force an update to the UI / character preview
     */
    // tg: code/modules/loadout/loadout_items.dm:108
    public virtual async DmTask<object> handle_loadout_action(datum_preference_middleware_loadout manager = null, mob user = null, object action = null, DmList @params = null)
    {
        if (Dm.eq(action, "select_color"))
        {
            if (Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_GREYSCALING_ALLOWED)) && !Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_JOB_GREYSCALING)))
                return await set_item_color(manager, user);
        }
        else if (Dm.eq(action, "set_name"))
        {
            if (Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_ALLOW_NAMING)))
                return await set_name(manager, user);
        }
        else if (Dm.eq(action, "set_skin"))
        {
            if (reskin_datum != null)
                return set_skin(manager, user, @params);
        }

        return TRUE;
    }

    /// Opens up the GAGS editing menu.
    // tg: code/modules/loadout/loadout_items.dm:126
    public virtual async DmTask<object> set_item_color(datum_preference_middleware_loadout manager = null, mob user = null)
    {
        if (manager.menu != null)
            return FALSE;

        DmList loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList;
        DmList allowed_configs = Dm.list();
        if (Dm.truthy(Dm.initial(item_path, (atom p) => p.greyscale_config)))
            allowed_configs.Add(Dm.text("[]", Dm.initial(item_path, (atom p) => p.greyscale_config)));
        if (Dm.truthy(Dm.initial(item_path, (obj_item p) => p.greyscale_config_worn)))
            allowed_configs.Add(Dm.text("[]", Dm.initial(item_path, (obj_item p) => p.greyscale_config_worn)));
        if (Dm.truthy(Dm.initial(item_path, (obj_item p) => p.greyscale_config_inhand_left)))
            allowed_configs.Add(Dm.text("[]", Dm.initial(item_path, (obj_item p) => p.greyscale_config_inhand_left)));
        if (Dm.truthy(Dm.initial(item_path, (obj_item p) => p.greyscale_config_inhand_right)))
            allowed_configs.Add(Dm.text("[]", Dm.initial(item_path, (obj_item p) => p.greyscale_config_inhand_right)));

        object saved_colors = (loadout?[item_path] as DmList)?[INFO_GREYSCALE];
        var menu = await Dm.new_async<datum_greyscale_modify_menu>(
            manager,
            user,
            allowed_configs,
            Dm.@new<datum_callback>(this, nameof(set_slot_greyscale), manager),
            Dm.initial(item_path, (atom p) => p.icon_state),
            Dm.initial(item_path, (atom p) => p.greyscale_config),
            Dm.truthy(saved_colors) ? saved_colors : Dm.initial(item_path, (atom p) => p.greyscale_colors));

        manager.register_greyscale_menu(menu);
        await menu.ui_interact(user);
        return TRUE;
    }

    /// Callback for GAGS menu to set this item's color.
    // tg: code/modules/loadout/loadout_items.dm:152
    public virtual object set_slot_greyscale(datum_preference_middleware_loadout manager = null, datum_greyscale_modify_menu open_menu = null)
    {
        if (open_menu == null)
            throw Dm.CRASH("set_slot_greyscale called without a greyscale menu!", "code/modules/loadout/loadout_items.dm", 154);

        DmList loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList;
        if (!Dm.truthy(loadout?[item_path]))
            return FALSE;

        DmList colors = open_menu.split_colors;
        if (colors == null)
            return FALSE;

        ((DmList)loadout[item_path])[INFO_GREYSCALE] = colors.Join("");
        manager.preferences.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)], loadout);
        return TRUE; // update UI
    }

    /// Sets the name of the item.
    // tg: code/modules/loadout/loadout_items.dm:168
    public virtual async DmTask<object> set_name(datum_preference_middleware_loadout manager = null, mob user = null)
    {
        DmList loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList;
        object input_name = await tgui_input_text(
            user: user,
            message: Dm.text("What name do you want to give the []? Leave blank to clear.", name),
            title: Dm.text("[] name", name),
            @default: (loadout?[item_path] as DmList)?[INFO_NAMED], // plop in existing name (if any)
            max_length: MAX_NAME_LEN);
        if (QDELETED(this) || QDELETED(user) || QDELETED(manager) || QDELETED(manager.preferences))
            return FALSE;

        loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList; // Make sure no shenanigans happened
        if (!Dm.truthy(loadout?[item_path]))
            return FALSE;

        if (Dm.truthy(input_name))
            ((DmList)loadout[item_path])[INFO_NAMED] = input_name;
        else if (Dm.eq(input_name, ""))
            ((DmList)loadout[item_path]).Remove(INFO_NAMED);

        manager.preferences.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)], loadout);
        return FALSE; // no update needed
    }

    /// Used for reskinning an item to an alt skin.
    // tg: code/modules/loadout/loadout_items.dm:191
    public virtual object set_skin(datum_preference_middleware_loadout manager = null, mob user = null, DmList @params = null)
    {
        object reskin_to = @params?["skin"]; // sanity checking isn't necessary because it's all checked when equipped anyways
        DmList loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList;
        if (!Dm.truthy(loadout?[item_path]))
            return FALSE;

        ((DmList)loadout[item_path])[INFO_RESKIN] = reskin_to;
        manager.preferences.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)], loadout);
        return TRUE; // always update UI
    }

    /// When passed an outfit, attempts to select a job-appropriate color from job_greyscale_palettes
    // tg: code/modules/loadout/loadout_items.dm:202
    public virtual object get_job_color(datum_outfit base_outfit = null)
    {
        if (base_outfit is not datum_outfit_job job_outfit)
            return job_greyscale_palettes[typeof(datum_job)]; // default color

        Type jobtype = job_outfit.jobtype;
        if (Dm.truthy(job_greyscale_palettes[jobtype]))
            return job_greyscale_palettes[jobtype];

        datum_job job = SSjob.get_job_type(jobtype) as datum_job;
        if (job.department_for_prefs != null && Dm.truthy(job_greyscale_palettes[job.department_for_prefs]))
            return job_greyscale_palettes[job.department_for_prefs];

        foreach (object job_dept in Dm.each(job.departments_list))
        {
            if (Dm.truthy(job_greyscale_palettes[job_dept]))
                return job_greyscale_palettes[job_dept];
        }

        return job_greyscale_palettes[typeof(datum_job)]; // default color
    }

    /**
     * Place our [item_path] into the passed [outfit].
     *
     * By default, just adds the item into the outfit's backpack contents, if non-visual.
     *
     * Arguments:
     * * outfit - The outfit we're equipping our items into.
     * * equipper - If we're equipping out outfit onto a mob at the time, this is the mob it is equipped on. Can be null.
     * * visual - If TRUE, then our outfit is only for visual use (for example, a preview).
     */
    // tg: code/modules/loadout/loadout_items.dm:233
    public virtual void insert_path_into_outfit(datum_outfit outfit = null, mob_living_carbon_human equipper = null, float? visuals_only = null)
    {
        visuals_only ??= FALSE;
        if (!Dm.truthy(visuals_only))
            LAZYADD(ref outfit.backpack_contents, item_path);
    }

    /**
     * Called When the item is equipped on [equipper].
     *
     * At this point the item is in the mob's contents
     *
     * Arguments:
     * * preference_source - the datum/preferences our loadout item originated from - cannot be null
     * * item_details - the details of the item in the loadout preferences, such as greyscale, name, reskin, etc
     * * equipper - the mob we're equipping this item onto
     * * outfit - the rest of the outfit being equipped, may be null
     * * visuals_only - whether or not this is only concerned with visual things (not backpack, not renaming, etc)
     *
     * Return a bitflag of slot flags to update
     */
    // tg: code/modules/loadout/loadout_items.dm:251
    public virtual async DmTask<object> on_equip_item(obj_item equipped_item = null, DmList item_details = null, mob_living_carbon_human equipper = null, datum_outfit outfit = null, float? visuals_only = null)
    {
        visuals_only ??= FALSE;
        if (equipped_item == null)
            return NONE;

        if (!Dm.truthy(visuals_only))
            ADD_TRAIT(equipped_item, TRAIT_ITEM_OBJECTIVE_BLOCKED, "Loadout");

        object update_flag = NONE;

        if (Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_GREYSCALING_ALLOWED)) && (Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_JOB_GREYSCALING)) || Dm.truthy(item_details?[INFO_GREYSCALE])))
        {
            object item_color = Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_JOB_GREYSCALING)) ? get_job_color(outfit) : item_details?[INFO_GREYSCALE];
            await equipped_item.set_greyscale(item_color);
            update_flag = Dm.bitor(update_flag, equipped_item.slot_flags);
        }

        if (Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_ALLOW_NAMING)) && Dm.truthy(item_details?[INFO_NAMED]) && !Dm.truthy(visuals_only))
        {
            equipped_item.name = Dm.str(trim(item_details[INFO_NAMED], MAX_NAME_LEN + 1)); // PREVENT_CHARACTER_TRIM_LOSS (__DEFINES/text.dm:65)
            ADD_TRAIT(equipped_item, TRAIT_WAS_RENAMED, "Loadout");
        }

        if (reskin_datum != null && Dm.truthy(item_details?[INFO_RESKIN]))
        {
            object skin_chosen = item_details[INFO_RESKIN];
            DmList atom_skins = get_atom_skins();
            foreach (Type skin_path in Dm.each<Type>(valid_subtypesof(reskin_datum)))
            {
                if (!Dm.eq(Dm.initial(skin_path, (datum_atom_skin p) => p.preview_name), skin_chosen))
                    continue;
                if (!Dm.eq(Dm.initial(skin_path, (datum_atom_skin p) => p.preview_name), skin_chosen))
                    continue;
                var skin_instance = atom_skins[skin_path] as datum_atom_skin;
                skin_instance.apply(equipped_item);
                if (equipped_item is obj_item_clothing_accessory)
                {
                    // Snowflake handing for accessories, because we need to update the thing it's attached to instead
                    if (isclothing(equipped_item.loc))
                    {
                        var attached_to = (obj_item_clothing)equipped_item.loc;
                        update_flag = Dm.bitor(update_flag, attached_to.slot_flags);
                    }
                }
                else
                    update_flag = Dm.bitor(update_flag, equipped_item.slot_flags);
                break;
            }
        }

        return update_flag;
    }

    /**
     * Returns a formatted list of data for this loadout item.
     */
    // tg: code/modules/loadout/loadout_items.dm:291
    public virtual DmList to_ui_data()
    {
        DmList formatted_item = Dm.list();
        DmList information = Dm.list();
        DmList fetched_info = get_item_information();
        foreach (object icon_name in Dm.each(fetched_info))
        {
            information.Add(Dm.list(Dm.list(
                Dm.kv("icon", icon_name),
                Dm.kv("tooltip", fetched_info[icon_name]))));
        }

        formatted_item["name"] = name;
        formatted_item["group"] = Dm.truthy(group) ? group : category.category_name;
        formatted_item["path"] = item_path;
        formatted_item["information"] = information;
        formatted_item["buttons"] = get_ui_buttons();
        formatted_item["reskins"] = get_reskin_options();
        formatted_item["icon"] = ui_icon;
        formatted_item["icon_state"] = ui_icon_state;
        return formatted_item;
    }

    /**
     * Checks if this item is disabled and cannot be selected or granted
     */
    // tg: code/modules/loadout/loadout_items.dm:317
    public virtual object is_disabled()
    {
        return Dm.truthy(required_holiday) && !Dm.truthy(check_holidays(required_holiday)) ? TRUE : FALSE;
    }

    /**
     * Checks if this item is disabled or unequippable for the given item details.
     */
    // tg: code/modules/loadout/loadout_items.dm:323
    public virtual object is_equippable(mob_living_carbon_human equipper = null, DmList item_details = null)
    {
        return Dm.truthy(is_disabled()) ? FALSE : TRUE;
    }

    /**
     * Returns a list of information to display about this item in the loadout UI.
     * Icon -> tooltip displayed when its hovered over
     */
    // tg: code/modules/loadout/loadout_items.dm:330
    public virtual DmList get_item_information()
    {
        // Mothblocks is hellbent on recolorable and reskinnable being only tooltips for items for visual clarity, so ask her before changing these
        DmList displayed_text = Dm.list();
        if (Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_GREYSCALING_ALLOWED)) && !Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_JOB_GREYSCALING)))
            displayed_text[FA_ICON_PALETTE] = "Recolorable";

        if (reskin_datum != null)
            displayed_text[FA_ICON_SWATCHBOOK] = "Reskinnable";

        if (Dm.truthy(required_holiday))
            displayed_text[FA_ICON_CALENDAR_CHECK] = Dm.text("Only available: []", required_holiday);

        return displayed_text;
    }

    /**
     * Returns a list of buttons that are shown in the loadout UI for customizing this item.
     *
     * Buttons contain
     * - 'L'abel: The text displayed beside the button
     * - act_key: The key that is sent to the loadout manager when the button is clicked,
     * for use in handle_loadout_action
     * - button_icon: The FontAwesome icon to display on the button
     * - active_key: In the loadout UI, this key is checked  in the user's loadout list for this item
     * to determine if the button is 'active' (green) or not (blue).
     * - active_text: Optional, if provided, the button appears to be a checkbox and this text is shown when 'active'
     * - inactive_text: Optional, if provided, the button appears to be a checkbox and this text is shown when not 'active'
     */
    // tg: code/modules/loadout/loadout_items.dm:360
    public virtual DmList get_ui_buttons()
    {
        DmList button_list = Dm.list();

        if (Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_GREYSCALING_ALLOWED)) && !Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_JOB_GREYSCALING)))
        {
            UNTYPED_LIST_ADD(ref button_list, Dm.list(
                Dm.kv("label", "Recolor"),
                Dm.kv("act_key", "select_color"),
                Dm.kv("button_icon", FA_ICON_PALETTE),
                Dm.kv("active_key", INFO_GREYSCALE)));
        }

        if (Dm.truthy(Dm.bitand(loadout_flags, LOADOUT_FLAG_ALLOW_NAMING)))
        {
            UNTYPED_LIST_ADD(ref button_list, Dm.list(
                Dm.kv("label", "Rename"),
                Dm.kv("act_key", "set_name"),
                Dm.kv("button_icon", FA_ICON_PEN),
                Dm.kv("active_key", INFO_NAMED)));
        }

        return button_list;
    }

    /**
     * Returns a list of options this item can be reskinned into.
     */
    // tg: code/modules/loadout/loadout_items.dm:386
    public virtual DmList get_reskin_options()
    {
        if (reskin_datum == null)
            return null;

        DmList reskins = Dm.list();
        DmList atom_skins = get_atom_skins();
        object reskin_choices;
        if (Dm.truthy(Dm.initial(reskin_datum, (datum_atom_skin p) => p.allow_all_subtypes_in_loadout)))
            reskin_choices = valid_subtypesof(reskin_datum);
        else
            reskin_choices = valid_direct_subtypesof(reskin_datum);

        foreach (Type skin_path in Dm.each<Type>(reskin_choices))
        {
            var atom_skin = atom_skins[skin_path] as datum_atom_skin;
            object new_name = Dm.initial(skin_path, (datum_atom_skin p) => p.new_name);
            object preview_icon_state = atom_skin?.get_preview_icon_state();
            UNTYPED_LIST_ADD(ref reskins, Dm.list(
                Dm.kv("name", Dm.truthy(new_name) ? new_name : Dm.initial(skin_path, (datum_atom_skin p) => p.preview_name)),
                Dm.kv("tooltip", Dm.initial(skin_path, (datum_atom_skin p) => p.preview_name)),
                Dm.kv("skin_icon", Dm.initial(skin_path, (datum_atom_skin p) => p.new_icon)),
                Dm.kv("skin_icon_state", Dm.truthy(preview_icon_state) ? preview_icon_state : Dm.initial(skin_path, (datum_atom_skin p) => p.new_icon))));
        }

        return reskins;
    }

    /// Default job gags colors for one color gags items
    // tg: code/modules/loadout/loadout_items.dm:412
    public virtual DmList default_one_color_job_palette()
    {
        return Dm.list(
            Dm.kv(typeof(datum_job_assistant), COLOR_JOB_ASSISTANT),
            Dm.kv(typeof(datum_job_bitrunner), COLOR_JOB_DEFAULT),
            Dm.kv(typeof(datum_job_botanist), COLOR_JOB_BOTANIST),
            Dm.kv(typeof(datum_job_chemist), COLOR_JOB_CHEMIST),
            Dm.kv(typeof(datum_job_chief_engineer), COLOR_JOB_CE),
            Dm.kv(typeof(datum_job_chief_medical_officer), COLOR_JOB_CMO),
            Dm.kv(typeof(datum_job_clown), COLOR_JOB_CLOWN),
            Dm.kv(typeof(datum_job_cook), COLOR_JOB_CHEF),
            Dm.kv(typeof(datum_job_coroner), COLOR_JOB_DEFAULT),
            Dm.kv(typeof(datum_job_curator), COLOR_DRIED_TAN),
            Dm.kv(typeof(datum_job_detective), COLOR_DRIED_TAN),
            Dm.kv(typeof(datum_job_geneticist), COLOR_BLUE_GRAY),
            Dm.kv(typeof(datum_job_janitor), COLOR_JOB_JANITOR),
            Dm.kv(typeof(datum_job_lawyer), COLOR_JOB_LAWYER),
            Dm.kv(typeof(datum_job_prisoner), COLOR_PRISONER_ORANGE),
            Dm.kv(typeof(datum_job_psychologist), COLOR_DRIED_TAN),
            Dm.kv(typeof(datum_job_roboticist), COLOR_JOB_DEFAULT),
            Dm.kv(typeof(datum_job_shaft_miner), COLOR_DARK_BROWN),
            Dm.kv(typeof(datum_job_department_command), COLOR_JOB_COMMAND_GENERIC),
            Dm.kv(typeof(datum_job_department_engineering), COLOR_JOB_ENGI_GENERIC),
            Dm.kv(typeof(datum_job_department_medical), COLOR_JOB_MED_GENERIC),
            Dm.kv(typeof(datum_job_department_security), COLOR_JOB_SEC_GENERIC),
            Dm.kv(typeof(datum_job_department_science), COLOR_JOB_SCI_GENERIC),
            Dm.kv(typeof(datum_job_department_cargo), COLOR_JOB_CARGO_GENERIC),
            Dm.kv(typeof(datum_job), COLOR_JOB_DEFAULT)); // default for any job not listed above
    }
}

public static partial class GlobalProcs
{
    // tg: code/__DEFINES/preferences.dm:186  #define COLOR_JOB_ASSISTANT /obj/item/clothing/under/color/grey::greyscale_colors (a type's initial value)
    public static object COLOR_JOB_ASSISTANT => Dm.initial(typeof(obj_item_clothing_under_color_grey), (atom p) => p.greyscale_colors);

    // tg: code/__DEFINES/preferences.dm:196  #define COLOR_JOB_JANITOR /obj/item/clothing/gloves/color/purple::greyscale_colors (a type's initial value)
    public static object COLOR_JOB_JANITOR => Dm.initial(typeof(obj_item_clothing_gloves_color_purple), (atom p) => p.greyscale_colors);
}
