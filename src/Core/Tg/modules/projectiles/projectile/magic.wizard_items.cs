// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/projectile/magic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/projectile/magic.dm:58
public partial class obj_projectile_magic_resurrection : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:62
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
        {
            if (Dm.truthy(Dm.bitand(victim.mob_biotypes, MOB_UNDEAD)))
            {
                victim.investigate_log("has been killed by a bolt of life.", INVESTIGATE_DEATHS);
                await victim.death();
                return result;
            }
            if (Dm.truthy(await victim.revive(ADMIN_HEAL_ALL & ~HEAL_REFRESH_ORGANS, force_grab_ghost: TRUE)))
                to_chat(victim, span_notice(I18n.T("You rise with a start, you're alive!!!")));
            else if (!Dm.eq(victim.stat, DEAD))
                to_chat(victim, span_notice(I18n.T("You feel great!")));
        }
        if (target is obj_machinery_hydroponics tray && tray.myseed != null)
            tray.set_plant_health(tray.myseed.endurance, forced: TRUE);
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:126
public partial class obj_projectile_magic_door : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:131
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is obj_machinery_door door)
            await OpenDoor(door);
        else if (get_turf(target) is turf_closed tile && !isindestructiblewall(tile))
            await CreateDoor(tile);
        return result;
    }

    // tg: code/modules/projectiles/projectile/magic.dm:140
    public virtual async DmTask CreateDoor(turf T = null)
    {
        var door_type = (Type)pick(door_types);
        var D = (obj_structure_mineral_door)Dm.@new(door_type, T);
        await T.ChangeTurf(typeof(turf_open_floor_plating), flags: CHANGETURF_INHERIT_AIR);
        await D.Open();
    }

    // tg: code/modules/projectiles/projectile/magic.dm:146
    public virtual async DmTask OpenDoor(obj_machinery_door D = null)
    {
        if (D is obj_machinery_door_airlock A)
            A.unlock();
        await D.open();
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:153
public partial class obj_projectile_magic_change : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:162
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
            await victim.wabbajack(set_wabbajack_effect, set_wabbajack_changeflags == null ? null : Dm.num(set_wabbajack_changeflags));
        if (target is obj_machinery_hydroponics tray && tray.myseed != null)
            await tray.polymorph();
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:176
public partial class obj_projectile_magic_animate : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:181
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (!Dm.truthy(is_type_in_typecache(target, GLOB.animatable_blacklist)))
            await target.animate_atom_living(firer as mob_living);
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:598
public partial class obj_projectile_magic_shrink : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:609
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (!isopenturf(target) && !isindestructiblewall(target))
            await target.AddComponent(typeof(datum_component_shrink), shrink_time);
        return result;
    }

    // tg: code/modules/projectiles/projectile/magic.dm:615
    public override object is_hostile_projectile() => TRUE;
}
