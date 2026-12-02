// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/adminjump.dm (admin_teleport; the jump verbs come with
// their admin verb slice)
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class atom_movable
{
    /// Proc to hook user-enacted teleporting behavior and keep logging of the event.
    // tg: code/modules/admin/verbs/adminjump.dm:87
    public virtual async DmTask admin_teleport(atom new_location = null)
    {
        if (new_location == null)
        {
            log_admin(Dm.text("[] teleported [] to nullspace", key_name(usr), key_name(this)));
            await moveToNullspace();
        }
        else
        {
            turf location = get_turf(new_location);
            log_admin(Dm.text("[] teleported [] to []", key_name(usr), key_name(this), AREACOORD(location)));
            await forceMove(new_location);
        }
    }
}

public partial class mob
{
    // tg: code/modules/admin/verbs/adminjump.dm:96
    public override async DmTask admin_teleport(atom new_location = null)
    {
        turf location = get_turf(new_location);
        string msg = Dm.text("[] teleported [] to []", key_name_admin(usr), ADMIN_LOOKUPFLW(this), new_location == null ? "nullspace" : ADMIN_VERBOSEJMP(location));
        message_admins(msg);
        admin_ticket_log(this, msg);
        await base.admin_teleport(new_location);
    }
}
