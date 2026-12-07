// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/cult/cult_structure_pylon.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the cult pylon, which heals nearby cultists and slowly converts the turfs around it to cult floor. The var block is
// generated.

// Cult pylon. Heals nearby cultists and converts turfs to cult turfs.
// tg: code/modules/antagonists/cult/cult_structure_pylon.dm:2
public partial class obj_structure_destructible_cult_pylon : obj_structure_destructible_cult
{
    // tg: code/modules/antagonists/cult/cult_structure_pylon.dm:14
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);

        Waiting.NoSleep(AddComponent(
            typeof(datum_component_aura_healing),
            Dm.named("range", 5),
            Dm.named("brute_heal", 0.4f),
            Dm.named("burn_heal", 0.4f),
            Dm.named("blood_heal", 0.4f),
            Dm.named("simple_heal", 1.2f),
            Dm.named("wound_clotting", 0.1f),
            Dm.named("requires_visibility", FALSE),
            Dm.named("limit_to_trait", TRAIT_HEALS_FROM_CULT_PYLONS),
            Dm.named("healing_color", COLOR_CULT_RED)));

        START_PROCESSING(SSfastprocess, this);
        return dot;
    }

    // tg: code/modules/antagonists/cult/cult_structure_pylon.dm:30
    public override object Destroy(float? force = null)
    {
        STOP_PROCESSING(SSfastprocess, this);
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/cult/cult_structure_pylon.dm:34
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (!Dm.truthy(anchored))
            return null;
        if (!(corruption_cooldown <= world.time)) // COOLDOWN_FINISHED
            return null;

        DmList validturfs = Dm.list();
        DmList cultturfs = Dm.list();
        foreach (object nearby_turf in Dm.each(circle_view_turfs(this, 5)))
        {
            if (istype(nearby_turf, typeof(turf_open_floor_engine_cult)))
            {
                Dm.combine(ref cultturfs, nearby_turf);
                continue;
            }
            if (isgroundlessturf(nearby_turf) || Dm.truthy(is_type_in_typecache(nearby_turf, blacklisted_pylon_turfs)))
                continue;
            Dm.combine(ref validturfs, nearby_turf);
        }

        if (Dm.num(length(validturfs)) != 0)
        {
            var converted_turf = pick(validturfs) as turf;
            if (isplatingturf(converted_turf))
                Waiting.NoSleep(converted_turf.place_on_top(typeof(turf_open_floor_engine_cult), flags: CHANGETURF_INHERIT_AIR));
            else
                Waiting.NoSleep(converted_turf.ChangeTurf(typeof(turf_open_floor_engine_cult), flags: CHANGETURF_INHERIT_AIR));
        }
        else if (Dm.num(length(cultturfs)) != 0)
        {
            var cult_turf = pick(cultturfs) as turf_open_floor_engine_cult;
            Dm.@new<obj_effect_temp_visual_cult_turf_floor>(cult_turf);
        }
        else
        {
            // Are we in space or something? No cult turfs or convertable turfs? Double the cooldown
            corruption_cooldown = world.time + corruption_cooldown_duration * 2; // COOLDOWN_START
            return null;
        }

        corruption_cooldown = world.time + corruption_cooldown_duration; // COOLDOWN_START
        return null;
    }

    // tg: code/modules/antagonists/cult/cult_structure_pylon.dm:68
    private static DmList blacklisted_pylon_turfs => TgState.Current.obj_structure_destructible_cult_pylon__process__blacklisted_pylon_turfs ??= typecacheof(Dm.list(
        typeof(turf_closed),
        typeof(turf_open_floor_engine_cult),
        typeof(turf_open_misc_asteroid))) as DmList;

    // tg: code/modules/antagonists/cult/cult_structure_pylon.dm:84
    public override void conceal()
    {
        base.conceal();
        STOP_PROCESSING(SSfastprocess, this);
    }

    // tg: code/modules/antagonists/cult/cult_structure_pylon.dm:88
    public override void reveal()
    {
        base.reveal();
        START_PROCESSING(SSfastprocess, this);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/antagonists/cult/cult_structure_pylon.dm:46  var/static/list/blacklisted_pylon_turfs
    internal DmList obj_structure_destructible_cult_pylon__process__blacklisted_pylon_turfs;
}
