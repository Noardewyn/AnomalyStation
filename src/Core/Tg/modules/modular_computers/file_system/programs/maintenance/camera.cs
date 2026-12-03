// Translated from tgstation (snapshot 1d99bd7f): code/modules/modular_computers/file_system/programs/maintenance/camera.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the PDA's Camera app (a maintenance program, from a maintenance disk): a right click with the PDA snaps a photo with
// its built-in camera, which the app shows, names, saves as an image file or prints on the PDA's paper, with its NtosCamera window.
// DEVIATION(DV843): the window's photo is the picture's image resource, read when the window updates (tg keeps icon2base64 of the
// image from the moment of the shot; the port's image comes from the photographer's client a moment later, DV685). The var blocks are
// generated (D111).

// tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:1
public partial class datum_computer_file_program_maintenance_camera : datum_computer_file_program_maintenance
{
    // the trims' lengths are tg's PREVENT_CHARACTER_TRIM_LOSS(n), n + 1 (__DEFINES/text.dm:65)

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:36
    public override void on_install(datum_computer_file source = null, obj_item_modular_computer computer_installing = null, mob user = null)
    {
        base.on_install(source, computer_installing, user);
        internal_camera = Dm.@new<obj_item_camera_app>(computer);
        RegisterSignal(internal_camera, COMSIG_CAMERA_IMAGE_CAPTURED, nameof(on_image_captured));
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:41
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref internal_camera);
        QDEL_NULL(ref internal_picture);
        return base.Destroy(force);
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:46
    public override async DmTask<object> tap(atom tapped_atom = null, mob_living user = null, DmList modifiers = null)
    {
        object dot = await base.tap(tapped_atom, user, modifiers);
        take_picture(user, get_turf(tapped_atom));
        return dot;
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:50
    public override async DmTask on_made_active_program(mob user = null)
    {
        RegisterSignal(computer, COMSIG_RANGED_ITEM_INTERACTING_WITH_ATOM_SECONDARY, nameof(on_computer_ranged_interact));
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:53
    public override object kill_program(mob user = null)
    {
        object dot = base.kill_program(user);
        UnregisterSignal(computer, COMSIG_RANGED_ITEM_INTERACTING_WITH_ATOM_SECONDARY);
        QDEL_NULL(ref internal_picture);
        return dot;
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:58
    public override object background_program(mob user = null)
    {
        object dot = base.background_program(user);
        UnregisterSignal(computer, COMSIG_RANGED_ITEM_INTERACTING_WITH_ATOM_SECONDARY);
        return dot;
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:62
    [SignalHandler]
    public virtual void on_computer_ranged_interact(datum _source = null, mob user = null, atom target = null, DmList modifiers = null)
    {
        take_picture(user, get_turf(target));
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:66
    public virtual void take_picture(mob user = null, turf target = null)
    {
        internal_camera.see_ghosts = Dm.locate_type(typeof(datum_computer_file_program_maintenance_spectre_meter), computer.stored_files) != null ? CAMERA_SEE_GHOSTS_BASIC : CAMERA_NO_GHOSTS;
        internal_camera.attempt_picture(target, user);
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:70
    [SignalHandler]
    public virtual void on_image_captured(datum cam = null, atom target = null, atom user = null, datum_picture picture = null)
    {
        QDEL_NULL(ref internal_picture);
        internal_picture = picture;
        internal_picture_icon = null; // icon2base64(internal_picture.picture_image): DV843, ui_data reads the image when it has come
        current_picture_name = null;
        current_picture_desc = null;
        current_picture_caption = null;
        can_edit_metadata = TRUE;
        picture_number++;
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:82
    public virtual void commit_metadata()
    {
        if (!Dm.truthy(can_edit_metadata))
            return;
        internal_picture.picture_name = Dm.str(current_picture_name);
        internal_picture.picture_desc = Dm.text("[] - []", current_picture_desc, internal_picture.picture_desc);
        internal_picture.caption = current_picture_caption;
        can_edit_metadata = FALSE;
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:89
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        return Dm.list(
            Dm.kv("maxNameLength", 32),
            Dm.kv("maxDescLength", 128),
            Dm.kv("maxCaptionLength", 256),
            Dm.kv("printCost", 1),
            Dm.kv("minSize", 2),
            Dm.kv("maxSize", CAMERA_PICTURE_SIZE_HARD_LIMIT));
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:98
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();

        if (internal_picture != null)
        {
            data["photo"] = internal_picture.picture_image?.dm_resource(); // DEVIATION(DV843): tg's internal_picture_icon, a base64 PNG
            data["canEditMetadata"] = can_edit_metadata;
            data["name"] = current_picture_name;
            data["desc"] = current_picture_desc;
            data["caption"] = current_picture_caption;
            data["storedPaper"] = computer.stored_paper;
        }

        data["width"] = internal_camera.picture_size_x;
        data["height"] = internal_camera.picture_size_y;
        data["size"] = Dm.text("[]x[]", 2 * Dm.num(internal_camera.picture_size_x) - 1, 2 * Dm.num(internal_camera.picture_size_y) - 1); // APERTURE_TO_METERS

        return data;
    }

    // tg: code/modules/modular_computers/file_system/programs/maintenance/camera.dm:114
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        mob user = ui?.user ?? usr;

        if (Dm.eq(action, "adjustWidth"))
        {
            object new_size = text2num(@params["value"]);
            if (!Dm.truthy(new_size))
                return null;
            return await internal_camera.adjust_zoom(desired_x: new_size);
        }
        if (Dm.eq(action, "adjustHeight"))
        {
            object new_size = text2num(@params["value"]);
            if (!Dm.truthy(new_size))
                return null;
            return await internal_camera.adjust_zoom(desired_y: new_size);
        }
        if (Dm.eq(action, "setName"))
        {
            if (!(internal_picture != null && Dm.truthy(can_edit_metadata)))
                return FALSE;
            current_picture_name = trim(@params["value"], 32 + 1);
            return TRUE;
        }
        if (Dm.eq(action, "setDesc"))
        {
            if (!(internal_picture != null && Dm.truthy(can_edit_metadata)))
                return null;
            current_picture_desc = trim(@params["value"], 128 + 1);
            return TRUE;
        }
        if (Dm.eq(action, "setCaption"))
        {
            if (!(internal_picture != null && Dm.truthy(can_edit_metadata)))
                return null;
            current_picture_caption = trim(@params["value"], 256 + 1);
            return TRUE;
        }
        if (Dm.eq(action, "savePhoto"))
        {
            if (internal_picture == null)
                return null;
            object display_name = Dm.truthy(internal_picture.picture_name) ? internal_picture.picture_name : Dm.text("photo[]", picture_number);
            datum_computer_file_image photo_file = datum_computer_file_image.dm_of_picture(internal_picture, internal_picture, display_name);
            // tg's own inverted check: a stored file returns here, and the name and description are committed only when it was not
            if (Dm.truthy(computer.store_file(photo_file, user)))
                return FALSE;
            commit_metadata();
            return TRUE;
        }
        if (Dm.eq(action, "printPhoto"))
        {
            if (internal_picture == null)
                return FALSE;
            if (Dm.num(computer.stored_paper) < PHOTO_PAPER_COST)
                return FALSE;
            commit_metadata();
            obj_item_photo new_photo = Dm.@new<obj_item_photo>(computer.physical.drop_location());
            await new_photo.set_picture(internal_picture, TRUE, TRUE);
            await user.put_in_hands(new_photo);
            playsound(computer.physical, Dm.resource("sound/machines/printer.ogg"), 100, TRUE);
            computer.stored_paper = Dm.num(computer.stored_paper) - 1;
            computer.visible_message(span_notice(I18n.T("\\The [] prints out a paper.", computer)));
            return TRUE;
        }
        return dot;
    }
}
