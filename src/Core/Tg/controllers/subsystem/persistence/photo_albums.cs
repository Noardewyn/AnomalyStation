// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/photo_albums.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.
public partial class datum_controller_subsystem_persistence
{
    /// Removes the identifier of a persistent photo frame from the json.
    // tg: code/controllers/subsystem/persistence/photo_albums.dm:2
    public virtual void remove_photo_frames(object identifier)
    {
        DmFileRef frame_path = Dm.file("data/photo_frames.json");
        if (!Dm.truthy(fexists(frame_path)))
            return;

        object frame_json = Dm.json_decode(file2text(frame_path));
        (frame_json as DmList)?.Remove(identifier);

        frame_json = Dm.json_encode(frame_json);
        fdel(frame_path);
        Dm.output_to(frame_path, frame_json);
    }

    ///Loads photo albums, and populates them; also loads and applies frames to picture frames.
    // tg: code/controllers/subsystem/persistence/photo_albums.dm:15
    public virtual void load_photo_persistence()
    {
        photo_albums_database = Dm.@new<datum_json_database>("data/photo_albums.json");
        foreach (obj_item_storage_photo_album album in Dm.each<obj_item_storage_photo_album>(queued_photo_albums))
        {
            if (album.persistence_id == null)
                continue;

            object album_data = photo_albums_database.get_key(album.persistence_id);
            if (album_data != null)
                album.populate_from_id_list(album_data as DmList);
        }

        photo_frames_database = Dm.@new<datum_json_database>("data/photo_frames.json");
        foreach (obj_structure_sign_picture_frame frame in Dm.each<obj_structure_sign_picture_frame>(queued_photo_frames))
        {
            if (frame.persistence_id == null)
                continue;

            object frame_data = photo_frames_database.get_key(frame.persistence_id);
            if (frame_data != null)
                frame.load_from_id(frame_data);
        }

        queued_photo_albums = null;
        queued_photo_frames = null;
    }
}
