// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/effects/spawners/message_in_a_bottle.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the spawner of a message in a bottle (a fishing catch, a beach ruin's), which takes a bottle out of
// SSpersistence's message bottles database, or makes an empty one. The var blocks are generated.

// tg: code/game/objects/effects/spawners/message_in_a_bottle.dm:1
public partial class obj_effect_spawner_message_in_a_bottle : obj_effect_spawner
{
    // tg: code/game/objects/effects/spawners/message_in_a_bottle.dm:8
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (!prob(probability))
            return INITIALIZE_HINT_QDEL;
        if (SSpersistence == null) // PORT(harness): the toy worlds run without the subsystem
            return INITIALIZE_HINT_QDEL;
        if (!Dm.truthy(SSpersistence.initialized))
            RegisterSignal(SSpersistence, COMSIG_SUBSYSTEM_POST_INITIALIZE, nameof(on_persistence_init));
        else
        {
            Waiting.NoSleep(SSpersistence.load_message_bottle(loc));
            return INITIALIZE_HINT_QDEL;
        }
        return dot;
    }

    // tg: code/game/objects/effects/spawners/message_in_a_bottle.dm:18
    [SignalHandler]
    public virtual void on_persistence_init(datum source = null)
    {
        UnregisterSignal(SSpersistence, COMSIG_SUBSYSTEM_POST_INITIALIZE);
        Waiting.NoSleep(SSpersistence.load_message_bottle(loc));
        qdel(this);
    }
}
