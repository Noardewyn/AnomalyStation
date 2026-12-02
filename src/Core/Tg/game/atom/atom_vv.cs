// Translated from tgstation (snapshot 1d99bd7f): code/game/atom/atom_vv.dm (vv_edit_var :214 is not translated here)
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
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
            Dm.Deferred("code/game/atom/atom_vv.dm:128", "VV_HK_MODIFY_TRANSFORM: matrix.Shear is not ported");

        if (Dm.truthy(href_list[VV_HK_SPIN_ANIMATION]))
        {
            object num_spins = await tgui_alert(usr, "Do you want infinite spins?", "Spin Animation", Dm.list("Yes", "No"));
            if (Dm.eq(num_spins, "No"))
                num_spins = await tgui_input_number(usr, "How many spins?", "Spin Animation");
            else
                num_spins = -1;
            if (!Dm.truthy(num_spins))
                return dot;
            object spins_per_sec = await tgui_input_number(usr, "How many spins per second?", "Spin Animation");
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
            Dm.Deferred("code/game/atom/atom_vv.dm:179", "VV_HK_AUTO_RENAME: vv_auto_rename (the datum-level rename hook) is not ported");

        if (Dm.truthy(href_list[VV_HK_EDIT_FILTERS]))
            Dm.Deferred("code/game/atom/atom_vv.dm:186", "VV_HK_EDIT_FILTERS: the filter editor window comes with the admin tools' later slices");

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
        // The rename link and the rotate links are dropped with the header's HTML; the text is the name and the direction.
        dotList.Add(Dm.text("[]", this));
        dotList.Add(Dm.text("[]", Dm.truthy(dir2text(dir)) ? dir2text(dir) : dir));
        return dot;
    }
}
