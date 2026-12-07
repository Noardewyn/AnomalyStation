// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/spawn_panel/spawn_panel.dm and assets.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATIONS: (1) tg's page fetches the JSON asset of every obj, turf and mob type (assets.dm) and searches it in the
// browser (CreateObject.tsx: a fuzzy search over the paths and names). Those are over 25000 types, more than a window's data may hold,
// so the search runs here (a type matches when each word of the query is in its path and, unless searching by type, its name) and the
// window gets the first matches. (2) selected_atom holds a typepath in tg (a var typed /atom); the generated var is typed as an atom
// instance, so the path is kept in selected_type, which also takes the type of an atom picked in Copy mode (tg stores the atom itself,
// which spawn_atom then refuses). (3) "select-new-DMI" is input() as null|icon, a file upload from the admin's computer; the icon file
// is typed as a path of the game's icons instead. (4) The click intercept's mouse pointers and winset of the map window are BYOND's
// client skin and are not translated.

public sealed partial class TgState
{
    // tg: code/modules/admin/spawn_panel/assets.dm:4  generate()'s atom table (the obj, turf and mob types with their icon data)
    internal List<datum_spawnpanel.AtomRow> spawnpanel__atoms;
}

// tg: code/modules/admin/spawn_panel/spawn_panel.dm:21
public partial class datum_spawnpanel : datum
{
    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:1-14  the file-local #defines (spawn_handling.dm repeats the where and offset ones)
    private const string WHERE_FLOOR_BELOW_MOB = "Current location";
    private const string WHERE_SUPPLY_BELOW_MOB = "Current location (droppod)";
    private const string WHERE_MOB_HAND = "In own mob's hand";
    private const string WHERE_MARKED_OBJECT = "At a marked object";
    private const string WHERE_IN_MARKED_OBJECT = "In the marked object";
    private const string WHERE_TARGETED_LOCATION = "Targeted location";
    private const string WHERE_TARGETED_LOCATION_POD = "Targeted location (droppod)";
    private const string WHERE_TARGETED_MOB_HAND = "In targeted mob's hand";
    private const string PRECISE_MODE_OFF = "Off";
    private const string PRECISE_MODE_TARGET = "Target";
    private const string PRECISE_MODE_MARK = "Mark";
    private const string PRECISE_MODE_COPY = "Copy";
    private const string OFFSET_ABSOLUTE = "Absolute offset";
    private const string OFFSET_RELATIVE = "Relative offset";

    /// <summary>How many matches of the search the window gets.</summary>
    private const int MAX_RESULTS = 100;

    /// <summary>One obj, turf or mob type of tg's atom asset.</summary>
    internal sealed record AtomRow(Type Type, string Path, string Name, string Description, string Icon, string IconState, bool Mapping, string Kind);

    /// <summary>The path of the selected type (tg's selected_atom).</summary>
    public Type selected_type;

    /// <summary>The search text, the kind of atom searched ("Objects", "Turfs" or "Mobs"), by type or by name, and whether the mapping types are hidden (CreateObject.tsx's state).</summary>
    public string search_text = "";
    public string search_kind = "Objects";
    public bool search_by_type;
    public bool hide_mapping;

    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:51
    public override async DmTask New(params object[] __extra)
    {
        offset = Dm.list(Dm.kv("X", 0), Dm.kv("Y", 0), Dm.kv("Z", 0));
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:55
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "SpawnPanel");
            await ui.open();
            // ui_data searches every atom type: it runs when an act or a click changes the panel, not on every tgui tick
            ui.set_autoupdate(FALSE);
        }
        return null;
    }

    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:61
    public override void ui_close(mob user = null)
    {
        base.ui_close(user);
        if (Dm.truthy(precise_mode) && !Dm.eq(precise_mode, PRECISE_MODE_OFF))
            toggle_precise_mode(PRECISE_MODE_OFF, user);
    }

    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:66
    public override object ui_state(mob user = null) => ADMIN_STATE(R_SPAWN);

    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:69
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot) || !Dm.truthy(check_rights_for(ui.user.client, R_SPAWN)))
            return FALSE;

        switch (Dm.str(action))
        {
            case "search":
                // the search the window sends (see the file's note)
                search_text = Dm.str(@params["query"]) ?? "";
                if (search_text.Length > 256)
                    search_text = search_text.Substring(0, 256);
                search_kind = Dm.str(@params["kind"]) is "Turfs" or "Mobs" ? Dm.str(@params["kind"]) : "Objects";
                search_by_type = Dm.truthy(@params["by_type"]);
                hide_mapping = Dm.truthy(@params["hide_mapping"]);
                return TRUE;

            case "select-new-DMI":
            {
                // DEVIATION (3): the icon file is typed as a path
                object path = await tgui_input_text(ui.user, "Path of the icon file, for example icons/obj/toys/toy.dmi:", "Icon");
                if (Dm.truthy(path))
                {
                    DmList states = icon_states_fast(Dm.str(path));
                    if (length(states) == 0)
                        to_chat(ui.user, span_warning("No such icon file."));
                    else
                    {
                        selected_atom_icon = Dm.str(path);
                        available_icon_states = states;
                        if (!Dm.truthy(Dm.@in(selected_atom_icon_state, available_icon_states)))
                            selected_atom_icon_state = available_icon_states[1];
                    }
                }
                return TRUE;
            }

            case "set-apply-icon-override":
                apply_icon_override = Dm.truthy(@params["value"]) ? TRUE : FALSE;
                return TRUE;

            case "reset-DMI-icon":
                selected_atom_icon = null;
                selected_atom_icon_state = null;
                if (selected_type != null)
                {
                    selected_atom_icon = initial_icon(selected_type);
                    selected_atom_icon_state = initial_icon_state(selected_type);
                    available_icon_states = icon_states_fast(selected_atom_icon);
                }
                else
                    available_icon_states = Dm.list();
                return TRUE;

            case "select-new-icon-state":
                selected_atom_icon_state = @params["new_state"];
                return TRUE;

            case "reset-icon-state":
                selected_atom_icon_state = null;
                if (selected_type != null)
                    selected_atom_icon_state = initial_icon_state(selected_type);
                return TRUE;

            case "set-icon-size":
                atom_icon_size = Dm.num(@params["size"]);
                return TRUE;

            case "reset-icon-size":
                atom_icon_size = 100;
                return TRUE;

            case "get-icon-states":
                available_icon_states = icon_states_fast(selected_atom_icon);
                return TRUE;

            case "selected-atom-changed":
            {
                Type path = @params["newObj"] is string text ? text2path(text) : null;
                if (path != null)
                {
                    selected_atom_icon = initial_icon(path);
                    selected_atom_icon_state = initial_icon_state(path);
                    available_icon_states = icon_states_fast(selected_atom_icon);
                    selected_type = path;
                }
                return TRUE;
            }

            case "create-atom-action":
            {
                DmList spawn_params = Dm.list(
                    Dm.kv("selected_atom", selected_type),
                    Dm.kv("offset", @params["offset"]),
                    Dm.kv("atom_dir", Dm.truthy(text2num(@params["atom_dir"])) ? text2num(@params["atom_dir"]) : 1),
                    Dm.kv("atom_amount", Dm.truthy(text2num(@params["atom_amount"])) ? text2num(@params["atom_amount"]) : 1),
                    Dm.kv("atom_name", @params["atom_name"]),
                    Dm.kv("where_target_type", Dm.truthy(@params["where_target_type"]) ? @params["where_target_type"] : WHERE_FLOOR_BELOW_MOB),
                    Dm.kv("atom_icon_size", @params["atom_icon_size"]),
                    Dm.kv("offset_type", Dm.truthy(@params["offset_type"]) ? @params["offset_type"] : OFFSET_RELATIVE),
                    Dm.kv("apply_icon_override", apply_icon_override));

                if (Dm.truthy(apply_icon_override))
                {
                    spawn_params["selected_atom_icon"] = selected_atom_icon;
                    spawn_params["selected_atom_icon_state"] = selected_atom_icon_state;
                }

                await spawn_atom(spawn_params, usr);
                return TRUE;
            }

            case "toggle-precise-mode":
            {
                object precise_type = @params["newPreciseType"];
                if (Dm.eq(precise_type, PRECISE_MODE_TARGET) && Dm.truthy(@params["where_target_type"]))
                    where_target_type = Dm.str(@params["where_target_type"]);
                toggle_precise_mode(precise_type, ui.user);
                return TRUE;
            }

            case "update-settings":
                if (Dm.truthy(@params["atom_amount"]))
                    atom_amount = Dm.num(text2num(@params["atom_amount"]));
                if (Dm.truthy(@params["atom_dir"]))
                    atom_dir = Dm.num(text2num(@params["atom_dir"]));
                if (Dm.truthy(@params["offset"]))
                {
                    var temp_offset = @params["offset"] as DmList;
                    if (temp_offset != null && length(temp_offset) >= 3)
                    {
                        offset["X"] = temp_offset[1];
                        offset["Y"] = temp_offset[2];
                        offset["Z"] = temp_offset[3];
                    }
                }
                if (Dm.truthy(@params["atom_name"]))
                    atom_name = @params["atom_name"];
                if (Dm.truthy(@params["where_target_type"]))
                    where_target_type = Dm.str(@params["where_target_type"]);
                if (Dm.truthy(@params["offset_type"]))
                    offset_type = Dm.str(@params["offset_type"]);
                if (Dm.truthy(@params["atom_icon_size"]))
                    atom_icon_size = Dm.num(text2num(@params["atom_icon_size"]));
                if (Dm.truthy(@params["selected_atom_icon"]))
                    selected_atom_icon = @params["selected_atom_icon"];
                if (Dm.truthy(@params["selected_atom_icon_state"]))
                    selected_atom_icon_state = @params["selected_atom_icon_state"];
                return TRUE;
        }
        return null;
    }

    // initial(selected_atom.icon) and its icon_state, as the window draws them: an icon file as its path text, none for a non-file icon
    private static object initial_icon(Type path) => Dm.initial(path, (atom p) => p.icon) is DmResource resource ? resource.Path : Dm.initial(path, (atom p) => p.icon) as string;

    private static object initial_icon_state(Type path) => Dm.initial(path, (atom p) => p.icon_state);

    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:171
    public virtual void toggle_precise_mode(object precise_type = null, mob user = null)
    {
        precise_mode = Dm.str(precise_type);
        client admin_client = (user ?? usr)?.client;
        if (!Dm.truthy(admin_client))
            return;

        admin_client.mouse_up_icon = null;
        admin_client.mouse_down_icon = null;
        admin_client.mouse_override_icon = null;
        admin_client.click_intercept = null;

        if (!Dm.eq(precise_mode, PRECISE_MODE_OFF))
        {
            admin_client.mouse_up_icon = Dm.resource("icons/effects/mouse_pointers/supplypod_pickturf.dmi");
            admin_client.mouse_down_icon = Dm.resource("icons/effects/mouse_pointers/supplypod_pickturf_down.dmi");
            admin_client.mouse_override_icon = admin_client.mouse_up_icon;
            admin_client.mouse_pointer_icon = admin_client.mouse_override_icon;
            admin_client.click_intercept = this;

            // winset(admin_client, SKIN_MAPWINDOW_MAP, "right-click=true"): BYOND's client skin (the file's note, 4)
        }
        // else: winset(admin_client, SKIN_MAPWINDOW_MAP, "right-click=false")

        mob holder_mob = admin_client.mob;
        holder_mob?.update_mouse_pointer();
    }

    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:193
    public virtual async DmTask<object> InterceptClickOn(mob user = null, object @params = null, atom target = null)
    {
        // the 3D client's click carries no params: it is a left click
        DmList modifiers = @params == null ? Dm.list(Dm.kv(LEFT_CLICK, 1)) : params2list(@params);
        object left_click = LAZYACCESS(modifiers, LEFT_CLICK);
        object right_click = LAZYACCESS(modifiers, RIGHT_CLICK);

        if (Dm.truthy(right_click))
        {
            toggle_precise_mode(PRECISE_MODE_OFF, user);
            SStgui.update_uis(this);
            return TRUE;
        }

        if (Dm.truthy(left_click))
        {
            if (istype(target, typeof(atom_movable_screen)))
                return FALSE;

            turf clicked_turf = get_turf(target);
            if (clicked_turf == null)
                return FALSE;

            if (Dm.eq(precise_mode, PRECISE_MODE_TARGET))
            {
                DmList spawn_params = Dm.list(
                    Dm.kv("selected_atom", selected_type),
                    Dm.kv("atom_amount", atom_amount),
                    Dm.kv("offset", "0,0,0"),
                    Dm.kv("atom_dir", atom_dir),
                    Dm.kv("atom_name", atom_name),
                    Dm.kv("atom_desc", atom_desc),
                    Dm.kv("offset_type", OFFSET_ABSOLUTE),
                    Dm.kv("where_target_type", where_target_type),
                    Dm.kv("target", target),
                    Dm.kv("atom_icon_size", atom_icon_size),
                    Dm.kv("apply_icon_override", apply_icon_override));

                if (Dm.truthy(apply_icon_override))
                {
                    spawn_params["selected_atom_icon"] = selected_atom_icon;
                    spawn_params["selected_atom_icon_state"] = selected_atom_icon_state;
                }

                if (Dm.eq(where_target_type, WHERE_TARGETED_LOCATION) || Dm.eq(where_target_type, WHERE_TARGETED_LOCATION_POD))
                {
                    spawn_params["X"] = clicked_turf.x;
                    spawn_params["Y"] = clicked_turf.y;
                    spawn_params["Z"] = clicked_turf.z;
                }

                await spawn_atom(spawn_params, user);
            }
            else if (Dm.eq(precise_mode, PRECISE_MODE_MARK))
            {
                client admin_client = user.client;
                await admin_client.mark_datum(target);
                to_chat(user, span_notice(Dm.text("Marked object: [] []", icon2html(target, user), span_bold(Dm.text("[]", target)))));
                toggle_precise_mode(PRECISE_MODE_OFF, user);
                SStgui.update_uis(this);
            }
            else if (Dm.eq(precise_mode, PRECISE_MODE_COPY))
            {
                to_chat(user, span_notice(Dm.text("Picked object: [] []", icon2html(target, user), span_bold(Dm.text("[]", target)))));
                selected_type = target.GetType();
                selected_atom_icon = initial_icon(selected_type);
                selected_atom_icon_state = initial_icon_state(selected_type);
                available_icon_states = icon_states_fast(selected_atom_icon);
                toggle_precise_mode(PRECISE_MODE_OFF, user);
                SStgui.update_uis(this);
            }

            return TRUE;
        }
        return null;
    }

    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:259
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["icon"] = selected_atom_icon;
        data["iconState"] = selected_atom_icon_state;
        data["iconSize"] = atom_icon_size;
        data["apply_icon_override"] = apply_icon_override;
        DmList states = Dm.list();
        if (Dm.truthy(available_icon_states))
        {
            foreach (object state in Dm.each(available_icon_states))
                states.Add(state);
        }
        data["iconStates"] = states;
        data["precise_mode"] = precise_mode;
        data["selected_object"] = selected_type != null ? Dm.text("[]", selected_type) : "";
        // the selected type's name and description for the preview (the TSX has them in the asset), the search's matches
        AtomRow selected_row = selected_type == null ? null : atoms().FirstOrDefault(r => r.Type == selected_type);
        data["selected_name"] = selected_row?.Name ?? "";
        data["selected_description"] = selected_row?.Description ?? "";
        search(data);
        return data;
    }

    // tg: code/modules/admin/spawn_panel/spawn_panel.dm:274
    public override async DmTask<object> ui_assets(mob user = null)
    {
        // list(get_asset_datum(/datum/asset/json/spawnpanel)): the atoms are searched here (the file's note, 1)
        return Dm.list();
    }

    // tg: code/modules/admin/spawn_panel/assets.dm:4  /datum/asset/json/spawnpanel/generate()
    private static List<AtomRow> atoms()
    {
        ref List<AtomRow> rows = ref TgState.Current.spawnpanel__atoms;
        if (rows != null)
            return rows;

        var mapping_roots = new List<Type>();
        foreach (string root in new[] { "/obj/effect/mapping_helpers", "/obj/effect/landmark", "/obj/effect/spawner", "/obj/effect/mob_spawn", "/obj/effect/holodeck_effect", "/obj/docking_port", "/obj/modular_map_connector", "/obj/modular_map_root", "/obj/pathfind_guy" })
        {
            Type type = text2path(root);
            if (type != null)
                mapping_roots.Add(type);
        }
        bool is_mapping(Type t) => mapping_roots.Any(r => r.IsAssignableFrom(t));
        string text_of(object value, string fallback) => value is string s && s.Length > 0 ? s : fallback;
        string icon_of(object value, string fallback) => value is DmResource r ? r.Path : text_of(value, fallback);

        var built = new List<AtomRow>();
        foreach (Type each_object in Dm.each_cast<Type>(typesof(typeof(obj))))
        {
            built.Add(new AtomRow(each_object, Dm.text("[]", each_object), Dm.str(Dm.initial(each_object, (obj p) => p.name)) ?? "", Dm.str(Dm.initial(each_object, (obj p) => p.desc)) ?? "",
                icon_of(Dm.initial(each_object, (obj p) => p.icon_preview) ?? Dm.initial(each_object, (obj p) => p.icon), "none"),
                text_of(Dm.initial(each_object, (obj p) => p.icon_state_preview) ?? Dm.initial(each_object, (obj p) => p.icon_state), "none"), is_mapping(each_object), "Objects"));
        }
        foreach (Type each_turf in Dm.each_cast<Type>(typesof(typeof(turf))))
        {
            built.Add(new AtomRow(each_turf, Dm.text("[]", each_turf), Dm.str(Dm.initial(each_turf, (turf p) => p.name)) ?? "", Dm.str(Dm.initial(each_turf, (turf p) => p.desc)) ?? "",
                icon_of(Dm.initial(each_turf, (turf p) => p.icon), "noneturf"), text_of(Dm.initial(each_turf, (turf p) => p.icon_state), "noneturf"), is_mapping(each_turf), "Turfs"));
        }
        foreach (Type each_mob in Dm.each_cast<Type>(typesof(typeof(mob))))
        {
            built.Add(new AtomRow(each_mob, Dm.text("[]", each_mob), Dm.str(Dm.initial(each_mob, (mob p) => p.name)) ?? "", Dm.str(Dm.initial(each_mob, (mob p) => p.desc)) ?? "",
                icon_of(Dm.initial(each_mob, (mob p) => p.icon), "nonemob"), text_of(Dm.initial(each_mob, (mob p) => p.icon_state), "nonemob"), is_mapping(each_mob), "Mobs"));
        }
        rows = built;
        return rows;
    }

    // CreateObject.tsx:62-80  the fuzzy search of the list: here each word of the query must be in the path (and the name, unless
    // searching by type); fills "results" (the first matches) and "total"
    private void search(DmList data)
    {
        DmList results = Dm.list();
        float total = 0;
        string[] words = search_text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 0)
        {
            foreach (AtomRow row in atoms())
            {
                if (row.Kind != search_kind || (hide_mapping && row.Mapping))
                    continue;
                string hay = (search_by_type ? row.Path : row.Path + " " + row.Name).ToLowerInvariant();
                if (!words.All(hay.Contains))
                    continue;
                total++;
                if (results.len < MAX_RESULTS)
                    results.Add(Dm.list(Dm.list(Dm.kv("type", row.Path), Dm.kv("name", row.Name), Dm.kv("icon", row.Icon), Dm.kv("icon_state", row.IconState), Dm.kv("mapping", row.Mapping ? TRUE : FALSE))));
            }
        }
        data["results"] = results;
        data["total"] = total;
    }
}
