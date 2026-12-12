// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/admin.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: message_admins and relay_msg_admins (logging and chat: to_chat to GLOB.admins, which the Master, the timers and the
// boot code reach), the [DmPath] of /datum/admins (the type the /client var block names, client_defines.dm:43), the ghost drag (cmd_ghost_drag) and the spawn verbs
// (Spawn with its search window, PodSpawn, Spawn Cargo); the admin panels and the other tools of admin.dm come in the campaign's slices.

public static partial class GlobalProcs
{
    /// <summary>
    /// <see cref="Dm.Deferred"/> for an admin's click: the world log line as always, and the admin (the proc's <c>usr</c>, when it is one) is told
    /// that the tool is not available, by the name in front of the first colon of <paramref name="what"/>, so a click never ends in silence.
    /// </summary>
    public static void admin_deferred(string where, string what)
    {
        Dm.Deferred(where, what);
        if (usr?.client?.holder == null)
            return;
        int colon = what.IndexOf(':', StringComparison.Ordinal);
        to_chat(usr, span_warning(Dm.text("[] is not available yet.", colon > 0 ? what[..colon] : what)), confidential: TRUE);
    }

    ////////////////////////////////
    // tg: code/modules/admin/admin.dm:2
    public static void message_admins(object msg = null)
    {
        msg = Dm.text("<span class=\"admin\"><span class=\"prefix\">ADMIN LOG:</span> <span class=\"message\">[]</span></span>", msg);
        to_chat(GLOB.admins,
            type: MESSAGE_TYPE_ADMINLOG,
            html: msg,
            confidential: TRUE);
    }

    // tg: code/modules/admin/admin.dm:9
    public static void relay_msg_admins(object msg = null)
    {
        msg = Dm.text("<span class=\"admin\"><span class=\"prefix\">RELAY:</span> <span class=\"message\">[]</span></span>", msg);
        to_chat(GLOB.admins,
            type: MESSAGE_TYPE_ADMINLOG,
            html: msg,
            confidential: TRUE);
    }
}

// tg: code/modules/admin/admin.dm:18 (the earliest .dme file that declares /datum/admins, rules 2.3)
[DmPath("/datum/admins")]
public partial class datum_admins : datum
{
    // tg: code/modules/admin/admin.dm:18
    public virtual void Game(mob user = null)
    {
        user ??= usr;
        if (!Dm.truthy(check_rights(0)))
            return;

        string dat = "";
        dat += Dm.text("<a href='byond://?_src_=holder;[];gamemode_panel=1'>Dynamic Panel</a><BR>", HrefToken());
        dat += "<hr/>";

        dat += Dm.text("<a href='byond://?_src_=holder;[];spawn_panel=1'>Spawn Panel</a><br>", HrefToken());

        if (marked_datum is atom)
            dat += Dm.text("<a href='byond://?_src_=holder;[];dupe_marked_datum=1'>Duplicate Marked Datum</a><br>", HrefToken());

        var browser = Dm.@new<datum_browser>(user, "admin2", "Game Panel", 240, 280);
        browser.set_content(dat);
        browser.open();
    }

    //returns TRUE to let the dragdrop code know we are trapping this event
    //returns FALSE if we don't plan to trap the event
    // tg: code/modules/admin/admin.dm:131
    public virtual async DmTask<object> cmd_ghost_drag(mob_dead_observer frommob = null, mob tomob = null)
    {
        //this is the exact two check rights checks required to edit a ckey with vv.
        if (!Dm.truthy(check_rights(R_VAREDIT, 0)) || !Dm.truthy(check_rights(R_SPAWN | R_DEBUG, 0)))
            return FALSE;

        if (!Dm.truthy(frommob.ckey))
            return FALSE;

        string question = "";
        if (Dm.truthy(tomob.ckey))
            question = Dm.text("This mob already has a user ([]) in control of it! ", tomob.key);
        question += Dm.text("Are you sure you want to place []([]) in control of []?", frommob.name, frommob.key, tomob.name);

        object ask = await tgui_alert(usr, question, "Place ghost in control of mob?", Dm.list("Yes", "No"));
        if (!Dm.eq(ask, "Yes"))
            return TRUE;

        if (QDELETED(frommob) || QDELETED(tomob)) //make sure the mobs don't go away while we waited for a response
            return TRUE;

        // Disassociates observer mind from the body mind
        if (Dm.truthy(tomob.client))
            tomob.ghostize(FALSE);
        else
        {
            foreach (mob_dead_observer ghost in Dm.each<mob_dead_observer>(GLOB.dead_mob_list))
            {
                if (tomob.mind == ghost.mind)
                    ghost.mind = null;
            }
        }

        message_admins(span_adminnotice(Dm.text("[] has put [] in control of [].", key_name_admin(usr), frommob.key, tomob.name)));
        log_admin(Dm.text("[] stuffed [] into [].", key_name(usr), frommob.key, tomob.name));
        // BLACKBOX_LOG_ADMIN_VERB("Ghost Drag Control"): the blackbox (not translated)

        tomob.PossessByPlayer(frommob.key);
        tomob.client?.init_verbs();
        qdel(frommob);

        return TRUE;
    }
}

// tg: code/modules/admin/admin_verbs.dm:160  ADMIN_VERB(game_panel, R_ADMIN, "Game Panel", "Look at the state of the game.", ADMIN_CATEGORY_GAME)
public partial class datum_admin_verb_game_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.Game(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("Game Panel"): the blackbox (not translated)
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/admin.dm:38  ADMIN_VERB(spawn_atom, R_SPAWN, "Spawn", "Spawn an atom.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_spawn_atom : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_spawn_atom), "/datum/admin_verb/spawn_atom/proc/__avd_do_verb", "object", VERB_ARG_TYPE_TYPEPATH, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // a typepath argument arrives as the typed text, or as "" from the Admin Verb Panel's prompt (verb_metadata.dm:47)
        object @object = structured_args["object"];
        DmList atom_types = subtypesof(typeof(atom)); // tg caches it in a static

        object chosen_path = null;
        DmList preparsed = null;
        if (Dm.truthy(@object))
        {
            preparsed = splittext(Dm.str(@object), ":");
            DmList matches = filter_fancy_list(atom_types, preparsed[1]) as DmList;
            if (length(matches) == 1)
                chosen_path = matches[1];
        }

        if (!Dm.truthy(chosen_path))
        {
            datum_spawn_menu menu = user.holder.spawn_menu;
            if (menu == null)
            {
                menu = Dm.@new<datum_spawn_menu>();
                user.holder.spawn_menu = menu;
            }
            menu.init_value = @object;
            await menu.ui_interact(user.mob);
            // BLACKBOX_LOG_ADMIN_VERB("Spawn Atom"): the blackbox (not translated)
            return;
        }

        float amount = 1;
        if (length(preparsed) > 1)
            amount = clamp(Dm.num(text2num(preparsed[2])), 1, ADMIN_SPAWN_CAP);

        turf target_turf = get_turf(user.mob);
        if (ispath(chosen_path, typeof(turf)))
            await target_turf.ChangeTurf(chosen_path);
        else
        {
            for (float i = 1; i <= amount; i++)
            {
                atom spawned = await Dm.new_async((Type)chosen_path, target_turf) as atom;
                if (spawned != null)
                    Dm.combine(ref spawned.flags_1, ADMIN_SPAWNED_1);
            }
        }

        log_admin(Dm.text("[] spawned [] x [] at []", key_name(user.mob), amount, chosen_path, AREACOORD(user.mob)));
    }
}

// tg: code/modules/admin/admin.dm:78  ADMIN_VERB(spawn_atom_pod, R_SPAWN, "PodSpawn", "Spawn an atom via supply drop.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_spawn_atom_pod : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_spawn_atom_pod), "/datum/admin_verb/spawn_atom_pod/proc/__avd_do_verb", "object", VERB_ARG_TYPE_TYPEPATH, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object chosen = await pick_closest_path(structured_args["object"]);
        if (!Dm.truthy(chosen))
            return;
        turf target_turf = get_turf(user.mob);

        if (ispath(chosen, typeof(turf)))
            await target_turf.ChangeTurf(chosen);
        else
        {
            var pod = await podspawn(Dm.list(
                Dm.kv("target", target_turf),
                Dm.kv("path", typeof(obj_structure_closet_supplypod_centcompod)))) as obj_structure_closet_supplypod;
            //we need to set the admin spawn flag for the spawned items so we do it outside of the podspawn proc
            atom A = await Dm.new_async((Type)chosen, pod) as atom;
            if (A != null)
                Dm.combine(ref A.flags_1, ADMIN_SPAWNED_1);
        }

        log_admin(Dm.text("[] pod-spawned [] at []", key_name(user), chosen, AREACOORD(user.mob)));
    }
}

// tg: code/modules/admin/admin.dm:99  ADMIN_VERB(spawn_cargo, R_SPAWN, "Spawn Cargo", "Spawn a cargo crate.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_spawn_cargo : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_spawn_cargo), "/datum/admin_verb/spawn_cargo/proc/__avd_do_verb", "object", VERB_ARG_TYPE_TYPEPATH, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object chosen = await pick_closest_path(structured_args["object"], make_types_fancy(subtypesof(typeof(datum_supply_pack))) as DmList);
        if (!Dm.truthy(chosen))
            return;
        var S = Dm.@new((Type)chosen) as datum_supply_pack;
        Dm.combine(ref S.order_flags, ORDER_ADMIN_SPAWNED);
        await S.generate(get_turf(user.mob));

        log_admin(Dm.text("[] spawned cargo pack [] at []", key_name(user), chosen, AREACOORD(user.mob)));
    }
}

public partial class client : datum
{
    /// Sends a message to adminchat when anyone with a holder logs in or logs out.
    /// Is dependent on admin preferences and configuration settings, which means that this proc can fire without sending a message.
    // tg: code/modules/admin/admin.dm:172
    public virtual void adminGreet(float? logout = null)
    {
        logout ??= FALSE;
        if (!Dm.truthy(SSticker.HasRoundStarted()))
            return;

        if (Dm.truthy(logout) && Dm.truthy(config.Get(typeof(datum_config_entry_flag_announce_admin_logout))))
        {
            message_admins(Dm.text("Admin logout: []", key_name(this)));
            return;
        }

        if (!Dm.truthy(logout) && Dm.truthy(config.Get(typeof(datum_config_entry_flag_announce_admin_login))) && ((int)Dm.num(prefs?.toggles) & ANNOUNCE_LOGIN) != 0)
        {
            message_admins(Dm.text("Admin login: []", key_name(this)));
            return;
        }
    }
}
