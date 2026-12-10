// Translated from tgstation (snapshot 1d99bd7f): code/datums/json_database.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The files live on the world's file seam: a host keeps them on disk by mounting tg's data/ paths (the persistence
// folder), a test world keeps them in memory. The var block is generated.

/// Represents a json file being used as a database in the data/ folder.
/// Changes made here will save back to the associated file, with recovery.
/// Will defer writes until later if multiple happen in the same tick.
/// Do not add an extra cache on top of this. This IS your cache.
// tg: code/datums/json_database.dm:5
public partial class datum_json_database : datum
{
    // tg: code/datums/json_database.dm:13  var/static/existing_json_database = list()
    public static ref DmList existing_json_database => ref TgState.Current.datum_json_database__existing_json_database;

    // tg: code/datums/json_database.dm:15
    [DmParams("filepath")]
    public override async DmTask New(params object[] __extra)
    {
        object filepath = Dm.arg(__extra, 0);
        if (Dm.truthy(IsAdminAdvancedProcCall()))
        {
            to_chat(usr, span_adminprefix(Dm.text("json_database creation, linking to [], was blocked.", html_encode(filepath))), confidential: TRUE);
            return;
        }

        // ASSERT(isnull(existing_json_database[filepath]), ...) (__DEFINES/assert.dm:4, expanded inline)
        if (existing_json_database[filepath] != null)
            throw Dm.CRASH(Dm.text("assertion failed: isnull(existing_json_database[filepath]), message: [] already has an associated json_database. You must expose it somehow and use that instead of making a new one.", filepath), "code/datums/json_database.dm", 20);
        existing_json_database[filepath] = TRUE;

        this.filepath = filepath;
        backup_filepath = Dm.text("[].savebac", filepath);

        if (Dm.truthy(fexists(filepath)))
        {
            cached_data = safe_json_decode(file2text(filepath));

            if (cached_data == null)
            {
                string scenario = Dm.text("[] existed, but did not have valid JSON", filepath);

                if (Dm.truthy(fexists(backup_filepath)))
                    load_backup(scenario);
                else
                {
                    stack_trace(Dm.text("[]. No backup could be found.", scenario), "code/datums/json_database.dm", 34);
                    cached_data = Dm.list();
                }
            }
        }
        else
        {
            if (Dm.truthy(fexists(backup_filepath)))
                load_backup(Dm.text("[] didn't exist", filepath));
            else
                cached_data = Dm.list();
        }
    }

    // tg: code/datums/json_database.dm:43
    public override object Destroy(float? force = null)
    {
        if (Dm.truthy(save_queued))
            save();

        existing_json_database.Remove(filepath);

        return base.Destroy(force);
    }

    /// Returns the cached data.
    /// Be careful on holding onto this data for too long, as it can mutate when other stuff changes it.
    /// Do not mutate it yourself.
    // tg: code/datums/json_database.dm:54
    public virtual object get() => cached_data;

    /// Returns the data with the given key.
    /// For arrays, this is a number.
    /// Be careful on holding onto this data for too long, as it can mutate when other stuff changes it.
    /// Do not mutate it yourself.
    // tg: code/datums/json_database.dm:61
    public virtual object get_key(object key) => (cached_data as DmList)[key];

    /// Picks the data of a random key and then removes that key from the database.
    /// Since the list is no longer inside the database, you can mutate and use it as you like.
    // tg: code/datums/json_database.dm:66
    public virtual object pick_and_take_key()
    {
        var data = cached_data as DmList;
        if (!Dm.truthy(length(data)))
            return null;
        object key = pick(data);
        object dot = data[key];
        data.Remove(key);
        queue_save();
        return dot;
    }

    /// Sets the data at the key to the value, and queues a save.
    // tg: code/datums/json_database.dm:75
    public virtual void set_key(object key, object value)
    {
        (cached_data as DmList)[key] = value;
        queue_save();
    }

    /// Removes the data at the given item, and queues a save.
    /// For dictionaries, this can be the key.
    /// For arrays, this can be the value.
    // tg: code/datums/json_database.dm:82
    public virtual void remove(object item)
    {
        DmList data = cached_data as DmList;
        UNTYPED_LIST_REMOVE(ref data, item);
        cached_data = data;
        queue_save();
    }

    /// Inserts the data at the end of what is assumed to be an array, and queues a save.
    // tg: code/datums/json_database.dm:87
    public virtual void insert(object value)
    {
        DmList data = cached_data as DmList;
        UNTYPED_LIST_ADD(ref data, value);
        cached_data = data;
        queue_save();
    }

    /// Replaces the cache with the new data completely, and queues a save.
    /// Do not touch the new data after passing it in.
    // tg: code/datums/json_database.dm:93
    public virtual void replace(DmList new_data)
    {
        cached_data = new_data;
        queue_save();
    }

    // tg: code/datums/json_database.dm:97
    private void queue_save()
    {
        if (Dm.truthy(save_queued))
            return;

        _addtimer(Dm.@new<datum_callback>(this, nameof(save)), 0, file: "code/datums/json_database.dm", line: 103);
    }

    // tg: code/datums/json_database.dm:105
    public virtual void save()
    {
        save_queued = FALSE;

        if (Dm.truthy(fexists(filepath)))
            rustg_file_write(file2text(filepath), backup_filepath);

        rustg_file_write(Dm.json_encode(cached_data, JSON_PRETTY_PRINT), filepath);

        // ASSERT(!isnull(safe_json_decode(file2text(filepath))), ...) (__DEFINES/assert.dm:4, expanded inline)
        if (safe_json_decode(file2text(filepath)) == null)
            throw Dm.CRASH(Dm.text("assertion failed: !isnull(safe_json_decode(file2text(filepath))), message: JSON written to [] was not valid. Backup will be preserved.", filepath), "code/datums/json_database.dm", 115);

        fdel(backup_filepath);
    }

    // tg: code/datums/json_database.dm:119
    private void load_backup(string scenario)
    {
        string cached_contents = Dm.str(file2text(backup_filepath));
        var backed_up_data = safe_json_decode(cached_contents) as DmList;

        if (backed_up_data == null)
        {
            stack_trace(Dm.text("[]. Backup existed, but also did not have valid JSON.", scenario), "code/datums/json_database.dm", 126);
            cached_data = Dm.list();
        }
        else
        {
            stack_trace(Dm.text("[]. Backup existed and was used instead. The JSON file has been updated.", scenario), "code/datums/json_database.dm", 129);
            cached_data = backed_up_data;
            rustg_file_write(cached_contents, filepath);
        }
    }

    // tg: code/datums/json_database.dm:133
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        switch (Dm.str(var_name))
        {
            case nameof(filepath):
            case nameof(backup_filepath):
                return FALSE;
            default:
                return await base.vv_edit_var(var_name, var_value);
        }
    }
}

public sealed partial class TgState
{
    // tg: code/datums/json_database.dm:13  var/static/existing_json_database = list()
    internal DmList datum_json_database__existing_json_database = Dm.list();
}
