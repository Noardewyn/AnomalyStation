// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/admingame.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (syndicate package A1, D316): only the admin combo HUD (enable_combo_hud and disable_combo_hud, and the Toggle Combo HUD verb's
// body, which the admin console's combo-hud runs, D275): the data HUDs and every mind's antagonist icons; gaps SL1 (D333) the Show Skill
// Panel verb's body (the console's skill-panel); the Respawn Character verb. The file's other verbs (the player panel and the rest) are the admin tools not ported
// (the console's commands stand in, D275).

// tg: code/modules/admin/verbs/admingame.dm:404
public partial class client : datum
{
    // tg: code/modules/admin/verbs/admingame.dm:416  #define ADMIN_HUDS list(TRAIT_SECURITY_HUD, TRAIT_MEDICAL_HUD, TRAIT_DIAGNOSTIC_HUD, TRAIT_BOT_PATH_HUD) (#undef at :448)
    private static DmList ADMIN_HUDS => Dm.list(TRAIT_SECURITY_HUD, TRAIT_MEDICAL_HUD, TRAIT_DIAGNOSTIC_HUD, TRAIT_BOT_PATH_HUD);

    // ADMIN_VERB(combo_hud, R_ADMIN, "Toggle Combo HUD", "Toggles the Admin Combo HUD.", ADMIN_CATEGORY_GAME): the verb's body, which the
    // admin console's combo-hud runs (D275; the verb's rights are the console's)
    // tg: code/modules/admin/verbs/admingame.dm:404
    public void toggle_combo_hud()
    {
        if (Dm.truthy(combo_hud_enabled))
            disable_combo_hud();
        else
            enable_combo_hud();

        to_chat(this, Dm.text("You toggled your admin combo HUD [].", Dm.truthy(combo_hud_enabled) ? "ON" : "OFF"), confidential: TRUE);
        message_admins(Dm.text("[] toggled their admin combo HUD [].", key_name_admin(this), Dm.truthy(combo_hud_enabled) ? "ON" : "OFF"));
        log_admin(Dm.text("[] toggled their admin combo HUD [].", key_name(this), Dm.truthy(combo_hud_enabled) ? "ON" : "OFF"));
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Toggle Combo HUD", Dm.text("[]", Dm.truthy(combo_hud_enabled) ? "Enabled" : "Disabled"))); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
    }

    // ADMIN_VERB(show_skill_panel, R_ADMIN, "Show Skill Panel", "Edit mobs's experience and skill levels", ADMIN_CATEGORY_GAME): the verb's
    // body, which the admin console's skill-panel runs with its typed target (D275; the verb's rights are the console's); user is this client
    // tg: code/modules/admin/verbs/admingame.dm:462
    public async DmTask show_skill_panel(object target_mob)
    {
        datum_mind target_mind;
        if (target_mob is datum_mind)
            target_mind = (datum_mind)target_mob;
        else
            target_mind = ((mob)target_mob).mind;

        datum_skill_panel SP = await Dm.new_async<datum_skill_panel>(this, target_mind);
        await SP.ui_interact(mob);
    }

    // tg: code/modules/admin/verbs/admingame.dm:418
    public virtual void enable_combo_hud()
    {
        if (Dm.truthy(combo_hud_enabled))
            return;

        combo_hud_enabled = TRUE;

        foreach (object hudtrait in Dm.each(ADMIN_HUDS))
            ADD_TRAIT(mob, hudtrait, ADMIN_TRAIT);

        foreach (datum_atom_hud_alternate_appearance_basic_antagonist_hud antag_hud in Dm.each<datum_atom_hud_alternate_appearance_basic_antagonist_hud>(GLOB.active_alternate_appearances))
            antag_hud.show_to(mob);

        mob.lighting_cutoff = Dm.num(mob.default_lighting_cutoff());
        mob.update_sight();
    }

    // tg: code/modules/admin/verbs/admingame.dm:433
    public virtual void disable_combo_hud()
    {
        if (!Dm.truthy(combo_hud_enabled))
            return;

        combo_hud_enabled = FALSE;

        foreach (object hudtrait in Dm.each(ADMIN_HUDS))
            REMOVE_TRAIT(mob, hudtrait, ADMIN_TRAIT);

        foreach (datum_atom_hud_alternate_appearance_basic_antagonist_hud antag_hud in Dm.each<datum_atom_hud_alternate_appearance_basic_antagonist_hud>(GLOB.active_alternate_appearances))
            antag_hud.hide_from(mob);

        mob.lighting_cutoff = Dm.num(mob.default_lighting_cutoff());
        mob.update_sight();
    }
}

// tg: code/modules/admin/verbs/admingame.dm:404  ADMIN_VERB(combo_hud, R_ADMIN, "Toggle Combo HUD", ...) (D362: the verb datum of the body above)
public partial class datum_admin_verb_combo_hud : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.toggle_combo_hud();
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/admingame.dm:450  ADMIN_VERB(show_traitor_panel, R_ADMIN, "Show Traitor Panel", ...) (D362: the verb datum of the body above)
public partial class datum_admin_verb_show_traitor_panel : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_show_traitor_panel), "/datum/admin_verb/show_traitor_panel/proc/__avd_do_verb", "target_mob", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target_mob = structured_args["target_mob"] as mob;
        datum_mind target_mind = target_mob?.mind;
        if (target_mind == null)
        {
            to_chat(user, "This mob has no mind!", confidential: TRUE);
            return;
        }
        // if(!istype(target_mob) && !istype(target_mind)): both are typed here
        await target_mind.traitor_panel();
        // BLACKBOX_LOG_ADMIN_VERB("Traitor Panel"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/admingame.dm:462  ADMIN_VERB(show_skill_panel, R_ADMIN, "Show Skill Panel", ...) (D362: the verb datum of the body above)
public partial class datum_admin_verb_show_skill_panel : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_show_skill_panel), "/datum/admin_verb/show_skill_panel/proc/__avd_do_verb", "target_mob", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.show_skill_panel(structured_args["target_mob"]);
    }
}

/*
If a guy was gibbed and you want to revive him, this is a good way to do so.
Works kind of like entering the game with a new character. Character receives a new mind if they didn't have one.
Traitors and the like can also be revived with the previous role mostly intact.
/N */
// tg: code/modules/admin/verbs/admingame.dm:249  ADMIN_VERB(respawn_character, R_ADMIN, "Respawn Character", ...)
// The key's text prompt is tgui's (DV217). BLACKBOX_LOG_ADMIN_VERB("Respawn Character"): the blackbox (not translated).
public partial class datum_admin_verb_respawn_character : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object input = ckey(await tgui_input_text(user, "Please specify which key will be respawned.", "Key", "", encode: FALSE));
        await respawn(user, input);
    }

    // The verb's body after its key prompt, which returns the new mob.
    private static async DmTask<mob_living_carbon_human> respawn(client user, object input)
    {
        if (!Dm.truthy(input))
            return null;

        mob_dead_observer G_found = null;
        foreach (mob_dead_observer G in Dm.each<mob_dead_observer>(GLOB.player_list))
        {
            if (Dm.eq(G.ckey, input))
            {
                G_found = G;
                break;
            }
        }

        if (G_found == null) //If a ghost was not found.
        {
            to_chat(user, "<font color='red'>There is no active key like that in the game or the person is not currently a ghost.</font>", confidential: TRUE);
            return null;
        }

        if (G_found.mind != null && !Dm.truthy(G_found.mind.active)) //mind isn't currently in use by someone/something
        {
            //check if they were a monkey
            if (Dm.truthy(findtext(G_found.real_name, "monkey")))
            {
                if (Dm.eq(await tgui_alert(user, "This character appears to have been a monkey. Would you like to respawn them as such?", null, Dm.list("Yes", "No")), "Yes"))
                {
                    var new_monkey = Dm.@new<mob_living_carbon_human_species_monkey>();
                    SSjob.send_to_late_join(new_monkey);
                    await G_found.mind.transfer_to(new_monkey); //be careful when doing stuff like this! I've already checked the mind isn't in use
                    new_monkey.PossessByPlayer(G_found.key);
                    to_chat(new_monkey, "You have been fully respawned. Enjoy the game.", confidential: TRUE);
                    string monkey_msg = span_adminnotice(Dm.text("[] has respawned [] as a filthy monkey.", key_name_admin(user), new_monkey.key));
                    message_admins(monkey_msg);
                    admin_ticket_log(new_monkey, monkey_msg);
                    return null; //all done. The ghost is auto-deleted
                }
            }
        }

        //Ok, it's not a monkey. So, spawn a human.
        var new_character = Dm.@new<mob_living_carbon_human>(); //The mob being spawned.
        SSjob.send_to_late_join(new_character);

        datum_record_locked record_found = null; //Referenced to later to either randomize or not randomize the character.
        if (G_found.mind != null && !Dm.truthy(G_found.mind.active)) //mind isn't currently in use by someone/something
            record_found = find_record(G_found.name, locked_only: TRUE) as datum_record_locked;

        if (record_found != null) //If they have a record we can determine a few things.
        {
            new_character.real_name = Dm.str(record_found.name);
            new_character.gender = Dm.str(record_found.gender);
            new_character.age = Dm.num(record_found.age);
            datum_dna found_dna = record_found.locked_dna;
            await new_character.hardset_dna(found_dna.unique_identity, found_dna.mutation_index, null, record_found.name, record_found.blood_type, Dm.@new(record_found.species_type) as datum_species, found_dna.features);
        }
        else
        {
            await new_character.randomize_human_appearance();
            new_character.dna.update_dna_identity();
        }

        new_character.name = Dm.str(new_character.real_name);

        if (G_found.mind != null && !Dm.truthy(G_found.mind.active))
            await G_found.mind.transfer_to(new_character); //be careful when doing stuff like this! I've already checked the mind isn't in use
        else
            await new_character.mind_initialize();
        if (is_unassigned_job(new_character.mind.assigned_role))
            new_character.mind.set_assigned_role(SSjob.get_job_type(SSjob.overflow_role) as datum_job);

        new_character.PossessByPlayer(G_found.key);

        /*
        The code below functions with the assumption that the mob is already a traitor if they have a special role.
        So all it does is re-equip the mob with powers and/or items. Or not, if they have no special role.
        If they don't have a mind, they obviously don't have a special role.
        */

        //Two variables to properly announce later on.
        object admin = key_name_admin(user);
        object player_key = G_found.key;

        //Now for special roles and equipment.
        var traitordatum = new_character.mind.has_antag_datum(typeof(datum_antagonist_traitor)) as datum_antagonist_traitor;
        if (traitordatum != null)
        {
            await SSjob.equip_rank(new_character, new_character.mind.assigned_role, new_character.client);
            await new_character.mind.give_uplink(silent: TRUE, antag_datum: traitordatum);
        }

        bool skip_job_respawn = false;
        foreach (datum_antagonist antag in Dm.each_cast<datum_antagonist>(new_character.mind.antag_datums))
        {
            skip_job_respawn = skip_job_respawn || Dm.truthy(await antag.on_respawn(new_character));
            if (skip_job_respawn)
                break;
        }

        if (!skip_job_respawn)
            await new_character.mind.assigned_role.on_respawn(new_character);

        //Announces the character on all the systems, based on the record.
        if (record_found == null && Dm.truthy(Dm.bitand(new_character.mind.assigned_role.job_flags, JOB_CREW_MEMBER)))
        {
            //Power to the user!
            if (Dm.eq(await tgui_alert(new_character, "Warning: No data core entry detected. Would you like to announce the arrival of this character by adding them to various databases, such as medical records?", null, Dm.list("No", "Yes")), "Yes"))
                GLOB.manifest.inject(new_character);

            if (Dm.eq(await tgui_alert(new_character, "Would you like an active AI to announce this character?", null, Dm.list("No", "Yes")), "Yes"))
                await announce_arrival(new_character, new_character.mind.assigned_role.title);
        }

        string msg = span_adminnotice(Dm.text("[] has respawned [] as [].", admin, player_key, new_character.real_name));
        message_admins(msg);
        admin_ticket_log(new_character, msg);

        to_chat(new_character, "You have been fully respawned. Enjoy the game.", confidential: TRUE);

        return new_character;
    }
}

// tg: code/modules/admin/verbs/admingame.dm:4  ADMIN_VERB_ONLY_CONTEXT_MENU(show_player_panel, R_ADMIN, "Show Player Panel", /mob)
public partial class datum_admin_verb_show_player_panel : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_show_player_panel), "/datum/admin_verb/show_player_panel/proc/__avd_do_verb", "player", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var player = structured_args["player"] as mob;
        log_admin(Dm.text("[] checked the individual player panel for [][].", key_name(user), key_name(player), isobserver(user.mob) ? "" : " while in game"));

        if (player == null)
        {
            to_chat(user, span_warning("You seem to be selecting a mob that doesn't exist anymore."), confidential: TRUE);
            return;
        }

        // DEVIATION(DV912): the page (browser "adminplayeropts-REF", 550x540) is the client's PlayerPanel window; opening it again refreshes it
        var panels = user.holder.player_panels;
        foreach (string stale in System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(panels, e => e.Value.player == null || QDELETED(e.Value.player)), e => e.Key)))
            panels.Remove(stale);
        string key = Dm.str(REF(player));
        if (!panels.TryGetValue(key, out datum_player_panel panel))
            panels[key] = panel = Dm.@new<datum_player_panel>(user, player);
        panel.owner = user; // the holder outlives a reconnect; the window belongs to the client that opened it
        await panel.ui_interact(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("Player Panel"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/admingame.dm:155  ADMIN_VERB_ONLY_CONTEXT_MENU(show_occupants_player_panel, R_ADMIN, "Show Occupants PP", /obj)
public partial class datum_admin_verb_show_occupants_player_panel : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_show_occupants_player_panel), "/datum/admin_verb/show_occupants_player_panel/proc/__avd_do_verb", "target", VERB_ARG_TYPE_OBJ, typeof(obj), VERB_ARG_SOURCE_WORLD);
    }

    private static string Entry(mob occupant, string suffix = "") => Dm.text("[] ([])[]", occupant.name, occupant.tag, suffix);

    // the mobs inside each closet and folded body bag the target holds
    private static void AddBagged(DmList options, obj target)
    {
        foreach (obj_structure_closet obj_contents in Dm.each<obj_structure_closet>(target.contents))
            foreach (mob mob_in_bodybag in Dm.each<mob>(obj_contents.contents))
                options[Entry(mob_in_bodybag)] = REF(mob_in_bodybag);
        foreach (obj_item_bodybag obj_contents_folded in Dm.each<obj_item_bodybag>(target.contents))
            foreach (mob mob_in_bodybag_folded in Dm.each<mob>(obj_contents_folded.contents))
                options[Entry(mob_in_bodybag_folded)] = REF(mob_in_bodybag_folded);
    }

    private static void AddContents(DmList options, obj target)
    {
        foreach (mob mob_occupant in Dm.each<mob>(target.contents))
            options[Entry(mob_occupant)] = REF(mob_occupant);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target = structured_args["target"] as obj;
        DmList options = Dm.list();

        if (target is obj_vehicle target_vehicle)
        {
            if (target_vehicle.occupants is DmList occupants && Dm.truthy(Dm.length(occupants)))
                foreach (mob mob_occupant in Dm.each<mob>(occupants))
                    options[Entry(mob_occupant, Dm.truthy(target_vehicle.is_driver(mob_occupant)) ? " (Driver)" : "")] = REF(mob_occupant);
            // mobs in exosuit equipment (the cage, the sleepers)
            foreach (obj_item_mecha_parts_mecha_equipment obj_contents in Dm.each<obj_item_mecha_parts_mecha_equipment>(target.contents))
                foreach (mob mob_in_equipment in Dm.each<mob>(obj_contents.contents))
                    options[Entry(mob_in_equipment)] = REF(mob_in_equipment);
        }
        else if (target is obj_structure_closet)
        {
            AddContents(options, target);
            AddBagged(options, target);
        }
        else if (target is obj_item_bodybag)
            AddContents(options, target);
        else if (target is obj_structure_bodycontainer)
        {
            AddContents(options, target);
            AddBagged(options, target);
        }
        else if (target is obj_machinery)
            AddContents(options, target);
        else
        {
            await tgui_alert(user, "Unsupported object type! Supported types: /obj/vehicle; /obj/structure/closet; /obj/structure/bodycontainer; /obj/machinery; /obj/item/bodybag.");
            return;
        }

        if (!Dm.truthy(Dm.length(options)))
        {
            await tgui_alert(user, "No occupants found!");
            return;
        }

        object choice;
        if (Dm.length(options) == 1)
            choice = options[1];
        else
            choice = await tgui_input_list(user, "Select mob", "Player Panel", options);

        if (Dm.truthy(choice))
        {
            if (Dm.locate_ref(options[choice]) is mob selected_mob)
                await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_show_player_panel), selected_mob);
        }
    }
}

// tg: code/modules/admin/verbs/admingame.dm:497  ADMIN_VERB(spawn_panel, R_SPAWN, "Spawn Panel", "Spawn Panel (TGUI).", ADMIN_CATEGORY_GAME)
public partial class datum_admin_verb_spawn_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        datum_spawnpanel panel = user.holder.spawn_panel;
        if (panel == null)
        {
            panel = Dm.@new<datum_spawnpanel>();
            user.holder.spawn_panel = panel;
        }
        await panel.ui_interact(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("Spawn Panel"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/admingame.dm:351  ADMIN_VERB(manage_job_slots, R_ADMIN, "Manage Job Slots", "Manage the number of available job slots.", ADMIN_CATEGORY_GAME)
public partial class datum_admin_verb_manage_job_slots : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.manage_free_slots(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("Manage Job Slots"): the blackbox (not translated)
    }
}

public partial class datum_admins
{
    // tg: code/modules/admin/verbs/admingame.dm:355  (the admin to show the page to is passed: tg's usr)
    public virtual async DmTask manage_free_slots(mob user = null)
    {
        user ??= usr;
        if (!Dm.truthy(check_rights()))
            return;
        var browser = Dm.@new<datum_browser>(user, "jobmanagement", "Manage Free Slots", 520);
        DmList dat = Dm.list();
        float count = 0;

        if (!Dm.truthy(SSjob.initialized))
        {
            await tgui_alert(user, "You cannot manage jobs before the job subsystem is initialized!");
            return;
        }

        if (lag_switch_measure(DISABLE_NON_OBSJOBS))
            Dm.append(dat, "<div class='notice red' style='font-size: 125%'>Lag Switch \"Disable non-observer late joining\" is ON. Only Observers may join!</div>");

        Dm.append(dat, "<table>");

        foreach (datum_job job in Dm.each_cast<datum_job>(SSjob.joinable_occupations))
        {
            count++;
            string J_title = html_encode(job.title);
            string J_opPos = html_encode(job.total_positions - (job.total_positions - job.current_positions));
            string J_totPos = html_encode(job.total_positions);
            Dm.append(dat, Dm.text("<tr><td>[]:</td> <td>[]/[]", J_title, J_opPos, job.total_positions < 0 ? " (unlimited)" : J_totPos));

            Dm.append(dat, "</td>");
            Dm.append(dat, "<td>");
            if (job.total_positions >= 0)
            {
                Dm.append(dat, Dm.text("<A href='byond://?_src_=holder;[];customjobslot=[]'>Custom</A> | ", HrefToken(), job.title));
                Dm.append(dat, Dm.text("<A href='byond://?_src_=holder;[];addjobslot=[]'>Add 1</A> | ", HrefToken(), job.title));
                if (job.total_positions > job.current_positions)
                    Dm.append(dat, Dm.text("<A href='byond://?_src_=holder;[];removejobslot=[]'>Remove</A> | ", HrefToken(), job.title));
                else
                    Dm.append(dat, "Remove | ");
                Dm.append(dat, Dm.text("<A href='byond://?_src_=holder;[];unlimitjobslot=[]'>Unlimit</A></td>", HrefToken(), job.title));
            }
            else
                Dm.append(dat, Dm.text("<A href='byond://?_src_=holder;[];limitjobslot=[]'>Limit</A></td>", HrefToken(), job.title));
        }

        browser.height = Dm.min(100 + count * 20, 650);
        browser.set_content(dat.Join(""));
        browser.open();
    }
}

// tg: code/modules/admin/verbs/admingame.dm:473  ADMIN_VERB(lag_switch_panel, R_ADMIN, "Show Lag Switches", "Display the controls for drastic lag mitigation.", ADMIN_CATEGORY_GAME)
public partial class datum_admin_verb_lag_switch_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (SSlag_switch == null || !Dm.truthy(SSlag_switch.initialized))
        {
            to_chat(user, span_notice("The Lag Switch subsystem has not yet been initialized."));
            return;
        }
        string on_off(float measure_key) => SSlag_switch.measure(measure_key) ? "On" : "Off";
        string token = HrefToken();
        DmList dat = Dm.list("<html><head><meta http-equiv='Content-Type' content='text/html; charset=UTF-8'><title>Lag Switches</title></head><body><h2><B>Lag (Reduction) Switches</B></h2>");
        Dm.append(dat, Dm.text("Automatic Trigger: <a href='byond://?_src_=holder;[];change_lag_switch_option=TOGGLE_AUTO'><b>[]</b></a><br/>", token, Dm.truthy(SSlag_switch.auto_switch) ? "On" : "Off"));
        Dm.append(dat, Dm.text("Population Threshold: <a href='byond://?_src_=holder;[];change_lag_switch_option=NUM'><b>[]</b></a><br/>", token, SSlag_switch.trigger_pop));
        Dm.append(dat, Dm.text("Slowmode Cooldown (toggle On/Off below): <a href='byond://?_src_=holder;[];change_lag_switch_option=SLOWCOOL'><b>[] seconds</b></a><br/>", token, SSlag_switch.slowmode_cooldown / 10));
        Dm.append(dat, Dm.text("<br/><b>SET ALL MEASURES: <a href='byond://?_src_=holder;[];change_lag_switch=ALL_ON'>ON</a> | <a href='byond://?_src_=holder;[];change_lag_switch=ALL_OFF'>OFF</a></b><br/>", token, token));
        Dm.append(dat, Dm.text("<br/>Disable ghosts zoom and t-ray verbs (except staff): <a href='byond://?_src_=holder;[];change_lag_switch=[]'><b>[]</b></a><br/>", token, DISABLE_GHOST_ZOOM_TRAY, on_off(DISABLE_GHOST_ZOOM_TRAY)));
        Dm.append(dat, Dm.text("Disable late joining: <a href='byond://?_src_=holder;[];change_lag_switch=[]'><b>[]</b></a><br/>", token, DISABLE_NON_OBSJOBS, on_off(DISABLE_NON_OBSJOBS)));
        Dm.append(dat, "<br/>============! MAD GHOSTS ZONE !============<br/>");
        Dm.append(dat, Dm.text("Disable deadmob keyLoop (except staff, informs dchat): <a href='byond://?_src_=holder;[];change_lag_switch=[]'><b>[]</b></a><br/>", token, DISABLE_DEAD_KEYLOOP, on_off(DISABLE_DEAD_KEYLOOP)));
        Dm.append(dat, "==========================================<br/>");
        Dm.append(dat, "<br/><b>Measures below can be bypassed with a <abbr title='TRAIT_BYPASS_MEASURES'><u>special trait</u></abbr></b><br/>");
        Dm.append(dat, Dm.text("Slowmode say verb (informs world): <a href='byond://?_src_=holder;[];change_lag_switch=[]'><b>[]</b></a><br/>", token, SLOWMODE_SAY, on_off(SLOWMODE_SAY)));
        Dm.append(dat, Dm.text("Disable runechat: <a href='byond://?_src_=holder;[];change_lag_switch=[]'><b>[]</b></a> - <span style='font-size:80%'>trait applies to speaker</span><br/>", token, DISABLE_RUNECHAT, on_off(DISABLE_RUNECHAT)));
        Dm.append(dat, Dm.text("Disable dead runechat: <a href='byond://?_src_=holder;[];change_lag_switch=[]'><b>[]</b></a> - <span style='font-size:80%'>trait applies to speaker</span><br/>", token, DISABLE_DEAD_RUNECHAT, on_off(DISABLE_DEAD_RUNECHAT)));
        Dm.append(dat, Dm.text("Disable examine icons: <a href='byond://?_src_=holder;[];change_lag_switch=[]'><b>[]</b></a> - <span style='font-size:80%'>trait applies to examiner</span><br/>", token, DISABLE_USR_ICON2HTML, on_off(DISABLE_USR_ICON2HTML)));
        Dm.append(dat, Dm.text("Disable parallax: <a href='byond://?_src_=holder;[];change_lag_switch=[]'><b>[]</b></a> - <span style='font-size:80%'>trait applies to character</span><br />", token, DISABLE_PARALLAX, on_off(DISABLE_PARALLAX)));
        Dm.append(dat, Dm.text("Disable footsteps: <a href='byond://?_src_=holder;[];change_lag_switch=[]'><b>[]</b></a> - <span style='font-size:80%'>trait applies to character</span><br />", token, DISABLE_FOOTSTEPS, on_off(DISABLE_FOOTSTEPS)));
        Dm.append(dat, "</body></html>");
        ClientSeam.Browse(user, dat.Join(""), "window=lag_switch_panel;size=420x480"); // user << browse(...)
        await DmTask.CompletedTask;
    }
}
