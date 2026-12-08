// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/mapping.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Every verb of the file but two. Dirty Varedits exists only in tg's TESTING build (#ifdef TESTING), as the Check Missing Sprites verb,
// so the port has none. Generate job landmarks icons writes a .dmi into tg's source tree with BYOND's icon library: a mapper's tool of
// the DM project, which says so. BLACKBOX_LOG_ADMIN_VERB at the end of each verb below: the blackbox (not translated).
// DEVIATION(DV1044): Camera Range Display counts the cameras that see each turf (tg's loop keys its counts by the camera, a bug that
// writes the numbers on the cameras and leaves the turfs clean, so a second use never switches it off); the verbs that read a typed
// path, number or coordinate check them after the prompt and the admin's right again; the lists in the pages are bounded.

// tg: code/modules/admin/verbs/mapping.dm:2  ADMIN_VERB(camera_view, R_DEBUG, "Camera Range Display", ...)
public partial class datum_admin_verb_camera_view : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        bool on = false;
        foreach (turf T in Dm.each<turf>(world))
        {
            if (Dm.truthy(T.maptext))
                on = true;
            T.maptext = null;
        }

        if (!on)
        {
            DmList seen = Dm.list();
            foreach (obj_machinery_camera cam in Dm.each<obj_machinery_camera>(SScameras.cameras))
            {
                foreach (turf cam_turf in Dm.each<turf>(cam.can_see()))
                    seen[cam_turf] = Dm.num(seen[cam_turf]) + 1;
            }
            foreach (turf seen_turf in Dm.each<turf>(seen))
                seen_turf.maptext = MAPTEXT(Dm.text("[]", seen[seen_turf]));
        }
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:33  ADMIN_VERB(sec_camera_report, R_DEBUG, "Camera Report", ...)
public partial class datum_admin_verb_sec_camera_report : datum_admin_verb
{
    /// How many lines the report keeps: a station of overlapping cameras makes a line for each pair.
    private const int REPORT_LINES_MAX = 2000;

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList CL = Dm.list();

        foreach (obj_machinery_camera C in Dm.each<obj_machinery_camera>(SScameras.cameras))
            Dm.append(ref CL, C);

        DmList output = Dm.list();
        Dm.append(ref output, "<B>Camera Abnormalities Report</B><HR>\n<B>The following abnormalities have been detected. The ones in red need immediate attention: Some of those in black may be intentional.</B><BR><ul>");

        void Add(string line)
        {
            if (output.len < REPORT_LINES_MAX)
                Dm.append(ref output, line);
        }

        foreach (obj_machinery_camera C1 in Dm.each<obj_machinery_camera>(CL))
        {
            if (output.len >= REPORT_LINES_MAX)
                break;
            foreach (obj_machinery_camera C2 in Dm.each<obj_machinery_camera>(CL))
            {
                if (C1 == C2)
                    continue;
                if (output.len >= REPORT_LINES_MAX)
                    break;
                if (Dm.eq(C1.c_tag, C2.c_tag))
                    Add(Dm.text("<li><font color='red'>c_tag match for cameras at [] and [] - c_tag is []</font></li>", ADMIN_VERBOSEJMP(C1), ADMIN_VERBOSEJMP(C2), C1.c_tag));
                if (Dm.eq(C1.loc, C2.loc) && Dm.eq(C1.dir, C2.dir) && Dm.eq(C1.pixel_x, C2.pixel_x) && Dm.eq(C1.pixel_y, C2.pixel_y))
                    Add(Dm.text("<li><font color='red'>FULLY overlapping cameras at [] Networks: [] and []</font></li>", ADMIN_VERBOSEJMP(C1), json_encode(C1.network), json_encode(C2.network)));
                if (Dm.eq(C1.loc, C2.loc))
                    Add(Dm.text("<li>Overlapping cameras at [] Networks: [] and []</li>", ADMIN_VERBOSEJMP(C1), json_encode(C1.network), json_encode(C2.network)));
            }
            var T = get_step(C1, C1.dir) as turf;
            if (T == null || !Dm.truthy(T.density))
            {
                if (T == null || Dm.locate<obj_structure_grille>(T.contents) == null)
                {
                    bool window_check = false;
                    if (T != null)
                    {
                        foreach (obj_structure_window W in Dm.each<obj_structure_window>(T.contents))
                        {
                            if (Dm.eq(W.dir, REVERSE_DIR(Dm.num(C1.dir))) || Dm.@in(W.dir, Dm.list(NORTHEAST, SOUTHEAST, NORTHWEST, SOUTHWEST)))
                            {
                                window_check = true;
                                break;
                            }
                        }
                    }
                    if (!window_check)
                        Add(Dm.text("<li><font color='red'>Camera not connected to wall at [] Network: []</font></li>", ADMIN_VERBOSEJMP(C1), json_encode(C1.network)));
                }
            }
        }

        Dm.append(ref output, "</ul>");
        ClientSeam.Browse(user, output.Join(""), "window=airreport;size=1000x500");
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:67  ADMIN_VERB(intercom_view, R_DEBUG, "Intercom Range Display", ...)
public partial class datum_admin_verb_intercom_view : datum_admin_verb
{
    /// The display's state: tg keeps it in a static of the verb, the port in the verb's singleton, which each world makes.
    private bool intercom_range_display_status;

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        intercom_range_display_status = !intercom_range_display_status;

        foreach (obj_effect_abstract_marker_intercom marker in Dm.each<obj_effect_abstract_marker_intercom>(GLOB.all_abstract_markers).ToList())
            qdel(marker);

        if (intercom_range_display_status)
        {
            foreach (object frequency in Dm.each(GLOB.all_radios))
            {
                foreach (obj_item_radio_intercom intercom in Dm.each<obj_item_radio_intercom>(GLOB.all_radios[frequency]))
                {
                    foreach (turf turf in Dm.each<turf>(view(7, intercom.loc)))
                        await Dm.new_async<obj_effect_abstract_marker_intercom>(turf);
                }
            }
        }
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:82  ADMIN_VERB(show_map_reports, R_DEBUG, "Show Map Reports", ...)
public partial class datum_admin_verb_show_map_reports : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        string dat = "<b>List of all map reports:</b><br>";

        foreach (datum_map_report report in Dm.each<datum_map_report>(GLOB.map_reports))
            dat += Dm.text("[] ([]) - <a href='byond://?src=[];[];show=1'>View</a><br>", report.tag, report.original_path, REF(report), HrefToken());

        ClientSeam.Browse(user, dat, "window=map_reports");
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:93  ADMIN_VERB(cmd_show_at_list, R_DEBUG, "Show roundstart AT list", ...)
public partial class datum_admin_verb_cmd_show_at_list : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        string dat = "<b>Coordinate list of Active Turfs at Roundstart</b>\n\t\t<br>Real-time Active Turfs list you can see in Air Subsystem at active_turfs var<br>";

        foreach (turf T in Dm.each<turf>(GLOB.active_turfs_startlist))
        {
            dat += Dm.text("[]\n", ADMIN_VERBOSEJMP(T));
            dat += "<br>";
        }

        ClientSeam.Browse(user, dat, "window=at_list");
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:107  ADMIN_VERB(cmd_show_at_markers, R_DEBUG, "Show roundstart AT markers", ...)
public partial class datum_admin_verb_cmd_show_at_markers : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        float count = 0;
        foreach (obj_effect_abstract_marker_at AT in Dm.each<obj_effect_abstract_marker_at>(GLOB.all_abstract_markers).ToList())
        {
            qdel(AT);
            count++;
        }

        if (Dm.truthy(count))
            to_chat(user, Dm.text("[] AT markers removed.", count), confidential: TRUE);
        else
        {
            foreach (turf t in Dm.each<turf>(GLOB.active_turfs_startlist))
            {
                await Dm.new_async<obj_effect_abstract_marker_at>(t);
                count++;
            }
            to_chat(user, Dm.text("[] AT markers placed.", count), confidential: TRUE);
        }
    }
}

// tg: code/modules/admin/verbs/mapping.dm:125  ADMIN_VERB(enable_mapping_verbs, R_DEBUG, "Enable Mapping Verbs", ...)
public partial class datum_admin_verb_enable_mapping_verbs : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await SSadmin_verbs.update_visibility_flag(user, ADMIN_VERB_VISIBLITY_FLAG_MAPPING_DEBUG, TRUE);
    }
}

// tg: code/modules/admin/verbs/mapping.dm:130  ADMIN_VERB(disable_mapping_verbs, R_DEBUG, "Disable Mapping Verbs", ...)
public partial class datum_admin_verb_disable_mapping_verbs : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await SSadmin_verbs.update_visibility_flag(user, ADMIN_VERB_VISIBLITY_FLAG_MAPPING_DEBUG, FALSE);
    }
}

// tg: code/modules/admin/verbs/mapping.dm:134  ADMIN_VERB(count_objects_on_z_level, R_DEBUG, "Count Objects On Z-Level", ...)
public partial class datum_admin_verb_count_objects_on_z_level : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // DEVIATION(DV217): input(...) as text|null is tgui's text prompt
        object level = await tgui_input_text(user, "Which z-level?", "Level?");
        if (!Dm.truthy(level))
            return;
        float? num_level = Dm.text2num(level);
        if (!Dm.truthy(num_level))
            return;

        object type_text = await tgui_input_text(user, "Which type path?", "Path?");
        if (!Dm.truthy(type_text))
            return;
        Type type_path = Dm.text2path(Dm.str(type_text));
        if (type_path == null || !AdminVerbGuard.still_allowed(user, R_DEBUG))
            return;

        float count = 0;

        foreach (atom A in Dm.each<atom>(world))
        {
            if (type_path.IsInstanceOfType(A))
            {
                atom B = A;
                while (!(B.loc is turf))
                {
                    if (B.loc != null)
                        B = B.loc as atom;
                    else
                        break;
                }
                if (B != null)
                {
                    if (Dm.eq(B.z, num_level))
                        count++;
                }
            }
        }

        to_chat(world, Dm.text("There are [] objects of type [] on z-level []", count, type_path, num_level), confidential: TRUE);
    }
}

// tg: code/modules/admin/verbs/mapping.dm:170  ADMIN_VERB(count_objects_all, R_DEBUG, "Count Objects All", ...)
public partial class datum_admin_verb_count_objects_all : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object type_text = await tgui_input_text(user, "Which type path?", "");
        if (!Dm.truthy(type_text))
            return;
        Type type_path = Dm.text2path(Dm.str(type_text));
        if (type_path == null || !AdminVerbGuard.still_allowed(user, R_DEBUG))
            return;

        float count = 0;

        foreach (atom A in Dm.each<atom>(world))
        {
            if (type_path.IsInstanceOfType(A))
                count++;
        }

        to_chat(world, Dm.text("There are [] objects of type [] in the game world", count, type_path), confidential: TRUE);
    }
}

// tg: code/modules/admin/verbs/mapping.dm:190  ADMIN_VERB(disable_communication, R_DEBUG, "Disable all communication verbs", ...)
public partial class datum_admin_verb_disable_communication : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        GLOB.say_disabled = Dm.truthy(GLOB.say_disabled) ? FALSE : TRUE;
        if (Dm.truthy(GLOB.say_disabled))
            message_admins(Dm.text("[] used 'Disable all communication verbs', killing all communication methods.", key_name_admin(user)));
        else
            message_admins(Dm.text("[] used 'Disable all communication verbs', restoring all communication methods.", key_name_admin(user)));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:198  ADMIN_VERB(create_mapping_job_icons, R_DEBUG, "Generate job landmarks icons", ...)
public partial class datum_admin_verb_create_mapping_job_icons : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // the verb builds icons/mob/landmarks.dmi with BYOND's icon library (icon(), get_flat_human_icon, fcopy) for the mappers of the DM project
        Dm.Deferred("code/modules/admin/verbs/mapping.dm:198", "create_mapping_job_icons: writes icons/mob/landmarks.dmi with BYOND's icon library and fcopy (the port's landmarks are drawn from their own icons)");
        to_chat(user, span_warning("Generate job landmarks icons builds a .dmi of the DM project with BYOND's icon library; the port has no such file to make."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:225  ADMIN_VERB(debug_z_levels, R_DEBUG, "Debug Z-Levels", ...)
public partial class datum_admin_verb_debug_z_levels : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        to_chat(user, boxed_message(gather_z_level_information(append_grid: true)), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

public static partial class GlobalProcs
{
    /// Returns all necessary z-level information. Argument `append_grid` allows the user to see a table showing all of the z-level linkages, which is only visible and useful in-game.
    // tg: code/modules/admin/verbs/mapping.dm:229
    public static string gather_z_level_information(bool append_grid = false)
    {
        DmList messages = Dm.list();

        DmList z_list = SSmapping.z_list ?? Dm.list(); // a world that has no map selection has no levels managed
        Dm.append(ref messages, Dm.text("<b>World</b>: [] x [] x []\n", Dm.world.maxx, Dm.world.maxy, Dm.world.maxz));

        DmList linked_levels = Dm.list();
        float min_x = float.PositiveInfinity;
        float min_y = float.PositiveInfinity;
        float max_x = float.NegativeInfinity;
        float max_y = float.NegativeInfinity;

        for (float z = 1, z__end = max(Dm.world.maxz, z_list.len); z <= z__end; z++)
        {
            if (z > z_list.len)
            {
                Dm.append(ref messages, Dm.text("<b>[]</b>: Unmanaged (out of bounds)", z));
                continue;
            }
            var level = z_list[z] as datum_space_level;
            if (level == null)
            {
                Dm.append(ref messages, Dm.text("<b>[]</b>: Unmanaged (null)", z));
                continue;
            }
            string linkage;
            if (level.linkage == null) // UNAFFECTED
                linkage = "no linkage";
            else if (level.linkage == SELFLOOPING)
                linkage = "self-looping";
            else if (level.linkage == CROSSLINKED)
            {
                linkage = Dm.text("linked at ([], [])", level.xi, level.yi);
                Dm.append(ref linked_levels, level);
                min_x = MathF.Min(min_x, Dm.num(level.xi));
                min_y = MathF.Min(min_y, Dm.num(level.yi));
                max_x = MathF.Max(max_x, Dm.num(level.xi));
                max_y = MathF.Max(max_y, Dm.num(level.yi));
            }
            else
                linkage = Dm.text("unknown linkage '[]'", level.linkage);

            Dm.append(ref messages, Dm.text("<b>[]</b>: [], [], traits: []", z, level.name, linkage, json_encode(level.traits)));
            if (level.z_value != z)
                Dm.append(ref messages, Dm.text("-- z_value is [], should be []", level.z_value, z));
            if (Dm.eq(level.name, Dm.initial(typeof(datum_space_level), (datum_space_level l) => l.name)))
                Dm.append(ref messages, "-- name not set");
            if (z > Dm.world.maxz)
                Dm.append(ref messages, "-- exceeds max z");
        }

        // tg builds the grid as a list sized by the linked levels' bounds; a world with none has no grid to size
        if (append_grid && linked_levels.len > 0)
        {
            var grid = new Dictionary<(float, float), float>();
            foreach (datum_space_level linked_level in Dm.each<datum_space_level>(linked_levels))
                grid[(Dm.num(linked_level.xi), Dm.num(linked_level.yi))] = linked_level.z_value;

            Dm.append(ref messages, "<br><table border='1'>");
            for (float y = max_y; y >= min_y; y--)
            {
                DmList part = Dm.list();
                for (float x = min_x; x <= max_x; x++)
                    Dm.append(ref part, grid.TryGetValue((x, y), out float value) ? Dm.text("[]", value) : "");
                Dm.append(ref messages, Dm.text("<tr><td>[]</td></tr>", part.Join("</td><td>")));
            }
            Dm.append(ref messages, "</table>");
        }

        return messages.Join("\n");
    }
}

// tg: code/modules/admin/verbs/mapping.dm:292  ADMIN_VERB(station_food_debug, R_DEBUG, "Count Station Food", ...)
public partial class datum_admin_verb_station_food_debug : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList foodcount = Dm.list();
        foreach (obj_item_food fuck_me in Dm.each<obj_item_food>(world))
        {
            var location = get_turf(fuck_me) as turf;
            if (location == null || !Dm.truthy(SSmapping.level_trait(location.z, ZTRAIT_STATION)))
                continue;
            LAZYADDASSOC(ref foodcount, fuck_me.type, 1);
        }

        string table_header = "<tr><th>Name</th> <th>Type</th> <th>Amount</th>";
        DmList table_contents = Dm.list();
        foreach (Type type in Dm.each<Type>(foodcount))
        {
            object foodname = Dm.initial(type, (atom a) => a.name);
            object count = foodcount[type];
            Dm.append(ref table_contents, Dm.text("<tr><td>[]</td> <td>[]</td> <td>[]</td></tr>", foodname, type, count));
        }

        string page_style = "<style>table, th, td {border: 1px solid black;border-collapse: collapse;}</style>";
        string page_contents = Dm.text("[]<table style=\"width:100%\">[][]</table>", page_style, table_header, jointext(table_contents, ""));
        var popup = Dm.@new<datum_browser>(user.mob, "fooddebug", "Station Food Count", 600, 400);
        popup.set_content(page_contents);
        popup.open();
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:315  ADMIN_VERB(station_stack_debug, R_DEBUG, "Count Station Stacks", ...)
public partial class datum_admin_verb_station_stack_debug : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList stackcount = Dm.list();
        foreach (obj_item_stack fuck_me in Dm.each<obj_item_stack>(world))
        {
            var location = get_turf(fuck_me) as turf;
            if (location == null || !Dm.truthy(SSmapping.level_trait(location.z, ZTRAIT_STATION)))
                continue;
            LAZYADDASSOC(ref stackcount, fuck_me.type, fuck_me.amount);
        }

        string table_header = "<tr><th>Name</th> <th>Type</th> <th>Amount</th>";
        DmList table_contents = Dm.list();
        foreach (Type type in Dm.each<Type>(stackcount))
        {
            object stackname = Dm.initial(type, (atom a) => a.name);
            object count = stackcount[type];
            Dm.append(ref table_contents, Dm.text("<tr><td>[]</td> <td>[]</td> <td>[]</td></tr>", stackname, type, count));
        }

        string page_style = "<style>table, th, td {border: 1px solid black;border-collapse: collapse;}</style>";
        string page_contents = Dm.text("[]<table style=\"width:100%\">[][]</table>", page_style, table_header, jointext(table_contents, ""));
        var popup = Dm.@new<datum_browser>(user.mob, "stackdebug", "Station Stack Count", 600, 400);
        popup.set_content(page_contents);
        popup.open();
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:338  ADMIN_VERB(check_for_obstructed_atmospherics, R_DEBUG, "Check For Obstructed Atmospherics", ...)
public partial class datum_admin_verb_check_for_obstructed_atmospherics : datum_admin_verb
{
    /// How many obstructions the page lists.
    private const int OBSTRUCTIONS_MAX = 2000;

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        message_admins(span_adminnotice(Dm.text("[] is checking for obstructed atmospherics through the debug command.", key_name_admin(user))));

        DmList results = Dm.list();

        Dm.append(ref results, "<h2><b>Anything that is considered to aesthetically obstruct an atmospherics machine (vent, scrubber, port) is listed below.</b> Please re-arrange to accommodate for this.</h2><br>");

        // Ignore out stuff we see in normal and standard mapping that we don't care about (false alarms). Typically stuff that goes directionally off turfs or other undertile objects that we don't want to care about.
        DmList ignore_list = Dm.list(
            typeof(obj_effect),
            typeof(obj_item_shard), // it's benign enough to where we don't need to error, yet common enough to filter. fuck.
            typeof(obj_machinery_airalarm),
            typeof(obj_machinery_atmospherics_components_unary), //don't wanna flag on the vent or scrubber itself.
            typeof(obj_machinery_atmospherics_pipe),
            typeof(obj_machinery_button),
            typeof(obj_machinery_camera),
            typeof(obj_machinery_door_buttons),
            typeof(obj_machinery_door_window), // i kind of wish we didn't have to do it but we have some particularly compact areas that we need to be wary of
            typeof(obj_machinery_duct),
            typeof(obj_machinery_firealarm),
            typeof(obj_machinery_flasher),
            typeof(obj_machinery_light_switch),
            typeof(obj_machinery_light),
            typeof(obj_machinery_navbeacon),
            typeof(obj_machinery_newscaster),
            typeof(obj_machinery_portable_atmospherics),
            typeof(obj_machinery_power_apc),
            typeof(obj_machinery_power_terminal),
            typeof(obj_machinery_sparker),
            typeof(obj_machinery_status_display),
            typeof(obj_machinery_turretid),
            typeof(obj_structure_cable),
            typeof(obj_structure_disposalpipe),
            typeof(obj_structure_extinguisher_cabinet),
            typeof(obj_structure_lattice),
            typeof(obj_structure_sign),
            typeof(obj_structure_urinal), // the reason why this one gets to live and not the shower/sink is because it's pretty firmly on a wall.
            typeof(obj_structure_window_reinforced));

        foreach (turf iterated_turf in Dm.each<turf>(world))
        {
            var device = Dm.locate<obj_machinery_atmospherics_components_unary>(iterated_turf.contents);
            if (device == null)
                continue;
            var obstruction = Dm.locate<obj>(iterated_turf.contents);
            if (!Dm.truthy(is_type_in_list(obstruction, ignore_list)))
            {
                if (results.len > OBSTRUCTIONS_MAX)
                    break;
                Dm.append(ref results, Dm.text("There is an obstruction on top of an atmospherics machine at: [].<br>", ADMIN_VERBOSEJMP(iterated_turf)));
            }
        }

        if (results.len == 1) // only the header is in the list, we're good
            to_chat(user, "No obstructions detected.", confidential: TRUE);
        else
        {
            var popup = Dm.@new<datum_browser>(user.mob, "atmospherics_obstructions", "Atmospherics Obstructions", 900, 750);
            popup.set_content(results.Join(""));
            popup.open();
        }
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/mapping.dm:389  ADMIN_VERB(modify_lights, R_DEBUG, "Toggle Light Debug", ...)
public partial class datum_admin_verb_modify_lights : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (Dm.truthy(GLOB.light_debug_enabled))
        {
            undebug_light_sources();
            return;
        }

        foreach (obj_machinery_light fix_up in Dm.each_cast<obj_machinery_light>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_light))).ToList())
        {
            // Only fix lights that started out fixed
            if (Dm.eq(Dm.initial(fix_up.GetType(), (obj_machinery_light l) => l.status), LIGHT_OK))
                await fix_up.fix();
            CHECK_TICK();
        }
        debug_light_sources();
    }
}

// tg: code/modules/admin/verbs/mapping.dm:402  ADMIN_VERB(visualize_lights, R_DEBUG, "Visualize Lighting Corners", ...)
public partial class datum_admin_verb_visualize_lights : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        display_corners();
        await DmTask.CompletedTask;
    }
}
