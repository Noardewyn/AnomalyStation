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

    /// Helper to check if the new personality type is incompatible with the passed list of personality types
    // tg: code/controllers/subsystem/processing/personality.dm:48
    public virtual bool is_incompatible(DmList personality_types, object new_personality_type)
    {
        if (!Dm.truthy(length(incompatibilities_by_group)))
        {
            stack_trace("Checking personality incompatibilities before the incompatibility list was initialized?", "code/controllers/subsystem/processing/personality.dm", 50);
            return false;
        }
        // tg bug kept: the check is inverted (any picked personality makes everything compatible, and with none picked nothing
        // can clash), so no two personalities are ever refused here; the page greys the clashing ones out itself.
        if (Dm.truthy(length(personality_types)))
            // No incompatibilities possible with no personalities
            return false;
        var new_personality = (datum_personality)personalities_by_type[new_personality_type];
        if (!Dm.truthy(length(new_personality.groups)))
            // No groups, so no incompatibilities
            return false;

        // Filters all incompatibily groups against the new personality's groups
        var filtered = (DmList)Dm.bitand(incompatibilities_by_group, new_personality.groups);
        foreach (object group in Dm.each(filtered))
        {
            // Then checks if any personality type in the list is also in the group
            if (Dm.truthy(length(Dm.bitand(filtered[group], personality_types))))
                return true;
        }
        return false;
    }

    /// Helper to select a random list of personalities, respecting incompatibilities. REturns a list of typepaths
    // tg: code/controllers/subsystem/processing/personality.dm:68
    public virtual DmList select_random_personalities(float lower_end = 1, float? upper_end = null)
    {
        upper_end ??= Dm.num(config.Get(typeof(datum_config_entry_number_max_personalities)));
        var personality_pool = personalities_by_type.Copy();
        var selected_personalities = Dm.list();
        var num = rand(lower_end, upper_end.Value);
        var i = 1;
        while (i <= num)
        {
            if (!Dm.truthy(length(personality_pool)))
                break;
            var picked_type = pick(personality_pool);
            if (is_incompatible(selected_personalities, picked_type))
                continue;
            selected_personalities.Add(picked_type);
            personality_pool.Remove(picked_type);
            i += 1;
        }
        return selected_personalities;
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
