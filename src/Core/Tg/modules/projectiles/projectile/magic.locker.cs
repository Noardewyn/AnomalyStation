// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/projectile/magic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/projectile/magic.dm:207
public partial class obj_projectile_magic_locker : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:215
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        locker_ref = WEAKREF(Dm.@new<obj_structure_closet_decay>(this)) as datum_weakref;
        return result;
    }

    // tg: code/modules/projectiles/projectile/magic.dm:220
    public override async DmTask<object> prehit_pierce(atom target = null)
    {
        var result = await base.prehit_pierce(target);
        var locker = locker_ref?.resolve() as obj_structure_closet_decay;
        if (Dm.eq(result, PROJECTILE_DELETE_WITHOUT_HITTING))
        {
            qdel(locker);
            return result;
        }
        if (target is mob_living victim && Dm.truthy(locker_suck))
        {
            if (locker == null || !Dm.truthy(await locker.insertion_allowed(victim)))
                return result;
            await victim.forceMove(this);
            return PROJECTILE_PIERCE_PHASE;
        }
        return result;
    }

    // tg: code/modules/projectiles/projectile/magic.dm:235
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        if (!Dm.truthy(created))
        {
            if (contents.len > 0)
            {
                if (locker_ref.resolve() is not obj_structure_closet_decay locker)
                    return await base.on_hit(target, blocked, pierce_hit);
                foreach (var movable in Dm.each<atom_movable>(contents.Copy()))
                    await locker.insert(movable);
                locker.welded = weld;
                locker.update_appearance();
            }
            created = TRUE;
        }
        return await base.on_hit(target, blocked, pierce_hit);
    }

    // tg: code/modules/projectiles/projectile/magic.dm:249
    public override object Destroy(float? force = null)
    {
        locker_suck = FALSE;
        if (last_tick_turf != null)
            UnregisterSignal(last_tick_turf, COMSIG_ATOM_ENTERED);
        foreach (var movable in Dm.each<atom_movable>(contents.Copy()))
            Waiting.NoSleep(movable.forceMove(get_turf(this)));
        return base.Destroy(force);
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:258
public partial class obj_structure_closet_decay : obj_structure_closet
{
    // tg: code/modules/projectiles/projectile/magic.dm:266
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        if (Dm.truthy(auto_destroy))
            _addtimer(Dm.@new<datum_callback>(this, nameof(bust_open)), 3000);
        return result;
    }

    // tg: code/modules/projectiles/projectile/magic.dm:271
    public override async DmTask after_open(mob_living user = null, float? force = null)
    {
        await base.after_open(user, force);
        unmagify();
    }

    // tg: code/modules/projectiles/projectile/magic.dm:275
    public override void after_weld(object weld_state = null)
    {
        if (Dm.truthy(weld_state))
            unmagify();
    }

    // tg: code/modules/projectiles/projectile/magic.dm:280
    public virtual void unmagify()
    {
        icon_state = weakened_icon;
        update_appearance();
        _addtimer(Dm.@new<datum_callback>(this, nameof(decay)), 150);
    }

    // tg: code/modules/projectiles/projectile/magic.dm:287
    public virtual void decay()
    {
        Dm.animate(this, Dm.named("alpha", 0), Dm.named("time", 30));
        _addtimer(Dm.@new<datum_callback>(this, nameof(decay_finished)), 30);
    }

    // tg: code/modules/projectiles/projectile/magic.dm:291
    public virtual async DmTask decay_finished()
    {
        await dump_contents();
        qdel(this);
    }
}
