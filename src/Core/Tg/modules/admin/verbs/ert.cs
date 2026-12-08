// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/ert.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file except the preview picture (makeERTPreviewIcon and equipAntagOnDummy: the settings window's picture of the team). DEVIATION(DV1035):
// present_pref_like_picker (one settings window) becomes one tgui prompt per setting in the window's order, as Spawn Object-Mob's does;
// the settings a template sets (makeERTTemplateModified) are applied as soon as the template is chosen. The experienced leader is the
// most experienced of the volunteers by living playtime (tg sorts the volunteers by their mob references and picks among the first
// three), the spawn points are taken in turn and wrap (tg's index runs one past the last), a volunteer who has left is skipped, and the
// team size, the mission and the poll text are bounded.

// tg: code/modules/admin/verbs/ert.dm:266  ADMIN_VERB(summon_ert, R_FUN, "Summon ERT", ...)
public partial class datum_admin_verb_summon_ert : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        message_admins(Dm.text("[] is creating a CentCom response team...", key_name_admin(user)));
        if (Dm.truthy(await user.holder.make_emergency_response_team()))
            log_admin(Dm.text("[] created a CentCom response team.", key_name(user)));
        else
            log_admin(Dm.text("[] failed to create a CentCom response team.", key_name(user)));
    }
}

public partial class datum_admins
{
    /// If we spawn an ERT with the "choose experienced leader" option, select the leader from the top X playtimes
    // tg: code/modules/admin/verbs/ert.dm:1  #define ERT_EXPERIENCED_LEADER_CHOOSE_TOP 3
    private const int ERT_EXPERIENCED_LEADER_CHOOSE_TOP = 3;

    // the longest team and the longest texts the prompts take
    private const int ERT_MAX_TEAM_SIZE = 50, ERT_MAX_TEXT = 500;

    private static string yes_no(float value) => Dm.truthy(value) ? "Yes" : "No";

    // tg: code/modules/admin/verbs/ert.dm:11
    public virtual DmList makeERTTemplateModified(DmList settings = null)
    {
        DmList dot = settings;
        object template = ((DmList)((DmList)settings["mainsettings"])["template"])["value"];
        if (template == null)
            return dot;
        if (!ispath(template))
            template = text2path(Dm.str(template));
        if (!ispath(template, typeof(datum_ert)))
            return dot;
        var newtemplate = Dm.@new((Type)template) as datum_ert;
        DmList main = (DmList)settings["mainsettings"];
        ((DmList)main["teamsize"])["value"] = newtemplate.teamsize;
        ((DmList)main["mission"])["value"] = newtemplate.mission;
        ((DmList)main["polldesc"])["value"] = newtemplate.polldesc;
        ((DmList)main["open_armory"])["value"] = yes_no(newtemplate.opendoors);
        ((DmList)main["leader_experience"])["value"] = yes_no(newtemplate.leader_experience);
        ((DmList)main["random_names"])["value"] = yes_no(newtemplate.random_names);
        ((DmList)main["spawn_admin"])["value"] = yes_no(newtemplate.spawn_admin);
        ((DmList)main["use_custom_shuttle"])["value"] = yes_no(newtemplate.use_custom_shuttle);
        return dot;
    }

    // One setting of the picker: a text or a number is typed, a boolean is Yes or No, a type is picked among the types of its list, as tg's
    // picker does (datums/browser.dm:409-430). Null: the admin cancelled.
    private async DmTask<object> ask_ert_setting(DmList setting)
    {
        string desc = Dm.str(setting["desc"]);
        object value = setting["value"];
        switch (Dm.str(setting["type"]))
        {
            case "datum":
            {
                // the picker keeps the old value when nothing is picked
                Type path = (Type)setting["path"];
                var types = Dm.list();
                foreach (Type type in Dm.each_cast<Type>(subtypesof(path) as DmList))
                {
                    // the response teams are data only; a mob type whose code is not translated would run its parent's
                    if (path != typeof(datum_ert) && Attribute.IsDefined(type, typeof(DmGeneratedOnlyAttribute), inherit: false))
                        continue;
                    types.Add(type);
                }
                return await pick_closest_path(null, make_types_fancy(types) as DmList) ?? value ?? ""; // a species left unset is still an answer
            }
            case "number":
                return await tgui_input_number(owner, desc, "Customize ERT", value, ERT_MAX_TEAM_SIZE, 1, round_value: TRUE);
            case "boolean":
                return await tgui_alert(owner, Dm.text("[] (now [])", desc, value), "Customize ERT", Dm.list("Yes", "No"));
            default:
                return await tgui_input_text(owner, desc, "Customize ERT", Dm.str(value), max_length: ERT_MAX_TEXT);
        }
    }

    // tg: code/modules/admin/verbs/ert.dm:53
    public virtual async DmTask<object> make_emergency_response_team(Type ertemplate_type = null)
    {
        datum_ert ertemplate;
        if (ertemplate_type != null)
            ertemplate = await Dm.new_async(ertemplate_type) as datum_ert;
        else
            ertemplate = await Dm.new_async(typeof(datum_ert_centcom_official)) as datum_ert;

        object human_authority_setting = config.Get(typeof(datum_config_entry_string_human_authority));

        DmList settings = Dm.list(
            Dm.kv("mainsettings", Dm.list(
                Dm.kv("template", Dm.list(Dm.kv("desc", "Template"), Dm.kv("type", "datum"), Dm.kv("path", typeof(datum_ert)), Dm.kv("value", ertemplate.GetType()))),
                Dm.kv("teamsize", Dm.list(Dm.kv("desc", "Team Size"), Dm.kv("type", "number"), Dm.kv("value", ertemplate.teamsize))),
                Dm.kv("mission", Dm.list(Dm.kv("desc", "Mission"), Dm.kv("type", "string"), Dm.kv("value", ertemplate.mission))),
                Dm.kv("polldesc", Dm.list(Dm.kv("desc", "Ghost poll description"), Dm.kv("type", "string"), Dm.kv("value", ertemplate.polldesc))),
                Dm.kv("enforce_human", Dm.list(Dm.kv("desc", "Enforce human authority"), Dm.kv("type", "boolean"), Dm.kv("value", Dm.eq(human_authority_setting, HUMAN_AUTHORITY_ENFORCED) ? "Yes" : "No"))),
                Dm.kv("open_armory", Dm.list(Dm.kv("desc", "Open armory doors"), Dm.kv("type", "boolean"), Dm.kv("value", yes_no(ertemplate.opendoors)))),
                Dm.kv("leader_experience", Dm.list(Dm.kv("desc", "Pick an experienced leader"), Dm.kv("type", "boolean"), Dm.kv("value", yes_no(ertemplate.leader_experience)))),
                Dm.kv("random_names", Dm.list(Dm.kv("desc", "Randomize names"), Dm.kv("type", "boolean"), Dm.kv("value", yes_no(ertemplate.random_names)))),
                Dm.kv("spawn_admin", Dm.list(Dm.kv("desc", "Spawn yourself as briefing officer"), Dm.kv("type", "boolean"), Dm.kv("value", yes_no(ertemplate.spawn_admin)))),
                Dm.kv("use_custom_shuttle", Dm.list(Dm.kv("desc", "Use the ERT's custom shuttle (if it has one)"), Dm.kv("type", "boolean"), Dm.kv("value", yes_no(ertemplate.use_custom_shuttle)))),
                Dm.kv("mob_type", Dm.list(Dm.kv("desc", "Base Species"), Dm.kv("type", "datum"), Dm.kv("path", typeof(mob_living_carbon_human)), Dm.kv("value", ertemplate.mob_type))))));

        DmList prefs = (DmList)settings["mainsettings"];
        bool cancelled = false;
        foreach (object key in Dm.each(prefs.Copy()))
        {
            var setting = (DmList)prefs[key];
            object answer = await ask_ert_setting(setting);
            if (answer == null) // the window's button was not "OK"
            {
                cancelled = true;
                break;
            }
            setting["value"] = answer;
            if (Dm.eq(key, "template"))
                makeERTTemplateModified(settings); // the callback of the template
        }

        if (cancelled)
        {
            message_admins(Dm.text("[] changed [] mind and didn't create a CentCom response team.", key_name_admin(owner), owner.p_their()));
            return FALSE;
        }

        object templtype = ((DmList)prefs["template"])["value"];
        if (!ispath(templtype))
            templtype = text2path(Dm.str(templtype)); // new text2path ... doesn't compile in 511
        if (!ispath(templtype, typeof(datum_ert)))
            return FALSE;

        if (ertemplate.GetType() != (Type)templtype)
            ertemplate = await Dm.new_async((Type)templtype) as datum_ert;

        ertemplate.teamsize = Math.Clamp(Dm.num(((DmList)prefs["teamsize"])["value"]), 1, ERT_MAX_TEAM_SIZE);
        ertemplate.mission = Dm.str(((DmList)prefs["mission"])["value"]);
        ertemplate.polldesc = Dm.str(((DmList)prefs["polldesc"])["value"]);
        ertemplate.enforce_human = Dm.eq(((DmList)prefs["enforce_human"])["value"], "Yes") ? TRUE : FALSE; // these next 6 are effectively toggles
        ertemplate.opendoors = Dm.eq(((DmList)prefs["open_armory"])["value"], "Yes") ? TRUE : FALSE;
        ertemplate.leader_experience = Dm.eq(((DmList)prefs["leader_experience"])["value"], "Yes") ? TRUE : FALSE;
        ertemplate.random_names = Dm.eq(((DmList)prefs["random_names"])["value"], "Yes") ? TRUE : FALSE;
        ertemplate.spawn_admin = Dm.eq(((DmList)prefs["spawn_admin"])["value"], "Yes") ? TRUE : FALSE;
        ertemplate.use_custom_shuttle = Dm.eq(((DmList)prefs["use_custom_shuttle"])["value"], "Yes") ? TRUE : FALSE;
        object mob_type = ((DmList)prefs["mob_type"])["value"];
        ertemplate.mob_type = ispath(mob_type, typeof(mob_living_carbon_human)) ? (Type)mob_type : null;

        DmList spawn_points = GLOB.emergencyresponseteamspawn;

        var candidates = await SSpolling.poll_ghost_candidates(Dm.text("Do you wish to be considered for []?", span_notice(Dm.str(ertemplate.polldesc))), check_jobban: "deathsquad", alert_pic: typeof(obj_item_card_id_advanced_centcom_ert_commander), role_name_text: "emergency response team") as DmList;

        if (!Dm.truthy(length(candidates)))
        {
            message_admins(Dm.text("[] tried to create a CentCom response team but [] didn't find any candidates.", key_name_admin(owner), owner.p_they()));
            return FALSE;
        }

        // This list will take priority over spawn_points if not empty
        DmList spawn_turfs = Dm.list();

        // Takes precedence over spawn_points[1] if not null
        turf brief_spawn = null;

        if (Dm.truthy(ertemplate.use_custom_shuttle) && ertemplate.ert_template != null)
        {
            to_chat(owner.mob, span_boldnotice("Attempting to spawn ERT custom shuttle, this may take a few seconds..."));
            var ship = await Dm.new_async(ertemplate.ert_template) as datum_map_template_shuttle;
            float x = rand(TRANSITIONEDGE, world.maxx - TRANSITIONEDGE - ship.width);
            float y = rand(TRANSITIONEDGE, world.maxy - TRANSITIONEDGE - ship.height);
            float z = SSmapping.empty_space.z_value;
            var located_turf = locate(x, y, z) as turf;
            if (located_turf == null)
                throw Dm.CRASH("ERT shuttle found no place to load in", "code/modules/admin/verbs/ert.dm", 126);

            if (!Dm.truthy(await ship.load(located_turf)))
                throw Dm.CRASH("Loading ERT shuttle failed!", "code/modules/admin/verbs/ert.dm", 129);

            DmList shuttle_turfs = ship.get_affected_turfs(located_turf) as DmList;

            foreach (turf affected_turf in Dm.each<turf>(shuttle_turfs))
            {
                foreach (obj_effect_landmark_ert_shuttle_spawn spawner in Dm.each<obj_effect_landmark_ert_shuttle_spawn>(affected_turf.contents))
                    spawn_turfs.Add(get_turf(spawner));

                if (brief_spawn == null)
                    brief_spawn = get_turf(Dm.each<obj_effect_landmark_ert_shuttle_brief_spawn>(affected_turf.contents).FirstOrDefault());
            }

            if (!Dm.truthy(length(spawn_turfs)))
            {
                stack_trace("ERT shuttle loaded but found no spawn points, placing the ERT at wherever inside the shuttle instead.", file: "code/modules/admin/verbs/ert.dm", line: 144);

                foreach (turf_open_floor open_turf in Dm.each<turf_open_floor>(shuttle_turfs))
                {
                    if (!Dm.truthy(is_safe_turf(open_turf)))
                        continue;
                    spawn_turfs.Add(open_turf);
                }
            }
        }

        if (!Dm.truthy(length(spawn_turfs)) && !Dm.truthy(length(spawn_points)))
        {
            // tg indexes the empty list of spawn points
            message_admins(Dm.text("[] tried to create a CentCom response team but the map has no response team spawn points.", key_name_admin(owner)));
            return FALSE;
        }

        if (Dm.truthy(ertemplate.spawn_admin))
        {
            if (isobserver(owner.mob))
            {
                var admin_officer = await Dm.new_async(typeof(mob_living_carbon_human), brief_spawn ?? (turf)(Dm.truthy(length(spawn_points)) ? spawn_points[1] : spawn_turfs[1])) as mob_living_carbon_human;
                object chosen_outfit = owner.prefs?.read_preference(typeof(datum_preference_choiced_brief_outfit));
                owner.prefs.safe_transfer_prefs_to(admin_officer, is_antag: TRUE);
                await admin_officer.equipOutfit(chosen_outfit);
                admin_officer.PossessByPlayer(owner.mob.key);
            }
            else
                to_chat(owner.mob, span_warning("Could not spawn you in as briefing officer as you are not a ghost!"));
        }

        //Pick the (un)lucky players
        float numagents = Math.Min(ertemplate.teamsize, length(candidates));

        //Create team
        var ert_team = await Dm.new_async(ertemplate.team) as datum_team_ert;
        if (Dm.truthy(ertemplate.rename_team))
            ert_team.name = Dm.str(ertemplate.rename_team);

        //Assign team objective
        var missionobj = await Dm.new_async(typeof(datum_objective)) as datum_objective;
        missionobj.team = ert_team;
        missionobj.explanation_text = ertemplate.mission;
        missionobj.completed = TRUE;
        ert_team.objectives.Add(missionobj);
        ert_team.mission = missionobj;

        mob_dead_observer earmarked_leader;
        bool leader_spawned = false; // just in case the earmarked leader disconnects or becomes unavailable, we can try giving leader to the last guy to get chosen

        if (Dm.truthy(ertemplate.leader_experience))
        {
            // pick from the top ERT_EXPERIENCED_LEADER_CHOOSE_TOP contenders in playtime
            var contenders = Dm.each_cast<mob_dead_observer>(candidates)
                .OrderByDescending(potential_leader => Dm.num(potential_leader.client?.get_exp_living(TRUE)))
                .Take(ERT_EXPERIENCED_LEADER_CHOOSE_TOP).ToList();
            earmarked_leader = contenders.Count > 0 ? contenders[(int)rand(0, contenders.Count - 1)] : null;
        }
        else
            earmarked_leader = pick(candidates) as mob_dead_observer;

        int spawn_index = 0;
        while (numagents > 0 && length(candidates) > 0)
        {
            turf spawnloc;
            if (Dm.truthy(length(spawn_turfs)))
                spawnloc = pick(spawn_turfs) as turf;
            else
            {
                spawnloc = spawn_points[(spawn_index % length(spawn_points)) + 1] as turf;
                spawn_index++;
            }

            var chosen_candidate = earmarked_leader ?? pick(candidates) as mob_dead_observer; // this way we make sure that our leader gets chosen
            Dm.remove(ref candidates, chosen_candidate);
            if (chosen_candidate?.client == null || chosen_candidate.key == null)
            {
                // a volunteer who left while the others were picked
                if (chosen_candidate == earmarked_leader)
                    earmarked_leader = null;
                continue;
            }

            //Spawn the body
            mob_living_carbon_human ert_operative;
            if (ertemplate.mob_type != null)
                ert_operative = await Dm.new_async(ertemplate.mob_type, spawnloc) as mob_living_carbon_human;
            else
            {
                ert_operative = await Dm.new_async(typeof(mob_living_carbon_human), spawnloc) as mob_living_carbon_human;
                chosen_candidate.client.prefs.safe_transfer_prefs_to(ert_operative, is_antag: TRUE);
            }
            ert_operative.PossessByPlayer(chosen_candidate.key);

            if (Dm.truthy(ertemplate.enforce_human) || !Dm.truthy(Dm.bitand(((datum_species)ert_operative.dna.species).changesource_flags, ERT_SPAWN)))
                ert_operative.set_species(typeof(datum_species_human));

            //Give antag datum
            datum_antagonist_ert ert_antag;

            if (chosen_candidate == earmarked_leader || (numagents == 1 && !leader_spawned))
            {
                ert_antag = await Dm.new_async(ertemplate.leader_role) as datum_antagonist_ert;
                earmarked_leader = null;
                leader_spawned = true;
            }
            else
            {
                var role_type = ertemplate.roles[((int)(numagents - 1) % length(ertemplate.roles)) + 1] as Type;
                ert_antag = await Dm.new_async(role_type) as datum_antagonist_ert;
            }
            ert_antag.random_names = ertemplate.random_names;

            await ert_operative.mind.add_antag_datum(ert_antag, ert_team);
            ert_operative.mind.set_assigned_role(SSjob.get_job_type(ert_antag.ert_job_path) as datum_job);

            //Logging and cleanup
            ert_operative.log_message(Dm.text("has been selected as \\a [].", ert_antag.name), LOG_GAME);
            numagents--;
        }

        //Open the Armory doors
        if (Dm.truthy(ertemplate.opendoors))
        {
            foreach (obj_machinery_door_poddoor_ert door in Dm.each_cast<obj_machinery_door_poddoor_ert>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_door_poddoor_ert)) as DmList))
                await door.open();
        }

        message_admins(Dm.text("[] created a CentCom response team.", key_name_admin(owner)));
        message_admins(Dm.text("[] has spawned with the mission: []", capitalize(ertemplate.polldesc), ertemplate.mission));
        return TRUE;
    }
}
