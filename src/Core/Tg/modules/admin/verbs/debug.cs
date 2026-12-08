// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/debug.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Every verb of the file but the ones that only exist in BYOND's tooling: Edit/Debug Planes (BYOND's plane masters), the three line
// profiling verbs and the two Tracy verbs (BYOND's profiler), Run Empty Query (the database seam has no query queue to stress),
// Toggle Medal Disable (no medal hub), Re-establish Connection To TTS (no TTS server), Allow Browser Inspect (BYOND's browser), Export
// Save as Dev Preferences (BYOND's savefiles), Colorblind Testing (a screen filter of the client, not drawn yet), Toggle Pathfind Testing
// (it draws on the client's images) and Unload CTF (capture the flag is not ported, so nothing was ever loaded). Each of these is a verb
// that says so. DEVIATION(DV1043): Display Overlay Log (SSoverlays keeps no statistics), the instance counts (a table in a window instead of
// a JSON download), Hard-Del-All (BYOND's del() has no counterpart: qdel with force), Del-All of a type that would clear the world
// (refused). Debug Worn Item Sprites is offered only in a debugging build, as in tg.
// BLACKBOX_LOG_ADMIN_VERB at the end of each verb below: the blackbox (not translated).

/// <summary>The re-check a verb makes after a prompt: the admin may have been deadminned and the picked targets deleted while it was open.</summary>
public static class AdminVerbGuard
{
    /// <summary>True when <paramref name="user"/> still holds <paramref name="rights"/> and no target is deleted; otherwise tells the admin.</summary>
    public static bool still_allowed(client user, object rights, params datum[] targets)
    {
        if (!Dm.truthy(check_rights_for(user, rights)))
            return false;
        foreach (datum target in targets)
        {
            if (QDELETED(target))
            {
                to_chat(user, span_warning("The target no longer exists."));
                return false;
            }
        }
        return true;
    }
}

// tg: code/modules/admin/verbs/debug.dm:419
public partial class client
{
    /// The quick dress shop: the outfit to dress someone in, as "Naked", an outfit type or a custom outfit (null when cancelled).
    // tg: code/modules/admin/verbs/debug.dm:419
    public virtual async DmTask<object> robust_dress_shop()
    {
        DmList baseoutfits = Dm.list("Naked", "Custom", "As Job...", "As Plasmaman...");
        DmList outfits = Dm.list();
        DmList paths = Dm.sub(Dm.sub(subtypesof(typeof(datum_outfit)), typesof(typeof(datum_outfit_job))), typesof(typeof(datum_outfit_plasmaman))) as DmList;

        foreach (Type path in Dm.each<Type>(paths))
        {
            if (Attribute.IsDefined(path, typeof(DmGeneratedOnlyAttribute), inherit: false))
                continue; // a stand-in type has no translated equip procs
            outfits[Dm.str(Dm.initial(path, (datum_outfit O) => O.name))] = path; //not much to initalize here but whatever
        }

        object dresscode = await tgui_input_list(usr, "Select outfit", "Robust quick dress shop", Dm.add(baseoutfits, sort_list(outfits, "/proc/" + nameof(cmp_typepaths_asc))) as DmList);
        if (dresscode == null)
            return null;

        if (outfits[dresscode] != null)
            dresscode = outfits[dresscode];

        if (Dm.eq(dresscode, "As Job..."))
        {
            DmList job_paths = subtypesof(typeof(datum_outfit_job));
            DmList job_outfits = Dm.list();
            foreach (Type path in Dm.each<Type>(job_paths))
            {
                if (Attribute.IsDefined(path, typeof(DmGeneratedOnlyAttribute), inherit: false))
                    continue; // a stand-in type has no translated equip procs
                job_outfits[Dm.str(Dm.initial(path, (datum_outfit O) => O.name))] = path;
            }

            dresscode = await tgui_input_list(usr, "Select job equipment", "Robust quick dress shop", sort_list(job_outfits, "/proc/" + nameof(cmp_typepaths_asc)) as DmList);
            dresscode = job_outfits[dresscode];
            if (dresscode == null)
                return null;
        }

        if (Dm.eq(dresscode, "As Plasmaman..."))
        {
            DmList plasmaman_paths = typesof(typeof(datum_outfit_plasmaman));
            DmList plasmaman_outfits = Dm.list();
            foreach (Type path in Dm.each<Type>(plasmaman_paths))
            {
                if (Attribute.IsDefined(path, typeof(DmGeneratedOnlyAttribute), inherit: false))
                    continue; // a stand-in type has no translated equip procs
                plasmaman_outfits[Dm.str(Dm.initial(path, (datum_outfit O) => O.name))] = path;
            }

            dresscode = await tgui_input_list(usr, "Select plasmeme equipment", "Robust quick dress shop", sort_list(plasmaman_outfits, "/proc/" + nameof(cmp_typepaths_asc)) as DmList);
            dresscode = plasmaman_outfits[dresscode];
            if (dresscode == null)
                return null;
        }

        if (Dm.eq(dresscode, "Custom"))
        {
            DmList custom_names = Dm.list();
            foreach (datum_outfit D in Dm.each_cast<datum_outfit>(GLOB.custom_outfits))
                custom_names[D.name] = D;
            object selected_name = await tgui_input_list(usr, "Select outfit", "Robust quick dress shop", sort_list(custom_names, "/proc/" + nameof(cmp_typepaths_asc)) as DmList);
            dresscode = custom_names[selected_name];
            if (dresscode == null)
                return null;
        }

        return dresscode;
    }
}

// tg: code/modules/admin/verbs/debug.dm:470  ADMIN_VERB_ONLY_CONTEXT_MENU(cmd_admin_rejuvenate, R_ADMIN, "Rejuvenate", /mob/living)
public partial class datum_admin_verb_cmd_admin_rejuvenate : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_rejuvenate), "/datum/admin_verb/cmd_admin_rejuvenate/proc/__avd_do_verb", "M", VERB_ARG_TYPE_MOB, typeof(mob_living), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var M = structured_args["M"] as mob_living;
        if (M == null)
        {
            await tgui_alert(user, "Cannot revive a ghost");
            return;
        }
        await M.revive(ADMIN_HEAL_ALL);

        log_admin(Dm.text("[] healed / revived []", key_name(user), key_name(M)));
        string msg = span_danger(Dm.text("Admin [] healed / revived []!", key_name_admin(user), ADMIN_LOOKUPFLW(M)));
        message_admins(msg);
        admin_ticket_log(M, msg);
    }
}

// tg: code/modules/admin/verbs/debug.dm:491  ADMIN_VERB_ONLY_CONTEXT_MENU(cmd_check_contents, R_ADMIN, "Check Contents", /mob/living)
public partial class datum_admin_verb_cmd_check_contents : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_check_contents), "/datum/admin_verb/cmd_check_contents/proc/__avd_do_verb", "mob", VERB_ARG_TYPE_MOB, typeof(mob_living), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var @mob = structured_args["mob"] as mob_living;
        DmList mob_contents = @mob.get_contents() as DmList;
        foreach (object content in Dm.each(mob_contents))
            to_chat(user, Dm.text("[] [] []", content, ADMIN_VV(content), ADMIN_TAG(this, content)), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:1  ADMIN_VERB(toggle_game_debug, R_DEBUG, "Debug-Game", "Toggles game debugging.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_toggle_game_debug : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        GLOB.debugging_enabled = Dm.truthy(GLOB.debugging_enabled) ? FALSE : TRUE;
        string message = Dm.text("toggled debugging []", Dm.truthy(GLOB.debugging_enabled) ? "ON" : "OFF");
        message_admins(Dm.text("[] [].", key_name_admin(user), message));
        log_admin(Dm.text("[] [].", key_name(user), message));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:9  ADMIN_VERB(air_status, R_DEBUG, "Air Status In Location", "Gets the air status for your current turf.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_air_status : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var user_turf = get_turf(user.mob) as turf;
        if (user_turf == null)
            return;
        atmos_scan(user.mob, user_turf, silent: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:16  ADMIN_VERB(cmd_admin_robotize, R_FUN, "Make Cyborg", ADMIN_VERB_NO_DESCRIPTION, ADMIN_CATEGORY_HIDDEN)
public partial class datum_admin_verb_cmd_admin_robotize : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_robotize), "/datum/admin_verb/cmd_admin_robotize/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target = structured_args["target"] as mob;
        if (target == null)
            return;
        if (!Dm.truthy(SSticker.HasRoundStarted()))
        {
            await tgui_alert(user, "Wait until the game starts");
            return;
        }
        if (Dm.truthy(issilicon(target)))
        {
            await tgui_alert(user, "They are already a cyborg.");
            return;
        }
        log_admin(Dm.text("[] has robotized [].", key_name(user), target.key));
        Waiting.Detach(target.Robotize()); // INVOKE_ASYNC(target, TYPE_PROC_REF(/mob, Robotize))
    }
}

// tg: code/modules/admin/verbs/debug.dm:30
public partial class client
{
    /// The roots of the atom tree whose deletion would clear the world or its people.
    // DEVIATION(DV1043): tg deletes any type it is given, /atom and /turf included.
    private static readonly System.Collections.Immutable.ImmutableArray<Type> del_all_refused_roots = System.Collections.Immutable.ImmutableArray.Create(
        typeof(atom), typeof(atom_movable), typeof(area), typeof(turf), typeof(obj), typeof(mob), typeof(mob_living), typeof(turf_open),
        typeof(turf_closed), typeof(obj_machinery), typeof(obj_structure), typeof(obj_item), typeof(obj_effect), typeof(mob_dead));

    /// Whether the type is one of those roots (or no atom type at all), so deleting every instance of it is refused.
    public static bool del_all_refused(Type type) => type == null || !typeof(atom).IsAssignableFrom(type) || del_all_refused_roots.Contains(type);

    // tg: code/modules/admin/verbs/debug.dm:30
    public virtual async DmTask<object> poll_type_to_del(object search_string = null)
    {
        DmList types = get_fancy_list_of_atom_types() as DmList;
        if (search_string != null && !Dm.eq(search_string, ""))
            types = filter_fancy_list(types, search_string) as DmList;

        // a stand-in type (generated only) has no instances to delete
        DmList offered = Dm.list();
        foreach (object type_key in Dm.each(types))
        {
            if (types[type_key] is Type listed && !Attribute.IsDefined(listed, typeof(DmGeneratedOnlyAttribute), inherit: false))
                offered[type_key] = listed;
        }
        types = offered;

        if (!Dm.truthy(length(types)))
            return null;

        object key = await tgui_input_list(usr, "Choose an object to delete.", "Delete:", sort_list(types) as DmList); // input(...) as null|anything in (DV217)
        if (!Dm.truthy(key))
            return null;
        object chosen = types[key];
        if (chosen is Type type && !del_all_refused(type))
            return type;
        to_chat(this, span_warning(Dm.text("Deleting every [] would clear the world, it is refused: pick one of its subtypes.", key)), confidential: TRUE);
        return null;
    }

    // the loop of the three Del-All verbs: every atom of the type, deleted by delete; how many there were
    internal float del_all_of_type(Type type_to_del, Action<atom> delete)
    {
        float counter = 0;
        foreach (atom O in Dm.each<atom>(world))
        {
            if (istype(O, type_to_del))
            {
                counter++;
                delete(O);
            }
            CHECK_TICK();
        }
        return counter;
    }
}

// tg: code/modules/admin/verbs/debug.dm:41  ADMIN_VERB(cmd_del_all, R_DEBUG|R_SPAWN, "Del-All", "Delete all datums with the specified type.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_cmd_del_all : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_del_all), "/datum/admin_verb/cmd_del_all/proc/__avd_do_verb", "object", VERB_ARG_TYPE_TYPEPATH, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var type_to_del = await user.poll_type_to_del(structured_args["object"]) as Type;
        if (type_to_del == null || !AdminVerbGuard.still_allowed(user, R_DEBUG | R_SPAWN))
            return;

        float counter = user.del_all_of_type(type_to_del, O => qdel(O));
        log_admin(Dm.text("[] has deleted all ([]) instances of [].", key_name(user), counter, type_to_del));
        message_admins(Dm.text("[] has deleted all ([]) instances of [].", key_name_admin(user), counter, type_to_del));
    }
}

// tg: code/modules/admin/verbs/debug.dm:58  ADMIN_VERB(cmd_del_all_force, R_DEBUG|R_SPAWN, "Force-Del-All", "Forcibly delete all datums with the specified type.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_cmd_del_all_force : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_del_all_force), "/datum/admin_verb/cmd_del_all_force/proc/__avd_do_verb", "object", VERB_ARG_TYPE_TYPEPATH, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var type_to_del = await user.poll_type_to_del(structured_args["object"]) as Type;
        if (type_to_del == null || !AdminVerbGuard.still_allowed(user, R_DEBUG | R_SPAWN))
            return;

        float counter = user.del_all_of_type(type_to_del, O => qdel(O, force: TRUE));
        log_admin(Dm.text("[] has force-deleted all ([]) instances of [].", key_name(user), counter, type_to_del));
        message_admins(Dm.text("[] has force-deleted all ([]) instances of [].", key_name_admin(user), counter, type_to_del));
    }
}

// tg: code/modules/admin/verbs/debug.dm:75  ADMIN_VERB(cmd_del_all_hard, R_DEBUG|R_SPAWN, "Hard-Del-All", "Hard delete all datums with the specified type.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_cmd_del_all_hard : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_del_all_hard), "/datum/admin_verb/cmd_del_all_hard/proc/__avd_do_verb", "object", VERB_ARG_TYPE_TYPEPATH, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var type_to_del = await user.poll_type_to_del(structured_args["object"]) as Type;
        if (type_to_del == null)
            return;

        object choice = await tgui_alert(user, "ARE YOU SURE that you want to hard delete this type? It will cause MASSIVE lag.", "Hoooo lad what happen?", Dm.list("Yes", "No"));
        if (!Dm.eq(choice, "Yes"))
            return;

        choice = await tgui_alert(user, "Do you want to pre qdelete the atom? This will speed things up significantly, but may break depending on your level of fuckup.", "How do you even get it that bad", Dm.list("Yes", "No"));
        bool should_pre_qdel = !Dm.eq(choice, "No");

        // the third question (yield to the game or not) only chooses between two identical loops in tg
        await tgui_alert(user, "Ok one last thing, do you want to yield to the game? or do it all at once. These are hard deletes remember.", "Jesus christ man", Dm.list("Yield", "Ignore the server"));

        if (!AdminVerbGuard.still_allowed(user, R_DEBUG | R_SPAWN))
            return;

        // BYOND's del() has no counterpart (object-model.md section 7): the hard delete is qdel with force
        float counter = user.del_all_of_type(type_to_del, O =>
        {
            if (should_pre_qdel)
                qdel(O);
            qdel(O, force: TRUE);
        });
        log_admin(Dm.text("[] has hard deleted all ([]) instances of [].", key_name(user), counter, type_to_del));
        message_admins(Dm.text("[] has hard deleted all ([]) instances of [].", key_name_admin(user), counter, type_to_del));
    }
}

// tg: code/modules/admin/verbs/debug.dm:117  ADMIN_VERB(cmd_debug_make_powernets, R_DEBUG|R_SERVER, "Make Powernets", "Regenerates all powernets for all cables.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_cmd_debug_make_powernets : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        SSmachines.makepowernets();
        log_admin(Dm.text("[] has remade the powernet. makepowernets() called.", key_name(user)));
        message_admins(Dm.text("[] has remade the powernets. makepowernets() called.", key_name_admin(user)));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:124  ADMIN_VERB(cmd_admin_grantfullaccess, R_DEBUG, "Grant Full Access", "Grant full access to a mob.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_cmd_admin_grantfullaccess : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_grantfullaccess), "/datum/admin_verb/cmd_admin_grantfullaccess/proc/__avd_do_verb", "M", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var M = structured_args["M"] as mob;
        if (M == null)
            return;
        if (!Dm.truthy(SSticker.HasRoundStarted()))
        {
            await tgui_alert(user, "Wait until the game starts");
            return;
        }
        if (!AdminVerbGuard.still_allowed(user, R_DEBUG, M))
            return;
        if (M is mob_living_carbon_human H)
        {
            var worn = H.wear_id as obj_item;
            obj_item_card_id id = null;

            if (worn != null)
                id = worn.GetID() as obj_item_card_id;
            if (id != null)
            {
                if (id == worn)
                    worn = null;
                qdel(id);
            }

            id = await Dm.new_async<obj_item_card_id_advanced_debug>();

            id.registered_name = H.real_name;
            id.update_label();
            await id.update_icon();

            if (worn != null)
            {
                if (worn is obj_item_modular_computer worn_computer)
                    await worn_computer.insert_id(id, H);
                else if (worn is obj_item_storage_wallet W)
                {
                    W.front_id = id;
                    await id.forceMove(W);
                    await W.update_icon();
                }
            }
            else
                await H.equip_to_slot(id, ITEM_SLOT_ID);
        }
        else
            await tgui_alert(user, "Invalid mob");
        log_admin(Dm.text("[] has granted [] full access.", key_name(user), M.key));
        message_admins(span_adminnotice(Dm.text("[] has granted [] full access.", key_name_admin(user), M.key)));
    }
}

// tg: code/modules/admin/verbs/debug.dm:166  ADMIN_VERB(cmd_assume_direct_control, R_ADMIN, "Assume Direct Control", "Assume direct control of a mob.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_cmd_assume_direct_control : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_assume_direct_control), "/datum/admin_verb/cmd_assume_direct_control/proc/__avd_do_verb", "M", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var M = structured_args["M"] as mob;
        if (M == null)
            return;
        if (Dm.truthy(M.ckey))
        {
            if (!Dm.eq(await tgui_alert(user, Dm.text("This mob is being controlled by []. Are you sure you wish to assume control of it? [] will be made a ghost.", M.key, M.key), null, Dm.list("Yes", "No")), "Yes"))
                return;
        }
        if (!AdminVerbGuard.still_allowed(user, R_ADMIN, M))
            return;
        message_admins(span_adminnotice(Dm.text("[] assumed direct control of [].", key_name_admin(user), M)));
        log_admin(Dm.text("[] assumed direct control of [].", key_name(user), M));
        mob adminmob = user.mob;
        if (Dm.truthy(M.ckey))
            M.ghostize(FALSE);

        M.PossessByPlayer(user.key);

        user.init_verbs();
        if (adminmob is mob_dead_observer)
            qdel(adminmob);
    }
}

// tg: code/modules/admin/verbs/debug.dm:187  ADMIN_VERB(cmd_give_direct_control, R_ADMIN, "Give Direct Control", "Give direct control of a mob to another player.", ADMIN_CATEGORY_GAME)
public partial class datum_admin_verb_cmd_give_direct_control : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_give_direct_control), "/datum/admin_verb/cmd_give_direct_control/proc/__avd_do_verb", "M", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var M = structured_args["M"] as mob;
        if (M == null)
            return;
        if (Dm.truthy(M.ckey))
        {
            if (!Dm.eq(await tgui_alert(user, Dm.text("This mob is being controlled by []. Are you sure you wish to give someone else control of it? [] will be made a ghost.", M.key, M.key), null, Dm.list("Yes", "No")), "Yes"))
                return;
        }
        var newkey = await tgui_input_list(user, "Pick the player to put in control.", "New player", sort_list(GLOB.clients) as DmList) as client;
        if (newkey == null)
            return;
        mob oldmob = newkey.mob;
        bool delmob = false;
        if (oldmob is mob_dead_observer || !Dm.eq(await tgui_alert(user, Dm.text("Do you want to delete []'s old mob?", newkey), "Delete?", Dm.list("Yes", "No")), "No"))
            delmob = true;
        if (!AdminVerbGuard.still_allowed(user, R_ADMIN, M) || !Dm.@in(newkey, GLOB.clients))
            return;
        if (Dm.truthy(M.ckey))
            M.ghostize(FALSE);
        M.ckey = newkey.key;
        M.client?.init_verbs();
        if (delmob)
            qdel(oldmob);
        message_admins(span_adminnotice(Dm.text("[] gave away direct control of [] to [].", key_name_admin(user), M, newkey)));
        log_admin(Dm.text("[] gave away direct control of [] to [].", key_name(user), M, newkey));
    }
}

// tg: code/modules/admin/verbs/debug.dm:215  ADMIN_VERB(cmd_admin_areatest, R_DEBUG, "Test Areas", "Tests the areas for various machinery.", ADMIN_CATEGORY_MAPPING)
public partial class datum_admin_verb_cmd_admin_areatest : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_areatest), "/datum/admin_verb/cmd_admin_areatest/proc/__avd_do_verb", "on_station", VERB_ARG_TYPE_NUM, null, VERB_ARG_SOURCE_INPUT);
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_areatest), "/datum/admin_verb/cmd_admin_areatest/proc/__avd_do_verb", "filter_maint", VERB_ARG_TYPE_NUM, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object on_station = structured_args["on_station"];
        object filter_maint = structured_args["filter_maint"];
        DmList dat = Dm.list();
        DmList areas_all = Dm.list();
        DmList areas_with_APC = Dm.list();
        DmList areas_with_multiple_APCs = Dm.list();
        DmList areas_with_air_alarm = Dm.list();
        DmList areas_with_RC = Dm.list();
        DmList areas_with_light = Dm.list();
        DmList areas_with_LS = Dm.list();
        DmList areas_with_intercom = Dm.list();
        DmList areas_with_camera = Dm.list();
        /**We whitelist in case we're doing something on a planetary station that shares multiple different types of areas, this should only be full of "station" area types.
        This only goes into effect when we explicitly do the "on station" Areas Test.
        */
        DmList station_areas_whitelist = typecacheof(Dm.list(typeof(area_station))) as DmList;
        ///Additionally, blacklist in order to filter out the types of areas that can show up on station Z-levels that we never need to test for.
        DmList station_areas_blacklist = typecacheof(Dm.list(
            typeof(area_centcom_asteroid),
            typeof(area_mine),
            typeof(area_ruin),
            typeof(area_shuttle),
            typeof(area_space),
            typeof(area_station_engineering_supermatter),
            typeof(area_station_holodeck_rec_center),
            typeof(area_station_science_ordnance_bomb),
            typeof(area_station_solars))) as DmList;

        if (Dm.eq(SSticker.current_state, GAME_STATE_STARTUP))
        {
            to_chat(user, "Game still loading, please hold!", confidential: TRUE);
            return;
        }

        string log_message;
        if (Dm.truthy(on_station))
        {
            Dm.append(ref dat, "<b>Only checking areas on station z-levels.</b><br><br>");
            log_message = "station z-levels";
        }
        else
            log_message = "all z-levels";
        if (Dm.truthy(filter_maint))
        {
            Dm.append(ref dat, "<b>Maintenance Areas Filtered Out</b>");
            log_message += ", with no maintenance areas";
        }

        message_admins(span_adminnotice(Dm.text("[] used the Test Areas debug command checking [].", key_name_admin(user), log_message)));
        log_admin(Dm.text("[] used the Test Areas debug command checking [].", key_name(user), log_message));

        foreach (area A in Dm.each_cast<area>(GLOB.areas))
        {
            if (Dm.truthy(on_station))
            {
                DmList area_turfs = get_area_turfs(A.type) as DmList;
                if (!Dm.truthy(length(area_turfs)))
                    continue;
                var picked = pick(area_turfs) as turf;
                if (Dm.truthy(is_station_level(picked.z)))
                {
                    if (!Dm.@in(A.type, areas_all) && !Dm.truthy(is_type_in_typecache(A, station_areas_blacklist)) && Dm.truthy(is_type_in_typecache(A, station_areas_whitelist)))
                    {
                        if (Dm.truthy(filter_maint) && A is area_station_maintenance)
                            continue;
                        areas_all.Add(A.type);
                    }
                }
            }
            else if (!Dm.@in(A.type, areas_all))
                areas_all.Add(A.type);
            CHECK_TICK();
        }

        foreach (obj_machinery_power_apc APC in Dm.each_cast<obj_machinery_power_apc>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_power_apc))))
        {
            var A = APC.area as area;
            if (A == null)
            {
                Dm.append(ref dat, Dm.text("Skipped over [] in invalid location, [].", APC, APC.loc));
                continue;
            }
            if (!Dm.@in(A.type, areas_with_APC))
                areas_with_APC.Add(A.type);
            else if (Dm.@in(A.type, areas_all))
                areas_with_multiple_APCs.Add(A.type);
            CHECK_TICK();
        }

        foreach (obj_machinery_airalarm AA in Dm.each<obj_machinery_airalarm>(GLOB.air_alarms))
        {
            var A = get_area(AA) as area;
            if (A == null) //Make sure the target isn't inside an object, which results in runtimes.
            {
                Dm.append(ref dat, Dm.text("Skipped over [] in invalid location, [].<br>", AA, AA.loc));
                continue;
            }
            if (!Dm.@in(A.type, areas_with_air_alarm))
                areas_with_air_alarm.Add(A.type);
            CHECK_TICK();
        }

        foreach (obj_machinery_requests_console RC in Dm.each<obj_machinery_requests_console>(GLOB.req_console_all))
        {
            var A = get_area(RC) as area;
            if (A == null)
            {
                Dm.append(ref dat, Dm.text("Skipped over [] in invalid location, [].<br>", RC, RC.loc));
                continue;
            }
            if (!Dm.@in(A.type, areas_with_RC))
                areas_with_RC.Add(A.type);
            CHECK_TICK();
        }

        foreach (obj_machinery_light L in Dm.each_cast<obj_machinery_light>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_light))))
        {
            var A = get_area(L) as area;
            if (A == null)
            {
                Dm.append(ref dat, Dm.text("Skipped over [] in invalid location, [].<br>", L, L.loc));
                continue;
            }
            if (!Dm.@in(A.type, areas_with_light))
                areas_with_light.Add(A.type);
            CHECK_TICK();
        }

        foreach (obj_machinery_light_switch LS in Dm.each_cast<obj_machinery_light_switch>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_light_switch))))
        {
            var A = get_area(LS) as area;
            if (A == null)
            {
                Dm.append(ref dat, Dm.text("Skipped over [] in invalid location, [].<br>", LS, LS.loc));
                continue;
            }
            if (!Dm.@in(A.type, areas_with_LS))
                areas_with_LS.Add(A.type);
            CHECK_TICK();
        }

        foreach (obj_item_radio_intercom I in Dm.each_cast<obj_item_radio_intercom>(GLOB.intercoms_list))
        {
            var A = get_area(I) as area;
            if (A == null)
            {
                Dm.append(ref dat, Dm.text("Skipped over [] in invalid location, [].<br>", I, I.loc));
                continue;
            }
            if (!Dm.@in(A.type, areas_with_intercom))
                areas_with_intercom.Add(A.type);
            CHECK_TICK();
        }

        foreach (obj_machinery_camera C in Dm.each_cast<obj_machinery_camera>(SScameras.cameras))
        {
            var A = get_area(C) as area;
            if (A == null)
            {
                Dm.append(ref dat, Dm.text("Skipped over [] in invalid location, [].<br>", C, C.loc));
                continue;
            }
            if (!Dm.@in(A.type, areas_with_camera))
                areas_with_camera.Add(A.type);
            CHECK_TICK();
        }

        DmList areas_without_APC = Dm.sub(areas_all, areas_with_APC) as DmList;
        DmList areas_without_air_alarm = Dm.sub(areas_all, areas_with_air_alarm) as DmList;
        DmList areas_without_RC = Dm.sub(areas_all, areas_with_RC) as DmList;
        DmList areas_without_light = Dm.sub(areas_all, areas_with_light) as DmList;
        DmList areas_without_LS = Dm.sub(areas_all, areas_with_LS) as DmList;
        DmList areas_without_intercom = Dm.sub(areas_all, areas_with_intercom) as DmList;
        DmList areas_without_camera = Dm.sub(areas_all, areas_with_camera) as DmList;

        void section(DmList without, string heading)
        {
            if (!Dm.truthy(without.len))
                return;
            Dm.append(ref dat, heading);
            foreach (object areatype in Dm.each(without))
            {
                Dm.append(ref dat, Dm.text("[]<br>", areatype));
                CHECK_TICK();
            }
        }

        section(areas_without_APC, "<h1>AREAS WITHOUT AN APC:</h1>");
        section(areas_with_multiple_APCs, "<h1>AREAS WITH MULTIPLE APCS:</h1>");
        section(areas_without_air_alarm, "<h1>AREAS WITHOUT AN AIR ALARM:</h1>");
        section(areas_without_RC, "<h1>AREAS WITHOUT A REQUEST CONSOLE:</h1>");
        section(areas_without_light, "<h1>AREAS WITHOUT ANY LIGHTS:</h1>");
        section(areas_without_LS, "<h1>AREAS WITHOUT A LIGHT SWITCH:</h1>");
        section(areas_without_intercom, "<h1>AREAS WITHOUT ANY INTERCOMS:</h1>");
        section(areas_without_camera, "<h1>AREAS WITHOUT ANY CAMERAS:</h1>");

        if (!(Dm.truthy(areas_with_APC.len) || Dm.truthy(areas_with_multiple_APCs.len) || Dm.truthy(areas_with_air_alarm.len) || Dm.truthy(areas_with_RC.len) || Dm.truthy(areas_with_light.len) || Dm.truthy(areas_with_LS.len) || Dm.truthy(areas_with_intercom.len) || Dm.truthy(areas_with_camera.len)))
            Dm.append(ref dat, "<b>No problem areas!</b>");

        var popup = Dm.@new<datum_browser>(user.mob, "testareas", "Test Areas", 500, 750);
        popup.set_content(dat.Join(""));
        popup.open();
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:408  ADMIN_VERB(cmd_admin_areatest_station, R_DEBUG, "Test Areas (STATION ONLY)", ...)
public partial class datum_admin_verb_cmd_admin_areatest_station : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_cmd_admin_areatest), /* on_station = */ TRUE);
    }
}

// tg: code/modules/admin/verbs/debug.dm:412  ADMIN_VERB(cmd_admin_areatest_station_no_maintenance, R_DEBUG, "Test Areas (STATION - NO MAINT)", ...)
public partial class datum_admin_verb_cmd_admin_areatest_station_no_maintenance : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_cmd_admin_areatest), /* on_station = */ TRUE, /* filter_maint = */ TRUE);
    }
}

// tg: code/modules/admin/verbs/debug.dm:416  ADMIN_VERB(cmd_admin_areatest_all, R_DEBUG, "Test Areas (ALL)", ...)
public partial class datum_admin_verb_cmd_admin_areatest_all : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_cmd_admin_areatest));
    }
}

// tg: code/modules/admin/verbs/debug.dm:483  ADMIN_VERB_ONLY_CONTEXT_MENU(cmd_admin_delete, R_DEBUG|R_SPAWN, "Delete", /atom)
public partial class datum_admin_verb_cmd_admin_delete : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_delete), "/datum/admin_verb/cmd_admin_delete/proc/__avd_do_verb", "target", VERB_ARG_TYPE_OBJ | VERB_ARG_TYPE_MOB | VERB_ARG_TYPE_TURF, typeof(atom), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.admin_delete(structured_args["target"] as atom);
    }
}

// tg: code/modules/admin/verbs/debug.dm:494  ADMIN_VERB(modify_goals, R_ADMIN, "Modify Goals", "Modify the station goals for the shift.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_modify_goals : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.modify_goals();
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:497
public partial class datum_admins
{
    // tg: code/modules/admin/verbs/debug.dm:497
    public virtual void modify_goals()
    {
        string dat = "";
        foreach (datum_station_goal goal in Dm.each_cast<datum_station_goal>(SSstation.get_station_goals()))
            dat += Dm.text("[] - <a href='byond://?src=[];[];announce=1'>Announce</a> | <a href='byond://?src=[];[];remove=1'>Remove</a><br>", goal.name, REF(goal), HrefToken(), REF(goal), HrefToken());
        dat += Dm.text("<br><a href='byond://?src=[];[];add_station_goal=1'>Add New Goal</a>", REF(this), HrefToken());
        var browser = Dm.@new<datum_browser>(usr, "goals", "Modify Goals", 400, 400);
        browser.set_content(dat);
        browser.open();
    }
}

// tg: code/modules/admin/verbs/debug.dm:506  ADMIN_VERB(debug_mob_lists, R_DEBUG, "Debug Mob Lists", "For when you just gotta know.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_debug_mob_lists : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object chosen_list = await tgui_input_list(user, "Which list?", "Select List", Dm.list("Players", "Admins", "Mobs", "Living Mobs", "Dead Mobs", "Clients", "Joined Clients"));
        if (chosen_list == null)
            return;
        switch (Dm.str(chosen_list))
        {
            case "Players":
                to_chat(user, jointext(GLOB.player_list, ","), confidential: TRUE);
                break;
            case "Admins":
                to_chat(user, jointext(GLOB.admins, ","), confidential: TRUE);
                break;
            case "Mobs":
                to_chat(user, jointext(GLOB.mob_list, ","), confidential: TRUE);
                break;
            case "Living Mobs":
                to_chat(user, jointext(GLOB.alive_mob_list, ","), confidential: TRUE);
                break;
            case "Dead Mobs":
                to_chat(user, jointext(GLOB.dead_mob_list, ","), confidential: TRUE);
                break;
            case "Clients":
                to_chat(user, jointext(GLOB.clients, ","), confidential: TRUE);
                break;
            case "Joined Clients":
                to_chat(user, jointext(GLOB.joined_player_list, ","), confidential: TRUE);
                break;
        }
    }
}

// tg: code/modules/admin/verbs/debug.dm:526  ADMIN_VERB(del_log, R_DEBUG, "Display del() Log", "Display del's log of everything that's passed through it.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_del_log : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList dellog = Dm.list("<B>List of things that have gone through qdel this round</B><BR><BR><ol>");
        sortTim(SSgarbage.items, cmp: "/proc/" + nameof(GlobalProcs.cmp_qdel_item_time), associative: TRUE);
        foreach (object path in Dm.each(SSgarbage.items))
        {
            var I = SSgarbage.items[path] as datum_qdel_item;
            Dm.append(ref dellog, Dm.text("<li><u>[]</u><ul>", path));
            if (Dm.truthy(Dm.bitand(I.qdel_flags, QDEL_ITEM_SUSPENDED_FOR_LAG)))
                Dm.append(ref dellog, "<li>SUSPENDED FOR LAG</li>");
            if (Dm.truthy(I.failures))
                Dm.append(ref dellog, Dm.text("<li>Failures: []</li>", I.failures));
            Dm.append(ref dellog, Dm.text("<li>qdel() Count: []</li>", I.qdels));
            Dm.append(ref dellog, Dm.text("<li>Destroy() Cost: []ms</li>", I.destroy_time));
            if (Dm.truthy(I.hard_deletes))
            {
                Dm.append(ref dellog, Dm.text("<li>Total Hard Deletes []</li>", I.hard_deletes));
                Dm.append(ref dellog, Dm.text("<li>Time Spent Hard Deleting: []ms</li>", I.hard_delete_time));
                Dm.append(ref dellog, Dm.text("<li>Highest Time Spent Hard Deleting: []ms</li>", I.hard_delete_max));
                if (Dm.truthy(I.hard_deletes_over_threshold))
                    Dm.append(ref dellog, Dm.text("<li>Hard Deletes Over Threshold: []</li>", I.hard_deletes_over_threshold));
            }
            if (Dm.truthy(I.slept_destroy))
                Dm.append(ref dellog, Dm.text("<li>Sleeps: []</li>", I.slept_destroy));
            if (Dm.truthy(I.no_respect_force))
                Dm.append(ref dellog, Dm.text("<li>Ignored force: []</li>", I.no_respect_force));
            if (Dm.truthy(I.no_hint))
                Dm.append(ref dellog, Dm.text("<li>No hint: []</li>", I.no_hint));
            if (Dm.truthy(LAZYLEN(I.extra_details)))
            {
                object details = I.extra_details.Join("</li><li>");
                Dm.append(ref dellog, Dm.text("<li>Extra Info: <ul><li>[]</li></ul>", details));
            }
            Dm.append(ref dellog, "</ul></li>");
        }

        Dm.append(ref dellog, "</ol>");

        var browser = Dm.@new<datum_browser>(user.mob, "dellog", "Del Log", 400, 400); // tg's width is the typo 00
        browser.set_content(dellog.Join(""));
        browser.open();
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:561  ADMIN_VERB(display_overlay_log, R_DEBUG, "Display Overlay Log", "Display SSoverlays log of everything that's passed through it.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_display_overlay_log : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // render_stats(SSoverlays.stats, user): SSoverlays keeps no statistics (the overlay compiling is not timed, rules 13)
        Dm.Deferred("code/modules/admin/verbs/debug.dm:562", "Display Overlay Log: SSoverlays.stats, overlay profiling (rules 13)");
        to_chat(user, span_warning("The overlays subsystem keeps no statistics in this game."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:564  ADMIN_VERB(init_log, R_DEBUG, "Display Initialize() Log", "Displays a list of things that didn't handle Initialize() properly.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_init_log : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var browser = Dm.@new<datum_browser>(user, "initlog", "Initialize Log", 500, 500);
        browser.set_content(replacetext(SSatoms.InitLog(), "\n", "<br>"));
        browser.open();
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:569  ADMIN_VERB(debug_color_test, R_DEBUG, "Colorblind Testing", ...)
public partial class datum_admin_verb_debug_color_test : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // the colorblind tester filters the client's screen (colour matrices on the plane masters): the 3D view has no plane masters
        Dm.Deferred("code/modules/admin/verbs/debug.dm:570", "Colorblind Testing: the colorblind tester window, a colour filter on the client's view");
        to_chat(user, span_warning("Colorblind Testing needs a colour filter on the client's view, which this game does not have yet."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:574  ADMIN_VERB(debug_plane_masters, R_DEBUG, "Edit/Debug Planes", ...)
public partial class datum_admin_verb_debug_plane_masters : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // BYOND's plane masters and their relays do not exist in the 3D client (translation-rules.md 13)
        Dm.Deferred("code/modules/admin/verbs/debug.dm:575", "Edit/Debug Planes: BYOND's plane masters");
        to_chat(user, span_warning("Plane masters are a BYOND renderer feature: the 3D client has none to edit."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:587  ADMIN_VERB(debug_huds, R_DEBUG, "Debug HUDs", "Debug the data or antag HUDs.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_debug_huds : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_debug_huds), "/datum/admin_verb/debug_huds/proc/__avd_do_verb", "i", VERB_ARG_TYPE_NUM, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object i = structured_args["i"];
        // GLOB.huds[i]: an index outside the list is a runtime in tg, a message here
        if (!isnum(i) || Dm.num(i) < 1 || Dm.num(i) > length(GLOB.huds) || Dm.num(i) != MathF.Floor(Dm.num(i)))
        {
            to_chat(user, span_warning(Dm.text("There is no HUD number [] (1 to []).", i, length(GLOB.huds))), confidential: TRUE);
            return;
        }
        await user.debug_variables(GLOB.huds[i] as datum);
    }
}

// tg: code/modules/admin/verbs/debug.dm:591  ADMIN_VERB(jump_to_ruin, R_DEBUG, "Jump to Ruin", "Displays a list of all placed ruins to teleport to.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_jump_to_ruin : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList names = Dm.list();
        foreach (obj_effect_landmark_ruin ruin_landmark in Dm.each_cast<obj_effect_landmark_ruin>(GLOB.ruin_landmarks))
        {
            var template = ruin_landmark.ruin_template as datum_map_template_ruin;

            float count = 1;
            string name = template.name;
            string original_name = name;

            while (Dm.@in(name, names))
            {
                count++;
                name = Dm.text("[] ([])", original_name, count);
            }

            names[name] = ruin_landmark;
        }

        object ruinname = await tgui_input_list(user, "Select ruin", "Jump to Ruin", sort_list(names) as DmList);
        var landmark = names[ruinname] as obj_effect_landmark_ruin;
        if (landmark == null)
            return;
        var template__1 = landmark.ruin_template as datum_map_template_ruin;
        await user.mob.forceMove(get_turf(landmark));
        to_chat(user, span_name(template__1.name), confidential: TRUE);
        to_chat(user, span_italics(template__1.description), confidential: TRUE);
    }
}

// tg: code/modules/admin/verbs/debug.dm:616  ADMIN_VERB(place_ruin, R_DEBUG, "Spawn Ruin", "Attempt to randomly place a specific ruin.", ADMIN_CATEGORY_MAPPING)
public partial class datum_admin_verb_place_ruin : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList exists = Dm.list();
        foreach (obj_effect_landmark_ruin L in Dm.each<obj_effect_landmark_ruin>(GLOB.ruin_landmarks))
            exists[L.ruin_template] = L;

        DmList names = Dm.list();
        DmList themed_names;
        foreach (object theme in Dm.each(SSmapping.themed_ruins))
        {
            Dm.append(ref names, Dm.text("---- [] ----", theme));
            themed_names = Dm.list();
            DmList theme_ruins = SSmapping.themed_ruins[theme] as DmList;
            foreach (object ruin_name in Dm.each(theme_ruins))
            {
                object name = ruin_name;
                var ruin = theme_ruins[name] as datum_map_template_ruin;
                if (Dm.truthy(names[name]))
                    name = Dm.text("[] []", theme, name);
                themed_names[name] = Dm.list(ruin, theme, Dm.list(ruin.default_area));
            }
            // sort_list(themed_names) keeps no associated values (sortTim without associative), and the verb reads the ruin of the name the admin picks
            Dm.append(ref names, sortTim(themed_names.Copy(), "/proc/" + nameof(cmp_text_asc), associative: TRUE));
        }

        object ruinname = await tgui_input_list(user, "Select ruin", "Spawn Ruin", names);
        var data = names[ruinname] as DmList;
        if (!Dm.truthy(data) || !AdminVerbGuard.still_allowed(user, R_DEBUG))
            return;
        var template = data[1] as datum_map_template_ruin;
        if (Dm.truthy(exists[template]))
        {
            object response = await tgui_alert(user, Dm.text("There is already a [] in existence.", template), "Spawn Ruin", Dm.list("Jump", "Place Another"));
            if (!Dm.truthy(response) || !AdminVerbGuard.still_allowed(user, R_DEBUG))
                return;
            if (Dm.eq(response, "Jump"))
            {
                await user.mob.forceMove(get_turf(exists[template]));
                return;
            }
        }

        float len = GLOB.ruin_landmarks.len;
        await seedRuins(SSmapping.levels_by_trait(data[2]) as DmList, MathF.Max(1, Dm.num(template.cost)), data[3] as DmList, Dm.list(Dm.kv("ruinname", template)), immediate_load: TRUE);
        if (GLOB.ruin_landmarks.len > len)
        {
            var landmark = GLOB.ruin_landmarks[GLOB.ruin_landmarks.len] as obj_effect_landmark_ruin;
            log_admin(Dm.text("[] randomly spawned ruin [] at [].", key_name(user), ruinname, COORD(landmark)));
            await user.mob.forceMove(get_turf(landmark));
            to_chat(user, span_name(Dm.text("[]", template.name)), confidential: TRUE);
            to_chat(user, span_italics(template.description), confidential: TRUE);
        }
        else
            to_chat(user, span_warning(Dm.text("Failed to place [].", template.name)), confidential: TRUE);
    }
}

// tg: code/modules/admin/verbs/debug.dm:658  ADMIN_VERB(unload_ctf, R_DEBUG, "Unload CTF", "Despawns the majority of CTF.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_unload_ctf : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // toggle_id_ctf(user, CTF_GHOST_CTF_GAME_ID, unload = TRUE): capture the flag is not ported, so it was never loaded
        log_admin(Dm.text("[] is attempting to unload CTF.", key_name_admin(user)));
        message_admins(Dm.text("[] is attempting to unload CTF.", key_name_admin(user)));
        to_chat(user, span_warning("CTF cannot be unloaded if it was not loaded in the first place"));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:661  ADMIN_VERB(run_empty_query, R_DEBUG, "Run Empty Query", ...)
public partial class datum_admin_verb_run_empty_query : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // it stresses BYOND's database connection pool with empty queries: the round database is the server's SQLite (D76)
        Dm.Deferred("code/modules/admin/verbs/debug.dm:662", "Run Empty Query: a stress test of BYOND's database connection pool");
        to_chat(user, span_warning("Run Empty Query tests BYOND's database connection pool: this game has none."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:676  ADMIN_VERB(test_pathfinding, R_DEBUG, "Toggle Pathfind Testing", ...)
public partial class datum_admin_verb_test_pathfinding : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // the pathfind_debug actions draw the found paths as client images, which the 3D client does not have
        Dm.Deferred("code/modules/admin/verbs/debug.dm:677", "Toggle Pathfind Testing: the pathfind_debug actions (path_debugger.dm) draw on the client's images");
        to_chat(user, span_warning("Pathfind Testing draws the paths on the client's images, which this game does not have yet."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:684  ADMIN_VERB(clear_turf_reservations, R_DEBUG, "Clear Dynamic Turf Reservations", ...)
public partial class datum_admin_verb_clear_turf_reservations : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object answer = await tgui_alert(
            user,
            "WARNING: THIS WILL WIPE ALL RESERVED SPACE TO A CLEAN SLATE! ANY MOVING SHUTTLES, ELEVATORS, OR IN-PROGRESS PHOTOGRAPHY WILL BE DELETED!",
            "Really wipe dynamic turfs?",
            Dm.list("YES", "NO"));
        if (!Dm.eq(answer, "YES") || !AdminVerbGuard.still_allowed(user, R_DEBUG))
            return;
        message_admins(span_adminnotice(Dm.text("[] cleared dynamic transit space.", key_name_admin(user))));
        log_admin(Dm.text("[] cleared dynamic turf reservations.", key_name(user)));
        await SSmapping.wipe_reservations(); //this goes after it's logged, incase something horrible happens.
    }
}

// tg: code/modules/admin/verbs/debug.dm:698  ADMIN_VERB(toggle_medal_disable, R_DEBUG, "Toggle Medal Disable", ...)
public partial class datum_admin_verb_toggle_medal_disable : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // the safety lock on contacting BYOND's medal hub: the achievements are the server's own database (D76), with no hub to lock out
        Dm.Deferred("code/modules/admin/verbs/debug.dm:699", "Toggle Medal Disable: BYOND's medal hub lockout");
        to_chat(user, span_warning("There is no medal hub in this game to lock out."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:705  ADMIN_VERB(view_runtimes, R_DEBUG, "View Runtimes", "Opens the runtime viewer.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_view_runtimes : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        GLOB.error_cache.show_to(user);

        // The runtime viewer has the potential to crash the server if there's a LOT of runtimes
        // this has happened before, multiple times, so we'll just leave an alert on it
        if (TgState.Current.total_runtimes >= 50000) // arbitrary number, I don't know when exactly it happens
        {
            string warning = "There are a lot of runtimes, clicking any button (especially \"linear\") can have the potential to lag or crash the server";
            if (TgState.Current.total_runtimes >= 100000)
                warning = "There are a TON of runtimes, clicking any button (especially \"linear\") WILL LIKELY crash the server";
            await tgui_alert(user, Dm.text("[]. Proceed with caution. If you really need to see the runtimes, download the runtime log and view it in a text editor.", warning), "HEED THIS WARNING CAREFULLY MORTAL");
        }
    }
}

// tg: code/modules/admin/verbs/debug.dm:717  ADMIN_VERB(pump_random_event, R_DEBUG, "Pump Random Event", ...)
public partial class datum_admin_verb_pump_random_event : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        SSevents.scheduled = world.time;

        message_admins(span_adminnotice(Dm.text("[] pumped a random event.", key_name_admin(user))));
        log_admin(Dm.text("[] pumped a random event.", key_name(user)));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:725,733,741  the three line profiling verbs (LINE_PROFILE_START, LINE_PROFILE_STOP, profile_show)
public partial class datum_admin_verb_start_line_profiling : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        Dm.Deferred("code/modules/admin/verbs/debug.dm:726", "Start Line Profiling: BYOND's line profiler (LINE_PROFILE_START)");
        to_chat(user, span_warning("Line profiling is BYOND's profiler: this game has none."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

public partial class datum_admin_verb_stop_line_profiling : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        Dm.Deferred("code/modules/admin/verbs/debug.dm:734", "Stop Line Profiling: BYOND's line profiler (LINE_PROFILE_STOP)");
        to_chat(user, span_warning("Line profiling is BYOND's profiler: this game has none."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

public partial class datum_admin_verb_show_line_profiling : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        Dm.Deferred("code/modules/admin/verbs/debug.dm:742", "Show Line Profiling: BYOND's line profiler (profile_show)");
        to_chat(user, span_warning("Line profiling is BYOND's profiler: this game has none."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:753  ADMIN_VERB(reload_configuration, R_DEBUG, "Reload Configuration", ...)
public partial class datum_admin_verb_reload_configuration : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (!Dm.eq(await tgui_alert(user, "Are you absolutely sure you want to reload the configuration from the default path on the disk, wiping any in-round modifications?", "Really reset?", Dm.list("No", "Yes")), "Yes") || !AdminVerbGuard.still_allowed(user, R_DEBUG))
            return;
        await config.admin_reload();
    }
}

// tg: code/modules/admin/verbs/debug.dm:758  ADMIN_VERB(check_timer_sources, R_DEBUG, "Check Timer Sources", ...)
public partial class datum_admin_verb_check_timer_sources : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        string bucket_list_output = generate_timer_source_output(SStimer.bucket_list);
        string second_queue = generate_timer_source_output(SStimer.second_queue);

        var browser = Dm.@new<datum_browser>(user, "check_timer_sources", "Timer Sources", 700, 700);
        browser.set_content(Dm.text("\n\t\t<h3>bucket_list</h3>\n\t\t[]\n\n\t\t<h3>second_queue</h3>\n\t\t[]\n\t", bucket_list_output, second_queue));
        browser.open();
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:772  ADMIN_VERB(reestablish_tts_connection, R_DEBUG, "Re-establish Connection To TTS", ...)
public partial class datum_admin_verb_reestablish_tts_connection : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        message_admins(Dm.text("[] attempted to re-establish connection to the TTS HTTP server.", key_name_admin(user)));
        log_admin(Dm.text("[] attempted to re-establish connection to the TTS HTTP server.", key_name(user)));
        // SStts.establish_connection_to_tts(): there is no TTS server in this game, so the connection never exists
        Dm.Deferred("code/modules/admin/verbs/debug.dm:773", "Re-establish Connection To TTS: no TTS HTTP server");
        message_admins(Dm.text("[] failed to re-established the connection to the TTS HTTP server.", key_name_admin(user)));
        log_admin(Dm.text("[] failed to re-established the connection to the TTS HTTP server.", key_name(user)));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:783  ADMIN_VERB(allow_browser_inspect, R_DEBUG, "Allow Browser Inspect", ...)
public partial class datum_admin_verb_allow_browser_inspect : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        Dm.Deferred("code/modules/admin/verbs/debug.dm:784", "Allow Browser Inspect: BYOND 516's browser devtools");
        to_chat(user, span_warning("There is no BYOND browser to inspect in this game."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/admin/verbs/debug.dm:795
    public static string generate_timer_source_output(DmList events = null)
    {
        DmList per_source = Dm.list();

        // Collate all events and figure out what sources are creating the most
        foreach (object _event in Dm.each(events))
        {
            if (!Dm.truthy(_event))
                continue;
            var @event = _event as datum_timedevent;

            do
            {
                if (Dm.truthy(@event.source))
                {
                    if (per_source[@event.source] == null)
                        per_source[@event.source] = 1;
                    else
                        per_source[@event.source] = Dm.num(per_source[@event.source]) + 1;
                }
                @event = @event.next as datum_timedevent;
            }
            while (@event != null && @event != _event);
        }

        // Now, sort them in order
        DmList sorted = Dm.list();
        foreach (object source in Dm.each(per_source))
            Dm.append(ref sorted, Dm.list(Dm.list(Dm.kv("source", source), Dm.kv("count", per_source[source]))));
        sortTim(sorted, "/proc/" + nameof(cmp_timer_data));

        // Now that everything is sorted, compile them into an HTML output
        string output = "<table border='1'>";

        foreach (object _timer_data in Dm.each(sorted))
        {
            var timer_data = _timer_data as DmList;
            output += Dm.text("<tr>\n\t\t\t<td><b>[]</b></td>\n\t\t\t<td>[]</td>\n\t\t</tr>", timer_data["source"], timer_data["count"]);
        }

        output += "</table>";

        return output;
    }

    // tg: code/modules/admin/verbs/debug.dm:834
    public static object cmp_timer_data(DmList a = null, DmList b = null)
    {
        return Dm.num(b["count"]) - Dm.num(a["count"]);
    }
}

// tg: code/modules/admin/verbs/debug.dm:840  ADMIN_VERB(check_missing_sprites, R_DEBUG, "Debug Worn Item Sprites", ...)
public partial class datum_admin_verb_check_missing_sprites : datum_admin_verb
{
    // tg: code/modules/admin/verbs/debug.dm:833  ADMIN_VERB_CUSTOM_EXIST_CHECK: FALSE without TESTING
    public override object __avd_check_should_exist() => FALSE;

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // ADMIN_VERB_CUSTOM_EXIST_CHECK(check_missing_sprites) is FALSE in a build without TESTING: tg does not offer the verb
        Dm.Deferred("code/modules/admin/verbs/debug.dm:841", "Debug Worn Item Sprites: tg offers it only in a TESTING build (it makes a LOT of runtimes)");
        to_chat(user, span_warning("Debug Worn Item Sprites is offered only in a debugging build: it makes an object of every item type and checks the worn icon states."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:902,926  ADMIN_VERB(start_tracy, ...), ADMIN_VERB(queue_tracy, ...): BYOND's byond-tracy profiler
public partial class datum_admin_verb_start_tracy : datum_admin_verb
{
    // tg: code/modules/admin/verbs/debug.dm:923  ADMIN_VERB_CUSTOM_EXIST_CHECK: needs allow_tracy_start and byond-tracy's DLL, which this game has not
    public override object __avd_check_should_exist() => FALSE;

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        Dm.Deferred("code/modules/admin/verbs/debug.dm:903", "Run Tracy Now: the byond-tracy profiler");
        to_chat(user, span_warning("byond-tracy is BYOND's profiler: this game has none."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

public partial class datum_admin_verb_queue_tracy : datum_admin_verb
{
    // tg: code/modules/admin/verbs/debug.dm:934  ADMIN_VERB_CUSTOM_EXIST_CHECK: needs allow_tracy_queue and byond-tracy's DLL, which this game has not
    public override object __avd_check_should_exist() => FALSE;

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        Dm.Deferred("code/modules/admin/verbs/debug.dm:927", "Toggle Tracy Next Round: the byond-tracy profiler");
        to_chat(user, span_warning("byond-tracy is BYOND's profiler: this game has none."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/debug.dm:944  /datum/mc_dependency_ui
public partial class datum_mc_dependency_ui : datum
{
    // tg: code/modules/admin/verbs/debug.dm:946
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "MCDependencyDebug");
            ui.set_autoupdate(FALSE);
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/debug.dm:953
    public override object ui_state(mob user = null) => ADMIN_STATE(R_DEBUG);

    // the window is deleted with its last viewer (tg leaves it to the garbage collector)
    public override void ui_close(mob user = null)
    {
        qdel(this);
    }

    // tg: code/modules/admin/verbs/debug.dm:960  the plane background picture of the dependency graph: the client draws its own
    public override async DmTask<object> ui_assets(mob user = null)
    {
        await DmTask.CompletedTask;
        return Dm.list();
    }

    // tg: code/modules/admin/verbs/debug.dm:956
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();

        DmList subsystems = Master.subsystems.Copy();
        sortTim(subsystems, "/proc/" + nameof(GlobalProcs.cmp_subsystem_init));

        foreach (datum_controller_subsystem subsystem in Dm.each_cast<datum_controller_subsystem>(subsystems))
        {
            DmList sub_data = Dm.list();
            sub_data["name"] = subsystem.name;
            DmList dependents = Dm.list();
            foreach (datum_controller_subsystem dependent in Dm.each_cast<datum_controller_subsystem>(subsystem.dependents))
                Dm.append(ref dependents, dependent.name);
            sub_data["dependents"] = dependents;
            Dm.append(ref data, Dm.list(sub_data));
        }

        await DmTask.CompletedTask;
        return Dm.list(Dm.kv("subsystems", data));
    }
}

// tg: code/modules/admin/verbs/debug.dm:972  ADMIN_VERB(debug_mc_dependencies, R_DEBUG, "Debug MC Dependencies", ...)
public partial class datum_admin_verb_debug_mc_dependencies : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var data = Dm.@new<datum_mc_dependency_ui>();
        await data.ui_interact(user.mob);
    }
}

// tg: code/modules/admin/verbs/debug.dm:976  ADMIN_VERB(show_powernets, R_DEBUG, "Color Powernet Runs", ...)
public partial class datum_admin_verb_show_powernets : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        bool removing = false;
        foreach (obj_effect_abstract_marker_powernet marker in Dm.each<obj_effect_abstract_marker_powernet>(GLOB.all_abstract_markers))
        {
            qdel(marker);
            removing = true;
        }

        if (removing)
            return;

        DmList colors = GLOB.carp_colors.Copy();

        if (length(colors) < length(SSmachines.powernets))
            message_admins(Dm.text("[] powernets exist - [] colors available - Some powernets will be the same color!", SSmachines.powernets.len, length(colors)));

        foreach (datum_powernet net in Dm.each_cast<datum_powernet>(SSmachines.powernets))
        {
            if (!Dm.truthy(length(colors)))
                colors = GLOB.carp_colors.Copy();

            object selected_color = pick_n_take(colors);
            foreach (atom component in Dm.each_cast<atom>(Dm.add(net.nodes, net.cables)))
            {
                var component_turf = get_turf(component) as turf;
                bool existing = false;
                foreach (obj_effect_abstract_marker_powernet existing_marker in Dm.each<obj_effect_abstract_marker_powernet>(component_turf))
                {
                    if (!Dm.eq(existing_marker.powernet_owner, REF(net)))
                        continue;
                    existing = true;
                    break;
                }
                if (existing)
                    continue;
                var marker = await Dm.new_async<obj_effect_abstract_marker_powernet>(component_turf);
                marker.color = Dm.str(selected_color);
                marker.powernet_owner = REF(net);
            }
        }
    }
}

// tg: code/modules/admin/verbs/debug.dm:1009  ADMIN_VERB(count_instances, R_DEBUG, "Count Atoms/Datums", ...)
public partial class datum_admin_verb_count_instances : datum_admin_verb
{
    /// How many types of the count the window lists (the count is of every type).
    private const int COUNT_ROWS = 500;

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object option = await tgui_alert(user, "What type of instances do you wish to count?", "Instance Count", Dm.list("Atoms", "Datums"));
        if (!Dm.truthy(option))
            return;
        DmList result = null;
        to_chat(user, span_notice(Dm.text("Beginning instance count ([])", option)), type: MESSAGE_TYPE_DEBUG);
        switch (Dm.str(option))
        {
            case "Atoms":
                result = count_atoms();
                break;
            case "Datums":
                result = count_datums();
                break;
        }

        if (Dm.truthy(result))
        {
            to_chat(user, span_adminnotice(Dm.text("Counted [] types, showing the most common.", length(result))), type: MESSAGE_TYPE_DEBUG);
            // DEVIATION(DV1043): the counts are a window, not a JSON file sent for download (tg sends the whole list)
            string rows = "";
            float total = 0;
            float shown = 0;
            foreach (object type in Dm.each(result))
            {
                total += Dm.num(result[type]);
                if (shown < COUNT_ROWS)
                {
                    rows += Dm.text("<tr><td>[]</td><td>[]</td></tr>", type, result[type]);
                    shown++;
                }
            }
            var browser = Dm.@new<datum_browser>(user, "instance_count", Dm.text("[] instance count (round [])", option, GLOB.round_id), 600, 700);
            browser.set_content(Dm.text("<b>[]</b> instances of <b>[]</b> types, the first [] types:<br><table border='1'>[]</table>", total, length(result), shown, rows));
            browser.open();
        }
        await DmTask.CompletedTask;
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/admin/verbs/debug.dm:1030
    public static DmList count_atoms()
    {
        DmList dot = Dm.list();
        foreach (atom thing in Dm.each<atom>(world)) //atoms (don't believe its lies)
            dot[thing.type] = Dm.num(dot[thing.type]) + 1;
        sortTim(dot, cmp: "/proc/" + nameof(cmp_numeric_dsc), associative: TRUE);
        return dot;
    }

    // tg: code/modules/admin/verbs/debug.dm:1036
    public static DmList count_datums()
    {
        DmList dot = Dm.list();
        foreach (datum thing in Dm.each<datum>())
            dot[thing.type] = Dm.num(dot[thing.type]) + 1;
        sortTim(dot, cmp: "/proc/" + nameof(cmp_numeric_dsc), associative: TRUE);
        return dot;
    }
}

// tg: code/modules/admin/verbs/debug.dm:1053  ADMIN_VERB(export_save_to_dev_preference, R_DEBUG, "Export Save as Dev Preferences", ...)
public partial class datum_admin_verb_export_save_to_dev_preference : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        Dm.Deferred("code/modules/admin/verbs/debug.dm:1054", "Export Save as Dev Preferences: BYOND's savefile of a localhost guest");
        to_chat(user, span_warning("Guests' dev preferences are BYOND savefiles: this game has none."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}
