// Translated from tgstation (snapshot 1d99bd7f): code/modules/modular_computers/file_system/image_file.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: NtOS's PNG files, a photo's or a painting's picture kept on a computer or a disk (the camera app, a scanned photo,
// NanoPaint, the portrait printer, the virtual pet's photos), printed by the file manager. The var block is generated (D111).
// DEVIATION(DV843): a photo's image is rendered by its photographer's client and comes a moment after the photo (DV685), so a file
// made from a picture whose image has not come yet waits for it (dm_await_picture) and takes it when it comes, where tg's file would
// stay empty. The image's reference in a window is its resource, which the client draws (tg wraps the icon in an appearance for
// tgui's byond:// reference); the asset transport is the client's (DV44), so an image's asset name leads to the image's resource
// (dm_register_picture_asset, the messenger's photos).

/**
 * PNG file type
 * Stores an image which can be used by other programs.
 */
// tg: code/modules/modular_computers/file_system/image_file.dm:6
public partial class datum_computer_file_image : datum_computer_file
{
    /// <summary>DV843: the picture whose image this file waits for (its image is still being rendered), null when it waits for none.</summary>
    public datum_picture dm_awaited_picture;

    // tg: code/modules/modular_computers/file_system/image_file.dm:21
    [DmParams("stored_icon", "image_name", "display_name", "source_photo_or_painting")]
    public override async DmTask New(params object[] __extra)
    {
        icon stored_icon = Dm.arg(__extra, 0) as icon;
        object image_name = Dm.arg(__extra, 1);
        object display_name = Dm.arg(__extra, 2);
        object source_photo_or_painting = Dm.arg(__extra, 3);
        await base.New();
        if (stored_icon == null)
            return;
        filename = Dm.text("[] ([])", display_name, uid);
        this.stored_icon = stored_icon;
        this.image_name = image_name;
        set_source(source_photo_or_painting);
    }

    // tg: code/modules/modular_computers/file_system/image_file.dm:30
    public override object Destroy(float? force = null)
    {
        source_photo_or_painting = null;
        dm_awaited_picture?.dm_awaiting_files?.Remove(this);
        dm_awaited_picture = null;
        return base.Destroy(force);
    }

    // tg: code/modules/modular_computers/file_system/image_file.dm:34
    public override void on_install(datum_computer_file source = null, obj_item_modular_computer computer_installing = null, mob user = null)
    {
        base.on_install(source, computer_installing, user);
        assign_path();
        assign_ref_appearance();
    }

    /// Assigns an asset path to the stored image, for use in the UI.
    // tg: code/modules/modular_computers/file_system/image_file.dm:40
    public virtual void assign_path()
    {
        if (stored_icon == null)
            return;
        if (image_name != null)
            return;
        image_name = SSmodular_computers.get_next_picture_name();
        dm_register_picture_asset(image_name, stored_icon); // SSassets.transport.register_asset(image_name, stored_icon)
    }

    // tg: code/modules/modular_computers/file_system/image_file.dm:48
    public virtual void assign_ref_appearance()
    {
        if (ref_appearance != null)
            return;
        if (stored_icon == null) // DV843: the image is still coming
            return;
        ref_appearance = mutable_appearance(stored_icon) as mutable_appearance;
    }

    // DEVIATION(DV843): tg's REF(ref_appearance.appearance); the client draws the image from its resource
    // tg: code/modules/modular_computers/file_system/image_file.dm:53
    public virtual object get_image_ref()
    {
        return stored_icon?.dm_resource();
    }

    // tg: code/modules/modular_computers/file_system/image_file.dm:56
    public override datum_computer_file clone(object rename = null)
    {
        datum_computer_file_image temp = base.clone(rename) as datum_computer_file_image;
        temp.stored_icon = stored_icon;
        temp.ref_appearance = ref_appearance;
        temp.image_name = image_name;
        temp.source_photo_or_painting = source_photo_or_painting;
        temp.author_ckey = author_ckey;
        if (dm_awaited_picture != null) // DV843: the copy waits for the image too
            temp.dm_await_picture(dm_awaited_picture, null);
        return temp;
    }

    /// Assign this file's backing datum
    // tg: code/modules/modular_computers/file_system/image_file.dm:66
    public virtual void set_source(object new_source = null)
    {
        source_photo_or_painting = new_source;
        if (new_source is datum_picture source_picture)
            author_ckey = source_picture.author_ckey;
        if (new_source is datum_painting source_painting)
            author_ckey = source_painting.creator_ckey;
    }

    /// <summary>
    /// DV843: this file was made from <paramref name="picture"/> before its image came (a photo is rendered by its photographer's client,
    /// DV685): it takes tg's name now (<paramref name="display_name"/>, unless null) and the image when the picture develops.
    /// </summary>
    public void dm_await_picture(datum_picture picture, object display_name)
    {
        if (picture == null)
            return;
        if (display_name != null)
            filename = Dm.text("[] ([])", display_name, uid);
        dm_awaited_picture = picture;
        picture.dm_awaiting_files ??= Dm.list();
        picture.dm_awaiting_files.Add(this);
    }

    /// <summary>
    /// The port's form of <c>new /datum/computer_file/image(picture.picture_image, display_name = picture.picture_name, ...)</c> (the display
    /// name is the picture's unless given): the file of a photo's picture, which waits for the picture's image when it has not come yet (DV843).
    /// </summary>
    public static datum_computer_file_image dm_of_picture(datum_picture picture, object source_photo_or_painting = null, object display_name = null)
    {
        display_name ??= picture.picture_name;
        var image_file = Dm.@new<datum_computer_file_image>(picture.picture_image, Dm.named("display_name", display_name), Dm.named("source_photo_or_painting", source_photo_or_painting));
        if (picture.picture_image == null)
        {
            image_file.dm_await_picture(picture, display_name);
            image_file.set_source(source_photo_or_painting);
        }
        return image_file;
    }

    /// <summary>
    /// DV843: tg's <c>SSassets.transport.register_asset(name, icon)</c> for an NtOS picture: the world keeps the icon by its asset name, so
    /// <see cref="dm_picture_asset_url"/> finds the picture a messenger's photo names (the asset transport is the client's, DV44).
    /// </summary>
    public static void dm_register_picture_asset(object name, icon picture)
    {
        if (name == null || picture == null)
            return;
        GLOB.dm_picture_assets ??= Dm.list();
        GLOB.dm_picture_assets[name] = picture;
    }

    /// <summary>
    /// DV843: tg's <c>SSassets.transport.get_asset_url(name)</c> for an NtOS picture: the picture's resource, which the client draws; null
    /// for a name no picture was registered under (a rigged message's fake photo).
    /// </summary>
    public static string dm_picture_asset_url(object name)
    {
        if (name == null || GLOB.dm_picture_assets == null)
            return null;
        return (GLOB.dm_picture_assets[name] as icon)?.dm_resource();
    }

    /// <summary>DV843: <paramref name="picture"/>'s image came (PhotoSeam.Develop): the files waiting for it take it.</summary>
    public static void dm_picture_developed(datum_picture picture)
    {
        if (picture?.dm_awaiting_files == null)
            return;
        foreach (datum_computer_file_image file in Dm.each<datum_computer_file_image>(picture.dm_awaiting_files))
        {
            if (file.gc_destroyed != null)
                continue;
            file.dm_awaited_picture = null;
            file.stored_icon = picture.picture_image;
            if (file.computer != null || file.disk_host != null)
            {
                file.assign_path();
                file.assign_ref_appearance();
            }
        }
        picture.dm_awaiting_files = null;
    }
}

public partial class datum_controller_global_vars
{
    /// <summary>DV843: the NtOS pictures by their asset name (tg's asset cache of the image files' register_asset).</summary>
    public DmList dm_picture_assets;
}

public partial class datum_picture
{
    /// <summary>DV843: the NtOS image files made from this picture before its image came, which take it when it does.</summary>
    public DmList dm_awaiting_files;
}
