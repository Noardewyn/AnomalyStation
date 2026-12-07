// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/object_rain.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/object_rain.dm:53
public partial class datum_round_event_wizard_object_rain : datum_round_event_wizard
{
    private static DmList Regions() => Dm.list(
        Dm.kv("Cargo Bay", typeof(area_station_cargo)),
        Dm.kv("Engineering Division", typeof(area_station_engineering)),
        Dm.kv("Medbay", typeof(area_station_medical)),
        Dm.kv("Recreation and Relaxation Division", typeof(area_station_commons)),
        Dm.kv("Science Division", typeof(area_station_science)),
        Dm.kv("Security Department", typeof(area_station_security)),
        Dm.kv("Station Corridors", typeof(area_station_hallway)));

    // tg: code/modules/events/wizard/object_rain.dm:53
    public override async DmTask<object> setup()
    {
        var possible_regions = Regions();
        target_region ??= pick(possible_regions);
        target_turfs = Dm.list();
        foreach (var tile in Dm.each<turf>(get_area_turfs(possible_regions[target_region], subtypes: TRUE) as DmList))
            if (!Dm.truthy(await tile.is_blocked_turf(exclude_mobs: TRUE)))
                target_turfs.Add(tile);
        return null;
    }

    // tg: code/modules/events/wizard/object_rain.dm:62
    public override async DmTask tick()
    {
        for (float to_spawn = rand(0, max_things_per_second); to_spawn > 0; to_spawn--)
            _addtimer(Dm.@new<datum_callback>(this, nameof(drop_item)), rand(0, SECONDS), file: "code/modules/events/wizard/object_rain.dm", line: 67);
    }

    // tg: code/modules/events/wizard/object_rain.dm:69
    public async DmTask drop_item()
    {
        if (target_turfs.len == 0)
            return;
        object landing_atom = get_item();
        if (!Dm.truthy(landing_atom))
            return;
        await podspawn(Dm.list(Dm.kv("target", pick_n_take(target_turfs)), Dm.kv("style", typeof(datum_pod_style_seethrough)),
            Dm.kv("spawn", landing_atom), Dm.kv("delays", Dm.list(Dm.kv(POD_TRANSIT, 0), Dm.kv(POD_FALLING, 3 * SECONDS),
            Dm.kv(POD_OPENING, 0), Dm.kv(POD_LEAVING, 0))), Dm.kv("effectStealth", TRUE), Dm.kv("effectQuiet", TRUE)));
    }

    // tg: code/modules/events/wizard/object_rain.dm:83
    public override async DmTask announce__proc(object fake = null)
    {
        priority_announce(I18n.T("Anomalous weather patterns forecast in the [].", target_region), I18n.T("Janitorial alert"));
    }

    // tg: code/modules/events/wizard/object_rain.dm:87
    public virtual object get_item() => null;
}

// tg: code/modules/events/wizard/object_rain.dm:95
public partial class datum_round_event_wizard_object_rain_animal : datum_round_event_wizard_object_rain
{
    // tg: code/modules/events/wizard/object_rain.dm:94
    public override object get_item()
    {
        var possible_paths = Dm.list(
            Dm.kv(typeof(mob_living_basic_pet_dog_corgi_puppy), 5),
            Dm.kv(typeof(mob_living_basic_pet_cat_kitten), 5),
            Dm.kv(typeof(mob_living_basic_frog), 5),
            Dm.kv(typeof(mob_living_basic_frog_rare), 1),
            Dm.kv(typeof(mob_living_basic_axolotl), 1),
            Dm.kv(typeof(mob_living_basic_pet_dog_corgi_puppy_void), 1),
            Dm.kv(typeof(mob_living_basic_pet_dog_corgi_puppy_slime), 1));
        return Dm.@new((Type)pick_weight(possible_paths), pick(target_turfs));
    }
}

// tg: code/modules/events/wizard/object_rain.dm:113
public partial class datum_round_event_wizard_object_rain_food : datum_round_event_wizard_object_rain
{
    // tg: code/modules/events/wizard/object_rain.dm:111
    public override object get_item()
    {
        return get_random_food();
    }
}

// tg: code/modules/events/wizard/object_rain.dm:119
public partial class datum_round_event_wizard_object_rain_cash : datum_round_event_wizard_object_rain
{
    // tg: code/modules/events/wizard/object_rain.dm:117
    public override object get_item()
    {
        var possible_paths = Dm.list(
            Dm.kv(typeof(obj_item_coin_iron), 100),
            Dm.kv(typeof(obj_item_coin_plastic), 100),
            Dm.kv(typeof(obj_item_coin_silver), 60),
            Dm.kv(typeof(obj_item_coin_plasma), 30),
            Dm.kv(typeof(obj_item_coin_uranium), 30),
            Dm.kv(typeof(obj_item_coin_titanium), 30),
            Dm.kv(typeof(obj_item_coin_diamond), 20),
            Dm.kv(typeof(obj_item_coin_bananium), 20),
            Dm.kv(typeof(obj_item_coin_adamantine), 20),
            Dm.kv(typeof(obj_item_coin_mythril), 20),
            Dm.kv(typeof(obj_item_coin_runite), 20),
            Dm.kv(typeof(obj_item_coin_twoheaded), 10),
            Dm.kv(typeof(obj_item_coin_antagtoken), 10),
            Dm.kv(typeof(obj_item_stack_spacecash_c10), 80),
            Dm.kv(typeof(obj_item_stack_spacecash_c20), 50),
            Dm.kv(typeof(obj_item_stack_spacecash_c50), 30),
            Dm.kv(typeof(obj_item_stack_spacecash_c100), 10),
            Dm.kv(typeof(obj_item_stack_spacecash_c500), 5),
            Dm.kv(typeof(obj_item_stack_spacecash_c1000), 1));
        return Dm.@new((Type)pick_weight(possible_paths));
    }
}

// tg: code/modules/events/wizard/object_rain.dm:148
public partial class datum_round_event_wizard_object_rain_fish : datum_round_event_wizard_object_rain
{
    // tg: code/modules/events/wizard/object_rain.dm:146
    public override object get_item()
    {
        return Dm.@new((Type)pick(subtypesof(typeof(obj_item_fish))));
    }
}
