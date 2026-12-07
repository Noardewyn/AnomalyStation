// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/processing/personality.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;



// tg: code/controllers/subsystem/processing/personality.dm:1 PROCESSING_SUBSYSTEM_DEF(personalities)
public partial class datum_controller_subsystem_processing_personalities : datum_controller_subsystem_processing
{
    // The New() that PROCESSING_SUBSYSTEM_DEF(personalities) defines (__DEFINES/MC.dm:116-119), with NEW_SS_GLOBAL(SSpersonalities)
    // (__DEFINES/MC.dm:29) expanded inline (it reads src).
    // tg: code/controllers/subsystem/processing/personality.dm:1
    public override async DmTask New(params object[] __extra)
    {
        if (SSpersonalities != this)
        {
            if (SSpersonalities is datum_controller_subsystem_processing_personalities)
            {
                Recover();
                qdel(SSpersonalities);
            }
            SSpersonalities = this;
        }
        PreInit();
    }

    // tg: code/controllers/subsystem/processing/personality.dm:16
    public override DmTask<object> Initialize(params object[] __extra)
    {
        init_personalities();
        return DmTask<object>.FromResult(SS_INIT_SUCCESS);
    }

    // tg: code/controllers/subsystem/processing/personality.dm:21
    public virtual void init_personalities()
    {
        if (Dm.truthy(length(personalities_by_type)))
            return;
        personalities_by_type = Dm.list();
        personalities_by_key = Dm.list();
        incompatibilities_by_group = Dm.list();
        processing_personalities = Dm.list();
        foreach (Type type in Dm.each<Type>(subtypesof(typeof(datum_personality))))
        {
            var key = Dm.initial(type, (datum_personality p) => p.savefile_key);
            if (key == null)
                continue;
            if (personalities_by_key[key] is datum_personality previous)
            {
                stack_trace(Dm.text("Personality save key collision! key: [] - new: [] - old: []", key,
                    Dm.initial(type, (datum_personality p) => p.name), previous.name), "code/controllers/subsystem/processing/personality.dm", 35);
                continue;
            }
            var personality = (datum_personality)Dm.@new(type);
            personalities_by_type[type] = personality;
            personalities_by_key[personality.savefile_key] = personality;
            foreach (var group in Dm.each(personality.groups))
            {
                if (incompatibilities_by_group[group] is not DmList members)
                    incompatibilities_by_group[group] = members = Dm.list();
                members.Add(type);
            }
        }
    }
    // The fire() that PROCESSING_SUBSYSTEM_DEF(personalities) defines (__DEFINES/MC.dm:120): ..() /*just so it shows up on the profiler*/
    // tg: code/controllers/subsystem/processing/personality.dm:1
    [DmParams()]
    public override async DmTask fire(float? resumed = null, params object[] __extra)
    {
        await base.fire(resumed, __extra); /*just so it shows up on the profiler*/
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/processing/personality.dm:1  PROCESSING_SUBSYSTEM_DEF(personalities): GLOBAL_REAL(SSpersonalities, /datum/controller/subsystem/processing/personalities)
    internal datum_controller_subsystem_processing_personalities SSpersonalities;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_processing_personalities SSpersonalities => ref TgState.Current.SSpersonalities;
}
