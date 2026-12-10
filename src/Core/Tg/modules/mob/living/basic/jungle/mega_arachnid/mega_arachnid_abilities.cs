// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the mega arachnid's fleshy restraints (the spell's var block, its snare projectile and the legcuff it springs) and
// its slippery acid trail. The var blocks are generated (D111).

// tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:16
public partial class obj_projectile_mega_arachnid : obj_projectile
{
    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:21
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        object dot = await base.on_hit(target, blocked, pierce_hit);
        if (!iscarbon(target) || (blocked ?? 0) >= 100)
            return dot;
        var restraint = Dm.@new<obj_item_restraints_legcuffs_beartrap_mega_arachnid>(get_turf(target));
        await restraint.spring_trap(target as atom_movable);
        return dot;
    }
}

// tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:28
public partial class obj_item_restraints_legcuffs_beartrap_mega_arachnid : obj_item_restraints_legcuffs_beartrap
{
    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:36
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_swabable), CELL_LINE_TABLE_MEGA_ARACHNID, CELL_VIRUS_TABLE_GENERIC_MOB, 1, 5));
        return result;
    }
}

// tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:41
public partial class datum_action_cooldown_mob_cooldown_secrete_acid : datum_action_cooldown_mob_cooldown
{
    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:49
    [DmParams("target_atom")]
    public override async DmTask<object> Activate(atom target_atom = null)
    {
        RegisterSignal(owner, COMSIG_MOVABLE_MOVED, nameof(release_acid));
        _addtimer(Dm.@new<datum_callback>(this, nameof(deactivate_ability)), 3 * SECONDS);
        StartCooldown();
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:55
    [SignalHandler]
    public virtual void release_acid()
    {
        turf current_turf = owner.loc as turf;
        if (Dm.locate<obj_effect_slippery_acid>(current_turf.contents) != null)
            return;

        Dm.@new<obj_effect_slippery_acid>(current_turf);
    }

    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:64
    public virtual void deactivate_ability()
    {
        UnregisterSignal(owner, COMSIG_MOVABLE_MOVED);
    }
}

// tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:67
public partial class obj_effect_slippery_acid : obj_effect
{
    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm:76
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_slippery), 6 * SECONDS));
        // QDEL_IN(src, duration_time) (__DEFINES/qdel.dm:59), inline (rules 11.1 (f))
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), duration_time > GC_FILTER_QUEUE ? (object)WEAKREF(this) : this), duration_time, file: "code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid_abilities.dm", line: 79);
        return result;
    }
}
