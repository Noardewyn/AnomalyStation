// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/wormborn.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/components/wormborn.dm:1
public partial class datum_component_wormborn : datum_component
{
    // tg: code/datums/components/wormborn.dm:3
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        var result = await base.Initialize(__extra);
        return parent is mob_living ? result : COMPONENT_INCOMPATIBLE;
    }

    // tg: code/datums/components/wormborn.dm:8
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_LIVING_DEATH, nameof(second_breath));
    }

    // tg: code/datums/components/wormborn.dm:12
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        UnregisterSignal(parent, COMSIG_LIVING_DEATH);
    }

    // tg: code/datums/components/wormborn.dm:16
    [SignalHandler]
    public void second_breath(mob_living source)
    {
        if (get_area(source) == GLOB.areas_by_type[typeof(area_centcom_wizard_station)])
            return;
        if (source.buckled != null)
            Waiting.NoSleep(source.buckled.unbuckle_mob(source, force: TRUE));
        if (Dm.truthy(Dm.bitand(source.movement_type, VENTCRAWLING)))
            Waiting.NoSleep(source.forceMove(get_turf(source)));
        var worm = Dm.@new<mob_living_basic_wizard_worm>(get_turf(source));
        if (source.mind != null)
            Waiting.NoSleep(source.mind.transfer_to(worm));
        Waiting.NoSleep(source.forceMove(worm));
    }
}

// tg: code/datums/components/wormborn.dm:30
public partial class mob_living_basic_wizard_worm : mob_living_basic
{
    // tg: code/datums/components/wormborn.dm:50
    public override object has_gravity(turf gravity_turf = null) => TRUE;

    // tg: code/datums/components/wormborn.dm:53
    public override object can_be_pulled(object user = null, object force = null) => FALSE;

    // tg: code/datums/components/wormborn.dm:56
    [DmParams("mapload", "spawn_bodyparts")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_wall_tearer)));
        if (Dm.truthy(Dm.arg(__extra, 0) ?? TRUE))
            build_tail();
        return result;
    }

    // tg: code/datums/components/wormborn.dm:63
    public void build_tail(mob_living tail = null)
    {
        Waiting.NoSleep(AddComponent(typeof(datum_component_mob_chain), null, TRUE, TRUE));
        var previous = this;
        for (var i = 1; i <= 5; i++)
            previous = new_segment(previous);
        update_appearance(UPDATE_ICON_STATE);
    }

    // tg: code/datums/components/wormborn.dm:70
    public mob_living_basic_wizard_worm new_segment(mob_living_basic_wizard_worm behind)
    {
        var segment = (mob_living_basic_wizard_worm)Dm.@new(type, drop_location(), FALSE);
        ADD_TRAIT(segment, TRAIT_PERMANENTLY_MORTAL, INNATE_TRAIT);
        Waiting.NoSleep(segment.AddComponent(typeof(datum_component_mob_chain), behind, TRUE, TRUE));
        return segment;
    }
}
