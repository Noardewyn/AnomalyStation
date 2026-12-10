// Translated from tgstation (snapshot 1d99bd7f): code/modules/photography/_pictures.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The picture, its small icon and its copies; its image is the photographer's client's render (DV685, PhotoSeam). A camera's picture is
// logged to data/picture_logs/ (with LOG_PICTURES and PICTURE_LOGGING_CAMERA) once its image has come, and the frames and albums kept
// between rounds load their photos back from there by the picture's id. The var blocks are generated.

// tg: code/modules/photography/_pictures.dm:2
public partial class datum_picture : datum
{
    // tg: code/modules/photography/_pictures.dm:24
    [DmParams("name", "desc", "mobs_spotted", "dead_spotted", "names", "image", "icon", "size_x", "size_y", "bp", "caption_", "autogenerate_icon", "can_see_ghosts", "author_ckey_")]
    public override async DmTask New(params object[] __extra)
    {
        object name = Dm.arg(__extra, 0);
        object desc = Dm.arg(__extra, 1);
        object mobs_spotted = Dm.arg(__extra, 2);
        object dead_spotted = Dm.arg(__extra, 3);
        object names = Dm.arg(__extra, 4);
        object image = Dm.arg(__extra, 5);
        object icon_ = Dm.arg(__extra, 6);
        object size_x = Dm.arg(__extra, 7);
        object size_y = Dm.arg(__extra, 8);
        object bp = Dm.arg(__extra, 9);
        object caption_ = Dm.arg(__extra, 10);
        object autogenerate_icon = Dm.arg(__extra, 11);
        object can_see_ghosts = Dm.arg(__extra, 12);
        if (name != null)
            picture_name = Dm.str(name);
        if (desc != null)
            picture_desc = Dm.str(desc);
        if (mobs_spotted != null)
        {
            foreach (mob seen in Dm.each<mob>(mobs_spotted))
                mobs_seen.Add(WEAKREF(seen));
        }
        if (dead_spotted != null)
        {
            foreach (mob seen in Dm.each<mob>(dead_spotted))
                dead_seen.Add(WEAKREF(seen));
        }
        if (names != null)
        {
            foreach (object seen in Dm.each(names))
                names_seen.Add(seen);
        }
        if (image != null)
            picture_image = image as icon;
        if (icon_ != null)
            picture_icon = icon_ as icon;
        if (size_x != null)
            psize_x = Dm.num(size_x);
        if (size_y != null)
            psize_y = Dm.num(size_y);
        if (bp != null)
            has_blueprints = Dm.num(bp);
        if (caption_ != null)
            caption = caption_;
        if (Dm.truthy(autogenerate_icon) && picture_icon == null && picture_image != null)
            regenerate_small_icon();
        if (Dm.truthy(can_see_ghosts))
            see_ghosts = Dm.num(can_see_ghosts);
        // if(!isnull(author_ckey)) author_ckey = author_ckey: tg's own no-op (a typo of author_ckey_), kept out
    }

    // tg: code/modules/photography/_pictures.dm:57
    public virtual object get_small_icon(object iconstate = null)
    {
        if (picture_icon == null)
            regenerate_small_icon(iconstate);
        return picture_icon;
    }

    // tg: code/modules/photography/_pictures.dm:62
    public virtual void regenerate_small_icon(object iconstate = null)
    {
        if (picture_image == null)
            return;
        icon small_img = Dm.icon(picture_image);
        object state = Dm.truthy(iconstate) ? iconstate : "photo";
        icon ic = Dm.icon("icons/obj/art/camera.dmi", state);
        // DEVIATION(DV700): the picture is 32 x 32 (tg: 8 x 8 at 13, 13 on the photo card), as a held photo is drawn large in the 3D view;
        // the icon grows to 36 x 36 for the card around it, a grey edge and a white border in the state's own colours (the aged photo's yellowed)
        bool old = Dm.eq(state, "photo_old");
        ic.Crop(-1, -1, 34, 34);
        ic.DrawBox(old ? "#64624a" : "#535353", 1, 1, 36, 36);
        ic.DrawBox(old ? "#dbd9c0" : "#eeeeee", 2, 2, 35, 35);
        small_img.Scale(32, 32);
        ic.Blend(small_img, ICON_OVERLAY, 3, 3);
        picture_icon = ic;
    }

    // tg: code/modules/photography/_pictures.dm:195  (gaps S3: the photocopier's copies)
    public virtual object Copy(float? greyscale = null, float? cropx = null, float? cropy = null)
    {
        greyscale ??= FALSE;
        cropx ??= 0;
        cropy ??= 0;
        datum_picture P = Dm.@new<datum_picture>();
        P.picture_name = picture_name;
        P.picture_desc = picture_desc;
        if (picture_image != null)
            P.picture_image = Dm.icon(picture_image); //Copy, not reference.
        if (picture_icon != null)
            P.picture_icon = Dm.icon(picture_icon);
        P.psize_x = psize_x - cropx * 2;
        P.psize_y = psize_y - cropy * 2;
        P.has_blueprints = has_blueprints;
        if (Dm.truthy(greyscale))
        {
            P.picture_image?.GrayScale();
            P.picture_icon?.GrayScale();
        }
        if (Dm.truthy(cropx) || Dm.truthy(cropy))
        {
            P.picture_image?.Crop(cropx, cropy, psize_x - cropx, psize_y - cropy);
            P.regenerate_small_icon();
        }
        return P;
    }

    /// <summary>
    /// DEVIATION(DV1171): the picture's log waits for its image. tg logs a camera's picture as it is taken (camera.dm:386); here the image
    /// comes a moment later from the photographer's client (DV685), so a log asked for before it is made when PhotoSeam develops it.
    /// </summary>
    [NotHashed]
    public bool dm_log_when_developed;

    // tg: code/modules/photography/_pictures.dm:70
    public override object serialize_list(DmList options = null, DmList semvers = null)
    {
        var dot = base.serialize_list(options, semvers) as DmList;

        dot["id"] = id;
        dot["desc"] = picture_desc;
        dot["name"] = picture_name;
        dot["caption"] = caption;
        dot["pixel_size_x"] = psize_x;
        dot["pixel_size_y"] = psize_y;
        dot["logpath"] = logpath;
        dot["author"] = author_ckey;

        // SET_SERIALIZATION_SEMVER(semvers, "1.0.1") (__HELPERS/logging/_logging.dm:13)
        if (semvers != null)
            semvers[type] = "1.0.1";
        return dot;
    }

    // tg: code/modules/photography/_pictures.dm:85
    public override object deserialize_list(object json = null, DmList options = null)
    {
        var input = json as DmList;
        if (Dm.@in(SCHEMA_VERSION, options))
        {
            switch (Dm.str(options[SCHEMA_VERSION]))
            {
                case "1.0.0":
                    author_ckey = null;
                    break;
                case "1.0.1":
                    if (Dm.truthy(input["author"]))
                        author_ckey = input["author"];
                    break;
                default:
                    throw Dm.CRASH(Dm.text("Invalid schema version for datum/picture: [] (expected 1.0.0 or 1.0.1)", options[SCHEMA_VERSION]), "code/modules/photography/_pictures.dm", 95);
            }
        }
        object dot = base.deserialize_list(json, options);
        if (!Dm.truthy(dot))
            return dot;

        if (!Dm.truthy(input["logpath"]) || !Dm.truthy(fexists(input["logpath"])) || !Dm.truthy(input["id"]) || !Dm.truthy(input["pixel_size_x"]) || !Dm.truthy(input["pixel_size_y"]))
            return FALSE;

        picture_image = Dm.icon(Dm.file(Dm.str(input["logpath"])));
        logpath = input["logpath"];
        id = input["id"];
        psize_x = Dm.num(input["pixel_size_x"]);
        psize_y = Dm.num(input["pixel_size_y"]);
        if (Dm.truthy(input["caption"]))
            caption = input["caption"];
        if (Dm.truthy(input["desc"]))
            picture_desc = Dm.str(input["desc"]);
        if (Dm.truthy(input["name"]))
            picture_name = Dm.str(input["name"]);
        return dot;
    }

    //BE VERY CAREFUL WITH THIS PROC, TO AVOID DUPLICATION.
    // tg: code/modules/photography/_pictures.dm:172
    public virtual void log_to_file()
    {
        if (picture_image == null)
        {
            dm_log_when_developed = true; // DV1171: PhotoSeam logs it when the client's render comes
            return;
        }
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_log_pictures))))
            return;
        if (Dm.truthy(logpath))
            return; //we're already logged
        // fcopy(icon(picture_image, dir = SOUTH, frame = 1), finalpath): the picture's PNG, the client's render (DV685); an image the
        // server changed with icon operations (a photocopy's crop or greyscale) has no PNG on the server and is not logged (D104)
        byte[] png = picture_png();
        if (png == null)
            return;
        float number = Dm.num(GLOB.picture_logging_id);
        GLOB.picture_logging_id = number + 1;
        string finalpath = Dm.text("[]/[].png", GLOB.picture_log_directory, number);
        DmWorldState.Current.Files.WriteBytes(finalpath, png);
        logpath = finalpath;
        id = Dm.text("[][]", GLOB.picture_logging_prefix, number);
        DmFileRef jsonpath = Dm.file(Dm.text("[]/metadata.json", GLOB.picture_log_directory));
        DmList json;
        if (Dm.truthy(fexists(jsonpath)))
        {
            json = Dm.json_decode(file2text(jsonpath)) as DmList;
            fdel(jsonpath);
        }
        else
            json = Dm.list();
        json[id] = serialize_list(semvers: Dm.list());
        Dm.output_to(jsonpath, Dm.json_encode(json));
    }

    // The PNG of the picture's image as the client sent it, or null when the image is not one the world holds as a file.
    private byte[] picture_png()
    {
        if (picture_image == null || picture_image.dm_ops.Count > 0)
            return null;
        string path = picture_image.dm_file switch
        {
            DmResource r => r.Path,
            DmFileRef f => f.Path,
            string text => text,
            _ => null,
        };
        if (path == null)
            return null;
        DmWorldState state = DmWorldState.Current;
        return state.RuntimeResources.TryGetValue(path, out byte[] bytes) ? bytes : state.Files.ReadBytes(path);
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/photography/_pictures.dm:114
    public static obj_item_photo_old load_photo_from_disk(object id, object location = null)
    {
        datum_picture P = load_picture_from_disk(id);
        if (istype(P, typeof(datum_picture)))
        {
            var p = Dm.@new<obj_item_photo_old>(location, P);
            return p;
        }
        return null;
    }

    // tg: code/modules/photography/_pictures.dm:120
    public static datum_picture load_picture_from_disk(object id)
    {
        string pathstring = log_path_from_picture_ID(id);
        if (!Dm.truthy(pathstring))
            return null;
        DmFileRef path = Dm.file(pathstring);
        if (!Dm.truthy(fexists(path)))
            return null;
        float dir_index = findlasttext(pathstring, "/");
        string dir = copytext(pathstring, 1, dir_index);
        DmFileRef json_path = Dm.file(Dm.text("[]/metadata.json", dir));
        if (!Dm.truthy(fexists(json_path)))
            return null;
        var json = Dm.json_decode(file2text(json_path)) as DmList;
        if (!Dm.truthy(json[id]))
            return null;
        datum_picture P = Dm.@new<datum_picture>();

        // Old photos were saved as, and I shit you not, encoded JSON strings.
        if (istext(json[id]))
            P.deserialize_json(json[id]);
        else
            P.deserialize_list(json[id]);

        return P;
    }

    // tg: code/modules/photography/_pictures.dm:145
    public static string log_path_from_picture_ID(object id)
    {
        if (!istext(id))
            return null;
        string dot = "data/picture_logs/";
        DmList data = splittext(id, "_") as DmList;
        if (data.len < 3)
            return null;
        object mode = data[1];
        switch (Dm.str(mode))
        {
            case "L":
            {
                if (data.len < 5)
                    return null;
                string timestamp = Dm.str(data[2]);
                string year = copytext_char(timestamp, 1, 5);
                string month = copytext_char(timestamp, 5, 7);
                string day = copytext_char(timestamp, 7, 9);
                object round = data[4];
                dot += Dm.text("[]/[]/[]/round-[]", year, month, day, round);
                break;
            }
            case "O":
            {
                DmList path = data.Copy(2, data.len);
                dot += path.Join("");
                break;
            }
            default:
                return null;
        }
        object n = data[data.len];
        dot += Dm.text("/[].png", n);
        return dot;
    }
}
