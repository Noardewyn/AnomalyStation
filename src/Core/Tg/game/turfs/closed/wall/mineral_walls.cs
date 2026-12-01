// Translated from tgstation (snapshot 1d99bd7f): code/game/turfs/closed/wall/mineral_walls.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (M10 slice G3, D272): the shuttles' titanium walls, live so that they smooth (their copy keeps its turn when a
// shuttle moves); rust (M10+) is a live-partial stub. The MetaStation leftovers: the hulk's recoil off the mineral and plastitanium walls.
// Gaps G2 (D291): the plastitanium walls and their pod variants (they deconstruct as every wall, to plastitanium sheets); the
// explosive one keeps its bomb core. The diamond wall and the snow wall (their recoil), and the uranium wall, whose touch, hit
// or bump sends out a radiation pulse that its uranium neighbours pass on.

// tg: code/game/turfs/closed/wall/mineral_walls.dm:1
public partial class turf_closed_wall_mineral : turf_closed_wall
{
    // tg: code/game/turfs/closed/wall/mineral_walls.dm:189
    public override async DmTask hulk_recoil(obj_item_bodypart arm = null, mob_living_carbon_human hulkman = null, float? damage = null)
    {
        damage ??= 0;
        await base.hulk_recoil(arm, hulkman, damage); //No recoil damage, wood is weak
    }
}

// tg: code/game/turfs/closed/wall/mineral_walls.dm:40
public partial class turf_closed_wall_mineral_diamond : turf_closed_wall_mineral
{
    // tg: code/game/turfs/closed/wall/mineral_walls.dm:55
    public override async DmTask hulk_recoil(obj_item_bodypart arm = null, mob_living_carbon_human hulkman = null, float? damage = null)
    {
        damage ??= 41;
        await base.hulk_recoil(arm, hulkman, damage);
    }
}

// tg: code/game/turfs/closed/wall/mineral_walls.dm:88
public partial class turf_closed_wall_mineral_uranium : turf_closed_wall_mineral
{
    // tg: code/game/turfs/closed/wall/mineral_walls.dm:108
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        RegisterSignal(this, COMSIG_ATOM_PROPAGATE_RAD_PULSE, nameof(radiate));
        return dot;
    }

    // tg: code/game/turfs/closed/wall/mineral_walls.dm:112
    [SignalHandler]
    public virtual void radiate()
    {
        if (Dm.truthy(active))
            return;
        if (Dm.num(world.time) <= last_event + 1.5f * SECONDS)
            return;
        active = TRUE;
        radiation_pulse(
            this,
            max_range: 3,
            threshold: RAD_LIGHT_INSULATION,
            chance: URANIUM_IRRADIATION_CHANCE,
            minimum_exposure_time: URANIUM_RADIATION_MINIMUM_EXPOSURE_TIME);
        propagate_radiation_pulse();
        last_event = Dm.num(world.time);
        active = FALSE;
    }

    // tg: code/game/turfs/closed/wall/mineral_walls.dm:130
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        radiate();
        return await base.attack_hand(user, modifiers, __extra);
    }

    // tg: code/game/turfs/closed/wall/mineral_walls.dm:134
    public override async DmTask<object> attackby(obj_item W = null, mob user = null, DmList modifiers = null, DmList attack_modifiers = null)
    {
        radiate();
        return await base.attackby(W, user, modifiers, attack_modifiers);
    }

    // tg: code/game/turfs/closed/wall/mineral_walls.dm:138
    public override object Bumped(atom_movable AM = null)
    {
        radiate();
        return base.Bumped(AM);
    }

    // tg: code/game/turfs/closed/wall/mineral_walls.dm:142
    public override async DmTask hulk_recoil(obj_item_bodypart arm = null, mob_living_carbon_human hulkman = null, float? damage = null)
    {
        damage ??= 41;
        await base.hulk_recoil(arm, hulkman, damage);
    }
}

// tg: code/game/turfs/closed/wall/mineral_walls.dm:228
public partial class turf_closed_wall_mineral_snow : turf_closed_wall_mineral
{
    // tg: code/game/turfs/closed/wall/mineral_walls.dm:245
    public override async DmTask hulk_recoil(obj_item_bodypart arm = null, mob_living_carbon_human hulkman = null, float? damage = null)
    {
        damage ??= 0;
        await base.hulk_recoil(arm, hulkman, damage); //No recoil damage, snow is weak
    }
}

// tg: code/game/turfs/closed/wall/mineral_walls.dm:266
public partial class turf_closed_wall_mineral_titanium : turf_closed_wall_mineral
{
    // tg: code/game/turfs/closed/wall/mineral_walls.dm:303
    public override async DmTask<object> copyTurf(turf copy_to_turf = null, float? copy_air = null, object flags = null)
    {
        object dot = await base.copyTurf(copy_to_turf, copy_air, flags);
        ((turf)dot).transform = transform; // TURF-IDENTITY: the copy is the turf the base returns
        return dot;
    }
}

// tg: code/game/turfs/closed/wall/mineral_walls.dm:299
public partial class turf_closed_wall_mineral_titanium_interior : turf_closed_wall_mineral_titanium
{
    // tg: code/game/turfs/closed/wall/mineral_walls.dm:299
    public override async DmTask<object> copyTurf(turf copy_to_turf = null, float? copy_air = null, object flags = null)
    {
        object dot = await base.copyTurf(copy_to_turf, copy_air, flags);
        ((turf)dot).transform = transform;
        return dot;
    }
}

/////////////////////Plastitanium walls/////////////////////

// tg: code/game/turfs/closed/wall/mineral_walls.dm:316
public partial class turf_closed_wall_mineral_plastitanium : turf_closed_wall_mineral
{
    // tg: code/game/turfs/closed/wall/mineral_walls.dm:411
    public override async DmTask hulk_recoil(obj_item_bodypart arm = null, mob_living_carbon_human hulkman = null, float? damage = null)
    {
        damage ??= 41;
        await base.hulk_recoil(arm, hulkman, damage);
    }

    // tg: code/game/turfs/closed/wall/mineral_walls.dm:414
    public override async DmTask<object> copyTurf(turf copy_to_turf = null, float? copy_air = null, object flags = null)
    {
        object dot = await base.copyTurf(copy_to_turf, copy_air, flags);
        ((turf)dot).transform = transform; // TURF-IDENTITY: the copy is the turf the base returns
        return dot;
    }
}

// tg: code/game/turfs/closed/wall/mineral_walls.dm:160  (Lavaland's ash walker nest, winter biodome and mook village)
public partial class turf_closed_wall_mineral_wood : turf_closed_wall_mineral
{
    // tg: code/game/turfs/closed/wall/mineral_walls.dm:176
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy(tool.get_sharpness()) || !Dm.truthy(tool.force))
            return await base.item_interaction(user, tool, modifiers, __extra);

        float duration = (4.8f * SECONDS / Dm.num(tool.force)) * 2; //In seconds, for now.
        if (tool is obj_item_hatchet || tool is obj_item_fireaxe)
            duration /= 4; //Much better with hatchets and axes.
        if (!Dm.truthy(await do_after(user, duration * 1 * SECONDS, target: this))) //Into deciseconds.
            return ITEM_INTERACT_BLOCKING;

        await dismantle_wall(FALSE, FALSE);
        return ITEM_INTERACT_SUCCESS;
    }
}

// tg: code/game/turfs/closed/wall/mineral_walls.dm:406  (the syndicate lava base's rigged walls)
public partial class turf_closed_wall_mineral_plastitanium_explosive : turf_closed_wall_mineral_plastitanium
{
    // tg: code/game/turfs/closed/wall/mineral_walls.dm:406
    public override object ex_act(object severity = null, object target = null, params object[] __extra)
    {
        var bombcore = Dm.@new<obj_item_bombcore_large>(get_turf(this));
        Waiting.NoSleep(bombcore.detonate());
        return base.ex_act(severity, target, __extra);
    }
}
