// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/engravings.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the wall engravings kept per map in data/engravings/, of which a round puts 15 to 25 on the walls of
// maintenance and the prison.
public partial class datum_controller_subsystem_persistence
{
    // tg: code/__DEFINES/memory_defines.dm:4  #define ENGRAVING_SAVE_FILE "data/engravings/[SSmapping.current_map.map_name]_engravings.json"
    // A generated room (a test's, the map editor's) has no map config and keeps no engravings: null then.
    private static string ENGRAVING_SAVE_FILE => SSmapping?.current_map == null ? null : Dm.text("data/engravings/[]_engravings.json", SSmapping.current_map.map_name);

    ///Loads all engravings, and places a select amount in maintenance and the prison.
    // tg: code/controllers/subsystem/persistence/engravings.dm:2
    public virtual async DmTask load_wall_engravings()
    {
        if (ENGRAVING_SAVE_FILE == null)
            return;
        DmFileRef json_file = Dm.file(ENGRAVING_SAVE_FILE);
        if (!Dm.truthy(fexists(json_file)))
            return;

        var json = Dm.json_decode(file2text(json_file)) as DmList;
        if (!Dm.truthy(json))
            return;

        if (Dm.num(json["version"]) < ENGRAVING_PERSISTENCE_VERSION)
            update_wall_engravings(json);

        saved_engravings = json["entries"] as DmList ?? Dm.list();

        if (!Dm.truthy(saved_engravings.len))
        {
            log_world(Dm.text("Failed to load engraved messages on map []", SSmapping.current_map.map_name));
            return;
        }

        DmList viable_turfs = Dm.add(get_area_turfs(typeof(area_station_maintenance), subtypes: TRUE), get_area_turfs(typeof(area_station_security_prison), subtypes: TRUE)) as DmList;
        DmList turfs_to_pick_from = Dm.list();

        foreach (turf T in Dm.each<turf>(viable_turfs))
        {
            if (!isclosedturf(T))
                continue;
            turfs_to_pick_from.Add(T);
        }

        float successfully_loaded_engravings = 0;

        for (float iteration = 1, iteration__end = Math.Min(rand(MIN_PERSISTENT_ENGRAVINGS, MAX_PERSISTENT_ENGRAVINGS), saved_engravings.len); iteration <= iteration__end; iteration++)
        {
            object engraving = pick_n_take(saved_engravings);
            if (!islist(engraving))
            {
                stack_trace("something's wrong with the engraving data! one of the saved engravings wasn't a list!", "code/controllers/subsystem/persistence/engravings.dm", 35);
                continue;
            }

            if (turfs_to_pick_from.len == 0) // no closed turf left in maintenance or the prison: tg's pick() gives null here and HAS_TRAIT runtimes
                break;
            var engraved_wall = pick(turfs_to_pick_from) as turf_closed;

            if (HAS_TRAIT(engraved_wall, TRAIT_NOT_ENGRAVABLE))
                continue;

            var entry = (DmList)engraving;
            await engraved_wall.AddComponent(typeof(datum_component_engraved), entry["story"], FALSE, entry["story_value"]);
            successfully_loaded_engravings++;
            turfs_to_pick_from.Remove(engraved_wall);
        }

        log_world(Dm.text("Loaded [] engraved messages on map []", successfully_loaded_engravings, SSmapping.current_map.map_name));
    }

    ///Saves all new engravings in the world.
    // tg: code/controllers/subsystem/persistence/engravings.dm:47
    public virtual void save_wall_engravings()
    {
        if (ENGRAVING_SAVE_FILE == null)
            return;
        DmList saved_data = Dm.list();

        saved_data["version"] = ENGRAVING_PERSISTENCE_VERSION;
        saved_data["entries"] = Dm.list();

        DmFileRef json_file = Dm.file(ENGRAVING_SAVE_FILE);
        if (Dm.truthy(fexists(json_file)))
        {
            var old_json = Dm.json_decode(file2text(json_file)) as DmList;
            if (Dm.truthy(old_json))
                saved_data["entries"] = old_json["entries"];
        }

        foreach (datum_component_engraved engraving in Dm.each_cast<datum_component_engraved>(wall_engravings))
        {
            if (!Dm.truthy(engraving.persistent_save))
                continue;
            area engraved_area = get_area(engraving.parent) as area;
            if (!Dm.truthy(Dm.bitand(engraved_area.area_flags_mapping, PERSISTENT_ENGRAVINGS)))
                continue;
            saved_data["entries"] = Dm.add(saved_data["entries"], engraving.save_persistent());
        }

        fdel(json_file);

        Dm.output_to(json_file, Dm.json_encode(saved_data));
    }

    ///This proc can update entries if the format has changed at some point.
    // tg: code/controllers/subsystem/persistence/engravings.dm:76
    public virtual object update_wall_engravings(object json = null)
    {
        //no versioning yet

        //Save it to the file
        DmFileRef json_file = Dm.file(ENGRAVING_SAVE_FILE);
        fdel(json_file);
        Dm.output_to(json_file, Dm.json_encode(json));

        return json;
    }
}
