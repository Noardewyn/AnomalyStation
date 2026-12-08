// Translated from tgstation (snapshot 1d99bd7f): code/__HELPERS/admin.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

// The whole file.

public static partial class GlobalProcs
{
    /// Returns if the given client is an admin, REGARDLESS of if they're deadminned or not.
    // tg: code/__HELPERS/admin.dm:2
    public static object is_admin(client client = null)
    {
        return GLOB.admin_datums[client.ckey] != null || GLOB.deadmins[client.ckey] != null ? TRUE : FALSE;
    }

    /// Sends a message in the event that someone attempts to elevate their permissions through invoking a certain proc.
    // tg: code/__HELPERS/admin.dm:6
    public static void alert_to_permissions_elevation_attempt(mob user = null)
    {
        string message = " has tried to elevate permissions!";
        message_admins(Dm.str(key_name_admin(user)) + message);
        log_admin(Dm.str(key_name(user)) + message);
    }
}
