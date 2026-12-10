// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/tattoos.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the prisoner tattoos. Every persistent engraving also writes a tattoo story; a round picks as many as the
// prisoner job has spawn positions, and the prisoners' crimes put them on their limbs (prisoner.dm:77).
public partial class datum_controller_subsystem_persistence
{
    ///Loads all tattoos, and select a few based on the amount of prisoner spawn positions.
    // tg: code/controllers/subsystem/persistence/tattoos.dm:2
    public virtual void load_prisoner_tattoos()
    {
        DmFileRef json_file = Dm.file(PRISONER_TATTOO_SAVE_FILE);
        if (!Dm.truthy(fexists(json_file)))
            return;
        var json = Dm.json_decode(file2text(json_file)) as DmList;
        if (!Dm.truthy(json))
            return;

        if (Dm.num(json["version"]) < TATTOO_PERSISTENCE_VERSION)
            update_prisoner_tattoos(json);

        // PORT(harness): SSjob?. for the toy worlds without the job subsystem
        var prisoner_datum = SSjob?.name_occupations?[JOB_PRISONER] as datum_job;
        if (prisoner_datum == null)
            return;
        float iterations_allowed = Dm.num(prisoner_datum.spawn_positions);

        var entries = json["entries"] as DmList ?? Dm.list();
        if (Dm.truthy(entries.len))
        {
            for (float index = 1; index <= iterations_allowed; index++)
                prison_tattoos_to_use = Dm.add(prison_tattoos_to_use, Dm.list(entries[rand(1, entries.len)])) as DmList;
        }

        log_world(Dm.text("Loaded [] prison tattoos", length(prison_tattoos_to_use)));
    }

    ///Saves all tattoos, so they can appear on prisoners in future rounds
    // tg: code/controllers/subsystem/persistence/tattoos.dm:26
    public virtual void save_prisoner_tattoos()
    {
        DmFileRef json_file = Dm.file(PRISONER_TATTOO_SAVE_FILE);
        DmList saved_data = Dm.list();
        DmList entries = Dm.list();

        if (Dm.truthy(fexists(json_file)))
        {
            var old_json = Dm.json_decode(file2text(json_file)) as DmList;
            if (Dm.truthy(old_json))
                entries = Dm.add(entries, old_json["entries"]) as DmList; //Save the old if its there
        }

        entries = Dm.add(entries, prison_tattoos_to_save) as DmList;

        saved_data["version"] = TATTOO_PERSISTENCE_VERSION;
        saved_data["entries"] = entries;

        fdel(json_file);
        Dm.output_to(json_file, Dm.json_encode(saved_data));
    }

    ///This proc can update entries if the format has changed at some point.
    // tg: code/controllers/subsystem/persistence/tattoos.dm:45
    public virtual object update_prisoner_tattoos(object json = null)
    {
        //no versioning yet

        //Save it to the file
        DmFileRef json_file = Dm.file(PRISONER_TATTOO_SAVE_FILE);
        fdel(json_file);
        Dm.output_to(json_file, Dm.json_encode(json));

        return json;
    }
}
