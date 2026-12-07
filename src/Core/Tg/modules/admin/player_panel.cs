// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/player_panel.dm, the show_player_panel verb's page
// (code/modules/admin/verbs/admingame.dm:4) and the helpers they call. The two windows' datums are the port's own (DV912): they
// stand for the verbs' HTML pages.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_player_panel))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_players_panel))]

namespace Anomaly.Core.Tg;

public static partial class GlobalProcs
{
    // tg: code/__HELPERS/mobs.dm:450
    public static DmList sort_mobs()
    {
        DmList moblist = Dm.list();
        DmList sortmob = sort_names(GLOB.mob_list) as DmList;
        foreach (mob_living_silicon_ai mob_to_sort in Dm.each<mob_living_silicon_ai>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_eye mob_to_sort in Dm.each<mob_eye>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_living_silicon_pai mob_to_sort in Dm.each<mob_living_silicon_pai>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_living_silicon_robot mob_to_sort in Dm.each<mob_living_silicon_robot>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_living_carbon_human mob_to_sort in Dm.each<mob_living_carbon_human>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_living_brain mob_to_sort in Dm.each<mob_living_brain>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_living_carbon_alien mob_to_sort in Dm.each<mob_living_carbon_alien>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_dead_observer mob_to_sort in Dm.each<mob_dead_observer>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_dead_new_player mob_to_sort in Dm.each<mob_dead_new_player>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_living_basic_slime mob_to_sort in Dm.each<mob_living_basic_slime>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_living_simple_animal mob_to_sort in Dm.each<mob_living_simple_animal>(sortmob))
            moblist.Add(mob_to_sort);
        foreach (mob_living_basic mob_to_sort in Dm.each<mob_living_basic>(sortmob))
        {
            // slimes are basic mobs too: they were added above (tg adds them a second time, then skips them)
            moblist.Add(mob_to_sort);
        }
        return moblist;
    }

    //probably a bit iffy - will hopefully figure out a better solution
    // tg: code/modules/admin/holder2.dm:485
    public static object check_if_greater_rights_than(client other = null)
    {
        if (usr?.client != null)
        {
            if (usr.client.holder != null)
            {
                if (other == null || other.holder == null)
                    return TRUE;
                return usr.client.holder.check_if_greater_rights_than_holder(other.holder);
            }
        }
        return FALSE;
    }

    // tg: code/modules/admin/admin.dm:117
    public static DmList kick_clients_in_lobby(object message = null, float? kick_only_afk = null)
    {
        kick_only_afk ??= 0;
        DmList kicked_client_names = Dm.list();
        foreach (client C in Dm.each_cast<client>(GLOB.clients.Copy()))
        {
            if (isnewplayer(C.mob))
            {
                if (Dm.truthy(kick_only_afk) && !Dm.truthy(C.is_afk())) //Ignore clients who are not afk
                    continue;
                if (Dm.truthy(message))
                    to_chat(C, message, confidential: TRUE);
                kicked_client_names.Add(Dm.text("[]", C.key));
                qdel(C);
            }
        }
        return kicked_client_names;
    }
}

public partial class client
{
    /// Attempts to make the client orbit the given object, for administrative purposes.
    /// If they are not an observer, will try to aghost them.
    // tg: code/modules/client/client_procs.dm:1232
    public virtual async DmTask admin_follow(atom_movable target = null)
    {
        if (!isobserver(mob))
        {
            await SSadmin_verbs.dynamic_invoke_verb(this, typeof(datum_admin_verb_admin_ghost));
            if (!isobserver(mob))
                return;
        }

        var observer = (mob_dead_observer)mob;
        await observer.ManualFollow(target);
    }
}

public partial class datum_admins
{
    /// <summary>The admin's open individual player panels by REF of the mob (DV912), so the verb and the Find Updated Panel link reuse a window as tg's browser id does.</summary>
    public Dictionary<string, datum_player_panel> player_panels = new();

    /// <summary>The admin's Player Panel list window (DV912), kept so the verb updates one window as tg's browser id does.</summary>
    public datum_players_panel players_panel;

    // tg: code/modules/admin/player_panel.dm:1
    public virtual async DmTask player_panel_new() //The new one
    {
        if (!Dm.truthy(check_rights(0)))
            return;
        log_admin(Dm.text("[] checked the player panel.", key_name(usr)));
        // DEVIATION(DV912): the page (browser "players", 600x480) is the client's PlayersPanel window; opening it again refreshes it
        players_panel ??= Dm.@new<datum_players_panel>(owner);
        players_panel.owner = owner; // the holder outlives a reconnect; the window belongs to the client that opened it
        await players_panel.ui_interact(owner.mob);
    }
}

public partial class datum_admin_verb_cmd_player_panel : datum_admin_verb
{
    // tg: code/modules/admin/verbs/admingame.dm:1  ADMIN_VERB(cmd_player_panel, R_ADMIN, "Player Panel", ...)
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.player_panel_new();
    }
}

/// <summary>
/// DEVIATION(DV912): the Player Panel list (tgui interface "PlayersPanel"): tg's rows (the page's hidden spans: name, real name, key,
/// job, last IP, antagonist flag, old names, ref) as data, the page's search box as a client-side filter over <c>filter</c> (tg's
/// filter_data), and the row links (PP, N, VV, SP, TP, BP, PM, SM, FLW, LOGS, Check antagonists, the lobby kicks) as the href_list
/// of tg's Topic procs. The rows are all listed (tg shows a row's links on hover).
/// </summary>
[DmPath("/datum/players_panel")]
public partial class datum_players_panel : datum
{
    /// <summary>The client the window belongs to.</summary>
    public client owner;

    [DmParams("owner")]
    public override async DmTask New(params object[] __extra)
    {
        owner = Dm.arg<client>(__extra, 0);
        await DmTask.CompletedTask;
    }

    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "PlayersPanel");
            ui.set_autoupdate(FALSE); // tg's page is drawn once; the verb draws it again
            await ui.open();
        }
        return null;
    }

    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // tg: code/modules/admin/player_panel.dm:178: the job of a mob as the page prints it
    private static string job_of(mob M)
    {
        string M_job = "";
        if (isliving(M))
        {
            if (iscarbon(M)) //Carbon stuff
            {
                if (ishuman(M) && Dm.truthy(M.job))
                    M_job = Dm.str(M.job);
                else if (HAS_TRAIT(M, TRAIT_LESSER_HUMANOID))
                    M_job = "Monkey";
                else if (isalien(M)) //aliens
                    M_job = islarva(M) ? "Alien larva" : ROLE_ALIEN;
                else
                    M_job = "Carbon-based";
            }
            else if (issilicon(M)) //silicon
            {
                if (isAI(M))
                    M_job = "AI";
                else if (ispAI(M))
                    M_job = ROLE_PAI;
                else if (iscyborg(M))
                    M_job = "Cyborg";
                else
                    M_job = "Silicon-based";
            }
            else if (isanimal_or_basicmob(M)) //simple animals
            {
                if (M is mob_living_basic_pet_dog_corgi)
                    M_job = "Corgi";
                else if (isslime(M))
                    M_job = "slime";
                else
                    M_job = "Animal";
            }
            else
                M_job = "Living";
        }
        else if (isnewplayer(M))
            M_job = "New player";
        else if (isobserver(M))
        {
            var O = (mob_dead_observer)M;
            M_job = Dm.truthy(O.started_as_observer) ? "Observer" : "Ghost"; //Did they get BTFO or are they just not trying?
        }
        return M_job;
    }

    // player_panel.dm:156-241: one row per mob with a ckey (the text is not HTML-encoded: the window draws plain text)
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList rows = Dm.list();
        foreach (mob M in Dm.each_cast<mob>(sort_mobs()))
        {
            if (!Dm.truthy(M.ckey))
                continue;
            string M_job = job_of(M);
            string M_key = Dm.text("[]", M.key);
            string M_ip_address = M.lastKnownIP == null ? "+localhost+" : Dm.text("[]", M.lastKnownIP);
            string M_name = Dm.text("[]", M.name);
            string M_rname = Dm.text("[]", M.real_name);
            string M_rname_as_key = Dm.text("[]", ckey(M.real_name)); // so you can ignore punctuation
            if (M_rname == M_rname_as_key)
                M_rname_as_key = null;

            string previous_names_string = "";
            if (M.persistent_client != null)
            {
                DmList previous_names = Dm.list();
                foreach (object previous_name in Dm.each(M.persistent_client.played_names))
                    previous_names.Add(Dm.text("[] ([])", previous_name, M.persistent_client.played_names[previous_name]));
                previous_names_string = previous_names.Join("; ");
            }

            DmList row = Dm.list(
                Dm.kv("ref", REF(M)),
                Dm.kv("name", M_name),
                Dm.kv("rname", M_rname),
                Dm.kv("key", M_key),
                Dm.kv("job", M_job),
                Dm.kv("ip", M_ip_address),
                Dm.kv("antag", Dm.truthy(M.is_antag(NONE))),
                Dm.kv("old_names", previous_names_string),
                Dm.kv("filter", Dm.text("[] [] [] [] [] []", M_name, M_rname, M_rname_as_key, M_key, M_job, previous_names_string)),
                Dm.kv("borg", M_job == "Cyborg"));
            rows.Add(Dm.list(row));
        }
        await DmTask.CompletedTask;
        return Dm.list(Dm.kv("players", rows));
    }

    // The page's links; a row's ref comes from the window and is checked by the Topic proc it reaches, as tg's link would be
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot) || owner?.holder == null)
            return null;

        DmList href_list = Dm.list();
        href_list["admin_token"] = GLOB.href_token; // HrefToken()
        href_list["_src_"] = "holder";
        string target = @params?["ref"] as string;
        var target_mob = Dm.locate_ref(target) as mob;
        switch (action as string)
        {
            case "pp":
                href_list["adminplayeropts"] = target;
                break;
            case "notes":
                href_list["showmessageckey"] = target_mob?.ckey;
                break;
            case "vv":
                href_list["_src_"] = "vars";
                href_list["Vars"] = target;
                await owner.view_var_Topic(Dm.list2params(href_list), href_list, null);
                return TRUE;
            case "skill":
                href_list["skill"] = target;
                break;
            case "traitor":
                href_list["traitor"] = target;
                break;
            case "borgpanel":
                href_list["borgpanel"] = target;
                break;
            case "pm":
                // <a href='byond://?priv_msg=ckey'> is the client's Topic, not the holder's
                if (target_mob != null)
                    await owner.cmd_admin_pm(Dm.text("[]", target_mob.ckey), null);
                return TRUE;
            case "subtle":
                href_list["subtlemessage"] = target;
                break;
            case "follow":
                href_list["adminplayerobservefollow"] = target;
                break;
            case "logs":
                href_list["individuallog"] = target;
                break;
            case "check_antagonist":
                href_list["check_antagonist"] = "1";
                break;
            case "kick_lobby":
                href_list["kick_all_from_lobby"] = "1";
                href_list["afkonly"] = Dm.truthy(@params?["afkonly"]) ? "1" : "0";
                break;
            default:
                return null;
        }
        await owner.holder.Topic(Dm.list2params(href_list), href_list);
        return TRUE;
    }
}

/// <summary>
/// DEVIATION(DV912): one individual player panel (tgui interface "PlayerPanel"): tg's page of show_player_panel as data (the header,
/// rank and playtime, Heal, the account lines, the link groups and the mute colours) and its links as the href_list of tg's Topic
/// procs. The window sends only the link's name (and a mute, transformation or related-accounts kind); the server builds the href
/// from the panel's mob, so a window cannot aim a link at another mob.
/// </summary>
[DmPath("/datum/player_panel")]
public partial class datum_player_panel : datum
{
    /// <summary>The client the window belongs to.</summary>
    public client owner;

    /// <summary>The mob the panel is about.</summary>
    public mob player;

    [DmParams("owner", "player")]
    public override async DmTask New(params object[] __extra)
    {
        owner = Dm.arg<client>(__extra, 0);
        player = Dm.arg<mob>(__extra, 1);
        await DmTask.CompletedTask;
    }

    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "PlayerPanel");
            ui.set_autoupdate(FALSE); // tg's page is drawn once; its Find Updated Panel link opens another
            await ui.open();
        }
        return null;
    }

    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // a closed window lets the panel and its mob go: the holder's table would otherwise keep both until the next Show Player Panel
    public override void ui_close(mob user = null)
    {
        owner?.holder?.player_panels.Remove(Dm.str(REF(player)));
    }

    // admingame.dm:12-150
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        mob p = player;
        if (p == null || QDELETED(p))
            return Dm.list(Dm.kv("gone", TRUE));

        client c = p.client;
        DmList d = Dm.list(
            Dm.kv("ref", REF(p)),
            Dm.kv("title", Dm.text("Options for []", p.key)),
            Dm.kv("name", Dm.text("[]", p)),
            Dm.kv("key", Dm.text("[]", p.key)),
            Dm.kv("ckey", Dm.text("[]", p.ckey)),
            Dm.kv("has_client", c != null),
            Dm.kv("newplayer", isnewplayer(p)),
            Dm.kv("mob_type", Dm.text("[]", p.type)),
            Dm.kv("has_mind", p.mind != null),
            Dm.kv("cyborg", iscyborg(p)),
            Dm.kv("human_mind", ishuman(p) && p.mind != null),
            Dm.kv("observer", isobserver(p)),
            Dm.kv("human", ishuman(p) && !HAS_TRAIT(p, TRAIT_LESSER_HUMANOID)),
            Dm.kv("monkey", HAS_TRAIT(p, TRAIT_LESSER_HUMANOID)),
            Dm.kv("ai", isAI(p)));

        if (c != null)
        {
            d["client_name"] = Dm.text("[]", c);
            d["rank"] = c.holder != null ? Dm.text("[]", c.holder.rank_names()) : "Player";
            d["rank_action"] = Dm.truthy(GLOB.admin_datums[c.ckey]) || Dm.truthy(GLOB.deadmins[c.ckey]) ? "rank" : "add";
            if (Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_tracking))))
                d["exp"] = Dm.text("[]", c.get_exp_living(FALSE));
            d["first_seen"] = Dm.text("[]", c.player_join_date);
            d["account_registered"] = Dm.text("[]", c.account_join_date);
            d["centcom"] = Dm.truthy(config.Get(typeof(datum_config_entry_string_centcom_ban_db)));
            string full_version = "Unknown";
            if (Dm.truthy(c.byond_version))
                full_version = Dm.text("[].[]", c.byond_version, Dm.truthy(c.byond_build) ? c.byond_build : "xxx");
            d["byond_version"] = full_version;
            d["muted"] = c.prefs.muted;
            if (p.persistent_client != null)
            {
                DmList previous_names = Dm.list();
                foreach (object previous_name in Dm.each(p.persistent_client.played_names))
                    previous_names.Add(Dm.text("[] ([])", previous_name, p.persistent_client.played_names[previous_name]));
                d["old_names"] = previous_names.Join("; ");
            }
        }
        return d;
    }

    // The page's links. action -> (the holder Topic key, what the key's value is): the mob's REF unless noted
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot) || owner?.holder == null || player == null || QDELETED(player))
            return null;

        mob p = player;
        string REFp = Dm.str(REF(p));
        DmList href_list = Dm.list();
        href_list["admin_token"] = GLOB.href_token; // HrefToken()
        href_list["_src_"] = "holder";
        string kind = @params?["kind"] as string;
        switch (action as string)
        {
            case "editrights":
                href_list["editrights"] = Dm.truthy(GLOB.admin_datums[p.client?.ckey]) || Dm.truthy(GLOB.deadmins[p.client?.ckey]) ? "rank" : "add";
                href_list["key"] = p.key;
                break;
            case "getplaytimewindow":
            case "revive":
            case "traitor":
            case "skill":
            case "initmind":
            case "borgpanel":
            case "subtlemessage":
            case "HeadsetMessage":
            case "adminplayerobservefollow":
            case "boot2":
            case "sendtoprison":
            case "sendbacktolobby":
            case "jumpto":
            case "getmob":
            case "sendmob":
            case "narrateto":
            case "playsoundto":
            case "languagemenu":
            case "rpreminder":
            case "makeai":
            case "forcespeech":
            case "applyquirks":
            case "tdome1":
            case "tdome2":
            case "tdomeadmin":
            case "tdomeobserve":
            case "admincommend":
                href_list[(string)action] = REFp;
                break;
            case "ppbyckey":
                href_list["ppbyckey"] = p.ckey;
                href_list["ppbyckeyorigmob"] = REFp;
                break;
            case "centcomlookup":
                href_list["centcomlookup"] = p.client?.ckey;
                break;
            case "showrelatedacc":
                if (p.client == null || (kind != "cid" && kind != "ip"))
                    return null;
                href_list["showrelatedacc"] = kind;
                href_list["client"] = REF(p.client);
                break;
            case "vv":
                href_list["_src_"] = "vars";
                href_list["Vars"] = REFp;
                await owner.view_var_Topic(Dm.list2params(href_list), href_list, null);
                return TRUE;
            case "pm":
                // <a href='byond://?priv_msg=ckey'> is the client's Topic, not the holder's
                await owner.cmd_admin_pm(Dm.text("[]", p.ckey), null);
                return TRUE;
            case "individuallog":
                href_list["individuallog"] = REFp;
                href_list["log_src"] = Dm.truthy(p.ckey) ? LOGSRC_CKEY : LOGSRC_MOB; //Default to client logs if available
                break;
            case "newbankey":
                href_list["newbankey"] = p.key;
                if (p.client != null)
                {
                    href_list["newbanip"] = p.client.address;
                    href_list["newbancid"] = p.client.computer_id;
                }
                break;
            case "showmessageckey":
                href_list["showmessageckey"] = p.ckey;
                break;
            case "mute":
            {
                int mute_type = (int)Dm.num(@params?["mute_type"]);
                if (p.client == null || (mute_type != MUTE_IC && mute_type != MUTE_OOC && mute_type != MUTE_PRAY && mute_type != MUTE_ADMINHELP
                    && mute_type != MUTE_INTERNET_REQUEST && mute_type != MUTE_DEADCHAT && mute_type != MUTE_ALL))
                    return null;
                href_list["mute"] = p.ckey;
                href_list["mute_type"] = mute_type;
                break;
            }
            case "simplemake":
                if (kind != "observer" && kind != "human" && kind != "monkey" && kind != "robot")
                    return null;
                href_list["simplemake"] = kind;
                href_list["mob"] = REFp;
                break;
            default:
                return null;
        }
        await owner.holder.Topic(Dm.list2params(href_list), href_list);
        // the panel's header and mute colours follow the change (tg's page is drawn again by the admin's next click)
        if (ui != null && (action as string) is "mute" or "revive" or "simplemake" or "makeai")
            await ui.send_full_update();
        return TRUE;
    }
}
