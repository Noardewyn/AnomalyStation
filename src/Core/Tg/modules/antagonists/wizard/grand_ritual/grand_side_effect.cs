// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_grand_side_effect : datum
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:13
    public virtual object can_trigger(turf location) => Dm.truthy(@abstract) ? FALSE : TRUE;
    public virtual DmTask trigger(float potency, turf location) => DmTask.CompletedTask;

    protected static async DmTask<DmList> clear_tiles(int radius, turf location)
    {
        var tiles = Dm.list();
        foreach (var tile in Dm.each<turf>(range(radius, location)))
            if (!Dm.truthy(await tile.is_blocked_turf(exclude_mobs: TRUE)))
                tiles.Add(tile);
        return tiles;
    }
}

public partial class datum_grand_side_effect_emp : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:130
    public override async DmTask trigger(float potency, turf location)
    {
        var heavy = 3 * potency / GRAND_RITUAL_FINALE_COUNT;
        await empulse(location, heavy, 3 + heavy, emp_source: this);
    }
}

public partial class datum_grand_side_effect_smoke : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:249
    public override async DmTask trigger(float potency, turf location)
    {
        // DEVIATION(DV1023): the smoke's sound plays at the ritual's location.
        playsound(location, Dm.resource("sound/effects/magic/smoke.ogg"), 50, TRUE);
        await do_smoke(round(2 + 2 * potency / GRAND_RITUAL_FINALE_COUNT), location, location, smoke_type: typeof(datum_effect_system_fluid_spread_smoke_colourful));
    }
}

public partial class obj_effect_particle_effect_fluid_smoke_colourful : obj_effect_particle_effect_fluid_smoke
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:273
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        color = Dm.pick(Dm.list("#ff0033", "#3366ff", "#10802d", "#ee55ba", "#e9ea53", "#3f484e",
            "#d6e1f0", "#6b30bc", "#72491e", "#39e2dd", "#50f038"));
        return result;
    }
}

public partial class datum_grand_side_effect_slippery : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:164
    public override async DmTask trigger(float potency, turf location)
    {
        var radius = 2 + 2 * potency / GRAND_RITUAL_FINALE_COUNT;
        var lube = Dm.@new<datum_reagents>(1000);
        await lube.add_reagent(typeof(datum_reagent_lube), 100);
        lube.my_atom = location;
        await lube.create_foam(typeof(datum_effect_system_fluid_spread_foam), DIAMOND_AREA(radius));
        qdel(lube);
    }
}

public partial class datum_grand_side_effect_gore : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:281
    public override async DmTask trigger(float potency, turf location)
    {
        var tiles = await clear_tiles(2, location);
        if (tiles.len > 0)
            for (int i = 0; i < 4; i++)
                Dm.@new<obj_effect_gibspawner_generic>(Dm.pick(tiles));
    }
}

public partial class datum_grand_side_effect_orchestra : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:407
    public override async DmTask trigger(float potency, turf location)
    {
        var tiles = await clear_tiles(2, location);
        for (float count = 1 + 3 * potency / GRAND_RITUAL_FINALE_COUNT; count > 0 && tiles.len > 0; count--)
        {
            var monkey = Dm.@new<mob_living_carbon_human_species_monkey>(pick_n_take(tiles));
            await monkey.equip_to_slot_or_del(Dm.@new<obj_item_clothing_under_suit_waiter>(monkey), ITEM_SLOT_ICLOTHING);
            await monkey.put_in_hands((obj_item)Dm.@new((Type)Dm.pick(subtypesof(typeof(obj_item_instrument)))));
        }
    }
}

public partial class datum_grand_side_effect_translocate : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:135
    public override object can_trigger(turf location)
    {
        int count = 0;
        foreach (var victim in Dm.each<mob_living>(range(5, location)))
            if (++count == 2)
                return TRUE;
        return FALSE;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:146
    public override async DmTask trigger(float potency, turf location)
    {
        var mobs = Dm.list();
        var locations = Dm.list();
        foreach (var victim in Dm.each<mob_living>(range(5, location)))
        {
            mobs.Add(victim);
            locations.Add(victim.loc);
        }
        shuffle_inplace(locations);
        shuffle_inplace(mobs);
        foreach (var victim in Dm.each<mob_living>(mobs))
        {
            if (locations.len == 0)
                break;
            Dm.@new<obj_effect_particle_effect_fluid_smoke>(get_turf(victim)).lifetime = 2 * SECONDS;
            await do_teleport(victim, pop(locations) as atom, channel: TELEPORT_CHANNEL_MAGIC);
        }
    }
}

public partial class datum_grand_side_effect_scramble_turfs : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:42
    public override async DmTask trigger(float potency, turf location)
    {
        playsound(location, "sound/effects/magic/timeparadox2.ogg", 60, TRUE);
        var spell = Dm.@new<datum_action_cooldown_spell_spacetime_dist>();
        await spell.cast(location);
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/qdel", spell), (10 + 5 * potency / GRAND_RITUAL_FINALE_COUNT) * SECONDS);
    }
}

public partial class datum_grand_side_effect_transmogrify_area : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:55
    public override async DmTask trigger(float potency, turf location)
    {
        var theme = (datum_dimension_theme)Dm.@new((Type)Dm.pick(subtypesof(typeof(datum_dimension_theme))));
        var radius = round(2 + 2 * potency / GRAND_RITUAL_FINALE_COUNT);
        var tiles = Dm.list();
        foreach (var tile in Dm.each<turf>(orange(radius, location)))
            if (Dm.truthy(theme.can_convert(tile)))
                tiles.Add(tile);
        if (Dm.truthy(theme.can_convert(location)))
            await theme.apply_theme(location);
        for (int distance = 1; distance <= radius; distance++)
        {
            var ring = Dm.list();
            foreach (var tile in Dm.each<turf>(tiles))
                if (get_dist(location, tile) == distance)
                    ring.Add(tile);
            _addtimer(Dm.@new<datum_callback>(this, nameof(staggered_transform), theme, ring), 5 * distance);
        }
    }
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:76
    public DmTask staggered_transform(datum_dimension_theme theme, DmList transform_turfs) =>
        theme.apply_theme_to_list_of_turfs(transform_turfs);
}

public partial class datum_grand_side_effect_create_anomalies : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:92
    public override async DmTask trigger(float potency, turf location)
    {
        var count = Math.Clamp(round(rand(1, 4) - 1 + 2 * potency / GRAND_RITUAL_FINALE_COUNT), 1, 4);
        var types = Dm.list(Dm.kv(typeof(obj_effect_anomaly_bioscrambler), 1), Dm.kv(typeof(obj_effect_anomaly_hallucination), 2),
            Dm.kv(typeof(obj_effect_anomaly_grav), 2), Dm.kv(typeof(obj_effect_anomaly_flux_minor), 3));
        var tiles = await clear_tiles(4, location);
        Dm.remove(tiles, location);
        while (tiles.len > 0 && count-- > 0)
        {
            var path = (Type)Dm.pick(types);
            types[path] = Dm.num(types[path]) - 1;
            if (!Dm.truthy(types[path]))
                Dm.remove(types, path);
            var anomaly = (obj_effect_anomaly)Dm.@new(path, Dm.pick(tiles), rand(15 * SECONDS, 30 * SECONDS));
            qdel(anomaly.anomaly_core_value);
            anomaly.anomaly_core_value = null;
        }
    }
}


public partial class datum_grand_side_effect_spawn_delayed_mobs : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:373
    public override async DmTask trigger(float potency, turf location)
    {
        var tiles = await clear_tiles(3, location);
        var path = Dm.pick(Dm.list(typeof(mob_living_basic_carp), typeof(mob_living_basic_illusion),
            typeof(mob_living_basic_killer_tomato), typeof(mob_living_basic_skeleton), typeof(mob_living_basic_wumborian_fugu),
            typeof(mob_living_simple_animal_hostile_ooze)));
        for (float count = 1 + 3 * potency / GRAND_RITUAL_FINALE_COUNT; count > 0 && tiles.len > 0; count--)
            _addtimer(Dm.@new<datum_callback>(this, nameof(create_portal), path, pick_n_take(tiles)), rand(0, SECONDS));
    }

    public void create_portal(Type path, turf tile)
    {
        var delay = rand(10 * SECONDS, 15 * SECONDS);
        Dm.@new<obj_effect_temp_visual_delayed_mob_portal>(tile, delay);
        _addtimer(Dm.@new<datum_callback>(this, nameof(create_mob), path, tile), delay);
    }

    public void create_mob(Type path, turf tile)
    {
        if (tile == null || path == null)
            return;
        // DEVIATION(DV1023): the portal's sound plays at the mob's arrival tile.
        playsound(tile, Dm.resource("sound/effects/magic/teleport_app.ogg"), 60, TRUE);
        do_sparks(5, FALSE, tile);
        Dm.@new(path, tile);
    }
}

public partial class datum_grand_side_effect_summon_crewmate : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:182
    private DmList eligible_crew(turf location)
    {
        var result = Dm.list();
        var ourArea = get_area(location);
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.human_list))
            if (Dm.truthy(is_valid_crewmate(human, ourArea as area)))
                result.Add(human);
        return result;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:196
    public object is_valid_crewmate(mob_living_carbon_human crewmate, area our_area) =>
        crewmate.mind != null && !Dm.truthy(datum_grand_finale.is_human_invader(crewmate)) && !Dm.eq(get_area(crewmate), our_area) ? TRUE : FALSE;

    public override object can_trigger(turf location) => Dm.truthy(base.can_trigger(location)) && eligible_crew(location).len > 0 ? TRUE : FALSE;

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:199
    public override async DmTask trigger(float potency, turf location)
    {
        var candidates = eligible_crew(location);
        var tiles = await clear_tiles(1, location);
        if (tiles.len == 0 || candidates.len == 0)
            return;
        playsound(location, "sound/effects/magic/lightning_chargeup.ogg", 65, TRUE);
        var tile = Dm.pick(tiles) as turf;
        Dm.@new<obj_effect_temp_visual_teleport_abductor>(tile);
        var human = (mob_living_carbon_human)Dm.pick(candidates);
        playsound(get_turf(human), "sound/effects/magic/repulse.ogg", 60, TRUE);
        await human.Immobilize(9 * SECONDS);
        await human.AddElement(typeof(datum_element_forced_gravity), 0);
        human.add_filter("teleport_glow", 2, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", "#de3aff48"), Dm.kv("size", 2)));
        human.visible_message(span_warning(I18n.T("[] suddenly floats up into the air!", human)), span_warning(I18n.T("You feel a tug in your chest, and are lifted upwards into the air!")));
        _addtimer(Dm.@new<datum_callback>(this, nameof(summon_crewmate), human, tile), 9 * SECONDS);
    }

    public async DmTask summon_crewmate(mob_living human, turf destination)
    {
        var origin = get_turf(human);
        human.RemoveElement(typeof(datum_element_forced_gravity), 0);
        human.remove_filter("teleport_glow");
        if (Dm.truthy(await do_teleport(human, destination, asoundin: "sound/effects/phasein.ogg", channel: TELEPORT_CHANNEL_MAGIC)))
        {
            Dm.@new<obj_effect_particle_effect_fluid_smoke>(origin).lifetime = 2 * SECONDS;
            origin.visible_message(span_warning(I18n.T("[] disappears in a puff of smoke!", human)));
        }
        else
            human.visible_message(span_notice(I18n.T("[] sinks back to the ground.", human)));
    }
}

public partial class datum_grand_side_effect_create_food : datum_grand_side_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:294
    public override DmTask trigger(float potency, turf location)
    {
        Dm.@new<obj_effect_abstract_local_food_rain>(location, (10 + 20 * potency / GRAND_RITUAL_FINALE_COUNT) * SECONDS);
        return DmTask.CompletedTask;
    }
}

public partial class obj_effect_abstract_local_food_rain : obj_effect_abstract
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:305
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        max_foods_per_second = 3;
        _addtimer(Dm.@new<datum_callback>(this, nameof(end_rain)), Dm.num(__extra.Length > 0 ? __extra[0] : null));
        Waiting.WaitforFalse(create_food(2 * SECONDS));
        START_PROCESSING(SSprocessing, this);
        return result;
    }

    public override object Destroy(float? force = null)
    {
        STOP_PROCESSING(SSprocessing, this);
        return base.Destroy(force);
    }

    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        Waiting.WaitforFalse(create_food(Dm.num(seconds_per_tick)));
        return null;
    }

    public async DmTask create_food(float seconds_per_tick)
    {
        var count = rand(0, max_foods_per_second * seconds_per_tick);
        if (count == 0)
            return;
        var tiles = Dm.list();
        foreach (var tile in Dm.each<turf>(Builtins.range(range, this)))
            if (!Dm.truthy(await tile.is_blocked_turf(exclude_mobs: TRUE)))
                tiles.Add(tile);
        while (count-- > 0 && tiles.len > 0)
            _addtimer(Dm.@new<datum_callback>(this, nameof(drop_food), pick_n_take(tiles)), rand(0, SECONDS * seconds_per_tick));
    }

    public async DmTask drop_food(turf tile)
    {
        await podspawn(Dm.list(Dm.kv("target", tile), Dm.kv("style", typeof(datum_pod_style_seethrough)), Dm.kv("spawn", get_random_food()),
            Dm.kv("delays", Dm.list(Dm.kv(POD_TRANSIT, 0), Dm.kv(POD_FALLING, 3 * SECONDS), Dm.kv(POD_OPENING, 0), Dm.kv(POD_LEAVING, 0))),
            Dm.kv("effectStealth", TRUE), Dm.kv("effectQuiet", TRUE)));
    }

    public void end_rain() => qdel(this);
}


public partial class obj_effect_temp_visual_delayed_mob_portal : obj_effect_temp_visual
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_side_effect.dm:394
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        duration = __extra.Length > 0 ? Dm.num(__extra[0]) : 15 * SECONDS;
        animate(this, Dm.named("transform", matrix().Scale(0)), Dm.named("time", 0));
        animate(Dm.named("transform", matrix()), Dm.named("time", 2));
        add_filter("portal_ripple", 2, Dm.list(Dm.kv("type", "ripple"), Dm.kv("flags", WAVE_BOUNDED), Dm.kv("radius", 0), Dm.kv("size", 2)));
        animate(get_filter("portal_ripple"), Dm.named("radius", 0), Dm.named("time", 2), Dm.named("size", 2), Dm.named("easing", JUMP_EASING), Dm.named("loop", -1), Dm.named("flags", ANIMATION_PARALLEL));
        animate(Dm.named("radius", 32), Dm.named("time", 15), Dm.named("size", 0));
        return base.Initialize(mapload, __extra);
    }
}
