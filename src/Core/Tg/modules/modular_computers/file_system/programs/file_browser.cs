// Translated from tgstation (snapshot 1d99bd7f): code/modules/modular_computers/file_system/programs/file_browser.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the File Manager app: deleting, renaming and copying files (the inserted computer disk's too), the alerts' mute,
// printing an image file on photo paper or a canvas (GLOB.print_types and its callbacks), and its NtosFileManager window. The var
// block is generated (D111).
// DEVIATION(DV842): photo paper's sizes are the port's photos' (PhotoSeam.PixelsPerTile, 64 pixels a metre; tg's ICON_SIZE, 32), so a
// photo prints whole on the paper of its focal length. The server draws a printout's picture itself, a PNG of the paper's size, white,
// with the image laid over it at the offset (tg's icon_transformer: scale, blend the white and the image, ICON_OVERLAY at x + 1,
// y + 1): the server reads the pixels of no icon but the PNGs the world made (D104). Only the print type's own item is printed (tg
// makes whatever type path the window sends).

public partial class datum_controller_global_vars
{
    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:1  GLOBAL_LIST_INIT(print_types, init_print_types())
    public DmList print_types;

    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:1  (GLOBAL_LIST_INIT, __DEFINES/_globals.dm)
    public virtual void InitGlobalprint_types()
    {
        print_types = init_print_types();
        Dm.append(ref gvars_datum_init_order, "print_types");
    }
}

public static partial class GlobalProcs
{
    // tg: code/__DEFINES/camera.dm:3  #define APERTURE_TO_METERS(value)(2 * value - 1)
    private static float APERTURE_TO_METERS(float value) => 2 * value - 1;

    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:3
    public static DmList init_print_types()
    {
        DmList print_types = Dm.list();
        foreach (Type canvas_type in Dm.each_cast<Type>(typesof(typeof(obj_item_canvas))))
        {
            object width = Dm.initial(canvas_type, (obj_item_canvas c) => c.width);
            object height = Dm.initial(canvas_type, (obj_item_canvas c) => c.height);
            LAZYADDASSOC(ref print_types, Dm.text("[]x[]", width, height), Dm.list(
                Dm.kv("displayText", Dm.text("Canvas ([]x[])", width, height)),
                Dm.kv("typepath", canvas_type),
                Dm.kv("width", width),
                Dm.kv("height", height),
                Dm.kv("check_callback", Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(check_can_print_canvas))),
                Dm.kv("prepare_callback", Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(prepare_canvas_from_file)))));
        }
        for (int size = 1; size <= CAMERA_PICTURE_SIZE_HARD_LIMIT; size++)
        {
            float meters = APERTURE_TO_METERS(size);
            float width = PhotoSeam.PixelsPerTile * meters; // DEVIATION(DV842): tg's ICON_SIZE_X * meters
            float height = PhotoSeam.PixelsPerTile * meters; // DEVIATION(DV842): tg's ICON_SIZE_Y * meters
            LAZYADDASSOC(ref print_types, Dm.text("[]x[]", width, height), Dm.list(
                Dm.kv("displayText", Dm.text("Photo Paper ([]m focal length)", meters)),
                Dm.kv("typepath", typeof(obj_item_photo)),
                Dm.kv("width", width),
                Dm.kv("height", height),
                Dm.kv("check_callback", Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(check_can_print_photo))),
                Dm.kv("prepare_callback", Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(prepare_photo_from_file)))));
        }
        return print_types;
    }

    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:30
    public static object check_can_print_canvas(object _typepath = null, object _image_file = null, obj_item_modular_computer computer = null, mob user = null)
    {
        if (!Dm.truthy(Dm.bitand(computer.hardware_flag, PROGRAM_CONSOLE)))
        {
            to_chat(user, span_notice(I18n.T("Printing error: Canvas printing is only supported on stationary consoles.")));
            return FALSE;
        }
        if (Dm.num(computer.stored_paper) < CANVAS_PAPER_COST)
        {
            to_chat(user, span_notice(I18n.T("Printing error: Your printer needs at least [] paper to print a canvas.", CANVAS_PAPER_COST)));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:39
    public static async DmTask prepare_canvas_from_file(obj_item_canvas canvas = null, datum_computer_file_image image_file = null, obj_item_modular_computer computer = null, object width = null, object height = null, object x = null, object y = null)
    {
        computer.stored_paper = Dm.num(computer.stored_paper) - CANVAS_PAPER_COST;
        if (image_file.source_photo_or_painting is datum_painting source_painting)
        {
            icon painting_icon = source_painting.get_icon();
            if (Dm.eq(width, painting_icon.Width()) && Dm.eq(height, painting_icon.Height()) && !Dm.truthy(x) && !Dm.truthy(y))
            {
                source_painting.fill_canvas(canvas);
                return;
            }
        }
        canvas.fill_grid_from_icon(dm_print_icon(image_file.stored_icon, width, height, x, y));
        canvas.painting_metadata.medium = "Digital Art";
        canvas.used = TRUE;
        await canvas.update_icon();
    }

    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:60
    public static object check_can_print_photo(object _typepath = null, object _image_file = null, obj_item_modular_computer computer = null, mob user = null)
    {
        if (Dm.num(computer.stored_paper) < PHOTO_PAPER_COST)
        {
            to_chat(user, span_notice(I18n.T("Printing error: Your printer needs at least [] paper to print a photo.", PHOTO_PAPER_COST)));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:66
    public static async DmTask prepare_photo_from_file(obj_item_photo photo = null, datum_computer_file_image image_file = null, obj_item_modular_computer computer = null, object width = null, object height = null, object x = null, object y = null)
    {
        computer.stored_paper = Dm.num(computer.stored_paper) - PHOTO_PAPER_COST;
        icon photo_image = image_file.stored_icon;
        float image_width = photo_image.Width();
        float image_height = photo_image.Height();
        if (image_file.source_photo_or_painting is datum_picture source_photo && Dm.eq(width, image_width) && Dm.eq(height, image_height) && !Dm.truthy(x) && !Dm.truthy(y))
        {
            await photo.set_picture(source_photo, TRUE, TRUE);
            return;
        }
        // DV842: the picture's size is in tg's 32 pixels a tile, the paper's in the photos' 64
        var new_photo = Dm.@new<datum_picture>(image_file.filename, Dm.named("desc", I18n.T("A printout of a digital image.")), Dm.named("image", dm_print_icon(photo_image, width, height, x, y)),
            Dm.named("size_x", Dm.num(width) * ICON_SIZE_X / PhotoSeam.PixelsPerTile), Dm.named("size_y", Dm.num(height) * ICON_SIZE_Y / PhotoSeam.PixelsPerTile), Dm.named("autogenerate_icon", TRUE), Dm.named("author_ckey_", image_file.author_ckey));
        image_file.source_photo_or_painting = new_photo;
        await photo.set_picture(new_photo, TRUE, TRUE);
    }

    /// <summary>
    /// DV842: tg's printout picture (file_browser.dm:47-52 and :76-81: a blank icon scaled to <paramref name="width"/> x <paramref name="height"/>,
    /// white blended over it, then the image with ICON_OVERLAY at <paramref name="x"/> + 1, <paramref name="y"/> + 1, 1, 1 being the lower left),
    /// drawn by the server as a PNG the world keeps (its runtime resources), so its pixels can be read and every client is sent it.
    /// </summary>
    public static icon dm_print_icon(icon image, object width, object height, object x, object y)
    {
        int w = Math.Max(1, (int)Dm.num(width)), h = Math.Max(1, (int)Dm.num(height));
        int ox = (int)Dm.num(x), oy = (int)Dm.num(y);
        var rgba = new uint[w * h];
        Array.Fill(rgba, 0xFFFFFFFFu);
        string path = (image?.dm_file as DmResource)?.Path;
        if (path != null && DmWorldState.Current.RuntimeResources.TryGetValue(path, out byte[] png))
        {
            (int iw, int ih, uint[] pixels) = DmPng.Decode(png);
            for (int row = 0; row < ih; row++) // row 0 is the top of the image
            {
                int ty = h - 1 - (ih - 1 - row + oy); // the image's lower left pixel lands on the paper's (ox + 1, oy + 1)
                if (ty < 0 || ty >= h)
                    continue;
                for (int col = 0; col < iw; col++)
                {
                    int tx = col + ox;
                    if (tx < 0 || tx >= w)
                        continue;
                    rgba[ty * w + tx] = Over(pixels[row * iw + col], rgba[ty * w + tx]);
                }
            }
        }
        byte[] made = DmPng.Encode(w, h, rgba);
        string key = DmShim.icon.RuntimePrefix + Convert.ToHexString(System.Security.Cryptography.MD5.HashData(made)).ToLowerInvariant() + ".png";
        DmWorldState.Current.AddRuntimeResource(key, made);
        return Dm.icon(Dm.resource(key));
    }

    // A pixel (RGBA, 8 bits each) laid over an opaque one, as BYOND's ICON_OVERLAY blends
    private static uint Over(uint top, uint under)
    {
        uint a = top & 0xFF;
        if (a == 255)
            return top;
        if (a == 0)
            return under;
        uint Mix(int shift) => (((top >> shift) & 0xFF) * a + ((under >> shift) & 0xFF) * (255 - a) + 127) / 255;
        return Mix(24) << 24 | Mix(16) << 16 | Mix(8) << 8 | 0xFF;
    }
}

// tg: code/modules/modular_computers/file_system/programs/file_browser.dm:96
public partial class datum_computer_file_program_filemanager : datum_computer_file_program
{
    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:101
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        await base.ui_act(action, @params, ui, state);
        if (Dm.eq(action, "PRG_deletefile"))
        {
            datum_computer_file file = computer.find_file_by_name(@params["name"]);
            if (file == null || Dm.truthy(file.undeletable))
                return null;
            computer.remove_file(file);
            return TRUE;
        }
        if (Dm.eq(action, "PRG_renamefile"))
        {
            datum_computer_file file = computer.find_file_by_name(@params["name"]);
            if (file == null)
                return null;
            object newname = trim(@params["new_name"], MAX_MESSAGE_LEN);
            if (Dm.length(newname) == 0 || !Dm.truthy(filter_filename_pda(newname)))
            {
                playsound(computer, Dm.resource("sound/machines/terminal/terminal_error.ogg"), 25, FALSE);
                return null;
            }
            file.filename = Dm.str(newname);
            return TRUE;
        }
        if (Dm.eq(action, "PRG_usbdeletefile"))
        {
            if (computer.inserted_disk is not obj_item_disk_computer disk)
                return null;
            datum_computer_file file = computer.find_file_by_name(@params["name"], disk);
            if (file == null || Dm.truthy(file.undeletable))
                return null;
            disk.remove_file(file);
            return TRUE;
        }
        if (Dm.eq(action, "PRG_usbrenamefile"))
        {
            if (computer.inserted_disk is not obj_item_disk_computer disk)
                return null;
            datum_computer_file file = computer.find_file_by_name(@params["name"], disk);
            if (file == null)
                return null;
            object newname = trim(@params["new_name"], MAX_MESSAGE_LEN);
            if (Dm.length(newname) == 0 || !Dm.truthy(filter_filename_pda(newname)))
            {
                playsound(computer, Dm.resource("sound/machines/terminal/terminal_error.ogg"), 25, FALSE);
                return null;
            }
            file.filename = Dm.str(newname);
            return TRUE;
        }
        if (Dm.eq(action, "PRG_copytousb"))
        {
            if (computer.inserted_disk is not obj_item_disk_computer disk)
                return null;
            datum_computer_file F = computer.find_file_by_name(@params["name"]);
            if (F == null)
                return null;
            if (computer.find_file_by_name(@params["name"], disk) != null)
                return null;
            datum_computer_file C = F.clone(FALSE);
            disk.add_file(C);
            return TRUE;
        }
        if (Dm.eq(action, "PRG_copyfromusb"))
        {
            if (computer.inserted_disk is not obj_item_disk_computer disk)
                return null;
            datum_computer_file F = computer.find_file_by_name(@params["name"], disk);
            if (F == null)
                return null;
            if (!Dm.truthy(computer.can_store_file(F)))
                return FALSE;
            datum_computer_file C = F.clone(FALSE);
            computer.store_file(C, usr);
            return TRUE;
        }
        if (Dm.eq(action, "PRG_togglesilence"))
        {
            if (!(computer.find_file_by_name(@params["name"]) is datum_computer_file_program binary))
                return null;
            binary.alert_silenced = !Dm.truthy(binary.alert_silenced) ? TRUE : FALSE;
        }
        if (Dm.eq(action, "PRG_usbprint"))
        {
            if (computer.inserted_disk is not obj_item_disk_computer disk)
                return null;
            if (!(computer.find_file_by_name(@params["name"], disk) is datum_computer_file_image picture))
                return null;
            await try_print(picture, @params["width"], @params["height"], @params["offsetX"], @params["offsetY"], @params["typepath"], usr);
        }
        if (Dm.eq(action, "PRG_print"))
        {
            if (!(computer.find_file_by_name(@params["name"]) is datum_computer_file_image picture))
                return null;
            await try_print(picture, @params["width"], @params["height"], @params["offsetX"], @params["offsetY"], @params["typepath"], usr);
        }
        return null;
    }

    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:180
    public virtual async DmTask try_print(datum_computer_file_image picture = null, object width = null, object height = null, object offset_x = null, object offset_y = null, object typepath = null, mob user = null)
    {
        DmList print_type = GLOB.print_types[Dm.text("[]x[]", width, height)] as DmList;
        if (Dm.length(print_type) == 0)
            return;
        if (picture.stored_icon == null) // DV843: the image is still coming
            return;
        float image_width = picture.stored_icon.Width();
        float image_height = picture.stored_icon.Height();
        float min_offset_x = Math.Min(Dm.num(width) - image_width, 0);
        float max_offset_x = Math.Max(Dm.num(width) - image_width, 0);
        float min_offset_y = Math.Min(Dm.num(height) - image_height, 0);
        float max_offset_y = Math.Max(Dm.num(height) - image_height, 0);
        if (!ISINRANGE(Dm.num(offset_x), min_offset_x, max_offset_x) || !ISINRANGE(Dm.num(offset_y), min_offset_y, max_offset_y))
            return;
        Type path = text2path(Dm.str(typepath));
        // DEVIATION(DV842): only the print type's own item is printed (tg makes whatever type path the window sends)
        if (path == null || path != print_type["typepath"] as Type)
            return;
        datum_callback check_callback = print_type["check_callback"] as datum_callback;
        if (!Dm.truthy(await check_callback.Invoke(path, picture, computer, user)))
            return;
        obj_item printed_item = Dm.@new(path, computer.physical.drop_location()) as obj_item;
        datum_callback prepare_callback = print_type["prepare_callback"] as datum_callback;
        await prepare_callback.Invoke(printed_item, picture, computer, width, height, offset_x, offset_y);
        if (user != null)
            await user.put_in_hands(printed_item);
        playsound(computer.physical, Dm.resource("sound/machines/printer.ogg"), 100, TRUE);
    }

    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:202
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        DmList print_types = Dm.list();
        foreach (object dimensions in Dm.each(GLOB.print_types))
        {
            DmList types_for_dimensions = GLOB.print_types[dimensions] as DmList;
            object typepath = types_for_dimensions["typepath"];
            if (ispath(typepath, typeof(obj_item_canvas)) && !Dm.truthy(Dm.bitand(computer.hardware_flag, PROGRAM_CONSOLE)))
                continue;
            Dm.append(ref print_types, Dm.list(Dm.list(
                Dm.kv("displayText", types_for_dimensions["displayText"]),
                Dm.kv("typepath", Dm.text("[]", typepath)),
                Dm.kv("width", types_for_dimensions["width"]),
                Dm.kv("height", types_for_dimensions["height"]))));
        }
        return Dm.list(Dm.kv("printTypes", print_types));
    }

    // tg: code/modules/modular_computers/file_system/programs/file_browser.dm:216
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        if (Dm.truthy(error))
            data["error"] = error;
        if (computer == null)
            data["error"] = I18n.T("I/O ERROR: Unable to access hard drive.");
        else
        {
            DmList files = Dm.list();
            foreach (datum_computer_file F in Dm.each<datum_computer_file>(computer.stored_files))
            {
                object noisy = FALSE;
                object silenced = FALSE;
                object printable = FALSE;
                object image_width = 0;
                object image_height = 0;
                object image_ref = null;
                if (F is datum_computer_file_program binary)
                {
                    noisy = binary.alert_able;
                    silenced = binary.alert_silenced;
                }
                if (F is datum_computer_file_image picture_file && picture_file.stored_icon != null) // DV843: not while its image is coming
                {
                    printable = TRUE;
                    image_width = picture_file.stored_icon.Width();
                    image_height = picture_file.stored_icon.Height();
                    image_ref = picture_file.get_image_ref();
                }
                Dm.append(ref files, Dm.list(Dm.list(
                    Dm.kv("name", F.filename),
                    Dm.kv("type", F.filetype),
                    Dm.kv("size", F.size),
                    Dm.kv("undeletable", F.undeletable),
                    Dm.kv("alert_able", noisy),
                    Dm.kv("alert_silenced", silenced),
                    Dm.kv("printable", printable),
                    Dm.kv("image_ref", image_ref),
                    Dm.kv("image_width", image_width),
                    Dm.kv("image_height", image_height))));
            }
            data["files"] = files;
            if (computer.inserted_disk is obj_item_disk_computer disk)
            {
                data["usbconnected"] = TRUE;
                DmList usbfiles = Dm.list();
                foreach (datum_computer_file F in Dm.each<datum_computer_file>(disk.stored_files))
                {
                    object printable = FALSE;
                    object image_width = 0;
                    object image_height = 0;
                    object image_ref = null;
                    if (F is datum_computer_file_image picture_file && picture_file.stored_icon != null) // DV843: not while its image is coming
                    {
                        printable = TRUE;
                        image_width = picture_file.stored_icon.Width();
                        image_height = picture_file.stored_icon.Height();
                        image_ref = picture_file.get_image_ref();
                    }
                    Dm.append(ref usbfiles, Dm.list(Dm.list(
                        Dm.kv("name", F.filename),
                        Dm.kv("type", F.filetype),
                        Dm.kv("size", F.size),
                        Dm.kv("undeletable", F.undeletable),
                        Dm.kv("printable", printable),
                        Dm.kv("image_ref", image_ref),
                        Dm.kv("image_width", image_width),
                        Dm.kv("image_height", image_height))));
                }
                data["usbfiles"] = usbfiles;
            }
        }

        return data;
    }
}
