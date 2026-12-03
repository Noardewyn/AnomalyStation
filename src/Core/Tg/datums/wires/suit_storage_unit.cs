// Translated from tgstation (snapshot 1d99bd7f): code/datums/wires/suit_storage_unit.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the suit storage unit's wires (the hack wire turns the UV bulb's super mode, the safety wire its safeties, the
// zap wire shocks). The var block is generated (D111).

// tg: code/datums/wires/suit_storage_unit.dm:1
public partial class datum_wires_suit_storage_unit : datum_wires
{
    // tg: code/datums/wires/suit_storage_unit.dm:5
    [DmParams("holder")]
    public override async DmTask New(params object[] __extra)
    {
        atom holder = Dm.arg<atom>(__extra, 0);
        wires = Dm.list(
            WIRE_HACK, WIRE_SAFETY,
            WIRE_ZAP
        );
        add_duds(2);
        await base.New(Dm.forward(__extra, holder));
    }

    // tg: code/datums/wires/suit_storage_unit.dm:13
    public override bool interactable(mob user)
    {
        if (!base.interactable(user))
            return false;
        obj_machinery_suit_storage_unit SSU = (obj_machinery_suit_storage_unit)holder;
        return Dm.truthy(SSU.panel_open);
    }

    // tg: code/datums/wires/suit_storage_unit.dm:20
    public override DmList get_status()
    {
        obj_machinery_suit_storage_unit SSU = (obj_machinery_suit_storage_unit)holder;
        DmList status = Dm.list();
        Dm.append(ref status, I18n.T("The UV bulb is [].", Dm.truthy(SSU.uv_super) ? "glowing" : "dim"));
        Dm.append(ref status, I18n.T("The service light is [].", Dm.truthy(SSU.safeties) ? "off" : "on"));
        return status;
    }

    // tg: code/datums/wires/suit_storage_unit.dm:27
    public override async DmTask on_pulse(object wire = null, mob_living user = null)
    {
        obj_machinery_suit_storage_unit SSU = (obj_machinery_suit_storage_unit)holder;
        object sw__1 = wire;
        if (Dm.eq(sw__1, WIRE_HACK))
            SSU.uv_super = Dm.num(!Dm.truthy(SSU.uv_super));
        else if (Dm.eq(sw__1, WIRE_SAFETY))
            SSU.safeties = Dm.num(!Dm.truthy(SSU.safeties));
        else if (Dm.eq(sw__1, WIRE_ZAP))
            await SSU.shock__proc(usr as mob_living, 100);
    }

    // tg: code/datums/wires/suit_storage_unit.dm:37
    public override async DmTask on_cut(object wire = null, float? mend = null, mob_living source = null)
    {
        obj_machinery_suit_storage_unit SSU = (obj_machinery_suit_storage_unit)holder;
        object sw__1 = wire;
        if (Dm.eq(sw__1, WIRE_HACK))
            SSU.uv_super = Dm.num(!Dm.truthy(mend));
        else if (Dm.eq(sw__1, WIRE_SAFETY))
            SSU.safeties = Dm.num(mend);
        else if (Dm.eq(sw__1, WIRE_ZAP))
            await SSU.shock__proc(usr as mob_living, 100);
    }
}
