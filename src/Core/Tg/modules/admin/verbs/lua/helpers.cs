// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/lua/helpers.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_promise))]

namespace Anomaly.Core.Tg;

// The whole file. A proc a script calls that sleeps would hand the script its value at the first sleep (a byondapi hook acts as
// "set waitfor = 0"); a promise runs the call as a thread of its own, and the script waits for its status (SS13.await).

// tg: code/modules/admin/verbs/lua/helpers.dm:1
[DmPath("/datum/promise")]
public partial class datum_promise : datum
{
    public const float PROMISE_PENDING = 0;
    public const float PROMISE_RESOLVED = 1;
    public const float PROMISE_REJECTED = 2;

    // tg: code/modules/admin/verbs/lua/helpers.dm:14
    public datum_callback callback;

    // tg: code/modules/admin/verbs/lua/helpers.dm:15
    public object return_value;

    // tg: code/modules/admin/verbs/lua/helpers.dm:16
    public object runtime_message;

    // tg: code/modules/admin/verbs/lua/helpers.dm:17
    public float status = PROMISE_PENDING;

    // tg: code/modules/admin/verbs/lua/helpers.dm:20
    public override async DmTask New(params object[] __extra)
    {
        if (usr == null)
            usr = GLOB.lua_usr;
        callback = Dm.@new<datum_callback>(__extra);
        Waiting.Detach(perform());
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/verbs/lua/helpers.dm:26
    [DmCallable]
    public virtual async DmTask<object> perform()
    {
        try
        {
            return_value = await callback.Invoke();
            status = PROMISE_RESOLVED;
            return return_value;
        }
        catch (DmRuntimeException e)
        {
            runtime_message = e.Message;
            status = PROMISE_REJECTED;
            return null;
        }
    }
}
