// Translated from tgstation (snapshot 1d99bd7f): code/modules/modular_computers/file_system/programs/nanopaint.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the NanoPaint app, a sprite editor workspace painted on a computer and kept as a NanoPaint project or a PNG image file,
// opened from one or the other (a photo or a painting kept as an image file among them), with its NtosNanopaint window. The var block
// is generated (D111); the opened file's type is kept in dm_opened_file_type (tg keeps the type path in a var typed as a file). The
// saved image's log to the disk (log_player_image_creation) is the logs' seam (D332).

public partial class datum_controller_global_vars
{
    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:4  GLOBAL_LIST_INIT(nanopaint_supported_filetypes, zebra_typecacheof(...))
    public DmList nanopaint_supported_filetypes;

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:4
    public virtual void InitGlobalnanopaint_supported_filetypes()
    {
        nanopaint_supported_filetypes = zebra_typecacheof(Dm.list(
            Dm.kv(typeof(datum_computer_file_data_paint_project), typeof(datum_computer_file_data_paint_project)),
            Dm.kv(typeof(datum_computer_file_image), typeof(datum_computer_file_image)))) as DmList;
        Dm.append(ref gvars_datum_init_order, "nanopaint_supported_filetypes");
    }
}

// tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:9
public partial class datum_computer_file_program_nanopaint : datum_computer_file_program
{
    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:1  #define PALETTE_SIZE 32 (file-local)
    private const int PALETTE_SIZE = 32;
    // I really don't think the server can handle someone editing large images, but a photo taken with the default camera dimensions shouldn't be too awful.
    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:2  #define SANE_PHOTO_EDITING_SIZE_LIMIT 96 (file-local)
    private const int SANE_PHOTO_EDITING_SIZE_LIMIT = 96;

    /// The typepath of the file that was opened (tg's opened_file_type), in case we are trying to save a file that is no longer accessible.
    public Type dm_opened_file_type;

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:37
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        return Dm.list(
            Dm.kv("templateSizes", GLOB.canvas_dimensions),
            Dm.kv("saveableTypes", Dm.list(
                Dm.list(
                    Dm.kv("displayText", Dm.text("NanoPaint Project (.[])", "NPNT")),
                    Dm.kv("typepath", typeof(datum_computer_file_data_paint_project)),
                    Dm.kv("extension", "NPNT")),
                Dm.list(
                    Dm.kv("displayText", Dm.text("PNG Image (.[])", "PNG")),
                    Dm.kv("typepath", typeof(datum_computer_file_image)),
                    Dm.kv("extension", "PNG")))),
            Dm.kv("minSize", 1),
            Dm.kv("maxSize", SANE_PHOTO_EDITING_SIZE_LIMIT));
    }

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:56
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["dialog"] = dialog;
        DmList editor_data = Dm.list();
        editor_data["serverSelectedColor"] = current_color;
        editor_data["serverPalette"] = palette;
        editor_data["maxServerColors"] = PALETTE_SIZE;
        editor_data["onSelectServerColor"] = "onSelectColor";
        editor_data["onAddServerColor"] = "onAddPaletteColor";
        editor_data["onRemoveServerColor"] = "onRemovePaletteColor";
        if (current_workspace != null)
            editor_data.Add(current_workspace.sprite_editor_ui_data());
        data["editorData"] = editor_data;
        data["workspaceOpen"] = Dm.num(current_workspace != null);
        data["diskInserted"] = Dm.num(computer.inserted_disk != null);
        DmList all_files = computer.get_files(TRUE);
        DmList drive_files = Dm.list();
        DmList disk_files = Dm.list();
        foreach (datum_computer_file file in Dm.each<datum_computer_file>(all_files))
        {
            object base_supported_type = is_type_in_typecache(file, GLOB.nanopaint_supported_filetypes);
            if (!Dm.truthy(base_supported_type))
                continue;
            DmList file_data = Dm.list(Dm.kv("name", file.filename), Dm.kv("extension", file.filetype), Dm.kv("uid", file.uid), Dm.kv("baseType", base_supported_type));
            if (file.computer != null)
                Dm.append(ref drive_files, Dm.list(file_data));
            else
                Dm.append(ref disk_files, Dm.list(file_data));
        }
        data["driveFiles"] = drive_files;
        data["diskFiles"] = disk_files;
        return data;
    }

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:85
    public virtual bool check_dialog(object act = null, object modal_type = null)
    {
        return dialog != null && Dm.eq(dialog["type"], modal_type) && (!Dm.truthy(act) || Dm.eq(dialog["action"], act));
    }

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:88
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        mob user = ui?.user ?? usr;
        if (Dm.eq(action, "spriteEditorCommand"))
        {
            if (current_workspace == null)
                return dot;
            object command = @params["command"];
            if (Dm.eq(command, "transaction"))
            {
                current_workspace.new_transaction(@params["transaction"]);
                if (!Dm.truthy(source_on_undo_all) && Dm.truthy(source_photo_or_painting))
                {
                    source_on_undo_all = source_photo_or_painting;
                    source_photo_or_painting = null;
                }
            }
            else if (Dm.eq(command, "toggleVisible"))
                current_workspace.toggle_layer_visible(@params["layer"]);
            else if (Dm.eq(command, "undo"))
            {
                current_workspace.undo();
                if (Dm.length(current_workspace.undo_stack) == 0)
                {
                    source_photo_or_painting = source_on_undo_all;
                    source_on_undo_all = null;
                }
            }
            else if (Dm.eq(command, "redo"))
            {
                current_workspace.redo();
                if (!Dm.truthy(source_on_undo_all) && Dm.truthy(source_photo_or_painting))
                {
                    source_on_undo_all = source_photo_or_painting;
                    source_photo_or_painting = null;
                }
            }
            return TRUE;
        }
        if (Dm.eq(action, "onSelectColor"))
        {
            current_color = Dm.str(@params["color"]);
            return TRUE;
        }
        if (Dm.eq(action, "onAddPaletteColor"))
        {
            if (Dm.length(palette) >= PALETTE_SIZE)
                return dot;
            palette.Add(@params["color"]);
            return dot;
        }
        if (Dm.eq(action, "onRemovePaletteColor"))
        {
            float index = Dm.num(@params["index"]);
            if (index < 1 || index > Dm.length(palette)) // tg: a Cut out of bounds is a runtime
                return dot;
            palette.Cut(index, index + 1);
            return TRUE;
        }
        if (Dm.eq(action, "closeDialog"))
        {
            dialog = null;
            return TRUE;
        }
        if (Dm.eq(action, "newDialog"))
        {
            dialog = Dm.list(Dm.kv("type", "new"));
            return TRUE;
        }
        if (Dm.eq(action, "new"))
        {
            if (!check_dialog(null, "new"))
                return dot;
            object width = @params["width"];
            if (!isnum(width) || !ISINRANGE(Dm.num(width), 1, SANE_PHOTO_EDITING_SIZE_LIMIT))
                return dot;
            object height = @params["height"];
            if (!isnum(height) || !ISINRANGE(Dm.num(height), 1, SANE_PHOTO_EDITING_SIZE_LIMIT))
                return dot;
            dialog = null;
            close_workspace();
            Waiting.Detach(new_workspace(width, height));
            return TRUE;
        }
        if (Dm.eq(action, "openDialog"))
        {
            dialog = Dm.list(Dm.kv("type", "select"), Dm.kv("title", "Open File"), Dm.kv("confirmText", "Open"), Dm.kv("action", "open"));
            return TRUE;
        }
        if (Dm.eq(action, "open"))
        {
            if (!check_dialog("open", "select"))
                return dot;
            dialog = null;
            Waiting.Detach(open_file(user, @params["uid"], @params["onDisk"], @params["name"], text2path(Dm.str(@params["type"]))));
            return TRUE;
        }
        if (Dm.eq(action, "save"))
        {
            datum_computer_file actual_file = backing_file?.resolve() as datum_computer_file;
            if (actual_file == null)
            {
                if (!Dm.truthy(opened_file_name))
                {
                    dialog = Dm.list(Dm.kv("type", "select"), Dm.kv("title", "Save As"), Dm.kv("confirmText", "Save"), Dm.kv("action", "saveAs"));
                    return TRUE;
                }
                actual_file = computer.find_file_by_full_name(Dm.text("[].[]", opened_file_name, FileType(dm_opened_file_type)));
            }
            if (actual_file != null && actual_file.computer != computer && actual_file.disk_host != computer.inserted_disk)
                actual_file = null;
            if (actual_file != null)
                Waiting.Detach(write_to_file(user, actual_file));
            else
                Waiting.Detach(save_file(user, opened_file_name, dm_opened_file_type));
            return TRUE;
        }
        if (Dm.eq(action, "saveAsDialog"))
        {
            dialog = Dm.list(Dm.kv("type", "select"), Dm.kv("title", "Save As"), Dm.kv("confirmText", "Save"), Dm.kv("action", "saveAs"));
            return TRUE;
        }
        if (Dm.eq(action, "saveAs") || Dm.eq(action, "overwrite"))
        {
            if (!check_dialog(action, Dm.eq(action, "saveAs") ? "select" : "confirm"))
                return dot;
            dialog = null;
            object uid = @params["uid"];
            string new_file_name = Dm.str(trim(@params["name"], MAX_MESSAGE_LEN));
            object saving_to_disk = @params["onDisk"];
            Type new_file_type = text2path(Dm.str(@params["typepath"]));
            if (new_file_type != typeof(datum_computer_file_data_paint_project) && new_file_type != typeof(datum_computer_file_image))
                return TRUE; // tg makes whatever type path the window sends; only NanoPaint's two file types are saved here
            string extension = FileType(new_file_type);
            datum_computer_file existing_file;
            if (Dm.length(new_file_name) == 0)
            {
                dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", "No name specified."));
                return TRUE;
            }
            if (Dm.truthy(saving_to_disk))
            {
                if (computer.inserted_disk is not obj_item_disk_computer disk)
                {
                    dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", Dm.text("[] - The disk has been removed.", new_file_name)));
                    return TRUE;
                }
                existing_file = Dm.truthy(uid) ? computer.find_file_by_uid(uid, disk) : computer.find_file_by_full_name(Dm.text("[].[]", new_file_name, extension), disk);
            }
            else
                existing_file = Dm.truthy(uid) ? computer.find_file_by_uid(uid) : computer.find_file_by_full_name(Dm.text("[].[]", new_file_name, extension));
            if (existing_file != null)
            {
                if (Dm.eq(action, "saveAs"))
                {
                    dialog = Dm.list(
                        Dm.kv("type", "confirm"),
                        Dm.kv("title", "Confirm Save As"),
                        Dm.kv("message", Dm.text("[] already exists. Do you want to overwrite this file?", new_file_name)),
                        Dm.kv("action", "overwrite"),
                        Dm.kv("params", Dm.list(Dm.kv("uid", uid),
                            Dm.kv("name", new_file_name),
                            Dm.kv("onDisk", saving_to_disk),
                            Dm.kv("typepath", new_file_type))));
                }
                else
                    Waiting.Detach(write_to_file(user, existing_file));
                return TRUE;
            }
            if (Dm.truthy(is_ic_filtered_for_pdas(new_file_name)) || Dm.truthy(is_soft_ic_filtered_for_pdas(new_file_name)))
            {
                dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", "The entered file name violates company policy."));
                return TRUE;
            }
            if (!Dm.truthy(filter_illegal_filename_chars(new_file_name)))
            {
                dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", Dm.text("[] - File names cannot include the following characters. \n \\ / : * ? \" < > |", new_file_name)));
                return TRUE;
            }
            Waiting.Detach(save_file(user, new_file_name, new_file_type, Dm.truthy(saving_to_disk) ? computer.inserted_disk as obj_item_disk_computer : null));
            return TRUE;
        }
        return dot;
    }

    // A file type's extension (tg's file_type::filetype)
    private static string FileType(Type file_type) =>
        file_type == null ? null : Dm.initial(file_type, (datum_computer_file f) => f.filetype) as string;

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:215
    public virtual async DmTask new_workspace(object width = null, object height = null)
    {
        current_workspace = Dm.@new<datum_sprite_editor_workspace>(width, height);
    }

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:218
    public virtual async DmTask open_file(mob user = null, object uid = null, object on_disk = null, object file_name = null, Type file_type = null)
    {
        datum_computer_file file_being_opened;
        string full_file_name = Dm.str(file_name) + FileType(file_type);
        if (Dm.truthy(on_disk))
        {
            if (computer.inserted_disk is not obj_item_disk_computer disk)
            {
                dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", Dm.text("[] - The disk has been removed.", full_file_name)));
                return;
            }
            file_being_opened = Dm.truthy(uid) ? computer.find_file_by_uid(uid, disk) : computer.find_file_by_full_name(full_file_name, disk);
        }
        else
            file_being_opened = Dm.truthy(uid) ? computer.find_file_by_uid(uid) : computer.find_file_by_full_name(full_file_name);
        if (file_being_opened == null)
        {
            dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", Dm.text("[] - The selected file could not be found", full_file_name)));
            return;
        }
        object base_supported_type = is_type_in_typecache(file_being_opened, GLOB.nanopaint_supported_filetypes);
        if (!Dm.truthy(base_supported_type))
        {
            dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", Dm.text("[] - Unsupported format", full_file_name)));
            return;
        }
        close_workspace();
        if (file_being_opened is datum_computer_file_data_paint_project project_file)
        {
            current_workspace = project_file.workspace?.copy();
            backing_file = WEAKREF(file_being_opened) as datum_weakref;
            opened_file_name = project_file.filename;
            source_photo_or_painting = project_file.source_photo_or_painting;
        }
        else if (file_being_opened is datum_computer_file_image image_file)
        {
            icon image = image_file.stored_icon;
            if (image == null) // DV843: a photo's image still coming
            {
                dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", Dm.text("[] - Invalid dimensions", file_name)));
                return;
            }
            float image_width = image.Width();
            float image_height = image.Height();
            if (image_width <= 0 || image_height <= 0)
            {
                dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", Dm.text("[] - Invalid dimensions", file_name)));
                return;
            }
            if (image_width > SANE_PHOTO_EDITING_SIZE_LIMIT || image_height > SANE_PHOTO_EDITING_SIZE_LIMIT)
            {
                dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", Dm.text("[] - Too large", file_name)));
                return;
            }
            current_workspace = Dm.@new<datum_sprite_editor_workspace>(image_width, image_height);
            fill_grid_from_icon(current_workspace.get_first_layer_pixel_data(), image);
            source_photo_or_painting = image_file.source_photo_or_painting;
        }
        dm_opened_file_type = base_supported_type as Type;
    }

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:259
    public virtual async DmTask write_to_file(mob user = null, datum_computer_file file = null)
    {
        if (current_workspace == null) // tg: a runtime on a closed workspace
            return;
        if (file is datum_computer_file_data_paint_project project_file)
        {
            project_file.workspace = current_workspace.copy();
            project_file.set_source(source_photo_or_painting);
            backing_file = WEAKREF(project_file) as datum_weakref;
        }
        else if (file is datum_computer_file_image image_file)
        {
            image_file.stored_icon = current_workspace.to_icon() as icon;
            image_file.image_name = null;
            image_file.assign_path();
            image_file.ref_appearance = null;
            image_file.assign_ref_appearance();
            image_file.set_source(source_photo_or_painting);
            if (!Dm.truthy(source_photo_or_painting))
            {
                image_file.author_ckey = user?.ckey;
                message_admins(Dm.text("[] has saved a custom image to [] as [].[].", ADMIN_LOOKUP(user), computer, file.filename, file.filetype));
                // log_player_image_creation("[key_name(user)] has saved a custom image to ...", user, image_file.stored_icon): the logs' seam (D332)
            }
        }
    }

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:281
    public virtual async DmTask save_file(mob user = null, object name = null, Type file_type = null, obj_item_disk_computer target_disk = null)
    {
        if (file_type == null) // tg: new null is a runtime
            return;
        datum_computer_file file = Dm.@new(file_type) as datum_computer_file;
        file.filename = Dm.str(name);
        object file_stored;
        if (target_disk != null)
            file_stored = target_disk.add_file(file);
        else
            file_stored = computer.store_file(file);
        if (Dm.truthy(file_stored))
            await write_to_file(user, file);
        else
        {
            dialog = Dm.list(Dm.kv("type", "error"), Dm.kv("message", Dm.text("[] - Unable to save file", name)));
            SStgui.update_uis(computer);
        }
    }

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:295
    public virtual void close_workspace()
    {
        backing_file = null;
        opened_file_name = null;
        dm_opened_file_type = null;
        current_workspace = null;
        source_photo_or_painting = null;
        source_on_undo_all = null;
        palette = Dm.list();
        current_color = "#ffffffff";
    }

    // tg: code/modules/modular_computers/file_system/programs/nanopaint.dm:305
    public override object kill_program(mob user = null)
    {
        close_workspace();
        return base.kill_program(user);
    }
}
