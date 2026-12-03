// Translated from tgstation (snapshot 1d99bd7f): code/modules/vehicles/mecha/mecha_mob_interaction.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:1
public partial class obj_vehicle_sealed_mecha : obj_vehicle_sealed
{
    // tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:1
    public override async DmTask<object> mob_try_enter(mob M = null)
    {
        if (!ishuman(M)) // no silicons or drones in mechas.
            return null;
        if (HAS_TRAIT(M, TRAIT_PRIMITIVE)) //no lavalizards either.
        {
            to_chat(M, span_warning(I18n.T("The knowledge to use this device eludes you!")));
            return null;
        }
        log_message(Dm.text("[] tried to move into [].", M, this), LOG_MECHA);
        if (Dm.truthy(dna_lock) && Dm.truthy(M.has_dna()))
        {
            mob_living_carbon entering_carbon = M as mob_living_carbon;
            if (!Dm.eq(entering_carbon.dna.unique_enzymes, dna_lock))
            {
                to_chat(M, span_warning(I18n.T("Access denied. [] is secured with a DNA lock.", name)));
                log_message("Permission denied (DNA LOCK).", LOG_MECHA);
                return null;
            }
        }
        if (Dm.truthy(Dm.bitand(mecha_flags, ID_LOCK_ON)) && !Dm.truthy(await allowed__proc(M)))
        {
            to_chat(M, span_warning(I18n.T("Access denied. Insufficient operation keycodes.")));
            log_message("Permission denied (No keycode).", LOG_MECHA);
            return null;
        }
        object dot = await base.mob_try_enter(M);
        if (Dm.truthy(dot))
            await moved_inside(M as mob_living);
        return dot;
    }

    // tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:22
    public override object enter_checks(mob M = null)
    {
        if (Dm.truthy(M.incapacitated))
            return FALSE;
        if (Dm.num(atom_integrity) <= 0)
        {
            to_chat(M, span_warning(I18n.T("You cannot get in the [], it has been destroyed!", this)));
            return FALSE;
        }
        if (Dm.truthy(M.buckled))
        {
            to_chat(M, span_warning(I18n.T("You can't enter the exosuit while buckled.")));
            log_message("Permission denied (Buckled).", LOG_MECHA);
            return FALSE;
        }
        if (Dm.truthy(M.has_buckled_mobs()))
        {
            to_chat(M, span_warning(I18n.T("You can't enter the exosuit with other creatures attached to you!")));
            log_message("Permission denied (Attached mobs).", LOG_MECHA);
            return FALSE;
        }

        foreach (obj_item thing in Dm.each<obj_item>(M.held_items))
        {
            if (!Dm.truthy(Dm.bitand(thing.item_flags, Dm.bitor(ABSTRACT, HAND_ITEM))))
            {
                to_chat(M, span_warning(I18n.T("You can't enter the exosuit while your hands are occupied!")));
                return FALSE;
            }
        }

        return base.enter_checks(M);
    }

    ///proc called when a new non-mmi mob enters this mech
    // tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:45
    public virtual async DmTask<object> moved_inside(mob_living newoccupant = null)
    {
        if (newoccupant?.client == null)
            return FALSE;
        if (ishuman(newoccupant) && !Dm.truthy(await Adjacent(newoccupant)))
            return FALSE;
        Dm.mask(ref mecha_flags, Dm.bitnot(PANEL_OPEN)); //Close panel if open
        await newoccupant.forceMove(this);
        newoccupant.update_mouse_pointer();
        add_fingerprint(newoccupant);
        log_message(Dm.text("[] moved in as pilot.", newoccupant), LOG_MECHA);
        await setDir(SOUTH);
        playsound(this, Dm.resource("sound/machines/windowdoor.ogg"), 50, TRUE);
        set_mouse_pointer();
        if (!Dm.truthy(internal_damage))
            Dm.output_to(newoccupant, sound(Dm.resource("sound/vehicles/mecha/nominal.ogg"), volume: 50)); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
        return TRUE;
    }

    ///proc called when a new mmi mob tries to enter this mech
    // tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:63
    public virtual async DmTask<object> mmi_move_inside(obj_item_brain_processor brain_obj = null, mob user = null)
    {
        if (!Dm.truthy(Dm.bitand(mecha_flags, MMI_COMPATIBLE)))
        {
            to_chat(user, span_warning(I18n.T("This mecha is not compatible with MMIs!")));
            return FALSE;
        }
        if (!Dm.truthy(brain_obj.brain_check(user)))
            return FALSE;
        mob_living_brain brain_mob = brain_obj.brainmob;
        if (Dm.num(LAZYLEN(occupants)) >= max_occupants)
        {
            to_chat(user, span_warning(I18n.T("It's full!")));
            return FALSE;
        }
        if (Dm.truthy(dna_lock) && (brain_mob.stored_dna == null || !Dm.eq(dna_lock, brain_mob.stored_dna.unique_enzymes)))
        {
            to_chat(user, span_warning(I18n.T("Access denied. [] is secured with a DNA lock.", name)));
            return FALSE;
        }

        visible_message(span_notice(I18n.T("[] starts to insert an MMI into [].", user, name)));

        if (!Dm.truthy(await do_after(user, 4 * SECONDS, target: this)))
        {
            to_chat(user, span_notice(I18n.T("You stop inserting the MMI.")));
            return FALSE;
        }
        if (Dm.num(LAZYLEN(occupants)) < max_occupants)
            return await mmi_moved_inside(brain_obj, user);
        to_chat(user, span_warning(I18n.T("Maximum occupants exceeded!")));
        return FALSE;
    }

    ///proc called when a new mmi mob enters this mech
    // tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:88
    public virtual async DmTask<object> mmi_moved_inside(obj_item_brain_processor brain_obj = null, mob user = null)
    {
        if (!(Dm.truthy(await Adjacent(brain_obj)) && Dm.truthy(await Adjacent(user))))
            return FALSE;
        if (!Dm.truthy(brain_obj.brain_check(user)))
            return FALSE;

        mob_living_brain brain_mob = brain_obj.brainmob;
        if (!Dm.truthy(await user.transferItemToLoc(brain_obj, this)))
        {
            to_chat(user, span_warning(I18n.T("[] is stuck to your hand, you cannot put it in []!", brain_obj, this)));
            return FALSE;
        }

        await add_occupant(brain_mob);//Note this forcemoves the brain into the mech to allow relaymove
        Dm.mask(ref mecha_flags, Dm.bitnot(PANEL_OPEN)); //Close panel if open
        Dm.combine(ref mecha_flags, SILICON_PILOT);
        await brain_mob.reset_perspective(this);
        brain_mob.remote_control = this;
        brain_mob.update_mouse_pointer();
        RegisterSignal(brain_mob, COMSIG_MOB_RETRIEVE_ACCESS, nameof(retrieve_access));
        await setDir(SOUTH);
        log_message(Dm.text("[] moved in as pilot.", brain_obj), LOG_MECHA);
        if (!Dm.truthy(internal_damage))
            Dm.output_to(brain_obj, sound(Dm.resource("sound/vehicles/mecha/nominal.ogg"), volume: 50)); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
        user.log_message(Dm.text("has put the MMI/posibrain of [] into []", key_name(brain_mob), this), LOG_GAME);
        brain_mob.log_message(Dm.text("was put into [] by []", this, key_name(user)), LOG_GAME, log_globally: FALSE);
        // DEVIATION(DV862): tg's proc falls off its end and returns null, so a seated MMI still reads "initialization of MMI
        // failed!" and the Odysseus never gives it the medical HUD; a seated MMI returns TRUE
        return TRUE;
    }

    // tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:114
    public override async DmTask<object> mob_exit(mob M = null, object silent = null, object randomstep = null, object forced = null)
    {
        silent ??= FALSE;
        randomstep ??= FALSE;
        forced ??= FALSE;
        // FIXME: this code is really bad (shocker). Needs a refactor
        atom_movable mob_container;
        turf newloc = get_turf(this) as turf;
        if (ishuman(M))
            mob_container = M;
        else if (isbrain(M))
        {
            mob_living_brain brain = M as mob_living_brain;
            UnregisterSignal(brain, COMSIG_MOB_RETRIEVE_ACCESS);
            mob_container = brain.container;
        }
        else if (isAI(M))
        {
            mob_living_silicon_ai AI = M as mob_living_silicon_ai;
            mob_container = AI;
            //stop listening to this signal, as the static update is now handled by the eyeobj's setLoc
            AI.eyeobj?.UnregisterSignal(this, COMSIG_MOVABLE_MOVED);
            if (AI.eyeobj != null)
                await AI.eyeobj.forceMove(newloc); //kick the eye out as well
            AI.controlled_equipment = null;
            AI.remote_control = null;
            if (Dm.truthy(forced))
            {
                if (AI.linked_core == null) //if the victim AI has no core
                {
                    if (!Dm.truthy(AI.can_shunt) || !Dm.truthy(length(AI.hacked_apcs)))
                    {
                        AI.investigate_log(I18n.T("has been gibbed by being forced out of their mech."), INVESTIGATE_DEATHS);
                        // If an AI with no core (and no shunting abilities) gets forced out of their mech
                        // (in a way that isn't handled by the normal handling of their mech being destroyed)
                        // we gib 'em here, too.
                        await AI.gib(DROP_ALL_REMAINS);
                        AI = null;
                        Dm.mask(ref mecha_flags, Dm.bitnot(SILICON_PILOT));
                        return await base.mob_exit(M, silent, randomstep, forced);
                    }
                    else
                    {
                        obj_machinery_power_apc emergency_shunt_apc = pick(AI.hacked_apcs) as obj_machinery_power_apc;
                        emergency_shunt_apc.malfoccupy(AI); //get shunted into a random APC (you don't get to choose which)
                        AI = null;
                        Dm.mask(ref mecha_flags, Dm.bitnot(SILICON_PILOT));
                        return await base.mob_exit(M, silent, randomstep, forced);
                    }
                }
            }
            if (!Dm.truthy(forced) && !Dm.truthy(silent))
                to_chat(AI, span_notice(I18n.T("Returning to core...")));
            Dm.mask(ref mecha_flags, Dm.bitnot(SILICON_PILOT));
            await AI.resolve_core_link();
            if (Dm.truthy(forced))
            {
                to_chat(AI, span_danger(I18n.T("ZZUZULU.ERR--ERRR-NEUROLOG-- PERCEP--- DIST-B**@")));
                for (int count = 1; count <= 5; count++)
                    _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(do_sparks), rand(10, 20), FALSE, AI), count * SECONDS, file: "code/modules/vehicles/mecha/mecha_mob_interaction.dm", line: 156);
                _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(empulse), get_turf(AI), /*heavy_range = */10, /*light_range = */20, AI), 10 * SECONDS, file: "code/modules/vehicles/mecha/mecha_mob_interaction.dm", line: 157);
            }
            return await base.mob_exit(M, silent, randomstep, forced);
        }
        else if (isliving(M))
            mob_container = M;
        else
            return await base.mob_exit(M, silent, randomstep, forced);
        mob_living ejector = M as mob_living;
        await mob_container.forceMove(newloc);//ejecting mob container
        log_message(Dm.text("[] moved out.", mob_container), LOG_MECHA);
        SStgui.close_user_uis(M, this);
        if (istype(mob_container, typeof(obj_item_brain_processor)))
        {
            obj_item_brain_processor mmi = mob_container as obj_item_brain_processor;
            if (mmi.brainmob != null)
            {
                await ejector.forceMove(mmi);
                await ejector.reset_perspective();
                await remove_occupant(ejector);
            }
            mmi.update_appearance();
        }
        await setDir(SOUTH);
        SEND_SIGNAL(COMSIG_MECHA_MOB_EXIT, Dm.list(this));
        return await base.mob_exit(M, silent, randomstep, forced);
    }

    // tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:178
    public override async DmTask<object> add_occupant(mob driver = null, object control_flags = null, object forced = null)
    {
        RegisterSignal(driver, COMSIG_MOB_CLICKON, nameof(on_mouseclick), TRUE);
        RegisterSignal(driver, COMSIG_MOB_SAY, nameof(display_speech_bubble), TRUE);
        RegisterSignal(driver, COMSIG_MOVABLE_KEYBIND_FACE_DIR, nameof(on_turn), TRUE);
        RegisterSignal(driver, COMSIG_MOB_ALTCLICKON, nameof(on_click_alt));
        object dot = await base.add_occupant(driver, control_flags, forced);
        update_appearance();
        // tg: code/modules/vehicles/mecha/_mecha.dm:364
        if (Dm.truthy(dot))
            await generate_equipment_actions(driver);
        refresh_arm_views();
        return dot;
    }

    // tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:186
    public override async DmTask<object> remove_occupant(mob driver = null)
    {
        remove_all_equipment_actions(driver); // tg: code/modules/vehicles/mecha/_mecha.dm:369
        UnregisterSignal(driver, Dm.list(
            COMSIG_MOB_CLICKON,
            COMSIG_MOB_SAY,
            COMSIG_MOVABLE_KEYBIND_FACE_DIR,
            COMSIG_MOB_ALTCLICKON));
        driver.clear_alert(ALERT_CHARGE);
        driver.clear_alert(ALERT_MECH_DAMAGE);
        if (driver.client != null)
        {
            driver.update_mouse_pointer();
            driver.client.view_size?.resetToDefault();
        }
        object dot = await base.remove_occupant(driver);
        refresh_arm_views();
        update_appearance();
        return dot;
    }

    // tg: code/modules/vehicles/mecha/mecha_mob_interaction.dm:201
    public override async DmTask<object> container_resist_act(mob_living user = null, params object[] __extra)
    {
        if (isAI(user))
        {
            mob_living_silicon_ai AI = user as mob_living_silicon_ai;
            if (AI.linked_core == null)
            {
                to_chat(AI, span_userdanger(I18n.T("Inactive core destroyed. Unable to return.")));
                if (!Dm.truthy(AI.can_shunt) || !Dm.truthy(length(AI.hacked_apcs)))
                {
                    to_chat(AI, span_warning(Dm.truthy(AI.can_shunt) ? I18n.T("No hacked APCs available.") : I18n.T("No shunting capabilities.")));
                    return null;
                }
                object confirm = await tgui_alert(AI, I18n.T("Shunt to a random APC? You won't have anywhere else to go!"), I18n.T("Confirm Emergency Shunt"), Dm.list("Yes", "No"));
                if (Dm.eq(confirm, "Yes"))
                {
                    // Mechs with open cockpits can have the pilot shot by projectiles, or EMPs may destroy the AI inside
                    // Alternatively, destroying the mech will shunt the AI if they can shunt, or a deadeye wizard can hit
                    // them with a teleportation bolt
                    if (AI.stat == DEAD || AI.loc != this)
                        return null;
                    await mob_exit(AI, forced: TRUE);
                }
                return null;
            }
        }
        to_chat(user, span_notice(I18n.T("You begin the ejection procedure. Equipment is disabled during this process. Hold still to finish ejecting.")));
        is_currently_ejecting = TRUE;
        if (Dm.truthy(await do_after(user, Dm.truthy(has_gravity()) ? exit_delay : 0, this)))
        {
            to_chat(user, span_notice(I18n.T("You exit the mech.")));
            if (Dm.truthy(cabin_sealed))
                await set_cabin_seal(user, FALSE);
            await mob_exit(user, silent: TRUE);
        }
        else
            to_chat(user, span_notice(I18n.T("You stop exiting the mech. Weapons are enabled again.")));
        is_currently_ejecting = FALSE;
        return null;
    }
}
