// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/projectile/magic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/projectile/magic.dm:31
public partial class obj_projectile_magic_death : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:35
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
        {
            if (Dm.truthy(Dm.bitand(victim.mob_biotypes, MOB_UNDEAD)))
            {
                if (Dm.truthy(await victim.revive(ADMIN_HEAL_ALL & ~HEAL_REFRESH_ORGANS, force_grab_ghost: TRUE)))
                {
                    victim.grab_ghost(force: TRUE);
                    to_chat(victim, span_notice(I18n.T("You rise with a start, you're undead!!!")));
                }
                else if (!Dm.eq(victim.stat, DEAD))
                    to_chat(victim, span_notice(I18n.T("You feel great!")));
                return result;
            }
            victim.investigate_log("has been killed by a bolt of death.", INVESTIGATE_DEATHS);
            await victim.death();
        }
        if (target is obj_machinery_hydroponics tray && tray.myseed != null)
        {
            tray.set_weedlevel(0);
            tray.plantdies();
        }
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:85
public partial class obj_projectile_magic_teleport : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:91
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        var count = 0;
        var tile = target is turf ? target : target.loc;
        foreach (var movable in Dm.each<atom_movable>(tile.contents.Copy()))
        {
            if (Dm.truthy(movable.anchored) || isobserver(movable))
                continue;
            if (Dm.truthy(await do_teleport(movable, movable, 10, channel: TELEPORT_CHANNEL_MAGIC)))
                await do_smoke(Math.Max(4 - ++count, 0), this, movable.loc);
        }
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:107
public partial class obj_projectile_magic_safety : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:111
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is turf)
            return BULLET_ACT_HIT;
        var origin = get_turf(target);
        var destination = find_safe_turf(extended_safety_checks: TRUE) as turf;
        if (target is atom_movable movable && Dm.truthy(await do_teleport(movable, destination, channel: TELEPORT_CHANNEL_MAGIC)))
        {
            await do_smoke(0, this, origin);
            await do_smoke(0, this, destination);
        }
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:296
public partial class obj_projectile_magic_flying : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:300
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
            await victim.throw_at(get_edge_target_turf(victim, angle2dir(Dm.num(angle))) as atom, 200, 4);
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:327
public partial class obj_projectile_magic_fetch : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:331
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
            await victim.throw_at(get_edge_target_turf(victim, get_dir(victim, firer)) as atom, 200, 4);
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:307
public partial class obj_projectile_magic_bounty : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:311
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
            await victim.apply_status_effect(typeof(datum_status_effect_bounty), firer);
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:317
public partial class obj_projectile_magic_antimagic : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:321
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
            await victim.apply_status_effect(typeof(datum_status_effect_song_antimagic));
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:349
public partial class obj_projectile_magic_necropotence : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:353
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
        {
            var tap = Dm.@new<datum_action_cooldown_spell_tap>(this);
            if (Dm.truthy(await tap.is_valid_target(victim)))
                await tap.cast(victim);
            qdel(tap);
        }
        return result;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:618
public partial class obj_projectile_magic_shrink_wand : obj_projectile_magic_shrink
{
    // tg: code/modules/projectiles/projectile/magic.dm:621
    public override DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        shrink_time = rand(600, 900);
        return base.on_hit(target, blocked, pierce_hit);
    }
}
