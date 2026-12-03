// Translated from tgstation (snapshot 1d99bd7f): code/game/turfs/open/water.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the water with its lazy fishing spot, its wetting (watery_tile), its scooping (reagent_scoopable_atom), the
// immersion of what enters it (the immerse element) and the deep water's swimming and drowning (swimming_tile); the Lavaland
// water's smoothing (Lavaland L1, D304); the hot spring's steam, waves and warm bath with its moods (the water hater's dislike).
// The var blocks are generated.

// tg: code/game/turfs/open/water.dm:1
[DmPath("/turf/open/water")]
public partial class turf_open_water : turf_open
{
    // tg: code/game/turfs/open/water.dm:45
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        RegisterSignal(this, COMSIG_ATOM_AFTER_SUCCESSFUL_INITIALIZED_ON, nameof(on_atom_inited));
        Waiting.NoSleep(AddElement(typeof(datum_element_watery_tile)));
        if (fishing_datum != null)
            add_lazy_fishing(fishing_datum);
        ADD_TRAIT(this, TRAIT_CATCH_AND_RELEASE, INNATE_TRAIT);
        if (reagent_to_extract != null)
            Waiting.NoSleep(AddElement(typeof(datum_element_reagent_scoopable_atom), reagent_to_extract));
        return dot;
    }

    ///We lazily add the immerse element when something is spawned or crosses this turf and not before.
    // tg: code/game/turfs/open/water.dm:56
    [SignalHandler]
    public virtual void on_atom_inited(datum source = null, atom_movable movable = null)
    {
        UnregisterSignal(this, COMSIG_ATOM_AFTER_SUCCESSFUL_INITIALIZED_ON);
        make_immersed(movable);
    }

    // tg: code/game/turfs/open/water.dm:61
    public override async DmTask<object> Entered(atom_movable arrived = null, atom old_loc = null, DmList old_locs = null)
    {
        object dot = await base.Entered(arrived, old_loc, old_locs);
        make_immersed(arrived);
        return dot;
    }

    // tg: code/game/turfs/open/water.dm:65
    public override async DmTask initialize_occupant(atom_movable occupant = null)
    {
        await base.initialize_occupant(occupant);
        make_immersed(occupant);
    }

    ///Makes this turf immersable, return true if we actually did anything so child procs don't have to repeat our checks
    // tg: code/game/turfs/open/water.dm:70
    public virtual object make_immersed(atom_movable triggering_atom = null)
    {
        if (Dm.truthy(immerse_added) || Dm.truthy(is_type_in_typecache(triggering_atom, GLOB.immerse_ignored_movable)))
            return FALSE;
        Waiting.NoSleep(AddElement(typeof(datum_element_immerse), immerse_overlay, immerse_overlay_alpha));
        immerse_added = TRUE;
        if (Dm.truthy(is_swimming_tile))
            Waiting.NoSleep(AddElement(typeof(datum_element_swimming_tile), stamina_entry_cost, ticking_stamina_cost, ticking_oxy_damage, exhaust_swimmer_prob));
        return TRUE;
    }

    // tg: code/game/turfs/open/water.dm:79
    public override object Destroy(float? force = null)
    {
        UnregisterSignal(this, COMSIG_ATOM_AFTER_SUCCESSFUL_INITIALIZED_ON);
        return base.Destroy(force);
    }
}

// Lavaland L1 (D304): Lavaland's water smooths with the basalt, siderite and shale around it and draws their outlines, as the
// smooth lava does (lava.cs).
// tg: code/game/turfs/open/water.dm:141
public partial class turf_open_water_lavaland_atmos_basalt : turf_open_water_lavaland_atmos
{
    // tg: code/game/turfs/open/water.dm:157
    public override void bitmask_smooth()
    {
        base.bitmask_smooth();
        basalt_junction = ALL_SMOOTHING_JUNCTIONS;
        siderite_junction = ALL_SMOOTHING_JUNCTIONS;
        shale_junction = ALL_SMOOTHING_JUNCTIONS;
        // We need to convert basalt/siderite/shale groups into a readable format
        TgState state = TgState.Current;
        if (state.turf_open_water_lavaland_atmos_basalt_bitmask_smooth__basalt_group == null)
        {
            SET_SMOOTHING_GROUPS(Dm.add(SMOOTH_GROUP_FLOOR_BASALT, SMOOTH_GROUP_MINERAL_WALLS), ref state.turf_open_water_lavaland_atmos_basalt_bitmask_smooth__basalt_group);
            SET_SMOOTHING_GROUPS(Dm.add(SMOOTH_GROUP_FLOOR_SIDERITE, SMOOTH_GROUP_RED_ROCK_WALLS), ref state.turf_open_water_lavaland_atmos_basalt_bitmask_smooth__siderite_group);
            SET_SMOOTHING_GROUPS(Dm.add(SMOOTH_GROUP_FLOOR_SHALE, SMOOTH_GROUP_SHALE_WALLS), ref state.turf_open_water_lavaland_atmos_basalt_bitmask_smooth__shale_group);
        }
        var basalt_group = (DmList)state.turf_open_water_lavaland_atmos_basalt_bitmask_smooth__basalt_group;
        var siderite_group = (DmList)state.turf_open_water_lavaland_atmos_basalt_bitmask_smooth__siderite_group;
        var shale_group = (DmList)state.turf_open_water_lavaland_atmos_basalt_bitmask_smooth__shale_group;
        // After smoothing normally we can check our smoothed directions for possible basalt/siderite/shale tiles
        foreach (object check_dir in Dm.each(GLOB.alldirs))
        {
            float junction = Dm.num(Dm.bitor(dir_to_junction(check_dir), all_junctions_of_dir(check_dir)));
            if (!Dm.truthy(Dm.bitand(junction, Dm.num(smoothing_junction))))
                continue;
            var to_smooth = get_step(this, Dm.num(check_dir)) as turf;
            if (to_smooth == null || !Dm.truthy(to_smooth.smoothing_groups))
                continue;
            DmList groups = (DmList)to_smooth.smoothing_groups;
            foreach (object key in Dm.each(groups))
            {
                object group = groups[key];
                if (Dm.truthy(Dm.bitand(group, basalt_group[key])))
                    basalt_junction = Dm.bitand(basalt_junction, Dm.bitnot(junction));
                else if (Dm.truthy(Dm.bitand(group, siderite_group[key])))
                    siderite_junction = Dm.bitand(siderite_junction, Dm.bitnot(junction));
                else if (Dm.truthy(Dm.bitand(group, shale_group[key])))
                    shale_junction = Dm.bitand(shale_junction, Dm.bitnot(junction));
            }
        }
    }

    // tg: code/game/turfs/open/water.dm:183
    public override void smooth_icon__proc()
    {
        base.smooth_icon__proc();
        update_appearance(Dm.bitnot(UPDATE_SMOOTHING));
    }

    // tg: code/game/turfs/open/water.dm:187
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        DmList dot = await base.update_overlays(__extra) as DmList;
        if (basalt_junction != ALL_SMOOTHING_JUNCTIONS)
            Dm.append(ref dot, mutable_appearance(Dm.resource("icons/turf/floors/basalt_outline.dmi"), Dm.text("basalt_outline-[]", basalt_junction)));
        if (siderite_junction != ALL_SMOOTHING_JUNCTIONS)
            Dm.append(ref dot, mutable_appearance(Dm.resource("icons/turf/floors/siderite_outline.dmi"), Dm.text("siderite_outline-[]", siderite_junction)));
        if (shale_junction != ALL_SMOOTHING_JUNCTIONS)
            Dm.append(ref dot, mutable_appearance(Dm.resource("icons/turf/floors/shale_outline.dmi"), Dm.text("shale_outline-[]", shale_junction)));
        return dot;
    }

    // tg: code/game/turfs/open/water.dm:196
    public override object get_smooth_underlay_icon(mutable_appearance underlay_appearance = null, turf asking_turf = null, object adjacency_dir = null)
    {
        underlay_appearance.icon = Dm.resource("icons/turf/floors.dmi"); // /turf/open/misc/asteroid/basalt::icon
        underlay_appearance.icon_state = "basalt"; // /turf/open/misc/asteroid/basalt::icon_state
        return TRUE;
    }
}

// rules 10.6: the proc-level statics above, made on first use
public sealed partial class TgState
{
    internal object turf_open_water_lavaland_atmos_basalt_bitmask_smooth__basalt_group;
    internal object turf_open_water_lavaland_atmos_basalt_bitmask_smooth__siderite_group;
    internal object turf_open_water_lavaland_atmos_basalt_bitmask_smooth__shale_group;
}

// tg: code/game/turfs/open/water.dm:107  (Lavaland's beach biodome)
public partial class turf_open_water_beach : turf_open_water
{
    // tg: code/game/turfs/open/water.dm:117
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_MESSAGE_IN_A_BOTTLE_LOCATION, INNATE_TRAIT);
        return dot;
    }
}

/**
 * A special subtype of water with steam particles and a status effect similar to showers, that's however only applied if
 * the living mob inside the turf is actually immersed in it (eg. not flying, not floating).
 */
// tg: code/game/turfs/open/water.dm:213
public partial class turf_open_water_hot_spring : turf_open_water
{
    // tg: code/game/turfs/open/water.dm:225
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        // We need to add the immerse element now because the icon_states are randomized and
        // we don't want to end up with 4 different immerse elements, which would cause
        // the immerse trait to be repeatedly removed and readded as someone moves within the pool,
        // replacing the status effect over and over, which can be seen through the status effect alert icon.
        if (!Dm.truthy(immerse_added))
        {
            Waiting.NoSleep(AddElement(typeof(datum_element_immerse), immerse_overlay, immerse_overlay_alpha));
            immerse_added = TRUE;
        }
        icon_state = Dm.text("pool_[]", rand(1, 4));
        var holder = add_shared_particles(typeof(particles_hotspring_steam), Dm.text("hot_springs_[]", GET_TURF_PLANE_OFFSET(this)), pool_size: 4) as obj_effect_abstract_shared_particle_holder;
        // Render the steam over mobs and objects on the game plane
        holder.vis_flags = Dm.bitand(holder.vis_flags, Dm.bitnot(VIS_INHERIT_PLANE));
        // And be unaffected by ambient occlusions, which would render the steam grey
        holder.plane = MUTATE_PLANE(MASSIVE_OBJ_PLANE, this);
        add_filter("hot_spring_waves", 1, wave_filter(y: 1, size: 1, offset: 0, flags: WAVE_BOUNDED) as DmList);
        object filter = get_filter("hot_spring_waves");
        Dm.animate(filter, Dm.named("offset", 1), Dm.named("time", 3 * SECONDS), Dm.named("loop", -1), Dm.named("easing", QUAD_EASING));
        Dm.animate(Dm.named("offset", 0), Dm.named("time", 3 * SECONDS), Dm.named("easing", QUAD_EASING));
        return dot;
    }

    // tg: code/game/turfs/open/water.dm:245
    public override object Destroy(float? force = null)
    {
        remove_shared_particles(Dm.text("hot_springs_[]", GET_TURF_PLANE_OFFSET(this)));
        remove_filter("hot_spring_waves");
        foreach (atom_movable movable in Dm.each<atom_movable>(contents))
            exit_hot_spring(movable);
        return base.Destroy(force);
    }

    // tg: code/game/turfs/open/water.dm:252
    public override async DmTask<object> Entered(atom_movable arrived = null, atom old_loc = null, DmList old_locs = null)
    {
        object dot = await base.Entered(arrived, old_loc, old_locs);
        if (!Dm.truthy(Dm.bitand(flags_1, INITIALIZED_1)))
            return dot;
        if (!Dm.truthy(Dm.bitand(arrived.flags_1, INITIALIZED_1))) // If arrived hasn't finished its own Initialize() yet (e.g. during its own creation during mapload), on_atom_inited() will already call enter_hot_spring() for it once
            return dot;
        enter_hot_spring(arrived);
        return dot;
    }

    // tg: code/game/turfs/open/water.dm:260
    public override async DmTask initialize_occupant(atom_movable occupant = null)
    {
        await base.initialize_occupant(occupant);
        // Uninitialized occupants use on_atom_inited() once their own initialization finishes.
        if (!Dm.truthy(Dm.bitand(occupant.flags_1, INITIALIZED_1)))
            return;
        enter_hot_spring(occupant);
    }

    // tg: code/game/turfs/open/water.dm:267
    [SignalHandler]
    public override void on_atom_inited(datum source = null, atom_movable movable = null)
    {
        enter_hot_spring(movable);
    }

    ///Registers the signals from the immerse element and calls dip_in if the movable has the required trait.
    // tg: code/game/turfs/open/water.dm:271
    public virtual object enter_hot_spring(atom_movable movable = null)
    {
        if (Dm.truthy(is_type_in_typecache(movable, GLOB.immerse_ignored_movable))) // So we don't immerse weird things like turf decals/effects, projectiles, etc
            return FALSE;
        RegisterSignal(movable, SIGNAL_ADDTRAIT(TRAIT_IMMERSED), nameof(dip_in));
        if (isliving(movable)) //so far, exiting a hot spring only has effects on living mobs.
            RegisterSignal(movable, SIGNAL_REMOVETRAIT(TRAIT_IMMERSED), nameof(dip_out));

        if (HAS_TRAIT(movable, TRAIT_IMMERSED))
            dip_in(movable);
        return null;
    }

    ///Handles washing the movable and adding a status effect plus mood event to living mobs.
    // tg: code/game/turfs/open/water.dm:282
    [SignalHandler]
    public virtual void dip_in(atom_movable movable = null, params object[] __extra)
    {
        Waiting.NoSleep(movable.wash(Dm.bitor(CLEAN_RAD, CLEAN_WASH)));
        if (!isliving(movable))
            return;

        mob_living living = (mob_living)movable;
        if (Dm.truthy(living.has_status_effect(typeof(datum_status_effect_washing_regen_hot_spring))))
            return;
        Waiting.NoSleep(living.apply_status_effect(typeof(datum_status_effect_washing_regen_hot_spring)));
        if (!HAS_TRAIT(living, TRAIT_WATER_HATER) || HAS_TRAIT(living, TRAIT_WATER_ADAPTATION))
            Waiting.NoSleep(living.add_mood_event("hot_spring", typeof(datum_mood_event_hot_spring)));
        else
            Waiting.NoSleep(living.add_mood_event("hot_spring", typeof(datum_mood_event_hot_spring_hater)));
    }

    // tg: code/game/turfs/open/water.dm:297
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        object dot = await base.Exited(gone, direction);
        exit_hot_spring(gone);
        return dot;
    }

    //Unregister the signals and remove the status effect from mobs unless they're moving to another hot spring turf.
    // tg: code/game/turfs/open/water.dm:302
    public virtual void exit_hot_spring(atom_movable movable = null)
    {
        UnregisterSignal(movable, Dm.list(SIGNAL_ADDTRAIT(TRAIT_IMMERSED), SIGNAL_REMOVETRAIT(TRAIT_IMMERSED)));
        if (!isliving(movable))
            return;
        mob_living living = (mob_living)movable;
        if (!Dm.truthy(living.has_status_effect(typeof(datum_status_effect_washing_regen_hot_spring))) || living.loc is turf_open_water_hot_spring)
            return;
        dip_out(living);
    }

    ///Handles removing the status effect from mobs.
    // tg: code/game/turfs/open/water.dm:312
    [SignalHandler]
    public virtual void dip_out(mob_living living = null, params object[] __extra)
    {
        living.remove_status_effect(typeof(datum_status_effect_washing_regen_hot_spring));
        if (!HAS_TRAIT(living, TRAIT_WATER_HATER) || HAS_TRAIT(living, TRAIT_WATER_ADAPTATION))
            Waiting.NoSleep(living.add_mood_event("hot_spring", typeof(datum_mood_event_hot_spring_left)));
        else
            Waiting.NoSleep(living.add_mood_event("hot_spring", typeof(datum_mood_event_hot_spring_hater_left)));
    }
}
