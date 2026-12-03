// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/igniter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: sets what its holder hits on fire (the pyromantic fantasy prefix, the turrets). The var block is generated.

// tg: code/datums/components/igniter.dm:1
public partial class datum_component_igniter : datum_component
{
    // tg: code/datums/components/igniter.dm:5
    [DmParams("fire_stacks", "fire_type")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object fire_stacks = Dm.arg(__extra, 0) ?? 1;
        Type fire_type = Dm.arg(__extra, 1) as Type ?? typeof(datum_status_effect_fire_handler_fire_stacks);
        if (!isitem(parent) && !ishostile(parent) && !isgun(parent) && !ismachinery(parent) && !isstructure(parent) && !isprojectilespell(parent) && !isbasicmob(parent))
            return COMPONENT_INCOMPATIBLE;

        this.fire_stacks = fire_stacks;
        this.fire_type = fire_type;
        return null;
    }

    // tg: code/datums/components/igniter.dm:12
    public override async DmTask RegisterWithParent()
    {
        if (ismachinery(parent) || isstructure(parent) || isgun(parent) || isprojectilespell(parent)) // turrets, etc
            RegisterSignal(parent, COMSIG_PROJECTILE_ON_HIT, nameof(projectile_hit));
        else if (isitem(parent))
            RegisterSignal(parent, COMSIG_ITEM_AFTERATTACK, nameof(item_afterattack));
        else if (isbasicmob(parent))
            RegisterSignal(parent, COMSIG_LIVING_UNARMED_ATTACK, nameof(unarmed_attack));
    }

    // tg: code/datums/components/igniter.dm:20
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_ITEM_AFTERATTACK, COMSIG_HOSTILE_POST_ATTACKINGTARGET, COMSIG_PROJECTILE_ON_HIT));
    }

    // tg: code/datums/components/igniter.dm:23
    [SignalHandler]
    public virtual void item_afterattack(obj_item source = null, atom target = null, mob user = null, DmList modifiers = null)
    {
        Waiting.NoSleep(do_igniter(target));
    }

    // tg: code/datums/components/igniter.dm:28
    [SignalHandler]
    public virtual void unarmed_attack(mob_living source = null, atom target = null, object proximity = null, DmList modifiers = null)
    {
        Waiting.NoSleep(do_igniter(target));
    }

    // tg: code/datums/components/igniter.dm:33
    [SignalHandler]
    public virtual void projectile_hit(datum fired_from = null, atom_movable firer = null, atom target = null, object Angle = null)
    {
        Waiting.NoSleep(do_igniter(target));
    }

    // tg: code/datums/components/igniter.dm:38
    public virtual async DmTask do_igniter(atom target = null)
    {
        if (isliving(target))
        {
            mob_living L = target as mob_living;
            await L.adjust_fire_stacks(fire_stacks, fire_type);
            L.ignite_mob();
        }
    }
}
