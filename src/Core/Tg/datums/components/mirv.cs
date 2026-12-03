// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/mirv.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a hit from its holder's projectile bursts into shrapnel on the ring of turfs around the target (the
// shrapnel fantasy suffix, the turrets); a grenade gets a pellet cloud of the same projectile. The var block is generated.

// tg: code/datums/components/mirv.dm:1
public partial class datum_component_mirv : datum_component
{
    // tg: code/datums/components/mirv.dm:6
    [DmParams("projectile_type", "radius", "override_projectile_range")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        Type projectile_type = Dm.arg(__extra, 0) as Type;
        object radius = Dm.arg(__extra, 1) ?? 1;
        object override_projectile_range = Dm.arg(__extra, 2);
        if (!isgun(parent) && !ismachinery(parent) && !isstructure(parent) && !isgrenade(parent) && !isprojectilespell(parent))
            return COMPONENT_INCOMPATIBLE;

        this.projectile_type = projectile_type;
        this.radius = radius;
        this.override_projectile_range = override_projectile_range;

        if (isgrenade(parent))
            await parent.AddComponent(typeof(datum_component_pellet_cloud), Dm.named("projectile_type", projectile_type));
        return null;
    }

    // tg: code/datums/components/mirv.dm:17
    public override async DmTask RegisterWithParent()
    {
        if (ismachinery(parent) || isstructure(parent) || isgun(parent) || isprojectilespell(parent)) // turrets, etc
            RegisterSignal(parent, COMSIG_PROJECTILE_ON_HIT, nameof(projectile_hit));
    }

    // tg: code/datums/components/mirv.dm:21
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_PROJECTILE_ON_HIT));
    }

    // tg: code/datums/components/mirv.dm:24
    [SignalHandler]
    public virtual void projectile_hit(datum fired_from = null, atom_movable firer = null, atom target = null, object Angle = null)
    {
        Waiting.Detach(do_shrapnel(firer as mob, target)); // INVOKE_ASYNC(src, PROC_REF(do_shrapnel), firer, target)
    }

    // tg: code/datums/components/mirv.dm:29
    public virtual async DmTask do_shrapnel(mob firer = null, atom target = null)
    {
        if (Dm.num(radius) < 1)
            return;
        turf target_turf = get_turf(target);
        foreach (turf shootat_turf in Dm.each<turf>(Dm.sub(RANGE_TURFS(radius, target), RANGE_TURFS(Dm.num(radius) - 1, target))))
        {
            obj_projectile proj = Dm.@new(projectile_type, target_turf) as obj_projectile;
            //Shooting Code:
            proj.range = Dm.num(radius) + 1;
            if (Dm.truthy(override_projectile_range))
                proj.range = Dm.num(override_projectile_range);
            await proj.aim_projectile(shootat_turf, target);
            proj.firer = firer; // don't hit ourself that would be really annoying
            proj.impacted = Dm.list(); // list(WEAKREF(target) = TRUE): don't hit the target we hit already with the flak
            proj.impacted[WEAKREF(target)] = TRUE;
            await proj.fire();
        }
    }
}
