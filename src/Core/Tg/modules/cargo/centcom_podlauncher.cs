// Translated from tgstation (snapshot 1d99bd7f): code/modules/cargo/centcom_podlauncher.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file except: GLOBAL_DATUM_INIT(podlauncher) (an unused launcher made without a user at boot; its only job was filling the
// static style lists, which each launcher fills for itself here); the sound files an admin uploads for the pod (a file from the admin's
// computer: the buttons reset a set sound, and say so when asked for a new one); the Game Panel and Build Mode buttons (those windows are
// not translated). DEVIATION(DV1036): createOrderedArea reads the bay's own z level (tg locates z 1), and takes the bounding box of the bay's turfs
// where tg's else-if chain could miss a corner; the window sends the REF of an atom to look from (the 3D client draws a map view from
// an entity, not from a camera's turfs). What the window sends is checked and what an admin types is bounded: tg trusts both, and a
// forged tab, bay, style, timer, or a huge range, delay or magnitude would break or hang the server.

// tg: code/modules/cargo/centcom_podlauncher.dm:15  ADMIN_VERB(centcom_podlauncher, R_ADMIN, "Config/Launch Supplypod", ...)
public partial class datum_admin_verb_centcom_podlauncher : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await Dm.new_async(typeof(datum_centcom_podlauncher), user.mob);
    }
}

public partial class datum_centcom_podlauncher : datum
{
    // tg: code/modules/cargo/centcom_podlauncher.dm:1  #define TAB_POD, TAB_BAY, LAUNCH_ALL, LAUNCH_ORDERED, LAUNCH_RANDOM
    private const int TAB_POD = 0; //Used to check if the UIs built in camera is looking at the pod
    private const int TAB_BAY = 1; //Used to check if the UIs built in camera is looking at the launch bay area
    private const int LAUNCH_ALL = 0; //Used to check if we're launching everything from the bay area at once
    private const int LAUNCH_ORDERED = 1; //Used to check if we're launching everything from the bay area in order
    private const int LAUNCH_RANDOM = 2; //Used to check if we're launching everything from the bay area randomly

    // the limits of what an admin types or the window sends: the longest explosion range, damage, pellet cloud, and delay (seconds)
    private const float MAX_RANGE = 40, MAX_DAMAGE = 5000, MAX_MAGNITUDE = 25, MAX_DELAY_SECONDS = 120, MAX_VOLUME = 100;

    /// Static typecache of atoms we won't lift up, or pod or whatever.
    // tg: code/modules/cargo/centcom_podlauncher.dm:24
    public static DmList ignored_atoms => TgState.Current.datum_centcom_podlauncher__ignored_atoms ??= (DmList)typecacheof(Dm.list(
        null, // I don't know why null is the first element of this typepache but it was there when I found it
        typeof(mob_dead),
        typeof(obj_effect_landmark),
        typeof(obj_docking_port),
        typeof(obj_effect_particle_effect_sparks),
        typeof(obj_effect_pod_landingzone),
        typeof(obj_effect_client_image_holder),
        typeof(obj_effect_light_emitter_podbay)));

    // the options of a reverse pod the window toggles (the pod's own list holds Objects where its code reads Unanchored)
    private static readonly System.Collections.Immutable.ImmutableArray<string> reverse_options = System.Collections.Immutable.ImmutableArray.Create("Mobs", "Objects", "Unanchored", "Anchored", "Underfloor", "Wallmounted", "Floors", "Walls", "Mecha");

    // the styles the window offers (tg's static pod_style_info and pod_style_lookup)
    private DmList pod_style_info;
    private DmList pod_style_lookup;

    // tg: code/modules/cargo/centcom_podlauncher.dm:70
    public override async DmTask New(params object[] __extra)
    {
        object user = Dm.arg(__extra, 0); //user can either be a client or a mob
        pod_style_info = Dm.list();
        pod_style_lookup = Dm.list();
        foreach (Type style in Dm.each_cast<Type>(typesof(typeof(datum_pod_style)) as DmList))
        {
            Dm.append(pod_style_info, Dm.list(Dm.list(Dm.kv("id", Dm.initial(style, (datum_pod_style s) => s.id)), Dm.kv("title", Dm.initial(style, (datum_pod_style s) => s.ui_name)), Dm.kv("icon_state", Dm.initial(style, (datum_pod_style s) => s.icon_state)))));
            pod_style_lookup[Dm.initial(style, (datum_pod_style s) => s.id)] = style;
        }
        if (user != null) //Prevents runtimes on datums being made without clients
            await setup(user);
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:84
    public virtual async DmTask setup(object user = null) //H can either be a client or a mob
    {
        if (user is client user_client)
            holder = user_client; //if its a client, assign it to holder
        else
            holder = (user as mob)?.client; //if its a mob, assign the mob's client to holder
        bay = Dm.each<area_centcom_central_command_areas_supplypod_loading_one>(GLOB.areas).FirstOrDefault(); //Locate the default bay (one) from the centcom map
        area_centcom_central_command_areas_supplypod_pod_storage pod_storage_area = Dm.each<area_centcom_central_command_areas_supplypod_pod_storage>(GLOB.areas).FirstOrDefault();
        if (holder == null || bay == null || pod_storage_area == null)
        {
            // tg runtimes here and leaves the datum behind
            to_chat(user, "No /area/centcom/central_command_areas/supplypod/loading/one and pod_storage in the world! The CentCom level has to be loaded.");
            qdel(this);
            return;
        }
        bayNumber = bay.loading_id; //Used as quick reference to what bay we're taking items from
        temp_pod = await Dm.new_async(typeof(obj_structure_closet_supplypod_centcompod), pick(get_area_turfs(pod_storage_area))) as obj_structure_closet_supplypod_centcompod; //Create a new temp_pod in the podStorage area on centcom (so users are free to look at it and change other variables if needed)
        orderedArea = createOrderedArea(bay); //Order all the turfs in the selected bay (top left to bottom right) to a single list. Used for the "ordered" mode (launchChoice = 1)
        selector = Dm.@new<obj_effect_client_image_holder_supplypod_selector>(null, holder.mob);
        indicator = Dm.@new<obj_effect_client_image_holder_dropoff_location>(null, holder.mob);
        await setDropoff(bay);
        await initMap();
        await refreshBay();
        await ui_interact(holder.mob);
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:101
    public virtual async DmTask initMap(datum_tgui ui = null)
    {
        if (cam_screen != null)
            QDEL_NULL(ref cam_screen);

        map_name = Dm.text("admin_supplypod_bay_[]_map", REF(this));
        // Initialize map objects
        cam_screen = Dm.@new<atom_movable_screen_map_view_camera>();
        cam_screen.generate_view(map_name);
        cam_screen.clear_with_screen = FALSE;
        cam_screen.cam_background.clear_with_screen = FALSE;
        // display_to doesn't send the planes to the client, so we have to do it via display_to_client

        if (ui == null)
            ui = await ui_interact(holder.mob) as datum_tgui;
        cam_screen.display_to(holder.mob, ui?.window);

        await refreshView();
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:118
    public override object ui_state(mob user = null)
    {
        if (Dm.num(SSticker.current_state) >= Dm.num(GAME_STATE_FINISHED))
            return GLOB.always_state; //Allow the UI to be given to players by admins after roundend
        return ADMIN_STATE(R_ADMIN);
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:123
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            // Open UI
            ui = Dm.@new<datum_tgui>(user, this, "CentcomPodLauncher");
            await ui.open();
            await refreshView();
        }
        return ui;
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:131
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        data["mapRef"] = map_name;
        data["defaultSoundVolume"] = Dm.initial(temp_pod, (obj_structure_closet_supplypod p) => p.soundVolume); //default volume for pods
        data["podStyles"] = pod_style_info;
        return data;
    }

    // the atom the window's map view is drawn from: the pod, a thing in the bay, or the dropoff marker
    private atom_movable view_anchor()
    {
        if (Dm.eq(tabIndex, TAB_POD))
            return temp_pod;
        if (indicator != null && indicator.loc != null && (Dm.eq(tabIndex, TAB_BAY) ? get_area(indicator) == bay : true))
            return indicator;
        foreach (atom_movable thing in Dm.each<atom_movable>(bay?.get_all_contents() as DmList))
            if (thing is not obj_effect_client_image_holder)
                return thing;
        return indicator;
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:138
    public override async DmTask<object> ui_data(mob user = null) //Sends info about the pod to the UI.
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list(); //*****NOTE*****: Many of these comments are similarly described in supplypod.dm. If you change them here, please consider doing so in the supplypod code as well!
        bayNumber = bay?.loading_id; //Used as quick reference to what bay we're taking items from
        data["bayNumber"] = bayNumber; //Holds the bay as a number. Useful for comparisons in centcom_podlauncher.ract
        data["oldArea"] = oldTurf != null ? (get_area(oldTurf) as area)?.name : null; //Holds the name of the area that the user was in before using the teleportCentcom action
        data["picking_dropoff_turf"] = picking_dropoff_turf; //If we're picking or have picked a dropoff turf. Only works when pod is in reverse mode
        data["customDropoff"] = customDropoff;
        data["launchClone"] = launchClone; //Do we launch the actual items in the bay or just launch clones of them?
        data["launchRandomItem"] = launchRandomItem; //Do we launch a single random item instead of everything on the turf?
        data["launchChoice"] = launchChoice; //Launch turfs all at once (0), ordered (1), or randomly(1)
        data["explosionChoice"] = explosionChoice; //An explosion that occurs when landing. Can be no explosion (0), custom explosion (1), or maxcap (2)
        data["damageChoice"] = damageChoice; //Damage that occurs to any mob under the pod when it lands. Can be no damage (0), custom damage (1), or gib+5000dmg (2)
        data["explosionSize"] = temp_pod.explosionSize; // List of 4 or 5 explosion range vars: devast, heavy, light, fire, flash
        data["delays"] = temp_pod.delays;
        data["rev_delays"] = temp_pod.reverse_delays;
        data["custom_rev_delay"] = temp_pod.custom_rev_delay;
        data["styleChoice"] = Dm.initial(temp_pod.style, (datum_pod_style s) => s.id); //Style is a variable that keeps track of what the pod is supposed to look like.
        data["effectShrapnel"] = temp_pod.effectShrapnel; //If true, creates a cloud of shrapnel of a decided type and magnitude on landing
        data["shrapnelType"] = Dm.text("[]", temp_pod.shrapnel_type); //Path2String
        data["shrapnelMagnitude"] = temp_pod.shrapnel_magnitude;
        data["effectStun"] = temp_pod.effectStun; //If true, stuns anyone under the pod when it launches until it lands, forcing them to get hit by the pod. Devilish!
        data["effectLimb"] = temp_pod.effectLimb; //If true, pops off a limb (if applicable) from anyone caught under the pod when it lands
        data["effectOrgans"] = temp_pod.effectOrgans; //If true, yeets the organs out of any bodies caught under the pod when it lands
        data["effectBluespace"] = temp_pod.bluespace; //If true, the pod deletes (in a shower of sparks) after landing
        data["effectStealth"] = temp_pod.effectStealth; //If true, a target icon isn't displayed on the turf where the pod will land
        data["effectQuiet"] = temp_pod.effectQuiet; //The female sniper. If true, the pod makes no noise (including related explosions, opening sounds, etc)
        data["effectMissile"] = temp_pod.effectMissile; //If true, the pod deletes the second it lands. If you give it an explosion, it will act like a missile exploding as it hits the ground
        data["effectCircle"] = temp_pod.effectCircle; //If true, allows the pod to come in at any angle. Bit of a weird feature but whatever its here
        data["effectBurst"] = effectBurst; //IOf true, launches five pods at once (with a very small delay between for added coolness), in a 3x3 area centered around the area
        data["effectReverse"] = temp_pod.reversing; //If true, the pod will not send any items. Instead, after opening, it will close again (picking up items/mobs) and fly back to centcom
        data["create_sparks"] = temp_pod.create_sparks; //If true, the pod will create sparks before being deleted. This might cause fires if there is plasma in the air.
        data["reverse_option_list"] = temp_pod.reverse_option_list;
        data["effectTarget"] = specificTarget != null ? REF(specificTarget) : null; //Launches the pod at the turf of a specific mob target, rather than wherever the user clicked. Useful for smites
        data["effectName"] = temp_pod.adminNamed; //Determines whether or not the pod has been named by an admin. If true, the pod's name will not get overridden when the style of the pod changes (changing the style of the pod normally also changes the name+desc)
        data["podName"] = temp_pod.name;
        data["podDesc"] = temp_pod.desc;
        data["effectAnnounce"] = effectAnnounce;
        data["giveLauncher"] = launcherActivated; //If true, the user is in launch mode, and whenever they click a pod will be launched (either at their mouse position or at a specific target)
        data["numObjects"] = numTurfs; //Counts the number of turfs that contain a launchable object in the centcom supplypod bay
        data["fallingSound"] = !Dm.eq(temp_pod.fallingSound, Dm.initial(temp_pod, (obj_structure_closet_supplypod p) => p.fallingSound)) ? TRUE : FALSE; //Admin sound to play as the pod falls
        data["landingSound"] = Dm.truthy(temp_pod.landingSound) ? TRUE : FALSE; //Admin sound to play when the pod lands
        data["openingSound"] = Dm.truthy(temp_pod.openingSound) ? TRUE : FALSE; //Admin sound to play when the pod opens
        data["leavingSound"] = Dm.truthy(temp_pod.leavingSound) ? TRUE : FALSE; //Admin sound to play when the pod leaves
        data["soundVolume"] = temp_pod.soundVolume; //Admin sound to play when the pod leaves
        data["mapFrom"] = view_anchor() is atom_movable anchor ? REF(anchor) : null;
        return data;
    }

    // a number the window sent, or null
    private static float? number_of(object value) => value is float or int or double ? Dm.num(value) : null;

    // a number the window sent, held within a range; null when it is not a number
    private static float? clamp_of(object value, float min, float max)
    {
        float? number = number_of(value);
        return number == null || float.IsNaN(number.Value) ? null : Math.Clamp(number.Value, min, max);
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:187
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        // after the round the window is given to players, as tg's state allows; before, only an admin runs it
        if (Dm.num(SSticker.current_state) < Dm.num(GAME_STATE_FINISHED) && !Dm.truthy(check_rights(R_ADMIN)))
            return null;
        if (holder == null || temp_pod == null)
            return null;

        switch (Dm.str(action))
        {
            ////////////////////////////UTILITIES//////////////////
            case "gamePanel":
                holder.holder?.Game(holder.mob);
                // BLACKBOX_LOG_ADMIN_VERB("Game Panel"): the blackbox (not translated)
                return TRUE;
            case "buildMode":
            {
                mob holder_mob = holder.mob;
                if (holder_mob != null && ((int)Dm.num(holder.holder?.rank_flags()) & R_BUILD) != 0)
                {
                    togglebuildmode(holder_mob);
                    // BLACKBOX_LOG_ADMIN_VERB("Toggle Build Mode"): the blackbox (not translated)
                }
                return TRUE;
            }
            case "loadDataFromPreset":
            {
                if (@params["payload"] is DmList savedData)
                    await loadData(savedData);
                return TRUE;
            }
            case "switchBay":
            {
                object number = @params["bayNumber"];
                if (number is not string || GLOB.supplypod_loading_bays[number] == null) //only a bay of the map
                    return null;
                bayNumber = number;
                await refreshBay();
                return TRUE;
            }
            case "pickDropoffTurf": //Enters a mode that lets you pick the dropoff location for reverse pods
                if (Dm.truthy(picking_dropoff_turf))
                {
                    picking_dropoff_turf = FALSE;
                    updateCursor(); //Update the cursor of the user to a cool looking target icon
                    return null;
                }
                if (Dm.truthy(launcherActivated))
                    launcherActivated = FALSE; //We don't want to have launch mode enabled while we're picking a turf
                picking_dropoff_turf = TRUE;
                updateCursor(); //Update the cursor of the user to a cool looking target icon
                return TRUE;
            case "clearDropoffTurf":
                await setDropoff(bay);
                customDropoff = FALSE;
                picking_dropoff_turf = FALSE;
                updateCursor();
                return TRUE;
            case "teleportDropoff": //Teleports the user to the dropoff point.
            {
                mob M = holder.mob; //We teleport whatever mob the client is attached to at the point of clicking
                turf current_location = get_turf(M);
                DmList coordinate_list = temp_pod.reverse_dropoff_coords;
                var dropoff_turf = locate(Dm.num(coordinate_list[1]), Dm.num(coordinate_list[2]), Dm.num(coordinate_list[3])) as turf;
                if (dropoff_turf == null)
                    return null;
                if (current_location != dropoff_turf)
                    oldTurf = current_location;
                await M.forceMove(dropoff_turf); //Perform the actual teleport
                log_admin(Dm.text("[] jumped to []", key_name(usr), AREACOORD(dropoff_turf)));
                message_admins(Dm.text("[] jumped to []", key_name_admin(usr), AREACOORD(dropoff_turf)));
                return TRUE;
            }
            case "teleportCentcom": //Teleports the user to the centcom supply loading facility.
            {
                mob holder_mob = holder.mob; //We teleport whatever mob the client is attached to at the point of clicking
                turf current_location = get_turf(holder_mob);
                area bay_area = bay;
                if (current_location?.loc != bay_area)
                    oldTurf = current_location;
                var teleport_turf = pick(get_area_turfs(bay_area)) as turf;
                if (teleport_turf == null)
                    return null;
                await holder_mob.forceMove(teleport_turf); //Perform the actual teleport
                if (holder.holder != null)
                {
                    log_admin(Dm.text("[] jumped to []", key_name(usr), AREACOORD(teleport_turf)));
                    message_admins(Dm.text("[] jumped to []", key_name_admin(usr), AREACOORD(teleport_turf)));
                }
                return TRUE;
            }
            case "teleportBack": //After teleporting to centcom/dropoff, this button allows the user to teleport to the last spot they were at.
            {
                mob M = holder.mob;
                if (oldTurf == null) //If theres no turf to go back to, error and cancel
                {
                    to_chat(M, "Nowhere to jump to!");
                    return null;
                }
                await M.forceMove(oldTurf); //Perform the actual teleport
                if (holder.holder != null)
                {
                    log_admin(Dm.text("[] jumped to []", key_name(usr), AREACOORD(oldTurf)));
                    message_admins(Dm.text("[] jumped to []", key_name_admin(usr), AREACOORD(oldTurf)));
                }
                return TRUE;
            }

            ////////////////////////////LAUNCH STYLE CHANGES//////////////////
            case "launchClone": //Toggles the launchClone var. See variable declarations above for what this specifically means
                launchClone = Dm.truthy(launchClone) ? FALSE : TRUE;
                return TRUE;
            case "launchRandomItem": //Pick random turfs from the supplypod bay at centcom to launch
                launchRandomItem = TRUE;
                return TRUE;
            case "launchWholeTurf": //Pick random turfs from the supplypod bay at centcom to launch
                launchRandomItem = FALSE;
                return TRUE;
            case "launchAll": //Launch turfs (from the orderedArea list) all at once, from the supplypod bay at centcom
                launchChoice = LAUNCH_ALL;
                await updateSelector();
                return TRUE;
            case "launchOrdered": //Launch turfs (from the orderedArea list) one at a time in order, from the supplypod bay at centcom
                launchChoice = LAUNCH_ORDERED;
                await updateSelector();
                return TRUE;
            case "launchRandomTurf": //Pick random turfs from the supplypod bay at centcom to launch
                launchChoice = LAUNCH_RANDOM;
                await updateSelector();
                return TRUE;

            ////////////////////////////POD EFFECTS//////////////////
            case "explosionCustom": //Creates an explosion when the pod lands
            {
                if (Dm.eq(explosionChoice, 1)) //If already a custom explosion, set to default (no explosion)
                {
                    explosionChoice = 0;
                    temp_pod.explosionSize = Dm.list(0, 0, 0, 0);
                    return null;
                }
                DmList expNames = Dm.list("Devastation", "Heavy Damage", "Light Damage", "Flame", "Flash"); //Explosions have a range of different types of damage
                DmList boomInput = Dm.list();
                for (int i = 1; i <= length(expNames); i++) //Gather input from the user for the value of each type of damage
                {
                    // WARNING: tg's explosion ignores the bomb cap here; the ranges are held to MAX_RANGE
                    object range = await tgui_input_number(usr, Dm.text("Enter the [] range of the explosion. WARNING: This ignores the bomb cap!", expNames[i]), Dm.text("[] Range", expNames[i]), 0, MAX_RANGE, 0, round_value: FALSE);
                    if (range == null)
                        return null;
                    boomInput.Add(range);
                }
                explosionChoice = 1;
                temp_pod.explosionSize = boomInput;
                return TRUE;
            }
            case "explosionBus": //Creates a maxcap when the pod lands
                if (Dm.eq(explosionChoice, 2)) //If already a maccap, set to default (no explosion)
                {
                    explosionChoice = 0;
                    temp_pod.explosionSize = Dm.list(0, 0, 0, 0);
                    return null;
                }
                explosionChoice = 2;
                temp_pod.explosionSize = Dm.list(GLOB.MAX_EX_DEVESTATION_RANGE, GLOB.MAX_EX_HEAVY_RANGE, GLOB.MAX_EX_LIGHT_RANGE, GLOB.MAX_EX_FLAME_RANGE); //Set explosion to max cap of server
                return TRUE;
            case "damageCustom": //Deals damage to whoevers under the pod when it lands
            {
                if (Dm.eq(damageChoice, 1)) //If already doing custom damage, set back to default (no damage)
                {
                    damageChoice = 0;
                    temp_pod.damage = 0;
                    return null;
                }
                object damageInput = await tgui_input_number(usr, "Enter the amount of brute damage dealt by getting hit", "How much damage to deal", 0, MAX_DAMAGE, -MAX_DAMAGE, round_value: FALSE);
                if (damageInput == null)
                    return null;
                damageChoice = 1;
                temp_pod.damage = Dm.num(damageInput);
                return TRUE;
            }
            case "damageGib": //Gibs whoever is under the pod when it lands. Also deals 5000 damage, just to be sure.
                if (Dm.eq(damageChoice, 2)) //If already gibbing, set back to default (no damage)
                {
                    damageChoice = 0;
                    temp_pod.damage = 0;
                    temp_pod.effectGib = FALSE;
                    return null;
                }
                damageChoice = 2;
                temp_pod.damage = 5000;
                temp_pod.effectGib = TRUE; //Gibs whoever is under the pod when it lands
                return TRUE;
            case "effectName": //Give the supplypod a custom name. Supplypods automatically get their name based on their style (see supplypod/set_style() proc), so doing this overrides that.
            {
                if (Dm.truthy(temp_pod.adminNamed)) //If we're already adminNamed, set the name of the pod back to default
                {
                    temp_pod.adminNamed = FALSE;
                    temp_pod.set_style(temp_pod.style); //This resets the name of the pod based on its current style (see supplypod/set_style() proc)
                    return null;
                }
                object nameInput = await tgui_input_text(usr, "Enter a custom name", "Custom name", Dm.initial(temp_pod.style, (datum_pod_style s) => s.name), max_length: MAX_NAME_LEN);
                if (nameInput == null)
                    return null;
                object descInput = await tgui_input_text(usr, "Enter a custom desc", "Custom description", Dm.initial(temp_pod.style, (datum_pod_style s) => s.desc), max_length: MAX_DESC_LEN);
                if (descInput == null)
                    return null;
                temp_pod.name = Dm.str(nameInput);
                temp_pod.desc = Dm.str(descInput);
                temp_pod.adminNamed = TRUE; //This variable is checked in the supplypod/set_style() proc
                return TRUE;
            }
            case "effectShrapnel": //Creates a cloud of shrapnel on landing
            {
                if (Dm.eq(temp_pod.effectShrapnel, TRUE)) //If already doing custom damage, set back to default (no shrapnel)
                {
                    temp_pod.effectShrapnel = FALSE;
                    return null;
                }
                DmList projectiles = sort_list(subtypesof(typeof(obj_projectile)) as DmList, "/proc/" + nameof(cmp_typepaths_asc)) as DmList;
                object shrapnelInput = await tgui_input_list(usr, "Please enter the type of pellet cloud you'd like to create on landing (Can be any projectile!)", "Projectile Typepath", projectiles);
                if (shrapnelInput == null)
                    return null;
                // the magnitude is the pellets of the cloud: tg warns that too many crash the server
                object shrapnelMagnitude = await tgui_input_number(usr, "Enter the magnitude of the pellet cloud. This is usually a value around 1-5. Please note that Ryll-Ryll has asked me to tell you that if you go too crazy with the projectiles you might crash the server. So uh, be gentle!", "Shrapnel Magnitude", 3, MAX_MAGNITUDE, 0, round_value: FALSE);
                if (shrapnelMagnitude == null)
                    return null;
                temp_pod.shrapnel_type = shrapnelInput as Type;
                temp_pod.shrapnel_magnitude = Dm.num(shrapnelMagnitude);
                temp_pod.effectShrapnel = TRUE;
                return TRUE;
            }
            case "effectStun": //Toggle: Any mob under the pod is stunned (cant move) until the pod lands, hitting them!
                temp_pod.effectStun = Dm.truthy(temp_pod.effectStun) ? FALSE : TRUE;
                return TRUE;
            case "effectLimb": //Toggle: Anyone carbon mob under the pod loses a limb when it lands
                temp_pod.effectLimb = Dm.truthy(temp_pod.effectLimb) ? FALSE : TRUE;
                return TRUE;
            case "effectOrgans": //Toggle: Anyone carbon mob under the pod loses a limb when it lands
                temp_pod.effectOrgans = Dm.truthy(temp_pod.effectOrgans) ? FALSE : TRUE;
                return TRUE;
            case "effectBluespace": //Toggle: Deletes the pod after landing
                temp_pod.bluespace = Dm.truthy(temp_pod.bluespace) ? FALSE : TRUE;
                return TRUE;
            case "effectStealth": //Toggle: There is no red target indicator showing where the pod will land
                temp_pod.effectStealth = Dm.truthy(temp_pod.effectStealth) ? FALSE : TRUE;
                return TRUE;
            case "effectQuiet": //Toggle: The pod makes no noise (explosions, opening sounds, etc)
                temp_pod.effectQuiet = Dm.truthy(temp_pod.effectQuiet) ? FALSE : TRUE;
                return TRUE;
            case "effectMissile": //Toggle: The pod deletes the instant it lands. Looks nicer than just setting the open delay and leave delay to zero. Useful for combo-ing with explosions
                temp_pod.effectMissile = Dm.truthy(temp_pod.effectMissile) ? FALSE : TRUE;
                return TRUE;
            case "effectCircle": //Toggle: The pod can come in from any descent angle. Goof requested this im not sure why but it looks p funny actually
                temp_pod.effectCircle = Dm.truthy(temp_pod.effectCircle) ? FALSE : TRUE;
                return TRUE;
            case "effectBurst": //Toggle: Launch 5 pods (with a very slight delay between) in a 3x3 area centered around the target
                effectBurst = Dm.truthy(effectBurst) ? FALSE : TRUE;
                return TRUE;
            case "effectAnnounce": //Toggle: Launch 5 pods (with a very slight delay between) in a 3x3 area centered around the target
                effectAnnounce = Dm.truthy(effectAnnounce) ? FALSE : TRUE;
                return TRUE;
            case "effectReverse": //Toggle: Don't send any items. Instead, after landing, close (taking any objects inside) and go back to the centcom bay it came from
                temp_pod.reversing = Dm.truthy(temp_pod.reversing) ? FALSE : TRUE;
                if (Dm.truthy(temp_pod.reversing))
                    indicator.alpha = 150;
                else
                    indicator.alpha = 0;
                return TRUE;
            case "reverseOption":
            {
                object reverseOption = @params["reverseOption"];
                if (reverseOption is not string option_name || !reverse_options.Contains(option_name)) //only an option the pod has
                    return null;
                temp_pod.reverse_option_list[option_name] = Dm.truthy(temp_pod.reverse_option_list[option_name]) ? FALSE : TRUE;
                return TRUE;
            }
            case "create_sparks": //Toggle: The creates sparks before the pod is deleted
                temp_pod.create_sparks = Dm.truthy(temp_pod.create_sparks) ? FALSE : TRUE;
                return TRUE;
            case "effectTarget": //Toggle: Launch at a specific mob (instead of at whatever turf you click on). Used for the supplypod smite
            {
                if (specificTarget != null)
                {
                    specificTarget = null;
                    return null;
                }

                var possible_destinations = await SSpoints_of_interest.get_mob_pois() as DmList;
                object target = await tgui_input_list(usr, "Select a mob! (Smiting does this automatically)", "Target", possible_destinations);

                if (target == null)
                    return null;

                var mob_target = possible_destinations[target] as mob;

                // During the break between opening the input menu and selecting our target, has this become an invalid option?
                if (!Dm.truthy(await SSpoints_of_interest.is_valid_poi(mob_target)))
                    return null;

                specificTarget = mob_target;

                return TRUE;
            }
            ////////////////////////////TIMER DELAYS//////////////////
            case "editTiming": //Change the different timers relating to the pod
            {
                object delay = @params["timer"];
                float? value = clamp_of(@params["value"], 0, MAX_DELAY_SECONDS);
                if (delay is not string || value == null || !(delay is POD_TRANSIT or POD_FALLING or POD_OPENING or POD_LEAVING)) //only a timer the pod has, a number of seconds
                    return null;
                if (Dm.truthy(@params["reverse"]))
                    temp_pod.reverse_delays[delay] = value.Value * 10;
                else
                    temp_pod.delays[delay] = value.Value * 10;
                return TRUE;
            }
            case "resetTiming":
                temp_pod.delays = Dm.list(Dm.kv(POD_TRANSIT, 20), Dm.kv(POD_FALLING, 4), Dm.kv(POD_OPENING, 30), Dm.kv(POD_LEAVING, 30));
                temp_pod.reverse_delays = Dm.list(Dm.kv(POD_TRANSIT, 20), Dm.kv(POD_FALLING, 4), Dm.kv(POD_OPENING, 30), Dm.kv(POD_LEAVING, 30));
                return TRUE;
            case "toggleRevDelays":
                temp_pod.custom_rev_delay = Dm.truthy(temp_pod.custom_rev_delay) ? FALSE : TRUE;
                return TRUE;
            ////////////////////////////ADMIN SOUNDS//////////////////
            case "fallingSound": //Admin sound from a local file that plays when the pod lands
                if (!Dm.eq(temp_pod.fallingSound, Dm.initial(temp_pod, (obj_structure_closet_supplypod p) => p.fallingSound)))
                {
                    temp_pod.fallingSound = Dm.initial(temp_pod, (obj_structure_closet_supplypod p) => p.fallingSound);
                    temp_pod.fallingSoundLength = Dm.num(Dm.initial(temp_pod, (obj_structure_closet_supplypod p) => p.fallingSoundLength));
                    return null;
                }
                return pick_sound_file("fallingSound");
            case "landingSound": //Admin sound from a local file that plays when the pod lands
                if (Dm.truthy(temp_pod.landingSound))
                {
                    temp_pod.landingSound = null;
                    return null;
                }
                return pick_sound_file("landingSound");
            case "openingSound": //Admin sound from a local file that plays when the pod opens
                if (Dm.truthy(temp_pod.openingSound))
                {
                    temp_pod.openingSound = null;
                    return null;
                }
                return pick_sound_file("openingSound");
            case "leavingSound": //Admin sound from a local file that plays when the pod leaves
                if (Dm.truthy(temp_pod.leavingSound))
                {
                    temp_pod.leavingSound = null;
                    return null;
                }
                return pick_sound_file("leavingSound");
            case "soundVolume": //Admin sound from a local file that plays when the pod leaves
            {
                if (!Dm.eq(temp_pod.soundVolume, Dm.initial(temp_pod, (obj_structure_closet_supplypod p) => p.soundVolume)))
                {
                    temp_pod.soundVolume = Dm.num(Dm.initial(temp_pod, (obj_structure_closet_supplypod p) => p.soundVolume));
                    return null;
                }
                object soundInput = await tgui_input_number(usr, "Please pick a volume. Default is between 4 and 100 with 50 being average, but pick whatever. I'm a notification, not a cop. If you still cant hear your sound, consider turning on the Quiet effect. It will silence all pod sounds except for the custom admin ones set by the previous three buttons.", "Pick Admin Sound Volume", 80, MAX_VOLUME, 0, round_value: FALSE);
                if (soundInput == null)
                    return null;
                temp_pod.soundVolume = Dm.num(soundInput);
                return TRUE;
            }
            ////////////////////////////STYLE CHANGES//////////////////
            //as a way to get the proper icon state, name, and description of the pod.
            case "tabSwitch":
            {
                float? tab = number_of(@params["tabIndex"]);
                if (tab == null || tab < 0 || tab > 2 || tab != MathF.Floor(tab.Value))
                    return null;
                tabIndex = tab.Value;
                await refreshView();
                return TRUE;
            }
            case "refreshView":
                await initMap(ui);
                return TRUE;
            case "setStyle":
            {
                object chosenStyle = @params["style"];
                if (chosenStyle is not string || pod_style_lookup[chosenStyle] is not Type style_type)
                    return null;
                temp_pod.set_style(style_type);
                return TRUE;
            }
            case "refresh": //Refresh the Pod bay. User should press this if they spawn something new in the centcom bay. Automatically called whenever the user launches a pod
                await refreshBay();
                return TRUE;
            case "giveLauncher": //Enters the "Launch Mode". When the launcher is activated, temp_pod is cloned, and the result it filled and launched anywhere the user clicks (unless specificTarget is true)
                launcherActivated = Dm.truthy(launcherActivated) ? FALSE : TRUE;
                if (Dm.truthy(picking_dropoff_turf))
                    picking_dropoff_turf = FALSE; //We don't want to have launch mode enabled while we're picking a turf
                updateCursor(); //Update the cursor of the user to a cool looking target icon
                await updateSelector();
                return TRUE;
            case "clearBay": //Delete all mobs and objs in the selected bay
                if (Dm.eq(await tgui_alert(usr, Dm.text("This will delete all objs and mobs in []. Are you sure?", bay), "Confirmation", Dm.list("Delete that shit", "No")), "Delete that shit"))
                {
                    await clearBay();
                    await refreshBay();
                }
                return TRUE;
        }
        return null;
    }

    // The sound files of tg's pod come from the admin's computer, which a server cannot ask for.
    private object pick_sound_file(string which)
    {
        Dm.Deferred("code/modules/cargo/centcom_podlauncher.dm:358", "pod sounds: the sound file an admin uploads for the pod's falling, landing, opening and leaving sounds");
        to_chat(holder.mob, span_warning("Custom pod sounds cannot be uploaded here; the pod keeps its standard sounds."));
        return null;
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:402
    public override void ui_close(mob user = null) //Uses the destroy() proc. When the user closes the UI, we clean up the temp_pod and supplypod_selector variables.
    {
        QDEL_NULL(ref temp_pod);
        qdel(this);
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:406
    public virtual async DmTask setupViewPod()
    {
        await setupView(RANGE_TURFS(2, temp_pod));
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:409
    public virtual async DmTask setupViewBay()
    {
        DmList visible_turfs = Dm.list();
        foreach (turf bay_turf in Dm.each<turf>(bay))
            visible_turfs.Add(bay_turf);
        await setupView(visible_turfs);
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:415
    public virtual async DmTask setupViewDropoff()
    {
        DmList coords_list = temp_pod.reverse_dropoff_coords;
        var drop = locate(Dm.num(coords_list[1]), Dm.num(coords_list[2]), Dm.num(coords_list[3])) as turf;
        if (drop != null)
            await setupView(RANGE_TURFS(3, drop));
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:420
    public virtual async DmTask setupView(DmList visible_turfs = null)
    {
        await DmTask.CompletedTask;
        DmList bbox = get_bbox_of_atoms(visible_turfs);
        float size_x = Dm.num(bbox[3]) - Dm.num(bbox[1]) + 1;
        float size_y = Dm.num(bbox[4]) - Dm.num(bbox[2]) + 1;

        cam_screen.show_camera(visible_turfs, size_x, size_y);
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:427
    public virtual void updateCursor(bool forceClear = false) //Update the mouse of the user
    {
        if (holder == null) //Can't update the mouse icon if the client doesnt exist!
            return;
        if (!forceClear && (Dm.truthy(launcherActivated) || Dm.truthy(picking_dropoff_turf))) //If the launching param is true, we give the user new mouse icons.
        {
            if (Dm.truthy(launcherActivated))
            {
                holder.mouse_up_icon = Dm.resource("icons/effects/mouse_pointers/supplypod_target.dmi"); //Icon for when mouse is released
                holder.mouse_down_icon = Dm.resource("icons/effects/mouse_pointers/supplypod_down_target.dmi"); //Icon for when mouse is pressed
            }
            else if (Dm.truthy(picking_dropoff_turf))
            {
                holder.mouse_up_icon = Dm.resource("icons/effects/mouse_pointers/supplypod_pickturf.dmi"); //Icon for when mouse is released
                holder.mouse_down_icon = Dm.resource("icons/effects/mouse_pointers/supplypod_pickturf_down.dmi"); //Icon for when mouse is pressed
            }
            holder.mouse_override_icon = holder.mouse_up_icon; //Icon for idle mouse (same as icon for when released)
            holder.mouse_pointer_icon = holder.mouse_override_icon;
            holder.click_intercept = this; //Create a click_intercept so we know where the user is clicking
        }
        else
        {
            mob holder_mob = holder.mob;
            holder.mouse_up_icon = null;
            holder.mouse_down_icon = null;
            holder.mouse_override_icon = null;
            if (holder.click_intercept == this) // tg clears it whatever it is: another window's intercept (the Spawn Panel's) is not ours to drop
                holder.click_intercept = null;
            holder_mob?.update_mouse_pointer(); //set the moues icons to null, then call update_moues_pointer() which resets them to the correct values based on what the mob is doing (in a mech, holding a spell, etc)()
        }
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:448
    public virtual async DmTask<object> InterceptClickOn(mob user = null, object @params = null, atom target = null) //Click Intercept so we know where to send pods where the user clicks
    {
        // the 3D client's click carries no params: it is a left click
        DmList modifiers = @params == null ? Dm.list(Dm.kv(LEFT_CLICK, 1)) : params2list(@params);

        object left_click = LAZYACCESS(modifiers, LEFT_CLICK);

        object dot = null;
        if (Dm.truthy(launcherActivated))
        {
            //Clicking on UI elements shouldn't launch a pod
            if (target is atom_movable_screen)
                return FALSE;

            dot = TRUE;

            if (Dm.truthy(left_click)) //When we left click:
            {
                await preLaunch(); //Fill the acceptableTurfs list from the orderedArea list. Then, fill up the launchList list with items from the acceptableTurfs list based on the manner of launch (ordered, random, etc)
                if (specificTarget != null)
                    target = get_turf(specificTarget); //if we have a specific target, then always launch the pod at the turf of the target
                else if (target != null)
                    target = get_turf(target); //Make sure we're aiming at a turf rather than an item or effect or something
                else
                    return dot; //if target is null and we don't have a specific target, cancel
                if (target == null)
                    return dot;
                if (Dm.truthy(effectAnnounce))
                    deadchat_broadcast("A special package is being launched at the station!", turf_target: target as turf, message_type: DEADCHAT_ANNOUNCEMENT);
                DmList bouttaDie = Dm.list();
                foreach (mob_living target_mob in Dm.each<mob_living>(target.contents))
                    bouttaDie.Add(target_mob);
                if (holder.holder != null)
                    await supplypod_punish_log(bouttaDie);
                if (!Dm.truthy(effectBurst)) //If we're not using burst mode, just launch normally.
                    await launch(target as turf);
                else
                {
                    for (int i = 1; i <= 5; i++) //If we're using burst mode, launch 5 pods
                    {
                        if (target == null)
                            break; //if our target gets deleted during this, we stop the show
                        await preLaunch(); //Same as above
                        var landingzone = locate(target.x + rand(-1, 1), target.y + rand(-1, 1), target.z) as turf; //Pods are randomly adjacent to (or the same as) the target
                        if (landingzone != null) //just incase we're on the edge of the map or something that would cause target.x+1 to fail
                            await launch(landingzone); //launch the pod at the adjacent turf
                        else
                            await launch(target as turf); //If we couldn't locate an adjacent turf, just launch at the normal target
                        await sleep(rand() * 2); //looks cooler than them all appearing at once. Gives the impression of burst fire.
                    }
                }
            }
        }
        else if (Dm.truthy(picking_dropoff_turf))
        {
            //Clicking on UI elements shouldn't pick a dropoff turf
            if (target is atom_movable_screen)
                return FALSE;

            dot = TRUE;
            if (Dm.truthy(left_click)) //When we left click:
            {
                turf target_turf = get_turf(target);
                if (target_turf == null)
                    return dot;
                await setDropoff(target_turf);
                customDropoff = TRUE;
                to_chat(user, span_notice(Dm.text("You've selected [] at [] as your dropoff location.", target_turf, COORD(target_turf))));
            }
        }
        return dot;
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:500
    public virtual async DmTask refreshView()
    {
        switch ((int)tabIndex)
        {
            case TAB_POD:
                await setupViewPod();
                break;
            case TAB_BAY:
                await setupViewBay();
                break;
            default:
                await setupViewDropoff();
                break;
        }
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:509
    public virtual async DmTask refreshBay() //Called whenever the bay is switched, as well as wheneber a pod is launched
    {
        bay = GLOB.supplypod_loading_bays[bayNumber] as area_centcom_central_command_areas_supplypod_loading;
        orderedArea = createOrderedArea(bay); //Create an ordered list full of turfs form the bay
        await preLaunch(); //Fill acceptable turfs from orderedArea, then fill launchList from acceptableTurfs (see proc for more info)
        await refreshView();
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:515
    public virtual DmList createOrderedArea(area area_to_order = null) //This assumes the area passed in is a continuous square
    {
        if (area_to_order == null) //If theres no supplypod bay mapped into centcom, throw an error
        {
            to_chat(holder.mob, "No /area/centcom/central_command_areas/supplypod/loading/one (or /two or /three or /four) in the world! You can make one yourself (then refresh) for now, but yell at a mapper to fix this, today!");
            throw Dm.CRASH("No /area/centcom/central_command_areas/supplypod/loading/one (or /two or /three or /four) has been mapped into the centcom z-level!", "code/modules/cargo/centcom_podlauncher.dm", 518);
        }
        orderedArea = Dm.list();
        if (Dm.truthy(length(area_to_order.contents))) //Go through the area passed into the proc, and figure out the top left and bottom right corners by calculating max and min values
        {
            float startX = float.MaxValue, endX = float.MinValue, startY = float.MinValue, endY = float.MaxValue, z = 0;
            foreach (turf turf_in_area in Dm.each<turf>(area_to_order)) //For each turf in the area, go through and find:
            {
                startX = Math.Min(startX, turf_in_area.x); //The turf with the smallest x value. This is our startX
                endX = Math.Max(endX, turf_in_area.x); //The turf with the largest x value. This is our endX
                startY = Math.Max(startY, turf_in_area.y); //The turf with the largest Y value. This is our startY
                endY = Math.Min(endY, turf_in_area.y); //The turf with the smallest Y value. This is our endY
                z = turf_in_area.z;
            }
            if (startX <= endX)
                for (float vertical = endY; vertical <= startY; vertical++)
                    for (float horizontal = startX; horizontal <= endX; horizontal++)
                        orderedArea.Add(locate(horizontal, startY - (vertical - endY), z)); //After gathering the start/end x and y, go through locating each turf from top left to bottom right, like one would read a book
        }
        return orderedArea; //Return the filled list
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:539
    public virtual async DmTask preLaunch() //Creates a list of acceptable items,
    {
        numTurfs = 0; //Counts the number of turfs that can be launched (remember, supplypods either launch all at once or one turf-worth of items at a time)
        acceptableTurfs = Dm.list();
        foreach (turf unchecked_turf in Dm.each<turf>(orderedArea)) //Go through the orderedArea list
        {
            if (iswallturf(unchecked_turf) || Dm.truthy(length(typecache_filter_list_reverse(unchecked_turf.contents, ignored_atoms)))) //if there is something in this turf that isn't in the blacklist, we consider this turf "acceptable" and add it to the acceptableTurfs list
            {
                acceptableTurfs.Add(unchecked_turf); //Because orderedArea was an ordered linear list, acceptableTurfs will be as well.
                numTurfs++;
            }
        }

        launchList = Dm.list(); //Anything in launchList will go into the supplypod when it is launched
        if (Dm.truthy(length(acceptableTurfs)) && !Dm.truthy(temp_pod.reversing) && !Dm.truthy(temp_pod.effectMissile)) //We dont fill the supplypod if acceptableTurfs is empty, if the pod is going in reverse (effectReverse=true), or if the pod is acitng like a missile (effectMissile=true)
        {
            switch ((int)launchChoice)
            {
                case LAUNCH_ALL: //If we are launching all the turfs at once
                    foreach (turf accepted_turf in Dm.each<turf>(acceptableTurfs))
                    {
                        Dm.combine(ref launchList, typecache_filter_list_reverse(accepted_turf.contents, ignored_atoms) as DmList); //We filter any blacklisted atoms and add the rest to the launchList
                        if (iswallturf(accepted_turf))
                            launchList.Add(accepted_turf);
                    }
                    break;
                case LAUNCH_ORDERED: //If we are launching one at a time
                {
                    if (launchCounter > length(acceptableTurfs)) //Check if the launchCounter, which acts as an index, is too high. If it is, reset it to 1
                        launchCounter = 1; //Note that the launchCounter index is incremented in the launch() proc
                    var next_turf_in_line = acceptableTurfs[launchCounter] as turf;
                    Dm.combine(ref launchList, typecache_filter_list_reverse(next_turf_in_line.contents, ignored_atoms) as DmList); //Filter the specicic turf chosen from acceptableTurfs, and add it to the launchList
                    if (iswallturf(next_turf_in_line))
                        launchList.Add(next_turf_in_line);
                    break;
                }
                case LAUNCH_RANDOM: //If we are launching randomly
                {
                    var acceptable_turf = pick_n_take(acceptableTurfs) as turf;
                    Dm.combine(ref launchList, typecache_filter_list_reverse(acceptable_turf.contents, ignored_atoms) as DmList); //filter a random turf from the acceptableTurfs list and add it to the launchList
                    if (iswallturf(acceptable_turf))
                        launchList.Add(acceptable_turf);
                    break;
                }
            }
        }
        await updateSelector(); //Call updateSelector(), which, if we are launching one at a time (launchChoice == 2), will move to the next turf that will be launched
        //UpdateSelector() is here (instead if the if(1) switch block) because it also moves the selector to nullspace (to hide it) if needed
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:572
    public virtual async DmTask launch(turf target_turf = null) //Game time started
    {
        if (target_turf == null)
            return;
        var toLaunch = await duplicate_object(temp_pod, GLOB.areas_by_type[typeof(area_centcom_central_command_areas_supplypod_supplypod_temp_holding)] as atom) as obj_structure_closet_supplypod_centcompod; //Duplicate the temp_pod (which we have been varediting or configuring with the UI) and store the result
        toLaunch.update_appearance(); //we update_appearance() here so that the door doesnt "flicker on" right after it lands
        if (Dm.truthy(launchClone)) //We arent launching the actual items from the bay, rather we are creating clones and launching those
        {
            if (Dm.truthy(launchRandomItem))
            {
                object launch_candidate = pick_n_take(launchList);
                if (launch_candidate != null)
                {
                    if (iswallturf(launch_candidate))
                    {
                        var atom_to_launch = (atom)launch_candidate;
                        toLaunch.turfs_in_cargo.Add(atom_to_launch.GetType());
                    }
                    else
                    {
                        var movable_to_launch = (atom_movable)launch_candidate;
                        await (await duplicate_object(movable_to_launch) as atom_movable).forceMove(toLaunch); //Duplicate a single atom/movable from launchList and forceMove it into the supplypod
                    }
                }
            }
            else
            {
                foreach (object launch_candidate in Dm.each(launchList.Copy()))
                {
                    if (launch_candidate == null)
                        continue;
                    if (iswallturf(launch_candidate))
                    {
                        var turf_to_launch = (turf)launch_candidate;
                        toLaunch.turfs_in_cargo.Add(turf_to_launch.GetType());
                    }
                    else
                    {
                        var movable_to_launch = (atom_movable)launch_candidate;
                        await (await duplicate_object(movable_to_launch) as atom_movable).forceMove(toLaunch); //Duplicate each atom/movable in launchList and forceMove them into the supplypod
                    }
                }
            }
        }
        else
        {
            if (Dm.truthy(launchRandomItem))
            {
                object random_item = pick_n_take(launchList);
                if (random_item != null)
                {
                    if (iswallturf(random_item))
                    {
                        var wall = (turf)random_item;
                        toLaunch.turfs_in_cargo.Add(wall.GetType());
                        await wall.ScrapeAway();
                    }
                    else
                    {
                        var random_item_movable = (atom_movable)random_item;
                        await random_item_movable.forceMove(toLaunch); //and forceMove any atom/moveable into the supplypod
                    }
                }
            }
            else
            {
                foreach (object thing_to_launch in Dm.each(launchList.Copy())) //If we aren't cloning the objects, just go through the launchList
                {
                    if (thing_to_launch == null)
                        continue;
                    if (iswallturf(thing_to_launch))
                    {
                        var wall = (turf)thing_to_launch;
                        toLaunch.turfs_in_cargo.Add(wall.GetType());
                        await wall.ScrapeAway();
                    }
                    else
                    {
                        var movable_to_launch = (atom_movable)thing_to_launch;
                        await movable_to_launch.forceMove(toLaunch); //and forceMove any atom/moveable into the supplypod
                    }
                }
            }
        }
        Dm.@new<obj_effect_pod_landingzone>(target_turf, toLaunch); //Then, create the DPTarget effect, which will eventually forceMove the temp_pod to its location
        if (Dm.truthy(launchClone))
            launchCounter++; //We only need to increment launchCounter if we are cloning objects.
        //If we aren't cloning objects, taking and removing the first item each time from the acceptableTurfs list will inherently iterate through the list in order
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:624
    public virtual async DmTask updateSelector() //Ensures that the selector effect will showcase the next item if needed
    {
        if (selector == null)
            return;
        if (Dm.eq(launchChoice, LAUNCH_ORDERED) && length(acceptableTurfs) > 1 && !Dm.truthy(temp_pod.reversing) && !Dm.truthy(temp_pod.effectMissile)) //We only show the selector if we are taking items from the bay
        {
            float index = launchCounter == 1 ? launchCounter : launchCounter + 1; //launchCounter acts as an index to the ordered acceptableTurfs list, so adding one will show the next item in the list. We don't want to do this for the very first item tho
            if (index > length(acceptableTurfs)) //out of bounds check
                index = 1;
            await selector.forceMove(acceptableTurfs[index] as atom); //forceMove the selector to the next turf in the ordered acceptableTurfs list
        }
        else
            await selector.moveToNullspace(); //Otherwise, we move the selector to nullspace until it is needed again
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:633
    public virtual async DmTask clearBay() //Clear all objs and mobs from the selected bay
    {
        foreach (obj @object in Dm.each<obj>(bay.get_all_contents() as DmList))
        {
            if (@object is obj_effect_light_emitter_podbay)
                continue;
            qdel(@object);
        }
        foreach (mob_living mob in Dm.each<mob_living>(bay.get_all_contents() as DmList))
        {
            mob.ghostize(FALSE);
            qdel(mob);
        }
        foreach (turf turf_to_clear in Dm.each<turf>(bay))
            await turf_to_clear.ChangeTurf(typeof(turf_open_floor_iron));
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:644
    public override object Destroy(float? force = null) //The Destroy() proc. This is called by ui_close proc, or whenever the user leaves the game
    {
        updateCursor(true); //Make sure our moues cursor resets to default. False means we are not in launch mode
        QDEL_NULL(ref selector); //Delete the selector effect
        QDEL_NULL(ref indicator);
        QDEL_NULL(ref cam_screen);
        return base.Destroy(force);
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:651
    public virtual async DmTask supplypod_punish_log(DmList whoDyin = null)
    {
        string podString = Dm.truthy(effectBurst) ? "5 pods" : "a pod";
        string whomString = "";
        if (Dm.truthy(length(whoDyin)))
        {
            foreach (mob_living M in Dm.each_cast<mob_living>(whoDyin))
                whomString += Dm.str(key_name(M)) + ", ";
        }

        string msg = Dm.text("launched [] towards []", podString, whomString);
        message_admins(Dm.text("[] [] in [].", key_name_admin(usr), msg, ADMIN_VERBOSEJMP(specificTarget)));
        if (Dm.truthy(length(whoDyin)))
        {
            foreach (mob_living M in Dm.each_cast<mob_living>(whoDyin))
                admin_ticket_log(M, Dm.text("[] []", key_name_admin(usr), msg));
        }
        await DmTask.CompletedTask;
    }

    // a boolean the window sent: 0 or 1, or null when it is neither
    private static float? flag_of(object value) => value is bool b ? (b ? 1 : 0) : number_of(value) is float n ? (n != 0 ? 1 : 0) : null;

    // a number the window sent, a whole number from a short list
    private static float? choice_of(object value, float max) => clamp_of(value, 0, max) is float n ? MathF.Floor(n) : null;

    // a delays list the window sent: its four timers as seconds-times-ten within the limit
    private static DmList delays_of(object value, DmList fallback)
    {
        if (value is not DmList sent)
            return fallback;
        DmList delays = Dm.list();
        foreach (string timer in new[] { POD_TRANSIT, POD_FALLING, POD_OPENING, POD_LEAVING })
            delays[timer] = clamp_of(sent[timer], 0, MAX_DELAY_SECONDS * 10) ?? Dm.num(fallback[timer]);
        return delays;
    }

    // tg: code/modules/cargo/centcom_podlauncher.dm:664  What a preset holds is checked field by field (a number within its range, a style, bay or option the pod has); the sounds, the target and the numbers of the bay's content are not loaded.
    public virtual async DmTask loadData(DmList dataToLoad = null)
    {
        object bay_number = dataToLoad["bayNumber"];
        if (bay_number is string && GLOB.supplypod_loading_bays[bay_number] != null)
            bayNumber = bay_number;
        customDropoff = flag_of(dataToLoad["customDropoff"]) ?? customDropoff;
        launchClone = flag_of(dataToLoad["launchClone"]) ?? launchClone; //Do we launch the actual items in the bay or just launch clones of them?
        launchRandomItem = flag_of(dataToLoad["launchRandomItem"]) ?? launchRandomItem; //Do we launch a single random item instead of everything on the turf?
        launchChoice = choice_of(dataToLoad["launchChoice"], 2) ?? launchChoice; //Launch turfs all at once (0), ordered (1), or randomly(1)
        explosionChoice = choice_of(dataToLoad["explosionChoice"], 2) ?? explosionChoice; //An explosion that occurs when landing. Can be no explosion (0), custom explosion (1), or maxcap (2)
        damageChoice = choice_of(dataToLoad["damageChoice"], 2) ?? damageChoice; //Damage that occurs to any mob under the pod when it lands. Can be no damage (0), custom damage (1), or gib+5000dmg (2)
        if (dataToLoad["explosionSize"] is DmList sent_size) // List of 4 or 5 explosion range vars: devast, heavy, light, fire, flash
        {
            DmList size = Dm.list();
            for (int i = 1; i <= Math.Min(length(sent_size), 5); i++)
                size.Add(clamp_of(sent_size[i], 0, MAX_RANGE) ?? 0);
            temp_pod.explosionSize = size;
        }
        temp_pod.delays = delays_of(dataToLoad["delays"], temp_pod.delays);
        temp_pod.reverse_delays = delays_of(dataToLoad["rev_delays"], temp_pod.reverse_delays);
        temp_pod.custom_rev_delay = flag_of(dataToLoad["custom_rev_delay"]) ?? temp_pod.custom_rev_delay;
        if (dataToLoad["styleChoice"] is string style_id && pod_style_lookup[style_id] is Type style_type)
            temp_pod.set_style(style_type); //Style is a variable that keeps track of what the pod is supposed to look like.
        temp_pod.effectShrapnel = flag_of(dataToLoad["effectShrapnel"]) ?? temp_pod.effectShrapnel; //If true, creates a cloud of shrapnel of a decided type and magnitude on landing
        if (dataToLoad["shrapnelType"] is string shrapnel_text && text2path(shrapnel_text) is Type shrapnel_type && ispath(shrapnel_type, typeof(obj_projectile)))
            temp_pod.shrapnel_type = shrapnel_type;
        temp_pod.shrapnel_magnitude = clamp_of(dataToLoad["shrapnelMagnitude"], 0, MAX_MAGNITUDE) ?? temp_pod.shrapnel_magnitude;
        temp_pod.effectStun = flag_of(dataToLoad["effectStun"]) ?? temp_pod.effectStun; //If true, stuns anyone under the pod when it launches until it lands, forcing them to get hit by the pod. Devilish!
        temp_pod.effectLimb = flag_of(dataToLoad["effectLimb"]) ?? temp_pod.effectLimb; //If true, pops off a limb (if applicable) from anyone caught under the pod when it lands
        temp_pod.effectOrgans = flag_of(dataToLoad["effectOrgans"]) ?? temp_pod.effectOrgans; //If true, yeets the organs out of any bodies caught under the pod when it lands
        temp_pod.bluespace = flag_of(dataToLoad["effectBluespace"]) ?? temp_pod.bluespace; //If true, the pod deletes (in a shower of sparks) after landing
        temp_pod.effectStealth = flag_of(dataToLoad["effectStealth"]) ?? temp_pod.effectStealth; //If true, a target icon isn't displayed on the turf where the pod will land
        temp_pod.effectQuiet = flag_of(dataToLoad["effectQuiet"]) ?? temp_pod.effectQuiet; //The female sniper. If true, the pod makes no noise (including related explosions, opening sounds, etc)
        temp_pod.effectMissile = flag_of(dataToLoad["effectMissile"]) ?? temp_pod.effectMissile; //If true, the pod deletes the second it lands. If you give it an explosion, it will act like a missile exploding as it hits the ground
        temp_pod.effectCircle = flag_of(dataToLoad["effectCircle"]) ?? temp_pod.effectCircle; //If true, allows the pod to come in at any angle. Bit of a weird feature but whatever its here
        effectBurst = flag_of(dataToLoad["effectBurst"]) ?? effectBurst; //IOf true, launches five pods at once (with a very small delay between for added coolness), in a 3x3 area centered around the area
        temp_pod.reversing = flag_of(dataToLoad["effectReverse"]) ?? temp_pod.reversing; //If true, the pod will not send any items. Instead, after opening, it will close again (picking up items/mobs) and fly back to centcom
        if (dataToLoad["reverse_option_list"] is DmList sent_options)
        {
            foreach (string option in reverse_options) //only the options the pod has
                temp_pod.reverse_option_list[option] = flag_of(sent_options[option]) ?? temp_pod.reverse_option_list[option];
        }
        temp_pod.create_sparks = flag_of(dataToLoad["create_sparks"]) ?? temp_pod.create_sparks; // If true, creates sparks when the pod vanishes.
        temp_pod.adminNamed = flag_of(dataToLoad["effectName"]) ?? temp_pod.adminNamed; //Determines whether or not the pod has been named by an admin. If true, the pod's name will not get overridden when the style of the pod changes (changing the style of the pod normally also changes the name+desc)
        // a preset comes from the client, so its name and description are encoded as the window's own prompts encode them
        if (dataToLoad["podName"] is string pod_name)
            temp_pod.name = html_encode(copytext(pod_name, 1, MAX_NAME_LEN + 1));
        if (dataToLoad["podDesc"] is string pod_desc)
            temp_pod.desc = html_encode(copytext(pod_desc, 1, MAX_DESC_LEN + 1));
        effectAnnounce = flag_of(dataToLoad["effectAnnounce"]) ?? effectAnnounce;
        temp_pod.soundVolume = clamp_of(dataToLoad["soundVolume"], 0, MAX_VOLUME) ?? temp_pod.soundVolume; //Admin sound to play when the pod leaves
        picking_dropoff_turf = FALSE;
        launcherActivated = FALSE;
        updateCursor();
        await refreshView();
    }

    //Set the dropoff location and indicator to either a specific turf or somewhere in an area
    // tg: code/modules/cargo/centcom_podlauncher.dm:711
    public virtual async DmTask setDropoff(object target = null)
    {
        turf target_turf;
        if (target is turf)
            target_turf = (turf)target;
        else if (target is area)
            target_turf = pick(get_area_turfs(target)) as turf;
        else
            throw Dm.CRASH("Improper type passed to setDropoff! Should be /turf or /area", "code/modules/cargo/centcom_podlauncher.dm", 717);
        temp_pod.reverse_dropoff_coords = Dm.list(target_turf.x, target_turf.y, target_turf.z);
        await indicator.forceMove(target_turf);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/cargo/centcom_podlauncher.dm:24  var/static/list/ignored_atoms
    internal DmList datum_centcom_podlauncher__ignored_atoms;
}
