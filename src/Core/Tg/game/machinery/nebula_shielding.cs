// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/nebula_shielding.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the radioactive nebula's shielders, the engineers' one and the short-lived emergency one of the care package.
// The papers' var blocks and all the vars are generated (D111).

///Machinery that block nebulas. This type is for convenience, you can set nebula shielding on other objects as well using add_to_nebula_shielding()
// tg: code/game/machinery/nebula_shielding.dm:2
public partial class obj_machinery_nebula_shielding : obj_machinery
{
    // tg: code/game/machinery/nebula_shielding.dm:18
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);

        add_to_nebula_shielding(this, nebula_type, nameof(get_nebula_shielding));
        return dot;
    }

    ///Nebula is asking us how strong we are. Return our shield strength is all is well
    // tg: code/game/machinery/nebula_shielding.dm:24
    public virtual async DmTask<object> get_nebula_shielding()
    {
        if (Dm.truthy(panel_open) || Dm.truthy(Dm.bitand(machine_stat, BROKEN)))
            return null;
        if (!Dm.truthy(powered__proc()))
        {
            update_appearance(UPDATE_ICON_STATE);
            return null;
        }

        use_power_from_net(power_use_per_block);
        generate_reward();

        update_appearance(UPDATE_ICON_STATE);

        return shielding_strength;
    }

    ///Generate a resource for defending against the nebula
    // tg: code/game/machinery/nebula_shielding.dm:39
    public virtual void generate_reward()
    {
        return;
    }

    // tg: code/game/machinery/nebula_shielding.dm:42
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        object dot = await base.update_icon_state(__extra);

        if (Dm.truthy(Dm.bitand(machine_stat, BROKEN)))
            icon_state = Dm.text("[]_broken", base_icon_state);
        else if (Dm.truthy(panel_open))
            icon_state = Dm.text("[]_open", base_icon_state);
        else if (Dm.truthy(powered__proc()))
            icon_state = Dm.text("[]_on", base_icon_state);
        else
            icon_state = (string)base_icon_state;
        return dot;
    }
}

///Short-lived nebula shielding sent by centcom in-case there hasn't been shielding for a while
// tg: code/game/machinery/nebula_shielding.dm:56
public partial class obj_machinery_nebula_shielding_emergency : obj_machinery_nebula_shielding
{
    // tg: code/game/machinery/nebula_shielding.dm:63
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);

        _addtimer(Dm.@new<datum_callback>(this, nameof(self_destruct)), detonate_in, file: "code/game/machinery/nebula_shielding.dm", line: 66);
        return dot;
    }

    ///We don't live for very long, so self-destruct
    // tg: code/game/machinery/nebula_shielding.dm:69
    public virtual async DmTask self_destruct()
    {
        await explosion(this, light_impact_range: 5, flame_range: 3, explosion_cause: this);
        qdel(this);
    }

    // tg: code/game/machinery/nebula_shielding.dm:73
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);

        Dm.append(ref dot, span_notice(I18n.T("[] will block the nebula for [] minute\\s with a shield strength of [].", p_They(), round(detonate_in / (1 * MINUTES)), shielding_strength)));
        return dot;
    }

    // tg: code/game/machinery/nebula_shielding.dm:78
    public override async DmTask<object> get_nebula_shielding()
    {
        return shielding_strength; //no strings attached, we will always produce shielding
    }

    // tg: code/game/machinery/nebula_shielding.dm:81
    public override void generate_reward()
    {
        return; //no reward for you
    }
}

///We shield against the radioactive nebula and passively generate tritium
// tg: code/game/machinery/nebula_shielding.dm:86
public partial class obj_machinery_nebula_shielding_radiation : obj_machinery_nebula_shielding
{
    // tg: code/game/machinery/nebula_shielding.dm:99
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);

        Dm.append(ref dot, span_notice(I18n.T("Passively generates tritium. Provides [] levels of nebula shielding when active.", shielding_strength)));
        return dot;
    }

    // tg: code/game/machinery/nebula_shielding.dm:104
    public override void generate_reward()
    {
        var turf = get_turf(this) as turf_open;
        if (isopenturf(turf))
            turf.atmos_spawn_air(Dm.text("[]=1;[]", GAS_TRITIUM, TURF_TEMPERATURE(T20C)));
    }

    // tg: code/game/machinery/nebula_shielding.dm:109
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        return default_deconstruction_screwdriver(user, tool);
    }

    // tg: code/game/machinery/nebula_shielding.dm:112
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        return await default_deconstruction_crowbar(user, tool);
    }
}

///Emergency shielding so people aren't permanently in a radstorm if shit goes very wrong in engineering
// tg: code/game/machinery/nebula_shielding.dm:117
public partial class obj_machinery_nebula_shielding_emergency_radiation : obj_machinery_nebula_shielding_emergency
{
    // tg: code/game/machinery/nebula_shielding.dm:126
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_update_icon_blocker)));
        return dot;
    }

    // tg: code/game/machinery/nebula_shielding.dm:130
    public override async DmTask self_destruct()
    {
        var turf = get_turf(this) as turf_open;
        if (isopenturf(turf))
            turf.atmos_spawn_air(Dm.text("[]=50;[]", GAS_TRITIUM, TURF_TEMPERATURE(T20C))); //causes a small tritium fire when combined with the explosion

        await base.self_destruct();
    }
}
