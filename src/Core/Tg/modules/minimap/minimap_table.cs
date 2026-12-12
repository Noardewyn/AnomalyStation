// Translated from tgstation (snapshot 1d99bd7f): code/modules/minimap/minimap_table.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The reconnaissance platform, the operatives' holotable on their base: a touch (or a click from up to three tiles) plays its hologram's
// startup and, 5.1 seconds later, opens tg's minimap display of the station for the toucher, as the minimap action does (the client draws
// it as a window, DEVIATION(DV1356)); its viewers share the operatives' annotations, and those with TRAIT_MINIMAP_TABLE_DRAW (the
// leader's implant) draw on it. A viewer who walks out of range, or touches it again, closes it; ten seconds after the last viewer goes
// the hologram closes. Its light pulses while it projects (DEVIATION(DV1358)).

// tg: code/modules/minimap/minimap_table.dm:1
public partial class obj_machinery_minimap_table : obj_machinery
{
    // tg: code/modules/minimap/minimap_table.dm:51
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        proximity = Dm.@new<datum_proximity_monitor>(this, interactivity_range);

        if (light_system == OVERLAY_LIGHT || light_system == OVERLAY_LIGHT_DIRECTIONAL || light_system == OVERLAY_LIGHT_BEAM) // IS_OVERLAY_LIGHT_SYSTEM (__DEFINES/lighting.dm), inline
        {
            middleman = Dm.@new<datum_light_middleman>(this, "holotable");
            RegisterSignal(middleman, COMSIG_LIGHT_MIDDLEMAN_UPDATED, nameof(light_pulsate));
            middleman.being_overriding_light();
        }
        return dot;
    }

    // tg: code/modules/minimap/minimap_table.dm:60
    public override object Destroy(float? force = null)
    {
        foreach (mob viewer in Dm.each<mob>(viewers))
            Waiting.NoSleep(remove_table_huds(viewer.hud_used));
        viewers = null;
        QDEL_NULL(ref proximity);
        QDEL_NULL(ref middleman);
        minimap = null;
        return base.Destroy(force);
    }

    // tg: code/modules/minimap/minimap_table.dm:69
    public override async DmTask post_machine_initialize()
    {
        await base.post_machine_initialize();
        Waiting.Detach(set_minimap()); // INVOKE_ASYNC(src, PROC_REF(set_minimap))
    }

    // tg: code/modules/minimap/minimap_table.dm:73
    public override async DmTask RangedAttackOn(mob attacker = null, DmList modifiers = null)
    {
        if (Dm.num(get_dist(this, attacker)) > interactivity_range)
            return;
        await interact(attacker);
    }

    // tg: code/modules/minimap/minimap_table.dm:78
    public override async DmTask<object> interact(mob user = null, params object[] __extra)
    {
        object dot = await base.interact(user, __extra);
        if (!Dm.truthy(is_operational) || minimap == null || user.hud_used == null)
            return FALSE;
        if (user.hud_used.screen_objects[HUD_TAC_MINIMAP] != null)
        {
            await hide_minimap(user);
            return TRUE;
        }
        if (Dm.truthy(active))
        {
            await show_minimap(user);
            return TRUE;
        }

        _addtimer(Dm.@new<datum_callback>(this, nameof(activate), user), animation_duration, Dm.bitor(TIMER_UNIQUE, TIMER_CLIENT_TIME),
            file: "code/modules/minimap/minimap_table.dm", line: 90);

        startup = TRUE;
        play_animation("startup");
        return TRUE;
    }

    // tg: code/modules/minimap/minimap_table.dm:96
    public virtual void play_animation(string icon_state = "startup", float? duration = null)
    {
        duration ??= animation_duration;
        // DEVIATION(DV1359): tg's pixel offsets (animation_x, animation_y) are in the fitted transform; the client moves an image's own pixel
        // offsets along the floor, which stood the projection a tile behind the table's picture, hidden by it
        image img = image(hologram_icon_file, this, icon_state, ABOVE_MOB_LAYER, dir);
        img.transform = HologramFit();
        // DEVIATION(DV12): the second image, the same frames on the emissive plane (_EMISSIVE_COLOR_NO_BLOOM), is not created

        flick_overlay_global(img, GLOB.clients, duration);
    }

    // tg: code/modules/minimap/minimap_table.dm:105
    public virtual async DmTask activate(mob activator = null)
    {
        if (Dm.truthy(active) || !Dm.truthy(is_operational))
            return;
        startup = FALSE;
        active = TRUE;
        if (activator != null && Dm.num(get_dist(this, activator)) <= interactivity_range)
            await show_minimap(activator);
        update_appearance(UPDATE_OVERLAYS);
        light_pulsate();
    }

    // tg: code/modules/minimap/minimap_table.dm:115
    public virtual async DmTask deactivate()
    {
        if (!Dm.truthy(active))
            return;
        active = FALSE;
        update_appearance(UPDATE_OVERLAYS);
        // animate(middleman.primary_intercept, time = 1 SECONDS): the light's loop ends (DV1358)
        if (middleman?.parent != null)
            middleman.parent.dm_light_pulse = false;
        play_animation("closing");
    }

    // tg: code/modules/minimap/minimap_table.dm:124
    [SignalHandler]
    public virtual void light_pulsate(datum source = null)
    {
        if (middleman == null)
            return;
        // DEVIATION(DV1358): tg centres its middleman's intercepted light on the two tiles (a 16 pixel translation, get_light_offset here)
        // and, while active, loops its alpha (150 to 255 and back, 2 s each way) and its scale (1.25 and 0.75, 3 s each) with sine easing;
        // the intercept is not made (DV688), so the light is marked to pulse and the client's lamp runs tg's two loops
        if (middleman.parent != null)
            middleman.parent.dm_light_pulse = Dm.truthy(active);
    }

    // tg: code/modules/minimap/minimap_table.dm:149
    public virtual async DmTask deactive_without_viewers()
    {
        if (!Dm.truthy(length(viewers)))
            await deactivate();
    }

    // tg: code/modules/minimap/minimap_table.dm:153
    public virtual async DmTask show_minimap(mob user = null)
    {
        await add_table_huds(user.hud_used);
        Dm.combine(ref viewers, user);
    }

    // tg: code/modules/minimap/minimap_table.dm:157
    public virtual async DmTask hide_minimap(mob user = null)
    {
        await remove_table_huds(user.hud_used);
        Dm.remove(ref viewers, user);
        if (!Dm.truthy(length(viewers)))
            _addtimer(Dm.@new<datum_callback>(this, nameof(deactive_without_viewers)), 10 * SECONDS, Dm.bitor(TIMER_OVERRIDE, TIMER_UNIQUE),
                file: "code/modules/minimap/minimap_table.dm", line: 162);
    }

    // tg: code/modules/minimap/minimap_table.dm:164
    public virtual async DmTask add_table_huds(datum_hud hud = null)
    {
        object target_z = resolve_target_z();
        bool allow_draw = can_user_draw(hud?.mymob);
        foreach (object element in Dm.each(table_huds))
        {
            Type hud_element_type = table_huds[element] as Type;
            object instanced = Dm.@new(hud_element_type, null, hud, minimap, null, target_z, MINIMAP_ANNOTATION_TAG_NUCLEAR, allow_draw ? TRUE : FALSE);
            await hud.add_screen_object(instanced, element, HUD_GROUP_STATIC, update_screen: TRUE);
        }
    }

    // tg: code/modules/minimap/minimap_table.dm:172
    public virtual bool can_user_draw(mob user = null)
    {
        return HAS_TRAIT(user, TRAIT_MINIMAP_TABLE_DRAW);
    }

    // tg: code/modules/minimap/minimap_table.dm:175
    public virtual async DmTask remove_table_huds(datum_hud hud = null)
    {
        foreach (object element in Dm.each(table_huds))
            await hud.remove_screen_object(element);
    }

    // tg: code/modules/minimap/minimap_table.dm:179
    public virtual object resolve_target_z()
    {
        if (target_z_trait == null)
            return null;
        DmList trait_levels = SSmapping.levels_by_trait(target_z_trait) as DmList;
        if (Dm.truthy(length(trait_levels)))
        {
            object top_level = null;
            foreach (object level in Dm.each(trait_levels))
            {
                if (top_level == null || Dm.num(level) > Dm.num(top_level))
                    top_level = level;
            }
            return top_level;
        }
        return null;
    }

    // tg: code/modules/minimap/minimap_table.dm:192
    public virtual async DmTask set_minimap()
    {
        object target_z = resolve_target_z();
        minimap = await get_minimap_for_z(target_z);
    }

    // tg: code/modules/minimap/minimap_table.dm:196
    public override async DmTask on_set_is_operational(object old_value = null)
    {
        update_appearance();
        await set_light_on(is_operational);

        if (!Dm.truthy(is_operational))
            await deactivate();
    }

    // tg: code/modules/minimap/minimap_table.dm:203
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        if (!Dm.truthy(is_operational))
            return dot;
        Dm.append(ref dot, mutable_appearance(icon, "idle"));
        // DEVIATION(DV12): . += emissive_appearance(icon, "idle", src), the glow on the emissive plane, is not created
        if (Dm.truthy(active))
        {
            string holo_state = "idle";
            var idle = (mutable_appearance)mutable_appearance(hologram_icon_file, holo_state, ABOVE_MOB_LAYER);
            idle.transform = HologramFit(); // DEVIATION(DV1359): with tg's pixel offsets (animation_x, animation_y) in it
            Dm.append(ref dot, idle);
            // DEVIATION(DV12): the hologram's emissive_appearance (EMISSIVE_NO_BLOOM) at the same offset is not created
        }
        return dot;
    }

    // tg: code/modules/minimap/minimap_table.dm:217
    public override async DmTask OnProximityExit(atom_movable gone = null)
    {
        if (!Dm.truthy(active) || gone is not mob mob_gone)
            return;
        DmList adjacent = orange(interactivity_range, this);
        if (Dm.@in(mob_gone, adjacent))
            return;
        if (Dm.@in(mob_gone, viewers))
            await hide_minimap(mob_gone);
    }

    // DEVIATION(DV1359): tg's 2D view draws the projection three tiles tall over the table (91x75 px from 18 px up); the first-person client
    // stands the table's picture up at two metres a tile under a two-metre ceiling, which hid all but the beam's foot. The hologram is
    // scaled to HologramScale about its centre and moved so it stands centred over the table from its front (HologramBase px up) to
    // just under the ceiling, at tg's offsets otherwise: about half the table's width, large enough that its panels still read (at a
    // quarter, over the table's screens alone, it showed as a few red specks).
    public const float HologramScale = 0.36f;
    public const float HologramBase = 4f;

    /// <summary>
    /// The hologram's transform (DV1359), in place of tg's pixel offsets: <see cref="HologramScale"/> about its centre, its foot moved to
    /// <see cref="HologramBase"/> px and its centre over the table's.
    /// </summary>
    public matrix HologramFit()
    {
        const float width = 91, height = 75; // minimap_table_hologram.dmi's frame
        float tableCentre = Dm.num(bound_width) / 2;
        return Dm.matrix(HologramScale, 0, tableCentre - width / 2, 0, HologramScale, HologramBase - (height / 2 - height * HologramScale / 2));
    }

    // DEVIATION(DV1358): tg's light_pulsate translates the middleman's light 16 pixels, to the middle of the table's two tiles
    public override object get_light_offset()
    {
        return middleman == null ? base.get_light_offset() : Dm.list(0.5f, 0);
    }
}
