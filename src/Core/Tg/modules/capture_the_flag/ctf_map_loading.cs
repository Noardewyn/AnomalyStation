// Translated from tgstation (snapshot 1d99bd7f): code/modules/capture_the_flag/ctf_map_loading.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file's landmark: the spawner of the capture the flag map, whose var block is generated. The game controller it sets the
// rules of is not ported (see load_map).

// tg: code/modules/capture_the_flag/ctf_map_loading.dm:1  GLOBAL_DATUM(ctf_spawner, /obj/effect/landmark/ctf)
public partial class datum_controller_global_vars
{
    // tg: code/modules/capture_the_flag/ctf_map_loading.dm:1  GLOBAL_DATUM(ctf_spawner, /obj/effect/landmark/ctf)
    public obj_effect_landmark_ctf ctf_spawner;

    // tg: code/modules/capture_the_flag/ctf_map_loading.dm:1  (GLOBAL_UNMANAGED(ctf_spawner), __DEFINES/__globals.dm:11)
    public virtual void InitGlobalctf_spawner()
    {
        return;
    }
}

// tg: code/modules/capture_the_flag/ctf_map_loading.dm:3
public partial class obj_effect_landmark_ctf : obj_effect_landmark
{
    // tg: code/modules/capture_the_flag/ctf_map_loading.dm:8
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (GLOB.ctf_spawner != null)
            qdel(GLOB.ctf_spawner);
        GLOB.ctf_spawner = this;
        return dot;
    }

    // tg: code/modules/capture_the_flag/ctf_map_loading.dm:14
    public override object Destroy(float? force = null)
    {
        if (map_bounds != null)
        {
            foreach (turf ctf_turf in Dm.each<turf>(block(
                Dm.num(map_bounds[MAP_MINX]), Dm.num(map_bounds[MAP_MINY]), Dm.num(map_bounds[MAP_MINZ]),
                Dm.num(map_bounds[MAP_MAXX]), Dm.num(map_bounds[MAP_MAXY]), Dm.num(map_bounds[MAP_MAXZ]))))
                Waiting.NoSleep(ctf_turf.empty());
        }
        GLOB.ctf_spawner = null;
        return base.Destroy(force);
    }

    // tg: code/modules/capture_the_flag/ctf_map_loading.dm:24
    public virtual async DmTask<object> load_map(object user = null)
    {
        if (map_bounds != null)
            return null;

        DmList map_options = subtypesof(typeof(datum_map_template_ctf));
        turf spawn_area = get_turf(this);
        Type current_map = null;
        object chosen_map = null;

        if (Dm.truthy(user))
        {
            DmList map_choices = Dm.list();
            foreach (Type map in Dm.each<Type>(map_options))
            {
                object mapname = Dm.initial(map, (datum_map_template p) => p.name);
                map_choices[mapname] = map;
            }
            chosen_map = await tgui_input_list(user, "Select a map", "Choose CTF Map", Dm.bitor(Dm.list("Random"), sort_list(map_choices)) as DmList);
            if (chosen_map == null)
                return FALSE;
            else
                current_map = map_choices[chosen_map] as Type;
        }

        if (!Dm.truthy(user) || Dm.eq(chosen_map, "Random"))
            current_map = pick(map_options) as Type;

        var current_map_template = Dm.@new(current_map) as datum_map_template_ctf;

        // NOT TRANSLATED: GLOB.ctf_games[CTF_GHOST_CTF_GAME_ID].setup_rules(current_map.points_to_win), the CTF game controller (ctf_controller.dm) is not ported

        if (spawn_area == null)
            throw Dm.CRASH("No spawn area detected for CTF!", "code/modules/capture_the_flag/ctf_map_loading.dm", 56);
        else if (current_map_template == null)
            throw Dm.CRASH("No map prepared", "code/modules/capture_the_flag/ctf_map_loading.dm", 58);
        map_bounds = await current_map_template.load(spawn_area, TRUE) as DmList;
        if (map_bounds == null)
            throw Dm.CRASH("Loading CTF map failed!", "code/modules/capture_the_flag/ctf_map_loading.dm", 61);
        return TRUE;
    }
}
