// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/petsplosion.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/petsplosion.dm:2
public partial class datum_controller_global_vars : datum_controller
{
    public DmList petsplosion_candidates;
    // tg: code/modules/events/wizard/petsplosion.dm:2
    public virtual void InitGlobalpetsplosion_candidates()
    {
        petsplosion_candidates = (DmList)typecacheof(Dm.list(
            typeof(mob_living_basic_bat),
            typeof(mob_living_basic_butterfly),
            typeof(mob_living_basic_carp_pet_cayenne),
            typeof(mob_living_basic_chicken),
            typeof(mob_living_basic_cow),
            typeof(mob_living_basic_goat),
            typeof(mob_living_basic_goose_vomit),
            typeof(mob_living_basic_lizard),
            typeof(mob_living_basic_mothroach),
            typeof(mob_living_basic_mouse_brown_tom),
            typeof(mob_living_basic_parrot),
            typeof(mob_living_basic_pet),
            typeof(mob_living_basic_pig),
            typeof(mob_living_basic_rabbit),
            typeof(mob_living_basic_sheep),
            typeof(mob_living_basic_sloth),
            typeof(mob_living_basic_snake),
            typeof(mob_living_basic_spider_giant_sgt_araneus)));
        Dm.append(ref gvars_datum_init_order, "petsplosion_candidates");
    }
}

// tg: code/modules/events/wizard/petsplosion.dm:36
public partial class datum_round_event_control_wizard_petsplosion : datum_round_event_control_wizard
{
    // tg: code/modules/events/wizard/petsplosion.dm:35
    public override async DmTask<object> preRunEvent()
    {
        foreach (var animal in Dm.each<mob_living_basic>(GLOB.alive_mob_list))
            count_mob(animal);
        foreach (var animal in Dm.each<mob_living_simple_animal>(GLOB.alive_mob_list))
            count_mob(animal);
        if (mobs_to_dupe > 100 || !Dm.truthy(mobs_to_dupe))
            return EVENT_CANT_RUN;
        return await base.preRunEvent();
    }

    // tg: code/modules/events/wizard/petsplosion.dm:46
    public void count_mob(mob_living animal)
    {
        if (Dm.truthy(is_type_in_typecache(animal, GLOB.petsplosion_candidates)) && Dm.truthy(is_station_level(animal.z)))
            mobs_to_dupe++;
    }
}

// tg: code/modules/events/wizard/petsplosion.dm:55
public partial class datum_round_event_wizard_petsplosion : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/petsplosion.dm:55
    public override async DmTask tick()
    {
        if (activeFor < 30 * countdown)
            return;
        countdown++;
        foreach (var animal in Dm.each<mob_living_basic>(GLOB.alive_mob_list))
            duplicate_mob(animal);
        foreach (var animal in Dm.each<mob_living_simple_animal>(GLOB.alive_mob_list))
            duplicate_mob(animal);
    }

    // tg: code/modules/events/wizard/petsplosion.dm:67
    public void duplicate_mob(mob_living animal)
    {
        if (!Dm.truthy(is_type_in_typecache(animal, GLOB.petsplosion_candidates)) || !Dm.truthy(is_station_level(animal.z)))
            return;
        Dm.@new(animal.type, animal.loc);
        mobs_duped++;
        if (mobs_duped > 400)
            kill();
    }
}
