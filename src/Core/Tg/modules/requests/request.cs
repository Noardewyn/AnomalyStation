// Translated from tgstation (snapshot 1d99bd7f): code/modules/requests/request.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

public sealed partial class TgState
{
    // tg: code/modules/requests/request.dm:10  var/static/atomic_id = 0
    internal float datum_request__atomic_id;
}

/**
 * # Request
 *
 * A representation of an in-game request, such as a prayer.
 */
// tg: code/modules/requests/request.dm:6
public partial class datum_request : datum
{
    /// Unique ID of the request
    // tg: code/modules/requests/request.dm:8
    public float id;

    /// Atomic ID for increment unique request IDs
    // tg: code/modules/requests/request.dm:10
    public static ref float atomic_id => ref TgState.Current.datum_request__atomic_id;

    /// The type of request
    // tg: code/modules/requests/request.dm:12
    public object req_type;

    /// The owner of the request, the player who created it
    // tg: code/modules/requests/request.dm:14
    public client owner;

    /// The ckey of the owner, used for re-binding variables on login
    // tg: code/modules/requests/request.dm:16
    public object owner_ckey;

    /// The name of the owner, in format <key>/<name>, assigned at time of request creation
    // tg: code/modules/requests/request.dm:18
    public object owner_name;

    /// The message associated with the request
    // tg: code/modules/requests/request.dm:20
    public object message;

    /// Just any information, which you can to send with request. For example paper datum.
    // tg: code/modules/requests/request.dm:22
    public object additional_information;

    /// When the request was created
    // tg: code/modules/requests/request.dm:24
    public object timestamp;

    // tg: code/modules/requests/request.dm:26  New(client/requestee, type, request, additional_info)
    public override async DmTask New(params object[] __extra)
    {
        client requestee = __extra.Length > 0 ? __extra[0] as client : null;
        object type = __extra.Length > 1 ? __extra[1] : null;
        object request = __extra.Length > 2 ? __extra[2] : null;
        object additional_info = __extra.Length > 3 ? __extra[3] : null;
        if (requestee == null)
        {
            qdel(this);
            return;
        }
        id = ++atomic_id;
        owner = requestee;
        owner_ckey = owner.ckey;
        req_type = type;
        message = request;
        additional_information = additional_info;
        timestamp = world.time;
        owner_name = key_name(requestee, FALSE);
        await DmTask.CompletedTask;
    }
}
