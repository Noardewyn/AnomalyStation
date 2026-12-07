// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/lock_on_cursor.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/components/lock_on_cursor.dm:9
public partial class datum_component_lock_on_cursor : datum_component
{
    // tg: code/datums/components/lock_on_cursor.dm:34
    [DmParams("lock_cursor_range", "lock_amount", "target_typecache", "immune", "icon", "icon_state", "on_lock", "can_target_callback")]
    public override DmTask<object> Initialize(params object[] __extra)
    {
        if (parent is not mob owner)
            return DmTask<object>.FromResult(COMPONENT_INCOMPATIBLE);
        lock_cursor_range = Dm.arg(__extra, 0) ?? 5;
        lock_amount = Dm.arg(__extra, 1) ?? 1;
        if (Dm.num(lock_amount) < 1 || Dm.num(lock_cursor_range) < 0)
            throw Dm.CRASH("Invalid range or amount argument.");
        target_typecache = Dm.arg<DmList>(__extra, 2) ?? Dm.list();
        on_lock = Dm.arg<datum_callback>(__extra, 6);
        can_target_callback = Dm.arg<datum_callback>(__extra, 7) ?? Dm.@new<datum_callback>(this, nameof(can_target));
        immune_weakrefs = Dm.list(Dm.kv(WEAKREF(owner), TRUE));
        foreach (var immune_thing in Dm.each(Dm.arg<DmList>(__extra, 3)))
        {
            if (immune_thing is datum_weakref weak_target)
                immune_weakrefs[weak_target] = TRUE;
            else if (immune_thing is atom target)
                immune_weakrefs[WEAKREF(target)] = TRUE;
        }
        lock_appearance = mutable_appearance(Dm.arg(__extra, 4) ?? Dm.resource("icons/mob/eyemob.dmi"),
            Dm.str(Dm.arg(__extra, 5) ?? "marker"), layer: FLOAT_LAYER) as mutable_appearance;
        // DEVIATION(DV1005): no lock_on cursor catcher fullscreen; process reads the crosshair hover instead.
        START_PROCESSING(SSfastprocess, this);
        return DmTask<object>.FromResult(null);
    }

    // tg: code/datums/components/lock_on_cursor.dm:65
    public override object Destroy(float? force = null)
    {
        clear_visuals();
        STOP_PROCESSING(SSfastprocess, this);
        on_lock = null;
        can_target_callback = null;
        return base.Destroy(force);
    }

    // tg: code/datums/components/lock_on_cursor.dm:76
    public virtual void show_visuals()
    {
        var client = (parent as mob)?.client;
        if (client == null)
            return;
        var images = client.images;
        lock_images ??= Dm.list();
        foreach (var weak_target in Dm.each<datum_weakref>(locked_weakrefs))
        {
            if (weak_target.resolve() is not atom target)
                continue;
            var target_overlay = image();
            target_overlay.appearance = lock_appearance.appearance;
            target_overlay.loc = target;
            Dm.combine(ref images, target_overlay);
            Dm.combine(ref lock_images, target_overlay);
        }
    }

    // tg: code/datums/components/lock_on_cursor.dm:92
    public virtual void clear_visuals()
    {
        var client = (parent as mob)?.client;
        if (client == null || lock_images == null)
            return;
        var images = client.images;
        foreach (var overlay in Dm.each<image>(lock_images))
            Dm.remove(ref images, overlay);
        lock_images.Cut();
    }

    // tg: code/datums/components/lock_on_cursor.dm:103
    public virtual void refresh_visuals()
    {
        clear_visuals();
        show_visuals();
    }

    // tg: code/datums/components/lock_on_cursor.dm:107
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        // DEVIATION(DV1005): the aim point is the validated world hover under the first-person crosshair.
        var center = get_turf((parent as mob)?.client?.dm_mouse_over);
        if (center == null)
            return null;
        clear_invalid_targets(center);
        if (length(locked_weakrefs) < Dm.num(lock_amount))
            find_targets(center);
        return null;
    }

    // tg: code/datums/components/lock_on_cursor.dm:117
    public virtual void clear_invalid_targets(turf center = null)
    {
        foreach (var weak_target in Dm.each<datum_weakref>(locked_weakrefs?.Copy()))
        {
            if (weak_target.resolve() is atom target)
            {
                float distance = get_dist(target, center);
                // DEVIATION(DV1005): Spell Cards keeps eligible locks within five tiles of the current aim point.
                if (on_lock?.@object is datum_action_cooldown_spell_pointed_projectile_spell_cards)
                {
                    if (get_turf(target)?.z == center.z && distance <= Dm.num(lock_cursor_range)
                        && Dm.truthy(Waiting.NoSleep(can_target_callback.Invoke(target))))
                        continue;
                }
                else if (distance > Dm.num(lock_cursor_range))
                    continue;
            }
            LAZYREMOVE(ref locked_weakrefs, weak_target);
        }
    }

    // tg: code/datums/components/lock_on_cursor.dm:125
    public virtual void find_targets(turf center = null)
    {
        if ((parent as mob)?.client == null)
            return;
        var targets = get_nearest(center);
        locked_weakrefs ??= Dm.list();
        locked_weakrefs.Cut();
        foreach (var target in Dm.each<atom>(targets))
        {
            var target_ref = WEAKREF(target);
            if (!Dm.truthy(immune_weakrefs[target_ref]))
                Dm.combine(ref locked_weakrefs, target_ref);
        }
        refresh_visuals();
        if (on_lock != null)
            Waiting.NoSleep(on_lock.Invoke(locked_weakrefs));
    }

    // tg: code/datums/components/lock_on_cursor.dm:141
    public virtual object can_target(atom target = null) =>
        Dm.truthy(is_type_in_typecache(target, target_typecache))
        && (target is not mob mob_target || !IS_UNCONSCIOUS_OR_CRIT(mob_target))
        && !Dm.truthy(immune_weakrefs[WEAKREF(target)]) ? TRUE : FALSE;

    // tg: code/datums/components/lock_on_cursor.dm:146
    public virtual DmList get_nearest(turf center = null)
    {
        if (center == null || !Dm.truthy(length(target_typecache)))
            return null;
        var limit = Dm.num(lock_amount);
        var radius = Dm.num(lock_cursor_range);
        if (radius == 0)
            return typecache_filter_list(Dm.add(center.contents, center) as DmList, target_typecache) as DmList;

        var targets = Dm.list();
        // DEVIATION(DV1005): the tile under the aim point is searched first.
        if (visit(center.x, center.y))
            return targets;
        for (int ring = 1; ring <= radius; ring++)
        {
            for (float x = center.x - ring + 1; x <= center.x + ring; x++)
                if (visit(x, center.y + ring))
                    return targets;
            for (float y = center.y - ring; y < center.y + ring; y++)
                if (visit(center.x + ring, y))
                    return targets;
            for (float x = center.x - ring; x < center.x + ring; x++)
                if (visit(x, center.y - ring))
                    return targets;
            for (float y = center.y - ring + 1; y <= center.y + ring; y++)
                if (visit(center.x - ring, y))
                    return targets;
        }
        return null;

        bool visit(float x, float y)
        {
            var target_turf = locate(x, y, center.z) as turf;
            foreach (var target in Dm.each<atom>(target_turf?.contents))
            {
                if (!Dm.truthy(Waiting.NoSleep(can_target_callback.Invoke(target))))
                    continue;
                Dm.combine(ref targets, target);
                if (targets.len >= limit)
                    return true;
            }
            return false;
        }
    }
}
