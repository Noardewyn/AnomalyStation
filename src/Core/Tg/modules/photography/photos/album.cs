// Translated from tgstation (snapshot 1d99bd7f): code/modules/photography/photos/album.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The base album and the head's and the mapped albums (gaps J4, D298); an album is a storage of 21 photos. An album with a persistence id keeps
// its photos' ids between rounds in SSpersistence's photo albums database, and its photos are loaded back from the picture logs.

// tg: code/modules/photography/photos/album.dm:5
public partial class obj_item_storage_photo_album : obj_item_storage
{
    // tg: code/modules/photography/photos/album.dm:18
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (SSpersistence != null && !Dm.truthy(SSpersistence.initialized))
            LAZYADD(ref SSpersistence.queued_photo_albums, this);
        else if (persistence_id != null)
            // Albums might spawn after roundstart (e.g. locker lazyload)
            persistence_load();
        return dot;
    }

    // tg: code/modules/photography/photos/album.dm:26
    public override object Destroy(float? force = null)
    {
        if (SSpersistence != null)
            LAZYREMOVE(ref SSpersistence.queued_photo_albums, this);
        return base.Destroy(force);
    }

    // tg: code/modules/photography/photos/album.dm:30
    public virtual object get_picture_id_list()
    {
        DmList L = Dm.list();
        foreach (object i in Dm.each(contents))
        {
            if (istype(i, typeof(obj_item_photo)))
                L.Add(i);
        }
        if (length(L) == 0)
            return null;
        DmList dot = Dm.list();
        foreach (obj_item_photo P in Dm.each<obj_item_photo>(L))
        {
            if (P.picture == null)
                continue;
            dot = Dm.bitor(dot, Dm.list(P.picture.id)) as DmList;
        }
        return dot;
    }

    //Manual loading, DO NOT USE FOR HARDCODED/MAPPED IN ALBUMS. This is for if an album needs to be loaded mid-round from an ID.
    // tg: code/modules/photography/photos/album.dm:45
    public virtual void persistence_load()
    {
        var data = SSpersistence?.photo_albums_database?.get_key(persistence_id);
        if (data != null)
            populate_from_id_list(data as DmList);
    }

    // tg: code/modules/photography/photos/album.dm:50
    public virtual void populate_from_id_list(DmList ids = null)
    {
        var current_ids = get_picture_id_list() as DmList;
        foreach (object i in Dm.each(ids))
        {
            if (Dm.@in(i, current_ids))
                continue;
            obj_item_photo_old P = load_photo_from_disk(i);
            if (istype(P, typeof(obj_item_photo_old)))
            {
                if (!Dm.truthy(atom_storage?.attempt_insert(P, @override: TRUE)))
                    qdel(P);
            }
        }
    }
}

// tg: code/modules/photography/photos/album.dm:60
public partial class datum_storage_photo_album : datum_storage
{
    // tg: code/modules/photography/photos/album.dm:64
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        set_holdable(typeof(obj_item_photo));
    }

    // tg: code/modules/photography/photos/album.dm:73
    public virtual void save_everything()
    {
        var album = parent as obj_item_storage_photo_album;
        // ASSERT(istype(album)) (__DEFINES/assert.dm:4, expanded inline)
        if (!istype(album, typeof(obj_item_storage_photo_album)))
            throw Dm.CRASH("assertion failed: istype(album)", "code/modules/photography/photos/album.dm", 74);
        // an album with no persistence id (one a player made) is not written: tg's set_key(null) puts a null key in the file
        if (album.persistence_id == null)
            return;
        SSpersistence?.photo_albums_database?.set_key(album.persistence_id, album.get_picture_id_list());
    }

    // tg: code/modules/photography/photos/album.dm:78
    public override void handle_enter(datum source = null, obj_item arrived = null)
    {
        base.handle_enter(source, arrived);
        save_everything();
    }

    // tg: code/modules/photography/photos/album.dm:82
    public override void handle_exit(datum source = null, obj_item gone = null)
    {
        base.handle_exit(source, gone);
        save_everything();
    }
}

// tg: code/modules/photography/photos/album.dm:91
public partial class obj_item_storage_photo_album_hos : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:91  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:100
public partial class obj_item_storage_photo_album_rd : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:100  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:109
public partial class obj_item_storage_photo_album_hop : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:109  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:118
public partial class obj_item_storage_photo_album_captain : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:118  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:127
public partial class obj_item_storage_photo_album_cmo : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:127  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:136
public partial class obj_item_storage_photo_album_qm : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:136  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:145
public partial class obj_item_storage_photo_album_ce : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:145  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:154
public partial class obj_item_storage_photo_album_bar : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:154  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:168
public partial class obj_item_storage_photo_album_library : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:168  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:177
public partial class obj_item_storage_photo_album_chapel : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:177  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}

// tg: code/modules/photography/photos/album.dm:196
public partial class obj_item_storage_photo_album_prison : obj_item_storage_photo_album
{
    // tg: code/modules/photography/photos/album.dm:196  (REGISTER_REQUIRED_MAP_ITEM is a unit test's)
    public override object Initialize(object mapload = null, params object[] __extra) => base.Initialize(mapload, __extra);
}
