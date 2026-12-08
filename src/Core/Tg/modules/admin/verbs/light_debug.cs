// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/light_debug.dm, code/_globalvars/lighting.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The light debug mode: the flag, the counts told to the admins, the debugged lights (traited, outlined and frozen so nothing changes
// them, with their toggle, edit and move buttons in their vis_contents), the Spawn Light action and its window, the light controller window,
// the light templates they list and the way back. Not drawn or translated (docs/ai/specs/not-translated.md): the glow overlay of a debugged light
// (a colour step over the lighting plane: the 3D client lights the world itself). The buttons are objects in the light's vis_contents as tg's, but the 3D client has no click on a vis_contents object, so the
// controller also opens from View Variables' "Light Controller" entry. The templates carry their icon and state in the window's data
// (tg sends a spritesheet class). DEVIATION(DV1046).

public partial class datum_controller_global_vars
{
    // tg: code/_globalvars/lighting.dm:1  GLOBAL_VAR_INIT(light_debug_enabled, FALSE)
    public object light_debug_enabled;

    // tg: code/_globalvars/lighting.dm:1
    public virtual void InitGloballight_debug_enabled()
    {
        light_debug_enabled = FALSE;
        Dm.append(ref gvars_datum_init_order, nameof(light_debug_enabled));
    }

    // tg: code/modules/admin/verbs/light_debug.dm:44  GLOBAL_LIST_EMPTY(light_debugged_atoms)
    public DmList light_debugged_atoms;

    // tg: code/modules/admin/verbs/light_debug.dm:44
    public virtual void InitGloballight_debugged_atoms()
    {
        light_debugged_atoms = Dm.list();
        Dm.append(ref gvars_datum_init_order, nameof(light_debugged_atoms));
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/admin/verbs/light_debug.dm:1
    public static void debug_light_sources()
    {
        GLOB.light_debug_enabled = TRUE;
        DmList sum = Dm.list();
        float total = 0;
        foreach (datum_light_source source in Dm.each<datum_light_source>().ToList())
        {
            if (source.source_atom == null)
                continue;
            source.source_atom.debug_lights();
            sum[source.source_atom.type] = Dm.num(sum[source.source_atom.type]) + 1;
            total += 1;
        }

        sortTim(sum, associative: TRUE);
        string text = "";
        foreach (object type in Dm.each(sum))
            text += Dm.text("[] = []\n", type, sum[type]);
        text += Dm.text("total iterated: []", total);

        foreach (client lad in Dm.each_cast<client>(GLOB.admins).ToList())
        {
            if (lad.mob == null)
                continue;
            var let_there_be = Dm.@new<datum_action_spawn_light>((datum)lad.mob.mind ?? lad.mob);
            Waiting.NoSleep(let_there_be.Grant(lad.mob));
        }

        // I am sorry
        SSdcs.RegisterSignal(SSdcs, COMSIG_GLOB_CLIENT_CONNECT, nameof(datum_controller_subsystem_processing_dcs.on_client_connect));
        message_admins(text);
    }

    // tg: code/modules/admin/verbs/light_debug.dm:32
    public static void undebug_light_sources()
    {
        GLOB.light_debug_enabled = FALSE;
        foreach (datum_weakref button_ref in Dm.each<datum_weakref>(GLOB.light_debugged_atoms).ToList())
        {
            var button = button_ref.resolve() as atom;
            if (button == null)
            {
                Dm.remove(ref GLOB.light_debugged_atoms, button_ref);
                continue;
            }
            button.undebug_lights();
        }

        // SEND_GLOBAL_SIGNAL(COMSIG_LIGHT_DEBUG_DISABLED) (__DEFINES/dcs/helpers.dm:7), expanded inline
        if (Dm.truthy(SSdcs._listen_lookup?[COMSIG_LIGHT_DEBUG_DISABLED]))
            SSdcs._SendSignal(COMSIG_LIGHT_DEBUG_DISABLED, Dm.list(SSdcs));
        SSdcs.UnregisterSignal(SSdcs, COMSIG_GLOB_CLIENT_CONNECT);
    }
}

public partial class atom
{
    /// Sets up this light source to be debugged, setting up in world buttons to control and move it
    /// Also freezes it, so it can't change in future
    // tg: code/modules/admin/verbs/light_debug.dm:47
    public virtual void debug_lights()
    {
        if (this is turf || HAS_TRAIT(this, TRAIT_LIGHTING_DEBUGGED))
            return;
        ADD_TRAIT(this, TRAIT_LIGHTING_DEBUGGED, LIGHT_DEBUG_TRAIT);
        Dm.append(ref GLOB.light_debugged_atoms, WEAKREF(this));
        add_filter("debug_light", 0, outline_filter(2, COLOR_CENTCOM_BLUE) as DmList);
        // the glow overlay (a render_step colour over the lighting plane) and its render_target: not drawn (file header)
        Dm.Deferred("code/modules/admin/verbs/light_debug.dm:53", "debug_lights: the glow overlay over the lighting plane");
        // Freeze our light would you please
        light_flags = Dm.bitor(light_flags, LIGHT_FROZEN);
        Dm.@new<atom_movable_screen_light_button_toggle>(this);
        Dm.@new<atom_movable_screen_light_button_edit>(this);
        Dm.@new<atom_movable_screen_light_button_move>(this);
    }

    /// Disables light debugging, so you can let a scene fall to what it visually should be, or just fix admin fuckups
    // tg: code/modules/admin/verbs/light_debug.dm:68
    public virtual void undebug_lights()
    {
        // I don't really want to undebug a light if it's off rn
        // Loses control if we turn it back on again
        if (this is turf || !HAS_TRAIT(this, TRAIT_LIGHTING_DEBUGGED) || light == null)
            return;
        REMOVE_TRAIT(this, TRAIT_LIGHTING_DEBUGGED, LIGHT_DEBUG_TRAIT);
        Dm.remove(ref GLOB.light_debugged_atoms, WEAKREF(this));
        remove_filter("debug_light");
        // Freeze our light would you please
        light_flags = Dm.bitand(light_flags, ~LIGHT_FROZEN);
        foreach (atom_movable_screen_light_button button in Dm.each(vis_contents).OfType<atom_movable_screen_light_button>().ToList())
            qdel(button);
    }
}

public partial class datum_controller_subsystem_processing_dcs
{
    // tg: code/modules/admin/verbs/light_debug.dm:25
    [SignalHandler]
    public virtual void on_client_connect(datum source = null, client new_lad = null)
    {
        // the button is the admins' (players hold no holder)
        if (new_lad?.mob == null || new_lad.holder == null)
            return;
        var let_there_be = Dm.@new<datum_action_spawn_light>((datum)new_lad.mob.mind ?? new_lad.mob);
        Waiting.NoSleep(let_there_be.Grant(new_lad.mob));
    }
}

public static partial class GlobalProcs
{
    /// The widest and strongest light, and the angles, an admin's window may set (tg takes any value: a huge range would make the light source
    /// walk every tile of the level).
    internal const float LIGHT_DEBUG_MAX_RANGE = 20;
    internal const float LIGHT_DEBUG_MAX_POWER = 10;

    // a finite number of a client's window params (0 too, as tg's isnull check), or null
    internal static float? light_debug_number(object value)
    {
        object number = value is float or int or double ? Convert.ToSingle(value) : value is string text ? text2num(text) : null;
        return number != null && float.IsFinite(Dm.num(number)) ? Dm.num(number) : null;
    }

    /// Hides all the lights around a source temporarially, for the sake of figuring out how bad a light bleeds
    /// (Except for turf lights, because they're a part of the "scene" and rarely modified)
    // tg: code/modules/admin/verbs/light_debug.dm:304
    public static async DmTask isolate_light(atom source = null, float delay = 7 * SECONDS)
    {
        DmList interesting_corners = source.light?.effect_str;

        DmList sources = Dm.list();
        foreach (datum_lighting_corner corner in Dm.each_cast<datum_lighting_corner>(interesting_corners))
        {
            foreach (datum_light_source target_spotted in Dm.each_cast<datum_light_source>(corner.affecting))
            {
                if (target_spotted.source_atom is turf)
                    continue;
                sources[target_spotted.source_atom] = TRUE;
            }
        }

        Dm.remove(ref sources, source); // Please don't disable yourself
        if (!Dm.truthy(length(sources)))
            return;

        // Now that we have all the lights (and a bit more), let's get rid of em
        foreach (atom light_source in Dm.each_cast<atom>(sources).ToList())
        {
            light_source.light_flags = Dm.bitand(light_source.light_flags, ~LIGHT_FROZEN);
            await light_source.set_light(l_on: FALSE);
            light_source.light_flags = Dm.bitor(light_source.light_flags, LIGHT_FROZEN);
        }

        // Now we sleep until the lighting system has processed them
        float current_tick = SSlighting.times_fired;

        // UNTIL(SSlighting.times_fired > current_tick || QDELETED(source) || !source.light) (__DEFINES/_helpers.dm), expanded inline
        while (!(SSlighting.times_fired > current_tick || QDELETED(source) || source.light == null))
            await stoplag();

        if (QDELETED(source) || source.light == null)
        {
            await repopulate_lights(sources);
            return;
        }

        // And finally, wait the allotted time, and reawake em
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(repopulate_lights), sources), delay, file: "code/modules/admin/verbs/light_debug.dm", line: 334);
    }

    // tg: code/modules/admin/verbs/light_debug.dm:338
    public static async DmTask repopulate_lights(DmList sources = null)
    {
        foreach (atom light_source in Dm.each_cast<atom>(sources).ToList())
        {
            if (QDELETED(light_source))
                continue;
            light_source.light_flags = Dm.bitand(light_source.light_flags, ~LIGHT_FROZEN);
            await light_source.set_light(l_on: TRUE);
            // the mode may have ended while the lights were off: they come back on, and stay unfrozen
            if (Dm.truthy(GLOB.light_debug_enabled))
                light_source.light_flags = Dm.bitor(light_source.light_flags, LIGHT_FROZEN);
        }
    }
}

// tg: code/modules/admin/verbs/light_debug.dm:84
public partial class atom_movable_screen_light_button : atom_movable_screen
{
    // tg: code/modules/admin/verbs/light_debug.dm:98
    [DmParams("mapload", "hud_owner")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        attach_to(loc);
        return dot;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:102
    public virtual void attach_to(atom new_owner = null)
    {
        if (loc != null)
        {
            UnregisterSignal(loc, COMSIG_QDELETING);
            Dm.remove(loc.vis_contents, this);
        }
        Waiting.NoSleep(forceMove(new_owner));
        layer = loc.layer;
        RegisterSignal(loc, COMSIG_QDELETING, nameof(delete_self));
        Dm.append(loc.vis_contents, this);
    }

    // BYOND takes a deleted object out of the vis_contents it hangs in; the port does it here
    public override object Destroy(float? force = null)
    {
        if (loc != null)
            Dm.remove(loc.vis_contents, this);
        return base.Destroy(force);
    }

    // tg: code/modules/admin/verbs/light_debug.dm:114
    [SignalHandler]
    public virtual void delete_self(datum source = null)
    {
        qdel(this);
    }

    // Entered and Exited won't fire while you're dragging something, because you're still "holding" it
    // Very much byond logic, but I want nice for my highlighting, so we fake it with drag
    // Copypasta from action buttons
    // tg: code/modules/admin/verbs/light_debug.dm:122
    public override async DmTask MouseDrag(atom over_object = null, object src_location = null, object over_location = null, object src_control = null, object over_control = null, object @params = null)
    {
        await base.MouseDrag(over_object, src_location, over_location, src_control, over_control, @params);
        if (IS_WEAKREF_OF(over_object, last_hovored_ref))
            return;
        atom old_object;
        if (last_hovored_ref != null)
            old_object = last_hovored_ref.resolve() as atom;
        else // If there's no current ref, we assume it was us. We also treat this as our "first go" location
            old_object = this;

        old_object?.MouseExited(over_location, over_control, @params);

        last_hovored_ref = WEAKREF(over_object) as datum_weakref;
        await over_object.MouseEntered(over_location, over_control, @params);
    }

    // tg: code/modules/admin/verbs/light_debug.dm:140
    public override async DmTask<object> mouse_drop_dragged(atom over = null, mob user = null, object src_location = null, object over_location = null, object @params = null)
    {
        last_hovored_ref = null;
        return null;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:144
    public override async DmTask MouseEntered(object location = null, object control = null, object @params = null)
    {
        await base.MouseEntered(location, control, @params);
        animate(this, Dm.named("alpha", 255), Dm.named("time", 2));
    }

    // tg: code/modules/admin/verbs/light_debug.dm:148
    public override void MouseExited(object location = null, object control = null, object @params = null)
    {
        base.MouseExited(location, control, @params);
        animate(this, Dm.named("alpha", Dm.initial(GetType(), (atom p) => p.alpha)), Dm.named("time", 2));
    }
}

// tg: code/modules/admin/verbs/light_debug.dm:144
public partial class atom_movable_screen_light_button_toggle : atom_movable_screen_light_button
{
    // tg: code/modules/admin/verbs/light_debug.dm:149
    public override void attach_to(atom new_owner = null)
    {
        if (loc != null)
            UnregisterSignal(loc, COMSIG_ATOM_UPDATE_LIGHT_ON);
        base.attach_to(new_owner);
        RegisterSignal(loc, COMSIG_ATOM_UPDATE_LIGHT_ON, nameof(on_changed));
        update_appearance();
    }

    // tg: code/modules/admin/verbs/light_debug.dm:155
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        object dot = await base.Click(location, control, @params);
        if (!Dm.truthy(check_rights_for(usr?.client, R_DEBUG)))
            return null;
        atom parent = loc;
        parent.light_flags = Dm.bitand(parent.light_flags, ~LIGHT_FROZEN);
        await loc.set_light(l_on: Dm.truthy(loc.light_on) ? FALSE : TRUE);
        parent.light_flags = Dm.bitor(parent.light_flags, LIGHT_FROZEN);
        return dot;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:163
    [SignalHandler]
    public virtual void on_changed()
    {
        update_appearance();
    }

    // tg: code/modules/admin/verbs/light_debug.dm:167
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        object dot = await base.update_icon_state(__extra);
        if (Dm.truthy(loc.light_on))
            icon_state = "light_enable";
        else
            icon_state = "light_disable";
        return dot;
    }
}

// tg: code/modules/admin/verbs/light_debug.dm:174
public partial class atom_movable_screen_light_button_edit : atom_movable_screen_light_button
{
    // tg: code/modules/admin/verbs/light_debug.dm:179
    public override void attach_to(atom new_owner = null)
    {
        base.attach_to(new_owner);
        if (usr != null)
            Waiting.NoSleep(SStgui.try_update_ui(usr, this, null));
    }

    // tg: code/modules/admin/verbs/light_debug.dm:183
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        object dot = await base.Click(location, control, @params);
        await ui_interact(usr);
        return dot;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:187
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_DEBUG);
    }

    // tg: code/modules/admin/verbs/light_debug.dm:190
    [DmParams("user")]
    public override async DmTask<object> can_interact(mob user = null, float? require_adjacent_turf = null)
    {
        return TRUE;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:194
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "LightController");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:200
    public override async DmTask<object> ui_assets(mob user = null)
    {
        // list(get_asset_datum(/datum/asset/spritesheet_batched/lights)): the templates carry their pictures (file header)
        await DmTask.CompletedTask;
        return Dm.list();
    }

    // tg: code/modules/admin/verbs/light_debug.dm:203
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();

        atom parent = loc;
        DmList light_info = Dm.list();
        light_info["name"] = full_capitalize(parent.name);
        light_info["on"] = parent.light_on;
        light_info["power"] = parent.light_power;
        light_info["range"] = parent.light_range;
        light_info["color"] = parent.light_color;
        light_info["angle"] = parent.light_angle;
        data["light_info"] = light_info;
        data["on"] = parent.light_on;
        data["direction"] = parent.dir;

        await DmTask.CompletedTask;
        return data;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:222
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        return light_template_static_data();
    }

    // tg: code/modules/admin/verbs/light_debug.dm:247
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        // the window's state checks the rights when it updates, not at an act that comes after a deadmin
        if (!Dm.truthy(check_rights_for(ui.user.client, R_DEBUG)) || loc == null)
            return null;

        atom parent = loc;
        parent.light_flags = Dm.bitand(parent.light_flags, ~LIGHT_FROZEN);
        switch (Dm.str(action))
        {
            case "set_on":
                await parent.set_light(l_on: Dm.truthy(@params["value"]) ? TRUE : FALSE);
                break;
            case "change_color":
            {
                object chosen_color = await tgui_color_picker(ui.user, "Pick new color", Dm.text("[]", parent), parent.light_color);
                // the picker took time: the rights and the light are checked again
                if (Dm.truthy(chosen_color) && Dm.truthy(check_rights_for(ui.user.client, R_DEBUG)) && !QDELETED(parent))
                    await parent.set_light(l_color: chosen_color);
                break;
            }
            case "set_power":
            {
                float? power = light_debug_number(@params["value"]);
                if (power != null)
                    await parent.set_light(l_power: clamp(power.Value, -LIGHT_DEBUG_MAX_POWER, LIGHT_DEBUG_MAX_POWER));
                break;
            }
            case "set_range":
            {
                float? range = light_debug_number(@params["value"]);
                if (range != null)
                    await parent.set_light(l_range: clamp(range.Value, 0, LIGHT_DEBUG_MAX_RANGE));
                break;
            }
            case "set_angle":
            {
                // We use dir instead of light dir because anything directional should have its lightdir tied
                // And this way we can update the sprite too
                float? angle = light_debug_number(@params["value"]);
                if (angle != null)
                    await parent.set_light(l_angle: clamp(angle.Value, 0, 360));
                break;
            }
            case "set_dir":
            {
                float? dir = light_debug_number(@params["value"]);
                if (dir != null && Dm.truthy(Dm.@in(dir.Value, Dm.list(NORTH, SOUTH, EAST, WEST))))
                    await parent.setDir(dir.Value);
                break;
            }
            case "mirror_template":
            {
                var template = (@params["id"] is string template_id ? GLOB.light_types[template_id] : null) as datum_light_template;
                if (template == null || parent.loc == null)
                    break;
                atom new_light = await template.create(parent.loc, parent.dir);
                foreach (atom_movable_screen_light_button button in Dm.each(parent.vis_contents).OfType<atom_movable_screen_light_button>().ToList())
                    button.attach_to(new_light);

                qdel(parent);
                break;
            }
            case "isolate":
                await isolate_light(parent);
                break;
        }

        if (!QDELETED(parent))
            parent.light_flags = Dm.bitor(parent.light_flags, LIGHT_FROZEN);
        return TRUE;
    }
}

// tg: code/modules/admin/verbs/light_debug.dm:318
public partial class atom_movable_screen_light_button_move : atom_movable_screen_light_button
{
    // tg: code/modules/admin/verbs/light_debug.dm:324
    public override async DmTask<object> mouse_drop_dragged(atom over_object = null, mob user = null, object src_location = null, object over_location = null, object @params = null)
    {
        if (loc is not atom_movable movable_owner)
            return null;
        // the drag is the admin's: the rights are checked here
        if (!Dm.truthy(check_rights_for(user?.client, R_DEBUG)))
            return null;
        await movable_owner.forceMove(get_turf(over_object));
        return null;
    }
}

// tg: code/modules/admin/verbs/light_debug.dm:330
public partial class datum_action_spawn_light : datum_action
{
    // tg: code/modules/admin/verbs/light_debug.dm:335
    [DmParams("Target")]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        RegisterSignal(SSdcs, COMSIG_LIGHT_DEBUG_DISABLED, nameof(debug_disabled));
    }

    // tg: code/modules/admin/verbs/light_debug.dm:338
    [SignalHandler]
    public virtual void debug_disabled()
    {
        qdel(this);
    }

    // tg: code/modules/admin/verbs/light_debug.dm:342
    public override async DmTask<object> Grant(mob grant_to = null, params object[] __extra)
    {
        object dot = await base.Grant(grant_to, __extra);
        if (grant_to?.client != null)
            RegisterSignal(grant_to.client, COMSIG_CLIENT_MOB_LOGIN, nameof(move_action), @override: TRUE);
        return dot;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:346
    [SignalHandler]
    public virtual void move_action(client source = null, mob new_mob = null)
    {
        Waiting.NoSleep(Grant(new_mob));
    }

    // tg: code/modules/admin/verbs/light_debug.dm:350
    public override async DmTask<object> Trigger(mob clicker = null, object trigger_flags = null, params object[] __extra)
    {
        object dot = await base.Trigger(clicker, trigger_flags, __extra);
        if (!Dm.truthy(dot))
            return dot;
        await ui_interact(usr);
        return dot;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:355
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_DEBUG);
    }

    // tg: code/modules/admin/verbs/light_debug.dm:358
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "LightSpawn");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/light_debug.dm:364
    public override async DmTask<object> ui_assets(mob user = null)
    {
        await DmTask.CompletedTask;
        return Dm.list();
    }

    // tg: code/modules/admin/verbs/light_debug.dm:367
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        return Dm.list();
    }

    // tg: code/modules/admin/verbs/light_debug.dm:371
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        return light_template_static_data();
    }

    // tg: code/modules/admin/verbs/light_debug.dm:395
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        if (!Dm.truthy(check_rights_for(ui.user.client, R_DEBUG)) || !Dm.truthy(GLOB.light_debug_enabled))
            return null;

        switch (Dm.str(action))
        {
            case "spawn_template":
            {
                // a template of the list and a cardinal direction; the light goes on the tile of the admin who owns the action
                var template = (@params["id"] is string template_id ? GLOB.light_types[template_id] : null) as datum_light_template;
                float? dir = light_debug_number(@params["dir"]);
                turf where = get_turf(owner);
                if (template == null || where == null)
                    break;
                await template.create(where, dir != null && Dm.truthy(Dm.@in(dir.Value, Dm.list(NORTH, SOUTH, EAST, WEST))) ? dir.Value : SOUTH);
                break;
            }
        }
        return TRUE;
    }
}
