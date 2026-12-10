// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/spawn_panel/admin_hotkeys.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/admin/spawn_panel/admin_hotkeys.dm:2 also defines /mob/dead/observer/CtrlShiftClickOn (View Variables of the target), but
// observer.dm:933 defines it again later in the build without calling ..(), so tg never runs it; the port has observer.dm's alone (observer.cs).
public partial class mob_dead_observer
{
    // Open "Show Player Panel" menu for target mob
    // tg: code/modules/admin/spawn_panel/admin_hotkeys.dm:7
    public override async DmTask CtrlClickOn(atom target = null)
    {
        if (Dm.truthy(check_rights(R_ADMIN)) && ismob(target))
            await SSadmin_verbs.dynamic_invoke_verb(client, typeof(datum_admin_verb_show_player_panel), target);
    }
}
