// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/echolocation.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the echolocation component (the blind echolocator's sight by echoes: every pulse of SSfastprocess shows the
// echolocator fading images of the walls, floors, doors, dangers and the focused kinds of things in range), its fullscreen and its
// focus action with the EcholocationFocus window. The plane masters' black-and-white and outline filters find no plane master in the
// port (the 3D client has no 2D render planes); the client draws the echo images as the outlined surfaces of the 3D world instead
// (DEVIATION(DV900)).

// tg: code/datums/components/echolocation.dm:1
public partial class datum_component_echolocation : datum_component
{
    // tg: code/datums/components/echolocation.dm:38
    [DmParams("echo_range", "image_expiry_time", "fade_in_time", "fade_out_time", "echo_icon")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object echo_range = Dm.arg(__extra, 0) ?? this.echo_range;
        object image_expiry_time = Dm.arg(__extra, 1) ?? this.image_expiry_time;
        object fade_in_time = Dm.arg(__extra, 2) ?? this.fade_in_time;
        object fade_out_time = Dm.arg(__extra, 3) ?? this.fade_out_time;
        object echo_icon = Dm.arg(__extra, 4);

        if (parent is not mob_living echolocator)
            return COMPONENT_INCOMPATIBLE;

        overlay_states = Dm.list(
            Dm.kv("danger", typecacheof(Dm.list(
                typeof(turf_closed_wall_space),
                typeof(turf_open_chasm),
                typeof(turf_open_floor_fakepit),
                typeof(turf_open_floor_fakespace),
                typeof(turf_open_lava),
                typeof(turf_open_openspace),
                typeof(turf_open_space)))),
            Dm.kv("door", typecacheof(Dm.list(
                typeof(obj_machinery_door),
                typeof(obj_structure_mineral_door)))));
        highlighted_paths = Dm.list();
        background_paths = typecacheof(Dm.list(typeof(obj_structure_bed), typeof(obj_structure_table))) as DmList;

        combined_filter = Dm.list();
        foreach ((object state, object typecache) in Dm.pairs(overlay_states))
            Dm.combine(combined_filter, typecache);
        Dm.combine(combined_filter, background_paths);

        black_white_matrix = Dm.list(85, 85, 85, 0, 85, 85, 85, 0, 85, 85, 85, 0, 0, 0, 0, 1, -254, -254, -254, 0);
        planes = Dm.list(ABOVE_GAME_PLANE, FLOOR_PLANE, GAME_PLANE, WALL_PLANE);

        focus = Dm.@new<datum_action_echolocation_focus>(this);
        await focus.Grant(parent as mob);

        this.echo_range = Dm.num(echo_range);
        this.image_expiry_time = Dm.num(image_expiry_time);
        this.fade_in_time = Dm.num(fade_in_time);
        this.fade_out_time = Dm.num(fade_out_time);

        ADD_TRAIT(echolocator, TRAIT_ECHOLOCATOR, ECHOLOCATION_TRAIT);
        deafness_check__proc();
        RegisterSignals(echolocator, Dm.list(SIGNAL_ADDTRAIT(TRAIT_DEAF), SIGNAL_REMOVETRAIT(TRAIT_DEAF)), nameof(deafness_check__proc));
        await echolocator.become_blind(ECHOLOCATION_TRAIT);
        echolocator.overlay_fullscreen(ECHOLOCATION_TRAIT, typeof(atom_movable_screen_fullscreen_echo), echo_icon);
        await echolocator.apply_status_effect(typeof(datum_status_effect_grouped_see_no_names), ECHOLOCATION_TRAIT);
        START_PROCESSING(SSfastprocess, this);

        if (Dm.truthy(echolocator.hud_used))
            hud_created();
        RegisterSignal(echolocator, COMSIG_MOB_HUD_CREATED, nameof(hud_created));
        echolocator.update_sight();
        return null;
    }

    // tg: code/datums/components/echolocation.dm:101
    public override object Destroy(float? force = null)
    {
        STOP_PROCESSING(SSfastprocess, this);
        mob_living echolocator = parent as mob_living;

        REMOVE_TRAIT(echolocator, TRAIT_ECHOLOCATOR, ECHOLOCATION_TRAIT);
        REMOVE_TRAIT(echolocator, TRAIT_SIGHT_BYPASS, ECHOLOCATION_TRAIT);
        UnregisterSignal(echolocator, Dm.list(SIGNAL_ADDTRAIT(TRAIT_DEAF), SIGNAL_REMOVETRAIT(TRAIT_DEAF)));
        echolocator.cure_blind(ECHOLOCATION_TRAIT);
        echolocator.clear_fullscreen(ECHOLOCATION_TRAIT);
        echolocator.remove_status_effect(typeof(datum_status_effect_grouped_see_no_names), ECHOLOCATION_TRAIT);
        QDEL_NULL(ref focus);

        foreach (object tplane in Dm.each(planes))
        {
            foreach (atom_movable_screen_plane_master game_plane in Dm.each<atom_movable_screen_plane_master>(echolocator.hud_used?.get_true_plane_masters(tplane)))
            {
                game_plane.remove_filter(Dm.text("[]_color", ECHOLOCATION_TRAIT));
                game_plane.remove_filter(Dm.text("[]_outline", ECHOLOCATION_TRAIT));
            }
        }

        UnregisterSignal(echolocator, COMSIG_MOB_HUD_CREATED);
        echolocator.update_sight();

        foreach ((object time, object image_list) in Dm.pairs(active_images))
        {
            foreach ((object atom_ref, object echo_image) in Dm.pairs(image_list))
                echolocator.client?.images.Remove(echo_image);
        }

        return base.Destroy(force);
    }

    /// Add or remove SIGHT_BYPASS depending on if we are deaf or not
    // tg: code/datums/components/echolocation.dm:128 (the proc shares its name with the cooldown var, rules 2.4)
    public virtual void deafness_check__proc(params object[] __extra)
    {
        if (HAS_TRAIT(parent, TRAIT_DEAF))
            REMOVE_TRAIT(parent, TRAIT_SIGHT_BYPASS, ECHOLOCATION_TRAIT);
        else
            ADD_TRAIT(parent, TRAIT_SIGHT_BYPASS, ECHOLOCATION_TRAIT);
    }

    /// If the mob had no hud when they gained echolocation we need to apply the effect now
    // tg: code/datums/components/echolocation.dm:137
    public virtual void hud_created(params object[] __extra)
    {
        mob_living echolocator = parent as mob_living;
        // the plane masters of the 2D view: the port makes none (hud.dm:261), so these filters find no plane; the 3D client draws
        // the echo images as outlined surfaces instead (DEVIATION(DV900))
        foreach (object tplane in Dm.each(planes))
        {
            foreach (atom_movable_screen_plane_master game_plane in Dm.each<atom_movable_screen_plane_master>(echolocator.hud_used.get_true_plane_masters(tplane)))
            {
                game_plane.add_filter(Dm.text("[]_color", ECHOLOCATION_TRAIT), 1, color_matrix_filter(black_white_matrix) as DmList);
                game_plane.add_filter(Dm.text("[]_outline", ECHOLOCATION_TRAIT), 1, outline_filter(size: 1, color: COLOR_WHITE) as DmList);
            }
        }
    }

    // tg: code/datums/components/echolocation.dm:146
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        mob_living echolocator = parent as mob_living;
        if (Dm.eq(echolocator.stat, DEAD))
            return null;
        deafness_check = world.time + 0 * SECONDS; // COOLDOWN_START(src, deafness_check, 0. SECONDS)
        echolocate();
        return null;
    }

    // tg: code/datums/components/echolocation.dm:153
    public virtual void echolocate()
    {
        mob_living echolocator = parent as mob_living;
        DmList filtered = Dm.list();

        foreach (atom seen_atom in Dm.each<atom>(dview(echo_range, get_turf((object)echolocator.client?.eye ?? echolocator), invis_flags: echolocator.see_invisible)))
        {
            if (!Dm.truthy(seen_atom.alpha))
                continue;
            if (!Dm.truthy(is_type_in_typecache(seen_atom, combined_filter)) && !Dm.truthy(is_type_in_typecache(seen_atom, highlighted_paths)))
                continue;
            filtered.Add(seen_atom);
        }

        if (Dm.length(filtered) == 0)
            return;

        DmList known_refs = Dm.list();
        foreach ((object time, object image_list) in Dm.pairs(active_images))
        {
            foreach ((object atom_ref, object echo_image) in Dm.pairs(image_list))
                known_refs[atom_ref] = time;
        }

        string current_time = Dm.text("[]", world.time);
        active_images[current_time] = Dm.list();

        foreach (atom filtered_atom in Dm.each<atom>(filtered))
        {
            // if we are already showing an image for this atom, just update its time so it sticks around longer
            object atom_ref = REF(filtered_atom);
            if (Dm.truthy(known_refs[atom_ref]))
            {
                object old_time = known_refs[atom_ref];
                DmList old_list = active_images[old_time] as DmList;
                image old_image = old_list[atom_ref] as image;
                Dm.remove(old_list, atom_ref);
                ((DmList)active_images[current_time])[atom_ref] = old_image;
                if (Dm.length(active_images[old_time]) == 0)
                    Dm.remove(active_images, old_time);
                // if they are mid fade, cancel it
                animate(old_image, Dm.named("time", 0), Dm.named("alpha", 255));
                continue;
            }

            image final_image = null;

            // check for special overlays first
            foreach ((object overlay_state, object overlay_typecache) in Dm.pairs(overlay_states))
            {
                if (!Dm.truthy(is_type_in_typecache(filtered_atom, overlay_typecache)))
                    continue;

                image special_overlay = TgState.Current.datum_component_echolocation__saved_appearances[overlay_state] as image;
                if (special_overlay == null)
                {
                    special_overlay = image(Dm.resource("icons/effects/echolocate.dmi"), null, overlay_state);
                    special_overlay.mouse_opacity = MOUSE_OPACITY_TRANSPARENT;
                    TgState.Current.datum_component_echolocation__saved_appearances[overlay_state] = special_overlay;
                }

                final_image = image(special_overlay);
                break;
            }

            // or generate a new image for this atom
            if (final_image == null)
            {
                string appearance_key = Dm.text("[]-[]", filtered_atom.icon, filtered_atom.icon_state);
                image found_appearance = TgState.Current.datum_component_echolocation__saved_appearances[appearance_key] as image;
                if (found_appearance == null)
                {
                    found_appearance = image(filtered_atom); // new /image(filtered_atom)
                    if (Dm.truthy(filtered_atom.icon) && Dm.truthy(filtered_atom.icon_state))
                        TgState.Current.datum_component_echolocation__saved_appearances[appearance_key] = found_appearance;
                    found_appearance.mouse_opacity = MOUSE_OPACITY_TRANSPARENT;
                }

                final_image = image(found_appearance);
                final_image.dir = filtered_atom.dir;
            }

            if (isopenturf(filtered_atom))
            {
                // Assume it's on the floor plane
                final_image.layer = LOW_FLOOR_LAYER;
                SET_PLANE(final_image, FLOOR_PLANE, filtered_atom);
            }
            else if (isclosedturf(filtered_atom))
            {
                // Assume it's on the wall plane
                final_image.layer = CLOSED_TURF_LAYER;
                SET_PLANE(final_image, WALL_PLANE, filtered_atom);
            }
            else if (Dm.truthy(is_type_in_typecache(filtered_atom, background_paths)) || Dm.eq(PLANE_TO_TRUE(final_image.plane), FLOOR_PLANE))
            {
                // I am being evil here and using wall plane due to being in-between of game plane and floor plane
                // Why? Because we need background/floor objects to have their own layering, otherwise the effect is blended in wrong
                // These objects will scarcely interact with real walls so it's... fine
                final_image.layer = ABOVE_NORMAL_TURF_LAYER;
                SET_PLANE(final_image, WALL_PLANE, filtered_atom);
            }
            else
            {
                // Must be on above game plane to separate the effects from game objects
                SET_PLANE(final_image, ABOVE_GAME_PLANE, filtered_atom);
            }

            // Setting loc so we should disregard pixel offsets
            final_image.pixel_w = 0;
            final_image.pixel_x = 0;
            final_image.pixel_y = 0;
            final_image.pixel_z = 0;
            final_image.loc = filtered_atom;
            // fade in
            if (fade_in_time > 0)
            {
                final_image.alpha = 0;
                animate(final_image, Dm.named("alpha", 255), Dm.named("time", fade_in_time));
            }

            active_images[current_time] ??= Dm.list();
            ((DmList)active_images[current_time])[atom_ref] = final_image;

            echolocator.client?.images.Add(final_image);
        }

        _addtimer(Dm.@new<datum_callback>(this, nameof(fade_images), current_time), image_expiry_time, file: "code/datums/components/echolocation.dm", line: 251);
    }

    // tg: code/datums/components/echolocation.dm:254
    public virtual void fade_images(object from_time = null)
    {
        if (fade_out_time <= 0)
        {
            cleanup_images(from_time);
            return;
        }

        foreach ((object atom_ref, object echo_image) in Dm.pairs(active_images[from_time]))
            animate(echo_image, Dm.named("alpha", 0), Dm.named("time", fade_out_time));

        _addtimer(Dm.@new<datum_callback>(this, nameof(cleanup_images), from_time), fade_out_time + 0.5f * SECONDS, file: "code/datums/components/echolocation.dm", line: 262);
    }

    // tg: code/datums/components/echolocation.dm:264
    public virtual void cleanup_images(object from_time = null)
    {
        mob_living echolocator = parent as mob_living;
        foreach ((object atom_ref, object echo_image) in Dm.pairs(active_images[from_time]))
            echolocator.client?.images.Remove(echo_image);
        Dm.remove(active_images, from_time);
    }
}

public sealed partial class TgState
{
    // tg: code/datums/components/echolocation.dm:14  VAR_PRIVATE/static/list/saved_appearances: every saved appearance, keyed by
    // icon-icon_state (and the special overlays by their state)
    internal DmList datum_component_echolocation__saved_appearances = Dm.list();

    // tg: code/datums/components/echolocation.dm:290  var/static/list/options: the focus's option name to its typecache, made by
    // the first focus action
    internal DmList datum_action_echolocation_focus__options;
}

// tg: code/datums/components/echolocation.dm:270
public partial class atom_movable_screen_fullscreen_echo : atom_movable_screen_fullscreen
{
    // tg: code/datums/components/echolocation.dm:276
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        particles = Dm.@new<particles_echo>();
        return dot;
    }

    // tg: code/datums/components/echolocation.dm:280
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref particles);
        return base.Destroy(force);
    }
}

// tg: code/datums/components/echolocation.dm:285
public partial class datum_action_echolocation_focus : datum_action
{
    // tg: code/datums/components/echolocation.dm:294
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        TgState state = TgState.Current; // var/static/list/options (:290)
        if (!Dm.truthy(state.datum_action_echolocation_focus__options))
        {
            DmList all_floor_objects = Dm.list(typeof(obj_machinery_atmospherics_components));
            foreach (object floor_type in Dm.each(typesof(typeof(obj_machinery), typeof(obj_structure))))
            {
                if (Dm.eq(Dm.initial(floor_type, "plane"), FLOOR_PLANE))
                    all_floor_objects.Add(floor_type);
            }

            DmList options = state.datum_action_echolocation_focus__options = Dm.list();
            options["Blood"] = typecacheof(typeof(obj_effect_decal_cleanable_blood));
            options["Items"] = typecacheof(typeof(obj_item));
            options["Floor Objects"] = typecacheof(all_floor_objects);
        }

        selected_options = Dm.list(state.datum_action_echolocation_focus__options[1], state.datum_action_echolocation_focus__options[2]);
        update_echocomp();
    }

    // tg: code/datums/components/echolocation.dm:310
    public virtual void update_echocomp()
    {
        DmList options = TgState.Current.datum_action_echolocation_focus__options;
        datum_component_echolocation echo_comp = target as datum_component_echolocation;
        echo_comp.highlighted_paths.Cut();
        foreach (object option_name in Dm.each(selected_options))
            Dm.combine(echo_comp.highlighted_paths, options[option_name]);
    }

    // tg: code/datums/components/echolocation.dm:316
    public override async DmTask<object> Trigger(mob clicker = null, object trigger_flags = null, params object[] __extra)
    {
        object dot = await base.Trigger(clicker, trigger_flags, __extra);
        if (!Dm.truthy(dot))
            return dot;

        await ui_interact(clicker);
        return dot;
    }

    // tg: code/datums/components/echolocation.dm:323
    public override async DmTask<object> ui_status(mob user = null, datum_ui_state state = null)
    {
        return Dm.truthy(await IsAvailable()) ? UI_INTERACTIVE : UI_CLOSE;
    }

    // tg: code/datums/components/echolocation.dm:326
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "EcholocationFocus");
            await ui.open();
        }
        return null;
    }

    // tg: code/datums/components/echolocation.dm:332
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();

        data["selected_options"] = selected_options;
        data["all_options"] = assoc_to_keys(TgState.Current.datum_action_echolocation_focus__options);

        return data;
    }

    // tg: code/datums/components/echolocation.dm:340
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        if (!Dm.eq(action, "toggle"))
            return dot;

        object toggled_option = @params["option"];
        if (Dm.@in(toggled_option, selected_options))
            Dm.remove(selected_options, toggled_option);
        else
            selected_options.Add(toggled_option);
        update_echocomp();
        return TRUE;
    }
}
