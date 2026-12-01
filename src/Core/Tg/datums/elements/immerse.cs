// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/immerse.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a movable on a water or lava turf is immersed (TRAIT_IMMERSED, which the water's wetting, swimming and the hot
// spring read) unless it flies, is thrown or is wall-mounted, and the part of its picture under the liquid's surface is seen
// faintly through it. DEVIATION(DV819): the mask is an alpha filter with the mask's own icon (its alpha blended in), not tg's
// relay object in the movable's vis_contents taken through its render_target (the client draws no vis_contents render target,
// DV207); so the mask does not counter the movable's own turn or spin, which tg's relay does. The var blocks are generated.

/// A list of movables that shouldn't be affected by the element, either because it'd look bad or barely perceptible
// tg: code/datums/elements/immerse.dm:2
public partial class datum_controller_global_vars
{
    // tg: code/datums/elements/immerse.dm:2  GLOBAL_LIST_INIT(immerse_ignored_movable, typecacheof(list(...)))
    public DmList immerse_ignored_movable;

    // tg: code/datums/elements/immerse.dm:2  (GLOBAL_MANAGED, __DEFINES/__globals.dm:5)
    public virtual void InitGlobalimmerse_ignored_movable()
    {
        immerse_ignored_movable = typecacheof(Dm.list(
            typeof(obj_effect),
            typeof(mob_dead),
            typeof(obj_projectile),
            typeof(obj_item_toy_hazard_warning))) as DmList;
        Dm.append(ref gvars_datum_init_order, "immerse_ignored_movable");
    }
}

/// A visual element that makes movables entering the attached turfs look immersed into that turf.
/// May the gods forgive me for the bullshit you're about to witness
// tg: code/datums/elements/immerse.dm:11
public partial class datum_element_immerse : datum_element
{
    // tg: code/datums/elements/immerse.dm:27
    [DmParams("target", "mask_icon", "alpha")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object mask_icon = Dm.arg(__extra, 0) ?? "immerse";
        object alpha = Dm.arg(__extra, 1) ?? 180;
        object dot = await base.Attach(target, Dm.forward(__extra, mask_icon, alpha));
        if (!isturf(target) || !Dm.truthy(mask_icon))
            return ELEMENT_INCOMPATIBLE;

        this.mask_icon = (string)mask_icon;
        this.alpha = Dm.num(alpha);

        RegisterSignal(target, SIGNAL_ADDTRAIT(TRAIT_IMMERSE_STOPPED), nameof(stop_immersion));
        RegisterSignal(target, SIGNAL_REMOVETRAIT(TRAIT_IMMERSE_STOPPED), nameof(start_immersion));

        if (!HAS_TRAIT(target, TRAIT_IMMERSE_STOPPED))
            start_immersion((turf)target);
        return dot;
    }

    // tg: code/datums/elements/immerse.dm:41
    [DmParams("source")]
    public override object Detach(datum source = null, params object[] __extra)
    {
        UnregisterSignal(source, Dm.list(SIGNAL_ADDTRAIT(TRAIT_IMMERSE_STOPPED), SIGNAL_REMOVETRAIT(TRAIT_IMMERSE_STOPPED)));
        if (!HAS_TRAIT(source, TRAIT_IMMERSE_STOPPED))
            stop_immersion((turf)source);
        return base.Detach(source, __extra);
    }

    /// Makes the element start affecting the turf and its contents. Called on Attach() or when TRAIT_IMMERSE_STOPPED is removed.
    // tg: code/datums/elements/immerse.dm:49
    [SignalHandler]
    public virtual void start_immersion(turf source = null, params object[] __extra)
    {
        RegisterSignals(source, Dm.list(COMSIG_ATOM_ABSTRACT_ENTERED, COMSIG_ATOM_AFTER_SUCCESSFUL_INITIALIZED_ON), nameof(on_init_or_entered));
        RegisterSignal(source, COMSIG_ATOM_ABSTRACT_EXITED, nameof(on_atom_exited));
        Dm.append(ref attached_turf_contents, source);
        foreach (atom_movable movable in Dm.each<atom_movable>(source))
        {
            if (!Dm.truthy(Dm.bitand(movable.flags_1, INITIALIZED_1)) || movable.invisibility >= INVISIBILITY_OBSERVER)
                continue;
            on_init_or_entered(source, movable);
        }
    }

    /// Stops the element from affecting on the turf and its contents. Called on Detach() or when TRAIT_IMMERSE_STOPPED is added.
    // tg: code/datums/elements/immerse.dm:60
    [SignalHandler]
    public virtual void stop_immersion(turf source = null, params object[] __extra)
    {
        UnregisterSignal(source, Dm.list(COMSIG_ATOM_ABSTRACT_ENTERED, COMSIG_ATOM_AFTER_SUCCESSFUL_INITIALIZED_ON, COMSIG_ATOM_ABSTRACT_EXITED));
        foreach (atom_movable movable in Dm.each<atom_movable>(attached_turf_contents[source] as DmList))
            remove_from_element(source, movable);
        Dm.remove(ref attached_turf_contents, source);
    }

    /**
     * If the movable is within the right layers and planes, not in the list of movable types to ignore,
     * or already affected by the element for that matter, signals will be registered and,
     * unless the movable is flying, it'll appear as if immersed in that water.
     */
    // tg: code/datums/elements/immerse.dm:72
    [SignalHandler]
    public virtual void on_init_or_entered(turf source = null, atom_movable movable = null, params object[] __extra)
    {
        if (QDELETED(movable))
            return;
        if (HAS_TRAIT(movable, TRAIT_IMMERSED) || HAS_TRAIT(movable, TRAIT_WALLMOUNTED))
            return;
        if (!ISINRANGE(Dm.num(PLANE_TO_TRUE(movable.plane)), FLOOR_PLANE, GAME_PLANE))
            return;

        // First, floor plane objects use TOPDOWN_LAYER, second this check shouldn't apply to them anyway.
        float layer_to_check = Dm.truthy(IS_TOPDOWN_PLANE(source.plane)) ? TOPDOWN_ABOVE_WATER_LAYER : ABOVE_ALL_MOB_LAYER;
        if (movable.layer >= layer_to_check)
            return;
        if (Dm.truthy(is_type_in_typecache(movable, GLOB.immerse_ignored_movable)))
            return;

        atom_movable buckled = null;
        if (movable is mob_living living_mob)
        {
            buckled = living_mob.buckled;
            RegisterSignal(living_mob, COMSIG_LIVING_SET_BUCKLED, nameof(on_set_buckled));
            RegisterSignal(living_mob, COMSIG_LIVING_UPDATE_OFFSETS, nameof(on_update_offsets));
            RegisterSignal(movable, COMSIG_LIVING_POST_UPDATE_TRANSFORM, nameof(on_update_transform));
        }

        RegisterSignal(movable, COMSIG_ATOM_SPIN_ANIMATION, nameof(on_spin_animation));
        RegisterSignal(movable, COMSIG_QDELETING, nameof(on_movable_qdel));
        try_immerse(movable, buckled);
        DmList contents = attached_turf_contents[source] as DmList;
        LAZYADD(ref contents, movable);
        attached_turf_contents[source] = contents;
        ADD_TRAIT(movable, TRAIT_IMMERSED, ELEMENT_TRAIT(this));
    }

    // tg: code/datums/elements/immerse.dm:102
    [SignalHandler]
    public virtual void on_movable_qdel(atom_movable source = null, params object[] __extra)
    {
        remove_from_element(source.loc as turf, source);
    }

    /**
     * Called by init_or_entered() and on_set_buckled().
     * This applies the overlay if neither the movable or whatever is buckled to (exclusive to living mobs) are flying
     * as well as movetype signals when the movable isn't buckled.
     */
    // tg: code/datums/elements/immerse.dm:111
    public virtual void try_immerse(atom_movable movable = null, atom_movable buckled = null)
    {
        atom_movable to_check = buckled ?? movable;
        if (!Dm.truthy(Dm.bitand(to_check.movement_type, MOVETYPES_NOT_TOUCHING_GROUND)) && movable.throwing == null)
            add_immerse_overlay(movable);
        if (buckled != null)
            return;
        RegisterSignal(movable, COMSIG_MOVETYPE_FLAG_ENABLED, nameof(on_move_flag_enabled));
        RegisterSignal(movable, COMSIG_MOVETYPE_FLAG_DISABLED, nameof(on_move_flag_disabled));
        RegisterSignal(movable, COMSIG_MOVABLE_POST_THROW, nameof(on_throw));
        RegisterSignal(movable, COMSIG_MOVABLE_THROW_LANDED, nameof(on_throw_landed));
    }

    /// Called by on_set_buckled() and remove_from_element().
    /// This removes the filter and signals from the movable unless it doesn't have them.
    // tg: code/datums/elements/immerse.dm:124
    public virtual void try_unimmerse(atom_movable movable = null, atom_movable buckled = null)
    {
        atom_movable to_check = buckled ?? movable;
        if (!Dm.truthy(Dm.bitand(to_check.movement_type, MOVETYPES_NOT_TOUCHING_GROUND)) && movable.throwing == null)
            remove_immerse_overlay(movable);
        if (buckled != null)
            return;
        UnregisterSignal(movable, Dm.list(
            COMSIG_MOVETYPE_FLAG_ENABLED,
            COMSIG_MOVETYPE_FLAG_DISABLED,
            COMSIG_MOVABLE_POST_THROW,
            COMSIG_MOVABLE_THROW_LANDED));
    }

    // tg: code/datums/elements/immerse.dm:137
    [SignalHandler]
    public virtual void on_set_buckled(mob_living source = null, atom_movable new_buckled = null, params object[] __extra)
    {
        try_unimmerse(source, source.buckled);
        try_immerse(source, new_buckled);
    }

    /// Removes the overlay from mob and bucklees is flying.
    // tg: code/datums/elements/immerse.dm:143
    [SignalHandler]
    public virtual void on_move_flag_enabled(atom_movable source = null, object flag = null, object old_movement_type = null, params object[] __extra)
    {
        if (!Dm.truthy(Dm.bitand(flag, MOVETYPES_NOT_TOUCHING_GROUND)) || Dm.truthy(Dm.bitand(old_movement_type, MOVETYPES_NOT_TOUCHING_GROUND)) || source.throwing != null)
            return;
        remove_immerse_overlay(source);
        foreach (mob_living buckled_mob in Dm.each<mob_living>(source.buckled_mobs))
            remove_immerse_overlay(buckled_mob);
    }

    /// Works just like on_move_flag_enabled, except it only has to check that movable isn't flying
    // tg: code/datums/elements/immerse.dm:152
    [SignalHandler]
    public virtual void on_throw(atom_movable source = null, params object[] __extra)
    {
        if (Dm.truthy(Dm.bitand(source.movement_type, MOVETYPES_NOT_TOUCHING_GROUND)))
            return;
        remove_immerse_overlay(source);
        foreach (mob_living buckled_mob in Dm.each<mob_living>(source.buckled_mobs))
            remove_immerse_overlay(buckled_mob);
    }

    /// Readds the overlay to the mob and bucklees if no longer flying.
    // tg: code/datums/elements/immerse.dm:161
    [SignalHandler]
    public virtual void on_move_flag_disabled(atom_movable source = null, object flag = null, object old_movement_type = null, params object[] __extra)
    {
        if (!Dm.truthy(Dm.bitand(flag, MOVETYPES_NOT_TOUCHING_GROUND)) || Dm.truthy(Dm.bitand(source.movement_type, MOVETYPES_NOT_TOUCHING_GROUND)) || source.throwing != null)
            return;
        add_immerse_overlay(source);
        foreach (mob_living buckled_mob in Dm.each<mob_living>(source.buckled_mobs))
            add_immerse_overlay(buckled_mob);
    }

    /// Works just like on_move_flag_disabled, except it only has to check that movable isn't flying
    // tg: code/datums/elements/immerse.dm:170
    [SignalHandler]
    public virtual void on_throw_landed(atom_movable source = null, params object[] __extra)
    {
        if (Dm.truthy(Dm.bitand(source.movement_type, MOVETYPES_NOT_TOUCHING_GROUND)))
            return;
        add_immerse_overlay(source);
        foreach (mob_living buckled_mob in Dm.each<mob_living>(source.buckled_mobs))
            add_immerse_overlay(buckled_mob);
    }

    /// Called when a movable exits the turf. If its new location is not in the list of turfs with this element,
    /// remove the movable from the element.
    // tg: code/datums/elements/immerse.dm:180
    [SignalHandler]
    public virtual void on_atom_exited(turf source = null, atom_movable exited = null, params object[] __extra)
    {
        if (exited.loc == null || !Dm.truthy(attached_turf_contents[exited.loc]))
        {
            remove_from_element(source, exited);
            return;
        }
        DmList old_contents = attached_turf_contents[source] as DmList;
        LAZYREMOVE(ref old_contents, exited);
        attached_turf_contents[source] = old_contents;
        DmList new_contents = attached_turf_contents[exited.loc] as DmList;
        LAZYADD(ref new_contents, exited);
        attached_turf_contents[exited.loc] = new_contents;
    }

    //// Remove any signal, overlay, trait given to the movable and reference to it within the element.
    // tg: code/datums/elements/immerse.dm:189
    public virtual void remove_from_element(turf source = null, atom_movable movable = null)
    {
        atom_movable buckled = null;
        if (movable is mob_living living_mob)
            buckled = living_mob.buckled;

        try_unimmerse(movable, buckled);
        if (source != null && Dm.@in(source, attached_turf_contents))
        {
            DmList contents = attached_turf_contents[source] as DmList;
            LAZYREMOVE(ref contents, movable);
            attached_turf_contents[source] = contents;
        }
        UnregisterSignal(movable, Dm.list(COMSIG_LIVING_SET_BUCKLED, COMSIG_QDELETING, COMSIG_LIVING_UPDATE_OFFSETS, COMSIG_ATOM_SPIN_ANIMATION, COMSIG_LIVING_POST_UPDATE_TRANSFORM));
        REMOVE_TRAIT(movable, TRAIT_IMMERSED, ELEMENT_TRAIT(this));
    }

    /// Generate a mask for the alpha filter based on provided width, height and immersion state: DEVIATION(DV819) an icon with its
    /// alpha blended in and its vertical offset, list(icon, pixel_y), where tg makes a mutable appearance for a render_source
    // tg: code/datums/elements/immerse.dm:201
    public virtual DmList generate_immerse_mask(float width, float height, object is_below_water)
    {
        if (width == 0 || height == 0)
            return null;
        float clean_height = height;
        width = ceil(width / ICON_SIZE_X) * ICON_SIZE_X;
        height = ceil(height / ICON_SIZE_Y) * ICON_SIZE_Y;

        string mask_key = Dm.text("[]-[]-[]", width, height, is_below_water);
        if (immersion_masks[mask_key] is DmList target_mask)
            return target_mask;

        icon immerse_icon;
        float mask_pixel_y = 0;
        if (width == ICON_SIZE_X && height == ICON_SIZE_Y)
            immerse_icon = icon(Dm.resource("icons/effects/effects.dmi"), mask_icon);
        else
        {
            icon column_icon = icon(Dm.resource("icons/effects/effects.dmi"), mask_icon);
            float y_tiles = 1;
            if (height != ICON_SIZE_Y)
            {
                column_icon.Crop(1, 1, ICON_SIZE_X, ICON_SIZE_Y); // Use base icon and crop it out so animation frames respect dmi's delays
                y_tiles = ceil((height / ICON_SIZE_Y - 1) / 2) + 1;
                column_icon.Scale(ICON_SIZE_X, y_tiles * ICON_SIZE_Y);
                icon effect_icon = icon(Dm.resource("icons/effects/effects.dmi"), mask_icon);
                icon fill_icon = icon(Dm.resource("icons/effects/alphacolors.dmi"), "white");
                for (float y_tile = 1; y_tile <= y_tiles - 1; y_tile++)
                    column_icon.Blend(fill_icon, ICON_OVERLAY, 1, 1 + (y_tile - 1) * ICON_SIZE_Y);
                column_icon.Blend(effect_icon, ICON_OVERLAY, 1, 1 + (y_tiles - 1) * ICON_SIZE_Y);
            }

            if (width == ICON_SIZE_X)
                immerse_icon = column_icon;
            else
            {
                immerse_icon = icon(Dm.resource("icons/effects/effects.dmi"), mask_icon); // Use base icon and crop it out so animation frames respect dmi's delays
                immerse_icon.Crop(1, 1, ICON_SIZE_X, ICON_SIZE_Y);
                immerse_icon.Scale(ceil(width / ICON_SIZE_X) * ICON_SIZE_X, ceil(height / ICON_SIZE_Y) * ICON_SIZE_Y);
                for (float x_tile = 1; x_tile <= ceil(width / ICON_SIZE_X); x_tile++)
                    immerse_icon.Blend(column_icon, ICON_OVERLAY, 1 + (x_tile - 1) * ICON_SIZE_X, 1);
            }
            mask_pixel_y = -(y_tiles - 1) * ICON_SIZE_Y + floor((clean_height - ICON_SIZE_Y) / 2);
        }
        // tg's mask appearance has the element's alpha: the masked part of the picture stays faintly seen
        immerse_icon.Blend(rgb(255, 255, 255, alpha), ICON_MULTIPLY);
        DmList made = Dm.list(immerse_icon, mask_pixel_y);
        immersion_masks[mask_key] = made;
        return made;
    }

    // tg: code/datums/elements/immerse.dm:245
    public virtual void add_immerse_overlay(atom_movable movable = null)
    {
        // This determines if the overlay should cover the entire surface of the object or not
        float layer_to_check = Dm.truthy(IS_TOPDOWN_PLANE(movable.plane)) ? TOPDOWN_WATER_LEVEL_LAYER : WATER_LEVEL_LAYER;
        string is_below_water = (movable.layer < layer_to_check) ? "underwater-" : "";
        float x_offset = 0;
        float y_offset = 0;
        float movable_width = Dm.num(movable.get_cached_width());
        if (movable is mob_living_carbon_human as_human)
        {
            if (Dm.truthy(as_human.cached_body_min_x_offset) && movable_width > ICON_SIZE_X)
                x_offset = as_human.cached_body_min_x_offset;
            if (Dm.truthy(as_human.cached_body_min_y_offset) && Dm.num(movable.get_cached_height()) > ICON_SIZE_Y)
                y_offset = as_human.cached_body_min_y_offset;
        }
        // Tall mobs still only get covered to their feet, unless they're offset down
        DmList immerse_mask = generate_immerse_mask(movable_width, max(ICON_SIZE_Y - movable.pixel_z - y_offset, ICON_SIZE_Y), is_below_water);
        if (immerse_mask == null)
            return;
        // DEVIATION(DV819): the relay's offsets (its mask's pixel_y, the body's x and y offsets) go into the filter's
        float relay_x = x_offset;
        float relay_y = Dm.num(immerse_mask[2]) + y_offset;
        generated_visual_overlays[movable] = Dm.list(relay_x, relay_y);
        // Should always render above any other filters that could be adding visuals
        movable.add_filter("immerse_mask", INFINITY, alpha_mask_filter(
            x: relay_x,
            y: -floor((Dm.num(movable.get_cached_height()) - ICON_SIZE_Y) / 2) - movable.pixel_z + relay_y,
            icon: immerse_mask[1],
            flags: MASK_INVERSE) as DmList);
    }

    // tg: code/datums/elements/immerse.dm:276
    public virtual void remove_immerse_overlay(atom_movable movable = null, float? deleting = null)
    {
        deleting ??= TRUE;
        movable.remove_filter("immerse_mask");
        if (!Dm.truthy(deleting))
            return;
        Dm.remove(ref generated_visual_overlays, movable);
    }

    /// A band-aid to keep the (unique) visual overlay from scaling and rotating along with its owner. I'm sorry.
    // tg: code/datums/elements/immerse.dm:286
    [SignalHandler]
    public virtual void on_update_transform(mob_living source = null, params object[] __extra)
    {
        // DEVIATION(DV819): there is no relay to turn back; the mask turns with the body
    }

    /// Spin the overlay in the opposite direction so it doesn't look like it's spinning at all.
    // tg: code/datums/elements/immerse.dm:299
    [SignalHandler]
    public virtual void on_spin_animation(atom source = null, params object[] __extra)
    {
        // DEVIATION(DV819): there is no relay to spin back; the mask spins with the movable
    }

    // tg: code/datums/elements/immerse.dm:305
    [SignalHandler]
    public virtual void on_update_offsets(mob_living source = null, object new_x = null, object new_y = null, object new_w = null, object new_z = null, object animate = null)
    {
        if (generated_visual_overlays[source] is not DmList relay)
            return;
        float old_height = ceil(max(ICON_SIZE_Y - source.pixel_z, ICON_SIZE_Y) / ICON_SIZE_Y);
        float new_height = ceil(max(ICON_SIZE_Y - Dm.num(new_z), ICON_SIZE_Y) / ICON_SIZE_Y);
        if (old_height != new_height)
        {
            remove_immerse_overlay(source, FALSE);
            add_immerse_overlay(source);
            relay = generated_visual_overlays[source] as DmList;
        }

        if (Dm.eq(source.pixel_z, new_z))
            return;

        float new_y_param = -floor((Dm.num(source.get_cached_height()) - ICON_SIZE_Y) / 2) - Dm.num(new_z) + Dm.num(relay?[2]);
        if (Dm.truthy(animate))
            source.transition_filter("immerse_mask", Dm.list(Dm.kv("y", new_y_param)), time: UPDATE_TRANSFORM_ANIMATION_TIME);
        else
            source.modify_filter("immerse_mask", Dm.list(Dm.kv("y", new_y_param)));
    }
}

// tg: code/datums/elements/immerse.dm:323
[DmPath("/atom/movable/immerse_mask")]
public partial class atom_movable_immerse_mask : atom_movable
{
}
