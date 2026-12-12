// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/message.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the messages kept for a key until its client connects (client/New shows them). The server's login checks
// (world/IsBanned, the host's) leave them for an admin who passed a ban.

public partial class datum_controller_global_vars
{
    // tg: code/modules/client/message.dm:1  GLOBAL_LIST_EMPTY(clientmessages)
    public DmList clientmessages;

    // tg: code/modules/client/message.dm:1  (GLOBAL_MANAGED(clientmessages, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalclientmessages()
    {
        clientmessages = Dm.list();
        Dm.append(ref gvars_datum_init_order, "clientmessages");
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/client/message.dm:3
    public static void addclientmessage(object ckey = null, object message = null)
    {
        ckey = Dm.ckey(ckey);
        if (!Dm.truthy(ckey) || !Dm.truthy(message))
            return;
        DmList L = GLOB.clientmessages[ckey] as DmList;
        if (L == null)
            GLOB.clientmessages[ckey] = L = Dm.list();
        Dm.append(L, message);
    }
}
