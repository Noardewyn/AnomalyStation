// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/zlevel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The away missions: the maps an admin or the round start loads (config/awaymissionconfig.txt, read with generateMapList; the
// converted maps are mounted at tg's _maps/RandomZLevels/<name>.dmm), createRandomZlevel and the away start landmarks that
// make the gateway's point destinations. generateMapList also reads the unbuyable shuttles (config/unbuyableshuttles.txt).

public partial class datum_controller_global_vars
{
    /// The away missions an admin can load and the round start picks from (tg reads awaymissionconfig.txt with generateMapList). tg
    /// ships the file with every map commented out, so the list is empty until a host enables some.
    // tg: code/modules/awaymissions/zlevel.dm:2  GLOBAL_LIST_INIT(potentialRandomZlevels, generateMapList(filename = "awaymissionconfig.txt"))
    public DmList potentialRandomZlevels;

    // tg: code/modules/awaymissions/zlevel.dm:2
    public virtual void InitGlobalpotentialRandomZlevels()
    {
        potentialRandomZlevels = generateMapList(filename: "awaymissionconfig.txt") as DmList;
        Dm.append(ref gvars_datum_init_order, nameof(potentialRandomZlevels));
    }

    /// The maps a host puts in the config folder's away_missions/ (the "config gateway" missions).
    // tg: code/modules/awaymissions/zlevel.dm:3  GLOBAL_LIST_INIT(potentialConfigRandomZlevels, generate_map_list_from_directory(directory = "[global.config.directory]/away_missions/"))
    public DmList potentialConfigRandomZlevels;

    // tg: code/modules/awaymissions/zlevel.dm:3
    public virtual void InitGlobalpotentialConfigRandomZlevels()
    {
        potentialConfigRandomZlevels = generate_map_list_from_directory(directory: Dm.text("[]/away_missions/", config?.directory));
        Dm.append(ref gvars_datum_init_order, nameof(potentialConfigRandomZlevels));
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/awaymissions/zlevel.dm:5
    public static async DmTask<object> createRandomZlevel(object config_gateway = null)
    {
        config_gateway ??= FALSE;
        object map;
        if (Dm.truthy(config_gateway) && Dm.truthy(GLOB.potentialConfigRandomZlevels?.len))
            map = pick_n_take(GLOB.potentialConfigRandomZlevels);
        else if (Dm.truthy(GLOB.potentialRandomZlevels?.len))
            map = pick_n_take(GLOB.potentialRandomZlevels);
        else
        {
            to_chat(world, span_boldannounce("No valid away mission files, loading aborted."));
            return null;
        }
        to_chat(world, span_boldannounce("Loading away mission..."));
        object loaded = await load_new_z_level(map, "Away Mission", config_gateway);
        to_chat(world, span_boldannounce(Dm.text("Away mission [].", Dm.truthy(loaded) ? "loaded" : "aborted due to errors")));
        if (!Dm.truthy(loaded))
        {
            message_admins(Dm.text("Away mission [] loading failed due to errors.", map));
            log_admin(Dm.text("Away mission [] loading failed due to errors.", map));
            await createRandomZlevel(config_gateway);
        }
        return null;
    }

    /// Returns a list of all maps to be found in the directory that is passed in.
    // tg: code/modules/awaymissions/zlevel.dm:104
    public static DmList generate_map_list_from_directory(object directory = null)
    {
        DmList config_maps = Dm.list();
        DmList maps = Dm.flist(directory);
        foreach (object map_file in Dm.each(maps))
        {
            if (!Dm.truthy(findtext(map_file, ".dmm")))
                continue;
            Dm.append(ref config_maps, Dm.add(directory, map_file));
        }
        return config_maps;
    }
}

// tg: code/modules/awaymissions/zlevel.dm:22
public partial class obj_effect_landmark_awaystart : obj_effect_landmark
{
    // tg: code/modules/awaymissions/zlevel.dm:27
    [DmParams("mapload")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        base.Initialize(mapload, __extra);
        datum_gateway_destination_point current = null;
        foreach (object entry in Dm.each(GLOB.gateway_destinations))
        {
            if (entry is datum_gateway_destination_point D && Dm.eq(D.id, id))
                current = D;
        }
        if (current == null)
        {
            current = Dm.@new<datum_gateway_destination_point>();
            current.name = name;
            current.id = id;
            if (Dm.truthy(delay))
            {
                DmList waits_by_id = config.Get(typeof(datum_config_entry_keyed_list_gateway_delays_by_id)) as DmList;
                object wait_to_use = waits_by_id?[id] != null ? waits_by_id[id] : config.Get(typeof(datum_config_entry_number_gateway_delay));
                current.wait = Dm.num(wait_to_use);
            }
            Dm.append(ref GLOB.gateway_destinations, current);
        }
        Dm.append(ref current.target_turfs, get_turf(this));
        return INITIALIZE_HINT_QDEL;
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/awaymissions/zlevel.dm:72
    public static object generateMapList(object filename = null)
    {
        DmList dot = Dm.list();
        // config?: a hand-built world makes GLOB with no Master, so no configuration (rules 10.6); tg's always exists
        filename = Dm.text("[]/[]", config?.directory, SANITIZE_FILENAME(filename));
        DmList Lines = world.file2list(filename) as DmList;

        if (!Dm.truthy(Lines?.len))
            return dot;
        foreach (object line in Dm.each(Lines))
        {
            object t = line;
            if (!Dm.truthy(t))
                continue;

            t = trim(t);
            if (length(t) == 0)
                continue;
            else if (Dm.eq(copytext(t, 1, 2), "#")) // t[1]
                continue;

            float pos = findtext(t, " ");
            object name = null;

            if (Dm.truthy(pos))
                name = LOWER_TEXT(copytext(t, 1, pos));
            else
                name = LOWER_TEXT(t);

            if (!Dm.truthy(name))
                continue;

            Dm.append(ref dot, t);
        }
        return dot;
    }
}
