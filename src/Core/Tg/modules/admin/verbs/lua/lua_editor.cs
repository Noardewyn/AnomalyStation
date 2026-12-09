// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/lua/lua_editor.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_lua_editor))]

namespace Anomaly.Core.Tg;

// The whole file. The two acts that open a file dialog on the admin's computer (runCodeFile, runFile: BYOND's input() as file) use the port's file
// prompt (the editor's own Open menu entry fills the text area from a file, and Run sends the text). The window's acts carry paths and indexes the
// client chose: each is checked to be a position inside what it names before it is used (tg indexes a list with them and runtimes), the
// states and the arguments a window holds are bounded, and a state's name is text of a bounded length.

// tg: code/modules/admin/verbs/lua/lua_editor.dm:2
[DmPath("/datum/lua_editor")]
public partial class datum_lua_editor : datum
{
    /// The most states, arguments and text a window holds.
    public const int MAX_ARGUMENTS = 256;
    public const int MAX_STATE_NAME_LENGTH = 64;

    /// <summary>The most bytes of a script file the admin's dialog may pick.</summary>
    public const int MAX_SCRIPT_FILE_BYTES = 1024 * 1024;

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:3
    public datum_lua_state current_state;

    /// Arguments for a function call or coroutine resume
    // tg: code/modules/admin/verbs/lua/lua_editor.dm:6
    public DmList arguments;

    /// If not set, the global table will not be shown in the lua editor
    // tg: code/modules/admin/verbs/lua/lua_editor.dm:9
    public float show_global_table = FALSE;

    /// The log page we are currently on
    // tg: code/modules/admin/verbs/lua/lua_editor.dm:12
    public float page = 0;

    /// If set, we will force the editor's modal to be this
    // tg: code/modules/admin/verbs/lua/lua_editor.dm:15
    public object force_modal;

    /// If set, we will force the editor to look at this chunk
    // tg: code/modules/admin/verbs/lua/lua_editor.dm:18
    public object force_view_chunk;

    /// If set, we will force the script input to be this
    // tg: code/modules/admin/verbs/lua/lua_editor.dm:21
    public object force_input;

    /// If set, the latest code execution performed from the editor raised an error, and this is the message from that error
    // tg: code/modules/admin/verbs/lua/lua_editor.dm:24
    public object last_error;

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:6
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        arguments = Dm.list();
    }

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:27
    [DmParams("state", "_quick_log_index")]
    public override async DmTask New(params object[] __extra)
    {
        object state = Dm.arg(__extra, 0);
        if (Dm.truthy(state))
        {
            current_state = state as datum_lua_state;
            if (current_state != null)
                LAZYADDASSOCLIST(ref SSlua.editors, text_ref(current_state), this);
        }
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:33
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "LuaEditor", "Lua");
            ui.set_autoupdate(FALSE);
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:40
    public override object Destroy(float? force = null)
    {
        object dot = base.Destroy(force);
        if (current_state != null)
            LAZYREMOVEASSOC(ref SSlua.editors, text_ref(current_state), this);
        return dot;
    }

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:46
    public override object ui_state(mob user = null) => ADMIN_STATE(R_DEBUG);

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:49
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["ss_lua_init"] = SSlua.initialized;
        if (!Dm.truthy(SSlua.initialized))
            return data;

        data["noStateYet"] = current_state == null ? TRUE : FALSE;
        data["showGlobalTable"] = show_global_table;
        if (current_state != null)
        {
            if (Dm.truthy(current_state.log))
            {
                DmList logs = current_state.log.Copy((page * 50) + 1, min((page + 1) * 50 + 1, current_state.log.len + 1));
                for (float i = 1, i__end = logs.len; i <= i__end; i++)
                {
                    DmList log = logs[i] as DmList;
                    log = log.Copy();
                    if (Dm.truthy(log["return_values"]))
                    {
                        log["return_values"] = kvpify_list(prepare_lua_editor_list(deep_copy_without_cycles(log["return_values"]) as DmList) as DmList);
                        logs[i] = log;
                    }
                }
                data["stateLog"] = logs;
            }
            data["page"] = page;
            data["pageCount"] = (float)Math.Ceiling(current_state.log.len / 50);
            data["tasks"] = current_state.get_tasks();
            if (Dm.truthy(show_global_table))
            {
                current_state.get_globals();
                DmList values = current_state.globals["values"] as DmList;
                values = deep_copy_without_cycles(values) as DmList;
                values = prepare_lua_editor_list(values) as DmList;
                values = kvpify_list(values) as DmList;
                DmList variants = current_state.globals["variants"] as DmList;
                data["globals"] = Dm.list(Dm.kv("values", values), Dm.kv("variants", variants));
            }
            if (Dm.truthy(last_error))
            {
                data["lastError"] = last_error;
                last_error = null;
            }
            data["supressRuntimes"] = current_state.supress_runtimes;
        }
        DmList state_names = Dm.list();
        data["states"] = state_names;
        foreach (datum_lua_state state in Dm.each_cast<datum_lua_state>(SSlua.states))
            state_names.Add(state.display_name);
        data["callArguments"] = kvpify_list(prepare_lua_editor_list(deep_copy_without_cycles(arguments) as DmList) as DmList);
        if (Dm.truthy(force_modal))
        {
            data["forceModal"] = force_modal;
            force_modal = null;
        }
        if (Dm.truthy(force_view_chunk))
        {
            data["forceViewChunk"] = force_view_chunk;
            force_view_chunk = null;
        }
        if (Dm.truthy(force_input))
        {
            data["force_input"] = force_input;
            force_input = null;
        }
        await DmTask.CompletedTask;
        return data;
    }

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:97
    public virtual object traverse_list(DmList path, DmList root, float traversal_depth_offset = 0)
    {
        float top_affected_list_depth = LAZYLEN(path) - traversal_depth_offset; // The depth of the element to get
        if (Dm.truthy(top_affected_list_depth))
        {
            object current_list = root;
            // We kvpify the list to the depth of the element to get - this allows us to reach list elements contained within a assoc list's key
            DmList path_list = kvpify_list(root, top_affected_list_depth - 1) as DmList;
            while (LAZYLEN(path) > traversal_depth_offset)
            {
                // Navigate to the index of the next path element within the current path element
                DmList path_element = popleft(path) as DmList;
                // the window names a position in the list: a whole number inside it
                object position = path_element?["index"];
                if (path_list == null || !Dm.isnum(position) || Dm.num(position) < 1 || Dm.num(position) > path_list.len || Dm.num(position) != Math.Floor(Dm.num(position)))
                {
                    to_chat(usr, span_warning("invalid path element index for list traversal"));
                    return null;
                }
                DmList list_element = path_list[position] as DmList;

                // Enter the next path element - be it the key or the value
                object entered;
                switch (Dm.str(path_element["type"]))
                {
                    case "key":
                        entered = list_element["key"];
                        break;
                    case "value":
                        entered = list_element["value"];
                        break;
                    default:
                        to_chat(usr, span_warning(Dm.text("invalid path element type \\[[]] for list traversal (expected \"key\" or \"value\"", path_element["type"])));
                        return null;
                }
                // The element we are entering SHOULD be a list, unless we're at the end of the path
                if (!islist(entered) && Dm.truthy(LAZYLEN(path)))
                {
                    to_chat(usr, span_warning(Dm.text("invalid path element \\[[]] for list traversal (expected a list)", entered)));
                    return null;
                }
                path_list = entered as DmList;
                current_list = entered;
            }
            return current_list;
        }
        else
        {
            return root;
        }
    }

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:128
    public virtual void run_code(object code)
    {
        object ckey = usr.ckey;
        current_state.ckey_last_runner = ckey;
        DmList result = current_state.load_script(code);
        object index_with_result = current_state.log_result(result);
        if (Dm.eq(result["status"], "error"))
            last_error = result["message"];
        message_admins(Dm.text("[] executed [] bytes of lua code. []", key_name(usr), length(code), ADMIN_LUAVIEW_CHUNK(current_state, index_with_result)));
    }

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:137
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        mob user = ui.user;
        if (!Dm.truthy(check_rights_for(user.client, R_DEBUG)))
            return null;
        if (Dm.eq(action, "runCodeFile") || Dm.eq(action, "runFile"))
        {
            // input(user, "Input File") as null|file and input(user, "Select a script to run.", "Lua") as file|null: the admin's file dialog (DV1072)
            if (current_state == null)
                return null;
            bool run_file = Dm.eq(action, "runFile");
            DmUploadedFile code_file = await FilePromptSeam.Ask(user, run_file ? "Select a script to run." : "Input File", run_file ? "Lua" : "Input File", "", MAX_SCRIPT_FILE_BYTES);
            // the admin may have been deadmined, or the state removed, while the dialog was open
            if (!Dm.truthy(check_rights_for(user.client, R_DEBUG)) || current_state == null || QDELETED(current_state))
                return null;
            if (code_file == null)
                return run_file ? TRUE : null;
            run_code(code_file.Text);
            return TRUE;
        }
        // every act but the creation of a state works on the state of the window
        bool needs_state = !Dm.eq(action, "newState") && !Dm.eq(action, "switchState") && !Dm.eq(action, "toggleShowGlobalTable");
        if (needs_state && current_state == null)
            return null;
        switch (Dm.str(action))
        {
            case "newState":
            {
                object state_name = @params["name"];
                if (!istext(state_name) || !Dm.truthy(length(state_name)))
                    return TRUE;
                if (Dm.length(state_name) > MAX_STATE_NAME_LENGTH)
                    state_name = copytext(state_name, 1, MAX_STATE_NAME_LENGTH + 1);
                if (!DreamLuau.IsAvailable)
                {
                    to_chat(user, span_warning("The Lua library is not available on this server's platform."));
                    return TRUE;
                }
                if (Dm.length(SSlua.states) >= DreamLuauHost.MaxStates)
                {
                    to_chat(user, span_warning("There are too many Lua states. Delete one first."));
                    return TRUE;
                }
                datum_lua_state new_state = Dm.@new<datum_lua_state>(state_name);
                if (QDELETED(new_state))
                    return null;
                Dm.append(ref SSlua.states, new_state);
                if (current_state != null)
                    LAZYREMOVEASSOC(ref SSlua.editors, text_ref(current_state), this);
                current_state = new_state;
                LAZYADDASSOCLIST(ref SSlua.editors, text_ref(current_state), this);
                page = 0;
                return TRUE;
            }
            case "switchState":
            {
                object state_index = @params["index"];
                if (!Dm.isnum(state_index) || Dm.num(state_index) < 1 || Dm.num(state_index) > SSlua.states.len || Dm.num(state_index) != Math.Floor(Dm.num(state_index)))
                    return null;
                if (current_state != null)
                    LAZYREMOVEASSOC(ref SSlua.editors, text_ref(current_state), this);
                current_state = SSlua.states[state_index] as datum_lua_state;
                LAZYADDASSOCLIST(ref SSlua.editors, text_ref(current_state), this);
                page = 0;
                return TRUE;
            }
            case "runCode":
            {
                if (!istext(@params["code"]))
                    return null;
                run_code(@params["code"]);
                return TRUE;
            }
            case "moveArgUp":
            case "moveArgDown":
            case "removeArg":
            {
                DmList path = @params["path"] as DmList;
                if (!Dm.truthy(LAZYLEN(path)))
                    return null;
                DmList path_copy = path.Copy();
                DmList target_list = traverse_list(path_copy, arguments, traversal_depth_offset: 1) as DmList;
                if (target_list == null || !Dm.truthy(LAZYLEN(path_copy)))
                    return null;
                object index = (popleft(path_copy) as DmList)?["index"];
                if (!Dm.isnum(index) || Dm.num(index) != Math.Floor(Dm.num(index)) || Dm.num(index) < 1 || Dm.num(index) > target_list.len)
                    return null;
                float position = Dm.num(index);
                switch (Dm.str(action))
                {
                    case "moveArgUp":
                        if (position > 1)
                            target_list.Swap(position - 1, position);
                        break;
                    case "moveArgDown":
                        if (position < target_list.len)
                            target_list.Swap(position, position + 1);
                        break;
                    default:
                        target_list.Cut(position, position + 1);
                        break;
                }
                return TRUE;
            }
            case "addArg":
            {
                DmList path = (@params["path"] as DmList)?.Copy();
                DmList target_list = traverse_list(path, arguments) as DmList;
                if (target_list == null)
                    return null;
                if (target_list.len >= MAX_ARGUMENTS || arguments.len >= MAX_ARGUMENTS)
                {
                    to_chat(user, span_warning("There are too many arguments."));
                    return TRUE;
                }
                if (target_list != arguments)
                {
                    if (user?.client != null)
                        await user.client.mod_list_add(target_list, null, "a lua editor", "arguments");
                }
                else
                {
                    DmList vv_val = user?.client != null ? await user.client.vv_get_value(restricted_classes: Dm.list(VV_RESTORE_DEFAULT)) : null;
                    object @class = vv_val?["class"];
                    if (!Dm.truthy(@class))
                        return null;
                    arguments.Add(Dm.list(vv_val["value"]));
                }
                return TRUE;
            }
            case "callFunction":
            {
                DmList recursive_indices = (@params["indices"] as DmList)?.Copy();
                if (current_state.globals == null || !islist(current_state.globals["values"]))
                    current_state.get_globals();
                DmList current_list = kvpify_list(current_state.globals["values"] as DmList) as DmList;
                DmList current_variants = current_state.globals["variants"] as DmList;
                DmList function = Dm.list();
                while (Dm.truthy(LAZYLEN(recursive_indices)))
                {
                    object index = popleft(recursive_indices);
                    if (!Dm.isnum(index) || Dm.num(index) != Math.Floor(Dm.num(index)) || Dm.num(index) < 1 || Dm.num(index) > current_list.len || Dm.num(index) > current_variants.len)
                        return null;
                    DmList element = current_list[index] as DmList;
                    object key = element["key"];
                    object value = element["value"];
                    DmList variant_pair = current_variants[index] as DmList;
                    object key_variant = variant_pair?["key"];
                    if (Dm.eq(key_variant, "function") || Dm.eq(key_variant, "thread") || Dm.eq(key_variant, "userdata") || Dm.eq(key_variant, "error_as_value"))
                    {
                        to_chat(user, span_warning(Dm.text("invalid table key \\[[]] for function call (expected text, num, path, list, or ref, got [])", key, key_variant)));
                        return null;
                    }
                    function.Add(key);
                    if (islist(value))
                    {
                        current_list = value as DmList;
                        current_variants = variant_pair?["value"] as DmList;
                        if (current_variants == null)
                            return null;
                    }
                    else
                    {
                        if (!Dm.eq(variant_pair?["value"], "function"))
                        {
                            to_chat(user, span_warning(Dm.text("invalid value \\[[]] for function call (expected list or function)", value)));
                            return null;
                        }
                    }
                }
                DmList result = current_state.call_function(function, Dm.each(arguments).ToArray());
                current_state.log_result(result);
                if (Dm.eq(result["status"], "error"))
                    last_error = result["message"];
                arguments.Cut();
                return null;
            }
            case "resumeTask":
            {
                object task_index = @params["index"];
                if (!Dm.isnum(task_index))
                    return null;
                SSlua.queue_resume(current_state, task_index, arguments);
                arguments.Cut();
                return TRUE;
            }
            case "killTask":
            {
                object is_sleep = @params["is_sleep"];
                object index = @params["index"];
                if (!Dm.isnum(index))
                    return null;
                SSlua.kill_task(current_state, is_sleep, index);
                return TRUE;
            }
            case "vvReturnValue":
            {
                object log_entry_index = @params["entryIndex"];
                if (!Dm.isnum(log_entry_index) || Dm.num(log_entry_index) != Math.Floor(Dm.num(log_entry_index)) || Dm.num(log_entry_index) < 1 || Dm.num(log_entry_index) > current_state.log.len)
                    return null;
                DmList log_entry = current_state.log[log_entry_index] as DmList;
                if (!islist(log_entry["return_values"]))
                    return null;
                DmList indices = (@params["indices"] as DmList)?.Copy();
                object debugged = traverse_list(indices, log_entry["return_values"] as DmList);
                await debug_traversed(user, debugged);
                return FALSE;
            }
            case "vvGlobal":
            {
                if (current_state.globals == null || !islist(current_state.globals["values"]))
                    return null;
                DmList indices = (@params["indices"] as DmList)?.Copy();
                object debugged = traverse_list(indices, current_state.globals["values"] as DmList);
                await debug_traversed(user, debugged);
                return FALSE;
            }
            case "clearArgs":
                arguments.Cut();
                return TRUE;
            case "toggleShowGlobalTable":
                show_global_table = Dm.truthy(show_global_table) ? FALSE : TRUE;
                return TRUE;
            case "toggleSupressRuntimes":
                current_state.supress_runtimes = Dm.truthy(current_state.supress_runtimes) ? FALSE : TRUE;
                return TRUE;
            case "nextPage":
                page = max(min(page + 1, (float)Math.Ceiling(current_state.log.len / 50) - 1), 0); // an empty log has no page before the first
                return TRUE;
            case "previousPage":
                page = max(page - 1, 0);
                return TRUE;
            case "nukeLog":
                current_state.log.Cut();
                return TRUE;
        }
        return null;
    }

    // vvReturnValue and vvGlobal: View Variables on the object a path leads to (a weakref is resolved; only a datum or a list is shown)
    private async DmTask debug_traversed(mob user, object thing_to_debug)
    {
        if (isweakref(thing_to_debug))
            thing_to_debug = (thing_to_debug as datum_weakref).resolve();
        if (user?.client == null || thing_to_debug == null)
            return;
        await user.client.debug_variables(thing_to_debug);
    }

    // tg: code/modules/admin/verbs/lua/lua_editor.dm:271
    public override void ui_close(mob user = null)
    {
        base.ui_close(user);
        qdel(this);
    }
}

// tg: code/modules/admin/verbs/lua/lua_editor.dm:285  ADMIN_VERB(lua_editor, R_DEBUG, "Open Lua Editor", "Its codin' time.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_lua_editor : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var editor = Dm.@new<datum_lua_editor>();
        await editor.ui_interact(user.mob);
    }
}
