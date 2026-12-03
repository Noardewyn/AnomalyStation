// Translated from tgstation (snapshot 1d99bd7f): code/datums/wires/collar_bomb.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the collar bomb's one wire, whose pulse (by a multitool or an attached assembly such as a signaler) starts the
// collar's countdown. Its wearer cannot reach it, and an EMP does not pulse it. The var block is generated (D111).

// tg: code/datums/wires/collar_bomb.dm:2
public partial class datum_wires_collar_bomb : datum_wires
{
    // tg: code/datums/wires/collar_bomb.dm:7
    public override bool interactable(mob user)
    {
        bool dot = base.interactable(user);
        if (user.get_item_by_slot(ITEM_SLOT_NECK) == holder)
            return false;
        return dot;
    }

    // tg: code/datums/wires/collar_bomb.dm:12
    public override async DmTask on_pulse(object wire = null, mob_living user = null)
    {
        var collar = (obj_item_clothing_neck_collar_bomb)holder;
        if (Dm.truthy(collar.active))
        {
            await base.on_pulse(wire, user);
            return;
        }
        await collar.explosive_countdown(ticks_left: 5);
        if (!ishuman(collar.loc))
        {
            await base.on_pulse(wire, user);
            return;
        }
        var brian = (mob_living_carbon_human)collar.loc;
        if (brian.get_item_by_slot(ITEM_SLOT_NECK) != collar)
        {
            await base.on_pulse(wire, user);
            return;
        }
        mob triggerer = user;
        obj_item_assembly assembly = null;
        if (triggerer == null)
        {
            assembly = assemblies?[colors[1]] as obj_item_assembly;
            if (assembly != null)
                triggerer = get_mob_by_key(assembly.fingerprintslast) as mob;
        }
        brian.investigate_log(Dm.text("has had their [] triggered []." , collar,
            triggerer != null ? Dm.text("by [][]", (object)user ?? assembly, assembly != null ? " last touched by triggerer" : "") : ""), INVESTIGATE_DEATHS);
        await base.on_pulse(wire, user);
    }

    ///I'd rather not get people killed by EMP here.
    // tg: code/datums/wires/collar_bomb.dm:32
    public override async DmTask emp_pulse()
    {
        return;
    }
}
