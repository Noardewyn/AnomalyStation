// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/finales/all_access.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_grand_finale_all_access : datum_grand_finale
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/all_access.dm:8
    public override DmTask trigger(mob_living invoker)
    {
        message_admins(I18n.T("[] removed all door access requirements", key_name(invoker)));
        foreach (var door in Dm.each<obj_machinery_door>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_door))))
        {
            if (!Dm.truthy(is_station_level(door.z)))
                continue;
            unlock_door(door);
        }
        priority_announce(I18n.T("AULIE OXIN FIERA!!"), sound: "sound/effects/magic/knock.ogg", sender_override: invoker.real_name, color_override: "purple");
        return DmTask.CompletedTask;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/all_access.dm:12
    public void unlock_door(obj_machinery_door door)
    {
        door.unlock();
        door.req_access = Dm.list();
        door.req_one_access = Dm.list();
        Waiting.Detach(door.open());
    }
}
