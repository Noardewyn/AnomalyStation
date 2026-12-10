// Translated from tgstation (snapshot 1d99bd7f): code/_globalvars/lists/client.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;

namespace Anomaly.Core.Tg;

// The whole file.

public partial class datum_controller_global_vars : datum_controller
{
    // tg: code/_globalvars/lists/client.dm:1  GLOBAL_LIST_EMPTY(default_hotkeys)
    public DmList default_hotkeys;

    // tg: code/_globalvars/lists/client.dm:1  (GLOBAL_MANAGED(default_hotkeys, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobaldefault_hotkeys()
    {
        default_hotkeys = Dm.list();
        Dm.append(ref gvars_datum_init_order, "default_hotkeys");
    }

    // tg: code/_globalvars/lists/client.dm:2  GLOBAL_LIST_EMPTY(keybindings_by_name)
    public DmList keybindings_by_name;

    // tg: code/_globalvars/lists/client.dm:2  (GLOBAL_MANAGED(keybindings_by_name, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalkeybindings_by_name()
    {
        keybindings_by_name = Dm.list();
        Dm.append(ref gvars_datum_init_order, "keybindings_by_name");
    }
}
