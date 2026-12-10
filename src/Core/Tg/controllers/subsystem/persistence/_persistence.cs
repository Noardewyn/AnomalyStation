// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/_persistence.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// SSpersistence: what a round keeps for the next ones, in tg's files under data/ (a host keeps them in its persistence folder, a test
// world in memory). Initialize and collect_data call tg's loads and saves of every kind (but load_poly's log export).
// The var block is generated (D111).

// tg: code/controllers/subsystem/persistence/_persistence.dm:4  SUBSYSTEM_DEF(persistence)
public partial class datum_controller_subsystem_persistence : datum_controller_subsystem
{
    // tg: code/controllers/subsystem/persistence/_persistence.dm:1-2  #define FILE_RECENT_MAPS, KEEP_ROUNDS_MAP (file-local)
    private const string FILE_RECENT_MAPS = "data/RecentMaps.json";
    private const int KEEP_ROUNDS_MAP = 3;

    // The New() that SUBSYSTEM_DEF(persistence) defines (__DEFINES/MC.dm:93-96), with NEW_SS_GLOBAL(SSpersistence)
    // (__DEFINES/MC.dm:29) expanded inline (it reads src).
    // tg: code/controllers/subsystem/persistence/_persistence.dm:4
    public override async DmTask New(params object[] __extra)
    {
        if (SSpersistence != this)
        {
            if (SSpersistence is datum_controller_subsystem_persistence)
            {
                Recover();
                qdel(SSpersistence);
            }
            SSpersistence = this;
        }
        PreInit();
    }

    // tg: code/controllers/subsystem/persistence/_persistence.dm:68
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        load_poly();
        await load_wall_engravings();
        load_prisoner_tattoos();
        load_trophies();
        load_recent_maps();
        load_photo_persistence();
        load_custom_outfits();
        load_delamination_counter();
        load_tram_counter();
        load_adventures();
        return SS_INIT_SUCCESS;
    }

    ///Collects all data to persist.
    // tg: code/controllers/subsystem/persistence/_persistence.dm:82
    public virtual async DmTask collect_data()
    {
        save_wall_engravings();
        save_prisoner_tattoos();
        collect_trophies();
        collect_maps();
        save_randomized_recipes();
        await save_scars();
        save_custom_outfits();
        save_delamination_counter();
        save_queued_message_bottles();
        if (Dm.truthy(SStransport.can_fire))
        {
            foreach (datum_transport_controller_linear_tram transport in Dm.each<datum_transport_controller_linear_tram>(SStransport.transports_by_type[TRANSPORT_TYPE_TRAM]))
                save_tram_history(transport.specific_transport_id);
            save_tram_counter();
        }
    }

    ///Loads up Poly's speech buffer.
    // tg: code/controllers/subsystem/persistence/_persistence.dm:98
    public virtual void load_poly()
    {
        // tg's twitterize(bird.get_static_list_of_phrases(), "polytalk") exports Poly's phrases to data/npc_saves/polytalk.json, a log
        // that nothing reads back, only with LOG_TWITTER, which tgstation ships off: not ported (not-translated.md section 317)
    }

    /// Loads up the amount of times maps appeared to alter their appearance in voting and rotation.
    // tg: code/controllers/subsystem/persistence/_persistence.dm:105
    public virtual void load_recent_maps()
    {
        string map_sav = FILE_RECENT_MAPS;
        if (!Dm.truthy(fexists(FILE_RECENT_MAPS)))
            return;
        var json = Dm.json_decode(file2text(map_sav)) as DmList;
        if (!Dm.truthy(json))
            return;
        saved_maps = json["data"] as DmList ?? Dm.list();

        //Convert the mapping data to a shared blocking list, saves us doing this in several places later.
        foreach (object map in Dm.each(config.maplist))
        {
            var VM = config.maplist[map] as datum_map_config;
            float run = 0;
            if (Dm.eq(VM.map_name, SSmapping.current_map?.map_name))
                run++;
            foreach (object name in Dm.each(SSpersistence.saved_maps))
            {
                if (Dm.eq(VM.map_name, name))
                    run++;
            }
            if (run >= 2) //If run twice in the last KEEP_ROUNDS_MAP + 1 (including current) rounds, disable map for voting and rotation.
                blocked_maps.Add(VM.map_name);
        }
    }

    ///Updates the list of the most recent maps.
    // tg: code/controllers/subsystem/persistence/_persistence.dm:127
    public virtual void collect_maps()
    {
        //Clear the list when everyone has gone to bed so we can start fresh tomorrow
        if (length(GLOB.clients) < Dm.num(config.Get(typeof(datum_config_entry_number_map_vote_minimum_pop_to_remember_maps))))
            saved_maps = Dm.list();
        else if (SSmapping.current_map != null) // a generated room (a test's, the map editor's) has no map config: its round is not remembered
        {
            if (length(saved_maps) > KEEP_ROUNDS_MAP) //Get rid of extras from old configs.
                saved_maps.Cut(KEEP_ROUNDS_MAP + 1);
            float mapstosave = Math.Min(length(saved_maps) + 1, KEEP_ROUNDS_MAP);
            if (length(saved_maps) < mapstosave) //Add extras if too short, one per round.
                saved_maps.Add(mapstosave);
            for (float i = mapstosave; i > 1; i--)
                saved_maps[i] = saved_maps[i - 1];
            saved_maps[1] = SSmapping.current_map.map_name;
        }
        DmFileRef json_file = Dm.file(FILE_RECENT_MAPS);
        DmList file_data = Dm.list();
        file_data["data"] = saved_maps;
        fdel(json_file);
        Dm.output_to(json_file, Dm.json_encode(file_data));
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/persistence/_persistence.dm:4  SUBSYSTEM_DEF(persistence): GLOBAL_REAL(SSpersistence, /datum/controller/subsystem/persistence)
    internal datum_controller_subsystem_persistence SSpersistence;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_persistence SSpersistence => ref TgState.Current.SSpersistence;
}
