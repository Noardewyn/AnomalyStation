// Translated from tgstation (snapshot 1d99bd7f): code/game/atom/atom_vv.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class atom
{
    /**
     * Return the markup to for the dropdown list for the VV panel for this atom
     *
     * Override in subtypes to add custom VV handling in the VV panel
     */
    // tg: code/game/atom/atom_vv.dm:6
    // The hidden "Jump To" link (:10-13) is not part of the window's option pairs (the window has its own jump).
    public override object vv_get_dropdown()
    {
        object dot = base.vv_get_dropdown();
        var dotList = (DmList)dot;
        VV_DROPDOWN_OPTION(dotList, "", "--- /atom ---");
        VV_DROPDOWN_OPTION(dotList, VV_HK_MODIFY_TRANSFORM, "Modify Transform");
        VV_DROPDOWN_OPTION(dotList, VV_HK_DEBUG_APPEARANCE, "Debug Appearance");
        VV_DROPDOWN_OPTION(dotList, VV_HK_DOWNLOAD_SPRITE, "Download Sprite");
        VV_DROPDOWN_OPTION(dotList, VV_HK_SPIN_ANIMATION, "SpinAnimation");
        VV_DROPDOWN_OPTION(dotList, VV_HK_STOP_ALL_ANIMATIONS, "Stop All Animations");
        VV_DROPDOWN_OPTION(dotList, VV_HK_SHOW_HIDDENPRINTS, "Show Hiddenprint log");
        VV_DROPDOWN_OPTION(dotList, VV_HK_ADD_REAGENT, "Add Reagent");
        VV_DROPDOWN_OPTION(dotList, VV_HK_TRIGGER_EMP, "EMP Pulse");
        VV_DROPDOWN_OPTION(dotList, VV_HK_TRIGGER_EXPLOSION, "Explosion");
        VV_DROPDOWN_OPTION(dotList, VV_HK_EDIT_FILTERS, "Edit Filters");
        VV_DROPDOWN_OPTION(dotList, VV_HK_EDIT_COLOR_MATRIX, "Edit Color as Matrix");
        VV_DROPDOWN_OPTION(dotList, VV_HK_TEST_MATRIXES, "Test Matrices");
        VV_DROPDOWN_OPTION(dotList, VV_HK_ADD_AI, "Add AI controller");
        VV_DROPDOWN_OPTION(dotList, VV_HK_ARMOR_MOD, "Modify Armor");
        if (Dm.truthy(greyscale_colors))
            VV_DROPDOWN_OPTION(dotList, VV_HK_MODIFY_GREYSCALE, "Modify greyscale colors");
        // the port's way to the light debug mode's edit button (a vis_contents object has no click in the 3D client)
        if (HAS_TRAIT(this, TRAIT_LIGHTING_DEBUGGED))
            VV_DROPDOWN_OPTION(dotList, "edit_light_controller", "Light Controller");
        return dot;
    }

    // tg: code/game/atom/atom_vv.dm:30
    public override async DmTask<object> vv_do_topic(DmList href_list = null)
    {
        object dot = await base.vv_do_topic(href_list);

        if (!Dm.truthy(dot))
            return dot;

        if (Dm.truthy(href_list[VV_HK_ADD_REAGENT]))
        {
            if (reagents == null)
            {
                object amount = await tgui_input_number(usr, Dm.text("Specify the reagent size of []", this), "Set Reagent Size", 50);
                if (!Dm.truthy(amount))
                    return dot;
                create_reagents(amount);
            }

            if (reagents == null)
                return dot;

            object chosen_id = null;
            object method = await tgui_alert(usr, "Choose a method.", "Add Reagents", Dm.list("Search", "Choose from a list", "I'm feeling lucky"));
            if (Dm.eq(method, "Search"))
            {
                object valid_id = null;
                while (!Dm.truthy(valid_id))
                {
                    chosen_id = await tgui_input_text(usr, "Enter the ID of the reagent you want to add.", "Search reagents");
                    if (chosen_id == null) //Get me out of here!
                        break;
                    if (!ispath(text2path(Dm.str(chosen_id))))
                    {
                        chosen_id = await pick_closest_path(chosen_id, make_types_fancy(subtypesof(typeof(datum_reagent))) as DmList);
                        if (ispath(chosen_id))
                            valid_id = TRUE;
                    }
                    else
                        valid_id = TRUE;
                    if (!Dm.truthy(valid_id))
                        to_chat(usr, span_warning("A reagent with that ID doesn't exist!"));
                }
            }
            else if (Dm.eq(method, "Choose from a list"))
                chosen_id = await tgui_input_list(usr, "Choose a reagent to add.", "Choose a reagent.", sort_list(subtypesof(typeof(datum_reagent)), "/proc/" + nameof(cmp_typepaths_asc)) as DmList);
            else if (Dm.eq(method, "I'm feeling lucky"))
                chosen_id = pick(subtypesof(typeof(datum_reagent)));

            if (!Dm.truthy(chosen_id))
                return dot;
            datum_reagents holder = (datum_reagents)reagents;
            object amount2 = await tgui_input_number(usr, "Choose the amount to add.", "Choose the amount.", Dm.sub(holder.maximum_volume, holder.total_volume), holder.maximum_volume);
            if (!Dm.truthy(amount2))
                return dot;
            await holder.add_reagent(chosen_id, amount2);
            log_admin(Dm.text("[] has added [] units of [] to []", key_name(usr), amount2, chosen_id, this));
            message_admins(span_notice(Dm.text("[] has added [] units of [] to []", key_name(usr), amount2, chosen_id, this)));
        }

        if (Dm.truthy(href_list[VV_HK_TRIGGER_EXPLOSION]))
            Dm.Deferred("code/game/atom/atom_vv.dm:84", "VV_HK_TRIGGER_EXPLOSION: the admin_explosion verb's body comes with the admin verbs (SSadmin_verbs.dynamic_invoke_verb)");

        if (Dm.truthy(href_list[VV_HK_TRIGGER_EMP]))
            Dm.Deferred("code/game/atom/atom_vv.dm:87", "VV_HK_TRIGGER_EMP: the admin_emp verb's body comes with the admin verbs (SSadmin_verbs.dynamic_invoke_verb)");

        if (Dm.truthy(href_list[VV_HK_SHOW_HIDDENPRINTS]))
            Dm.Deferred("code/game/atom/atom_vv.dm:90", "VV_HK_SHOW_HIDDENPRINTS: client.cmd_show_hiddenprints (the hiddenprint log window) comes with the admin tools' later slices");

        if (Dm.truthy(href_list[VV_HK_ARMOR_MOD]))
            Dm.Deferred("code/game/atom/atom_vv.dm:95", "VV_HK_ARMOR_MOD: present_picker (the armor picker window) comes with the admin tools' later slices");

        if (Dm.truthy(href_list[VV_HK_ADD_AI]))
        {
            object result = await tgui_input_list(usr, "Choose the AI controller to apply to this atom WARNING: Not all AI works on all atoms.", "AI controller", sort_list(subtypesof(typeof(datum_ai_controller)), "/proc/" + nameof(cmp_typepaths_asc)) as DmList);
            if (Dm.truthy(result))
                ai_controller = Dm.@new((Type)result, this);
        }

        if (Dm.truthy(href_list[VV_HK_MODIFY_TRANSFORM]))
        {
            object result = await tgui_input_list(usr, "Choose the transformation to apply", "Transform Mod", Dm.list("Scale", "Translate", "Rotate", "Shear"));
            matrix M = matrix(transform); // DM's transform read is a copy
            if (!Dm.truthy(result))
                return dot;
            switch (result)
            {
                case "Scale":
                {
                    object x = await tgui_input_number(usr, "Choose x mod", "Transform Mod", null, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);
                    object y = await tgui_input_number(usr, "Choose y mod", "Transform Mod", null, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);
                    if (x == null || y == null)
                        return dot;
                    transform = M.Scale(Dm.num(x), Dm.num(y));
                    break;
                }
                case "Translate":
                {
                    object x = await tgui_input_number(usr, "Choose x mod (negative = left, positive = right)", "Transform Mod", null, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);
                    object y = await tgui_input_number(usr, "Choose y mod (negative = down, positive = up)", "Transform Mod", null, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);
                    if (x == null || y == null)
                        return dot;
                    transform = M.Translate(Dm.num(x), Dm.num(y));
                    break;
                }
                case "Shear":
                {
                    object x = await tgui_input_number(usr, "Choose x mod", "Transform Mod", null, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);
                    object y = await tgui_input_number(usr, "Choose y mod", "Transform Mod", null, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);
                    if (x == null || y == null)
                        return dot;
                    transform = M.Shear(x, y);
                    break;
                }
                case "Rotate":
                {
                    object angle = await tgui_input_number(usr, "Choose angle to rotate", "Transform Mod", null, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);
                    if (angle == null)
                        return dot;
                    transform = M.Turn(Dm.num(angle));
                    break;
                }
            }
            if (Dm.truthy(this._listen_lookup?[COMSIG_ATOM_VV_MODIFY_TRANSFORM])) // SEND_SIGNAL(src, COMSIG_ATOM_VV_MODIFY_TRANSFORM)
                this._SendSignal(COMSIG_ATOM_VV_MODIFY_TRANSFORM, Dm.list(this));
        }

        if (Dm.truthy(href_list[VV_HK_SPIN_ANIMATION]))
        {
            object num_spins = await tgui_alert(usr, "Do you want infinite spins?", "Spin Animation", Dm.list("Yes", "No"));
            if (Dm.eq(num_spins, "No"))
                num_spins = await tgui_input_number(usr, "How many spins?", "Spin Animation", null, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE); // BYOND input() as num: any number
            else
                num_spins = -1;
            if (!Dm.truthy(num_spins))
                return dot;
            object spins_per_sec = await tgui_input_number(usr, "How many spins per second?", "Spin Animation", null, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);
            if (!Dm.truthy(spins_per_sec))
                return dot;
            object direction = await tgui_alert(usr, "Which direction?", "Spin Animation", Dm.list("Clockwise", "Counter-clockwise"));
            if (Dm.eq(direction, "Clockwise"))
                direction = 1;
            else if (Dm.eq(direction, "Counter-clockwise"))
                direction = 0;
            else
                return dot;
            SpinAnimation(Dm.num(Dm.div(1 * SECONDS, spins_per_sec)), Dm.num(num_spins), Dm.num(direction));
        }

        if (Dm.truthy(href_list[VV_HK_STOP_ALL_ANIMATIONS]))
        {
            // Critical: Needs to be accessible in case of animation spam breaking shit
            // Do not TGUIfy
            object result = await tgui_alert(usr, "Are you sure?", "Stop Animating", Dm.list("Yes", "No"));
            if (Dm.eq(result, "Yes"))
                animate(this, Dm.named("transform", null), Dm.named("flags", ANIMATION_END_NOW)); // Literally just fucking stop animating entirely because admin said so
            return dot;
        }

        if (Dm.truthy(href_list[VV_HK_AUTO_RENAME]))
        {
            // DEVIATION(DV340): input(...) as null|text is tgui's text prompt
            object newname = await tgui_input_text(usr, "What do you want to rename this to?", "Automatic Rename", encode: FALSE);
            // Check the new name against the chat filter. If it triggers the IC chat filter, give an option to confirm.
            if (Dm.truthy(newname) && !(Dm.truthy(is_ic_filtered(newname)) || Dm.truthy(is_soft_ic_filtered(newname)) && !Dm.eq(await tgui_alert(usr, "Your selected name contains words restricted by IC chat filters. Confirm this new name?", "IC Chat Filter Conflict", Dm.list("Confirm", "Cancel")), "Confirm")))
                await vv_auto_rename(newname);
        }

        if (Dm.truthy(href_list[VV_HK_EDIT_FILTERS]))
            if (usr.client != null)
                await usr.client.open_filter_editor(this);

        if (Dm.truthy(href_list["edit_light_controller"]) && Dm.truthy(check_rights_for(usr.client, R_DEBUG)))
        {
            var edit = Dm.each(vis_contents).OfType<atom_movable_screen_light_button_edit>().FirstOrDefault();
            if (edit != null)
                await edit.ui_interact(usr);
        }

        if (Dm.truthy(href_list[VV_HK_EDIT_COLOR_MATRIX]))
            Dm.Deferred("code/game/atom/atom_vv.dm:189", "VV_HK_EDIT_COLOR_MATRIX: the color matrix editor window comes with the admin tools' later slices");

        if (Dm.truthy(href_list[VV_HK_TEST_MATRIXES]))
            Dm.Deferred("code/game/atom/atom_vv.dm:192", "VV_HK_TEST_MATRIXES: the matrix tester window comes with the admin tools' later slices");

        if (Dm.truthy(href_list[VV_HK_DOWNLOAD_SPRITE]))
            Dm.NotTranslated("code/game/atom/atom_vv.dm:195", "VV_HK_DOWNLOAD_SPRITE: BYOND's flat icons and ftp file transfer (rules 13)");

        return dot;
    }

    // tg: code/game/atom/atom_vv.dm:197
    public override object vv_get_header()
    {
        object dot = base.vv_get_header();
        var dotList = (DmList)dot;
        // DEVIATION(DV912): the header's links are datum_vv_panel.header_link parts (the client window's buttons)
        dotList.Add(datum_vv_panel.header_line(datum_vv_panel.header_link(this, "option", "key", VV_HK_AUTO_RENAME)));
        dotList.Add(datum_vv_panel.header_line(
            datum_vv_panel.header_link("<<", "rotate", "dir", "left"), " ",
            datum_vv_panel.header_link(Dm.truthy(dir2text(dir)) ? dir2text(dir) : dir, VV_HK_BASIC_EDIT, "var", "dir"), " ",
            datum_vv_panel.header_link(">>", "rotate", "dir", "right")));
        return dot;
    }
}

public partial class atom
{
    // tg: code/game/atom/atom_vv.dm:214
    // tg's switch lists light_angle and light_dir twice; DM takes the first match, so the second pair (:263, :269) never runs.
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        object dot = null;
        float old_light_flags = light_flags;
        // Disable frozen lights for now, so we can actually modify it
        light_flags = Dm.bitand(light_flags, ~LIGHT_FROZEN);
        bool complex = Dm.eq(light_system, COMPLEX_LIGHT);
        switch (var_name)
        {
            case "light_range":
                if (complex)
                    await set_light(l_range: var_value);
                else
                    set_light_range(var_value);
                dot = TRUE;
                break;
            case "light_power":
                if (complex)
                    await set_light(l_power: var_value);
                else
                    set_light_power(var_value);
                dot = TRUE;
                break;
            case "light_color":
                if (complex)
                    await set_light(l_color: var_value);
                else
                    set_light_color(var_value);
                dot = TRUE;
                break;
            case "light_angle":
                if (complex)
                {
                    await set_light(l_angle: var_value);
                    dot = TRUE;
                }
                break;
            case "light_dir":
                if (complex)
                {
                    await set_light(l_dir: var_value);
                    dot = TRUE;
                }
                break;
            case "light_height":
                if (complex)
                {
                    await set_light(l_height: var_value);
                    dot = TRUE;
                }
                break;
            case "light_on":
                if (complex)
                    await set_light(l_on: var_value);
                else
                    await set_light_on(var_value);
                dot = TRUE;
                break;
            case "light_flags":
                set_light_flags(var_value);
                // I'm sorry
                old_light_flags = Dm.num(var_value);
                dot = TRUE;
                break;
            case "light_render_source":
                set_light_render_source(var_value as atom);
                dot = TRUE;
                break;
            case "smoothing_junction":
                set_smoothed_icon_state(var_value);
                dot = TRUE;
                break;
            case "opacity":
                await set_opacity(var_value);
                dot = TRUE;
                break;
            case "base_pixel_x":
                set_base_pixel_x(var_value);
                dot = TRUE;
                break;
            case "base_pixel_y":
                set_base_pixel_y(var_value);
                dot = TRUE;
                break;
            case "material_flags":
                await toggle_material_flags(var_value);
                dot = TRUE;
                break;
            case "material_modifier":
                await change_material_modifier(var_value);
                dot = TRUE;
                break;
        }

        light_flags = old_light_flags;
        if (dot != null)
        {
            datum_flags = Dm.bitor(datum_flags, DF_VAR_EDITED);
            return dot;
        }

        if (!Dm.truthy(GLOB.debugging_enabled))
            flags_1 = Dm.num(Dm.bitor(flags_1, ADMIN_SPAWNED_1));

        dot = await base.vv_edit_var(var_name, var_value);

        switch (var_name)
        {
            case "color":
                await add_atom_colour(color, ADMIN_COLOUR_PRIORITY);
                update_appearance();
                break;
        }
        return dot;
    }

    // tg: code/game/atom/atom_vv.dm:315
    public virtual async DmTask vv_auto_rename(object newname)
    {
        name = Dm.str(newname);
        await DmTask.CompletedTask;
    }
}
