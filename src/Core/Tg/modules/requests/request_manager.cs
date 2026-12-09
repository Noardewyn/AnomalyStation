// Translated from tgstation (snapshot 1d99bd7f): code/modules/requests/request_manager.dm, code/modules/admin/verbs/requests.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1040):
// the window gets the newest REQUEST_VIEW_LIMIT requests, in the order they were made (a window's data has a wire cap, and a window over
// it is dropped), the request's additional information (a fax's paper) is not sent, an act whose id names no request says so (tg
// throws), and an act on a player who has left says so (tg runs it on null).

// tg: code/modules/requests/request_manager.dm:14  GLOBAL_DATUM_INIT(requests, /datum/request_manager, new)
public partial class datum_controller_global_vars : datum_controller
{
    // tg: code/modules/requests/request_manager.dm:14
    public datum_request_manager requests;

    // tg: code/modules/requests/request_manager.dm:14  (GLOBAL_MANAGED(requests, new /datum/request_manager), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalrequests()
    {
        requests = Dm.@new<datum_request_manager>();
        Dm.append(ref gvars_datum_init_order, "requests");
    }
}

/**
 * # Request Manager
 *
 * Handles all player requests (prayers, centcom requests, syndicate requests)
 * that occur in the duration of a round.
 */
// tg: code/modules/requests/request_manager.dm:22
public partial class datum_request_manager : datum
{
    // tg: code/modules/requests/request_manager.dm:1-12  the request types (#define, #undef at the file's end)
    public const string REQUEST_PRAYER = "request_prayer";
    public const string REQUEST_CENTCOM = "request_centcom";
    public const string REQUEST_SYNDICATE = "request_syndicate";
    public const string REQUEST_NUKE = "request_nuke";
    public const string REQUEST_FAX = "request_fax";
    public const string REQUEST_INTERNET_SOUND = "request_internet_sound";

    /// <summary>The newest requests the window gets.</summary>
    private const int REQUEST_VIEW_LIMIT = 500;

    /// Associative list of ckey -> list of requests
    // tg: code/modules/requests/request_manager.dm:24
    public DmList requests;

    /// List where requests can be accessed by ID
    // tg: code/modules/requests/request_manager.dm:26
    public DmList requests_by_id;

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        requests = Dm.list();
        requests_by_id = Dm.list();
    }

    // tg: code/modules/requests/request_manager.dm:28
    public override object Destroy(float? force = null)
    {
        foreach (object ckey in Dm.each(requests))
        {
            foreach (datum_request request in Dm.each_cast<datum_request>(requests[ckey] as DmList))
                qdel(request);
        }
        return base.Destroy(force);
    }

    /**
     * Used in the new client pipeline to catch when clients are reconnecting and need to have their
     * reference re-assigned to the 'owner' variable of any requests
     *
     * Arguments:
     * * C - The client who is logging in
     */
    // tg: code/modules/requests/request_manager.dm:39
    public virtual void client_login(client C = null)
    {
        if (!Dm.truthy(requests[C.ckey]))
            return;
        foreach (datum_request request in Dm.each_cast<datum_request>(requests[C.ckey] as DmList))
            request.owner = C;
    }

    /**
     * Used in the destroy client pipeline to catch when clients are disconnecting and need to have their
     * reference nulled on the 'owner' variable of any requests
     *
     * Arguments:
     * * C - The client who is logging out
     */
    // tg: code/modules/requests/request_manager.dm:52
    public virtual void client_logout(client C = null)
    {
        if (!Dm.truthy(requests[C.ckey]))
            return;
        foreach (datum_request request in Dm.each_cast<datum_request>(requests[C.ckey] as DmList))
            request.owner = null;
    }

    /**
     * Creates a request for a prayer, and notifies admins who have the sound notifications enabled when appropriate
     *
     * Arguments:
     * * C - The client who is praying
     * * message - The prayer
     * * is_chaplain - Boolean operator describing if the prayer is from a chaplain
     */
    // tg: code/modules/requests/request_manager.dm:66
    public virtual void pray(client C = null, object message = null, object is_chaplain = null)
    {
        request_for_client(C, REQUEST_PRAYER, message);
        foreach (client admin in Dm.each<client>(GLOB.admins))
        {
            if (Dm.truthy(is_chaplain) && Dm.truthy(Dm.bitand(get_chat_toggles(admin), CHAT_PRAYER)) && Dm.truthy(Dm.bitand(admin.prefs.toggles, SOUND_PRAYERS)))
                Dm.output_to(admin, sound(Dm.resource("sound/effects/pray.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
        }
    }

    /**
     * Creates a request for a Centcom message
     *
     * Arguments:
     * * C - The client who is sending the request
     * * message - The message
     */
    // tg: code/modules/requests/request_manager.dm:79
    public virtual void message_centcom(client C = null, object message = null)
    {
        request_for_client(C, REQUEST_CENTCOM, message);
    }

    /**
     * Creates a request for a Syndicate message
     *
     * Arguments:
     * * C - The client who is sending the request
     * * message - The message
     */
    // tg: code/modules/requests/request_manager.dm:89
    public virtual void message_syndicate(client C = null, object message = null)
    {
        request_for_client(C, REQUEST_SYNDICATE, message);
    }

    /**
     * Creates a request for the nuclear self destruct codes
     *
     * Arguments:
     * * C - The client who is sending the request
     * * message - The message
     */
    // tg: code/modules/requests/request_manager.dm:99
    public virtual void nuke_request(client C = null, object message = null)
    {
        request_for_client(C, REQUEST_NUKE, message);
    }

    /**
     * Creates a request for fax answer
     *
     * Arguments:
     * * requester - The client who is sending the request
     * * message - Paper with text.. some stamps.. and another things.
     */
    // tg: code/modules/requests/request_manager.dm:109
    public virtual void fax_request(client requester = null, object message = null, object additional_info = null)
    {
        request_for_client(requester, REQUEST_FAX, message, additional_info);
    }

    /**
     * Creates a request for a song
     *
     * Arguments:
     * * requester - The client who is sending the request
     * * message - The URL of the song
     */
    // tg: code/modules/requests/request_manager.dm:120
    public virtual void music_request(client requester = null, object message = null)
    {
        request_for_client(requester, REQUEST_INTERNET_SOUND, message);
    }

    /**
     * Creates a request and registers the request with all necessary internal tracking lists
     *
     * Arguments:
     * * C - The client who is sending the request
     * * type - The type of request, see defines
     * * message - The message
     */
    // tg: code/modules/requests/request_manager.dm:131
    public virtual void request_for_client(client C = null, object type = null, object message = null, object additional_info = null)
    {
        if (C == null) // tg runtimes on C.ckey; a request needs the player's client
            return;
        var request = Dm.@new<datum_request>(C, type, message, additional_info);
        if (!Dm.truthy(requests[C.ckey]))
            requests[C.ckey] = Dm.list();
        Dm.append((DmList)requests[C.ckey], request);
        while (length(requests_by_id) < request.id) // requests_by_id.len++
            requests_by_id.Add(null);
        requests_by_id[request.id] = request;
    }

    // tg: code/modules/requests/request_manager.dm:139
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "RequestManager");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/requests/request_manager.dm:145
    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // the mob of the request's owner, or null with a note to the admin when the player has left
    private static mob owner_mob(datum_request request, mob user)
    {
        mob M = request.owner?.mob;
        if (M == null)
            to_chat(user, "The player of this request is not connected.", confidential: TRUE);
        return M;
    }

    // tg: code/modules/requests/request_manager.dm:148
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;

        mob user = ui.user;
        client admin = user.client;

        // Only admins should be sending actions
        if (!Dm.truthy(check_rights_for(admin, R_ADMIN)))
        {
            to_chat(user, "You do not have permission to do this, you require +ADMIN", confidential: TRUE);
            return null;
        }

        if (Dm.eq(action, "toggleprint"))
        {
            GLOB.fax_autoprinting = Dm.truthy(GLOB.fax_autoprinting) ? FALSE : TRUE;
            return TRUE;
        }

        // Get the request this relates to
        object raw_id = @params["id"];
        float id = raw_id != null ? (isnum(raw_id) ? Dm.num(raw_id) : Dm.num(text2num(raw_id))) : 0;
        if (!Dm.truthy(id))
        {
            to_chat(user, "Failed to find a request ID in your action, please report this", confidential: TRUE);
            return null;
        }
        datum_request request = id >= 1 && id <= length(requests_by_id) && id == MathF.Floor(id) ? requests_by_id[id] as datum_request : null;
        if (request == null)
        {
            to_chat(user, "Failed to find that request, please report this", confidential: TRUE);
            return null;
        }

        switch (Dm.str(action))
        {
            case "pp":
            {
                mob M = owner_mob(request, user);
                if (M != null)
                    await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_show_player_panel), M);
                return TRUE;
            }

            case "vv":
            {
                mob M = owner_mob(request, user);
                if (M != null)
                    await admin.debug_variables(M);
                return TRUE;
            }

            case "sm":
            {
                mob M = owner_mob(request, user);
                if (M != null)
                    await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_cmd_admin_subtle_message), M);
                return TRUE;
            }

            case "flw":
            {
                mob M = owner_mob(request, user);
                if (M != null)
                    await admin.admin_follow(M);
                return TRUE;
            }

            case "tp":
            {
                if (!Dm.truthy(SSticker.HasRoundStarted()))
                {
                    await tgui_alert(user, "The game hasn't started yet!");
                    return TRUE;
                }
                mob M = owner_mob(request, user);
                if (M != null)
                    await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_show_traitor_panel), M);
                return TRUE;
            }

            case "logs":
            {
                mob M = owner_mob(request, user);
                if (M != null)
                    await show_individual_logging_panel(M, null, null, user);
                return TRUE;
            }

            case "smite":
            {
                mob M = owner_mob(request, user);
                if (M != null)
                    await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_admin_smite), M);
                return TRUE;
            }

            case "rply":
            {
                if (Dm.eq(request.req_type, REQUEST_PRAYER))
                {
                    to_chat(user, "Cannot reply to a prayer", confidential: TRUE);
                    return TRUE;
                }
                mob M = owner_mob(request, user);
                if (M != null)
                    await admin.admin_headset_message(M, Dm.eq(request.req_type, REQUEST_SYNDICATE) ? RADIO_CHANNEL_SYNDICATE : RADIO_CHANNEL_CENTCOM);
                return TRUE;
            }

            case "setcode":
            {
                if (!Dm.eq(request.req_type, REQUEST_NUKE))
                {
                    to_chat(user, "You cannot set the nuke code for a non-nuke-code-request request!", confidential: TRUE);
                    return TRUE;
                }
                string code = random_nukecode();
                foreach (obj_machinery_nuclearbomb_selfdestruct SD in Dm.each<obj_machinery_nuclearbomb_selfdestruct>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_nuclearbomb_selfdestruct))))
                    SD.r_code = code;
                message_admins(Dm.text("[] has set the self-destruct code to \"[]\".", key_name_admin(user), code));
                return TRUE;
            }

            case "show":
            {
                if (!Dm.eq(request.req_type, REQUEST_FAX))
                {
                    to_chat(user, "Request doesn't have a paper to read.", confidential: TRUE);
                    return TRUE;
                }
                if ((request.additional_information as DmList)?["paper"] is not obj_item_paper request_message)
                {
                    to_chat(user, "Request doesn't have a paper to read.", confidential: TRUE);
                    return TRUE;
                }
                await request_message.ui_interact(user);
                return TRUE;
            }

            case "print":
            {
                if (!Dm.eq(request.req_type, REQUEST_FAX))
                {
                    to_chat(user, "Request doesn't have a paper to print.", confidential: TRUE);
                    return TRUE;
                }
                DmList info = request.additional_information as DmList;
                foreach (obj_machinery_fax_admin FAX in Dm.each<obj_machinery_fax_admin>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_fax_admin))))
                {
                    if (!Dm.eq(FAX.fax_id, info?["destination_id"]))
                        continue;
                    if (info["paper"] is obj_item request_paper)
                        await FAX.receive(request_paper, info["sender_name"]);
                    return TRUE;
                }
                break;
            }

            case "play":
                if (!Dm.eq(request.req_type, REQUEST_INTERNET_SOUND))
                {
                    to_chat(user, "Request doesn't have a sound to play.", confidential: TRUE);
                    return TRUE;
                }
                if (Dm.truthy(findtext(request.message, ":")) && !Dm.truthy(findtext(request.message, GLOB.is_http_protocol)))
                {
                    to_chat(user, "Request is not a valid URL.", confidential: TRUE);
                    return TRUE;
                }

                await web_sound(user, request.message);
                return TRUE;
        }
        return null;
    }

    // tg: code/modules/requests/request_manager.dm:260
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        DmList shown = Dm.list();
        int first = Math.Max(1, (int)length(requests_by_id) - REQUEST_VIEW_LIMIT + 1);
        for (int index = first; index <= length(requests_by_id); index++)
        {
            if (requests_by_id[index] is not datum_request request)
                continue;
            Dm.append(shown, Dm.list(Dm.list(
                Dm.kv("id", request.id),
                Dm.kv("req_type", request.req_type),
                Dm.kv("owner", request.owner != null ? Dm.text("[]", REF(request.owner)) : null),
                Dm.kv("owner_ckey", request.owner_ckey),
                Dm.kv("owner_name", request.owner_name),
                Dm.kv("message", request.message),
                Dm.kv("timestamp", request.timestamp),
                Dm.kv("timestamp_str", round_timestamp(wtime: Dm.num(request.timestamp))))));
        }
        data["requests"] = shown;
        data["fax_autoprinting"] = GLOB.fax_autoprinting;
        return data;
    }
}

// tg: code/modules/admin/verbs/requests.dm:2  ADMIN_VERB(requests, R_NONE, "Requests Manager", ...)
public partial class datum_admin_verb_requests : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await GLOB.requests.ui_interact(user.mob);
        // BLACKBOX_LOG_ADMIN_VERB("Request Manager"): the blackbox (not translated)
    }
}
