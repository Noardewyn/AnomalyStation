// Translated from tgstation (snapshot 1d99bd7f): code/modules/interview/interview.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The approved player's reconnect is BYOND's ".reconnect" command, which the host runs as a fresh client/New on the same
// connection (ClientSeam.Reconnect, DEVIATION(DV1366)). The CentCom ban database (check_centcom_permabans, open_centcom_bans) is an
// outside HTTP service the port does not call: with its address set, the window offers the button and says it is not available.

/**
 * Represents a new-player interview form
 *
 * Represents a new-player interview form, enabled by configuration to require
 * players with low playtime to request access to the server. To do so, they will
 * out a brief questionnaire, and are otherwise unable to do anything while they
 * wait for a response.
 */
// tg: code/modules/interview/interview.dm:9
public partial class datum_interview : datum
{
    /// Unique ID of the interview
    // tg: code/modules/interview/interview.dm:11
    public float id;
    /// Atomic ID for incrementing unique IDs
    // tg: code/modules/interview/interview.dm:13  var/static/atomic_id = 0 (rules 10.6)
    public static ref float atomic_id => ref TgState.Current.datum_interview__atomic_id;
    /// The /client who owns this interview, the intiator
    // tg: code/modules/interview/interview.dm:15
    public client owner;
    /// The Ckey of the owner, used for when a client could disconnect
    // tg: code/modules/interview/interview.dm:17
    public object owner_ckey;
    /// The welcome message shown at the top of the interview panel
    // tg: code/modules/interview/interview.dm:19
    public object welcome_message;
    /// The questions to display on the questionnaire of the interview
    // tg: code/modules/interview/interview.dm:21
    public DmList questions;
    /// The stored responses, will be filled as the questionnaire is answered
    // tg: code/modules/interview/interview.dm:23
    public DmList responses;
    /// Boolean operator controlling if the questionnaire's contents can be edited
    // tg: code/modules/interview/interview.dm:25
    public float read_only = FALSE;
    /// Integer that contains the current position in the interview queue, used for rendering
    // tg: code/modules/interview/interview.dm:27
    public object pos_in_queue;
    /// Contains the state of the form, used for rendering and sanity checking
    // tg: code/modules/interview/interview.dm:29
    public string status = INTERVIEW_PENDING;

    // tg: code/modules/interview/interview.dm:23
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        responses = Dm.list();
    }

    // tg: code/modules/interview/interview.dm:31
    public override async DmTask New(params object[] __extra)
    {
        var interviewee = __extra.Length > 0 ? __extra[0] as client : null;
        if (interviewee == null)
        {
            qdel(this);
            return;
        }
        id = ++atomic_id;
        owner = interviewee;
        owner_ckey = owner.ckey;
        questions = config.Get(typeof(datum_config_entry_str_list_interview_questions)) as DmList ?? Dm.list();
        responses.len = questions.len;
        welcome_message = config.Get(typeof(datum_config_entry_string_interview_welcome_msg));
        await DmTask.CompletedTask;
    }

    /**
     * Approves the interview, forces reconnect of owner if relevant.
     *
     * Approves the interview, and if relevant will force the owner to reconnect so that they have the proper
     * verbs returned to them.
     * Arguments:
     * * approved_by - The user who approved the interview, used for logging
     */
    // tg: code/modules/interview/interview.dm:50
    public virtual void approve(object approved_by = null)
    {
        status = INTERVIEW_APPROVED;
        read_only = TRUE;
        Dm.combine(ref GLOB.interviews.approved_ckeys, owner_ckey);
        GLOB.interviews.close_interview(this);
        log_admin_private(Dm.text("[] has approved interview #[] for [][].", key_name(approved_by), id, owner_ckey, owner == null ? "(DC)" : ""));
        message_admins(span_adminnotice(Dm.text("[] has approved [] for [][].", key_name(approved_by), link_self(), owner_ckey, owner == null ? "(DC)" : "")));
        if (owner != null)
        {
            Dm.output_to(owner, sound(Dm.resource("sound/effects/adminhelp.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
            to_chat(owner, "<font color='red' size='4'><b>" + I18n.T("-- Interview Update --") + "</b></font>"
                + "\n" + span_adminsay(I18n.T("Your interview was approved, you will now be reconnected in 5 seconds.")), confidential: TRUE);
            _addtimer(Dm.@new<datum_callback>(this, nameof(reconnect_owner)), 5 * SECONDS, file: "code/modules/interview/interview.dm", line: 61);
        }
    }

    /**
     * Denies the interview and adds the owner to the cooldown for new interviews.
     *
     * Arguments:
     * * denied_by - The user who denied the interview, used for logging
     */
    // tg: code/modules/interview/interview.dm:69
    public virtual void deny(object denied_by = null)
    {
        status = INTERVIEW_DENIED;
        read_only = TRUE;
        GLOB.interviews.close_interview(this);
        Dm.combine(ref GLOB.interviews.cooldown_ckeys, owner_ckey);
        log_admin_private(Dm.text("[] has denied interview #[] for [][].", key_name(denied_by), id, owner_ckey, owner == null ? "(DC)" : ""));
        message_admins(span_adminnotice(Dm.text("[] has denied [] for [][].", key_name(denied_by), link_self(), owner_ckey, owner == null ? "(DC)" : "")));
        // tg's cooldown is 18 seconds, though the player is told three minutes (kept as tg has it)
        _addtimer(Dm.@new<datum_callback>(GLOB.interviews, nameof(datum_interview_manager.release_from_cooldown), owner_ckey), 18 * SECONDS,
            file: "code/modules/interview/interview.dm", line: 76);
        if (owner != null)
        {
            Dm.output_to(owner, sound(Dm.resource("sound/effects/adminhelp.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
            to_chat(owner, "<font color='red' size='4'><b>" + I18n.T("-- Interview Update --") + "</b></font>"
                + "\n<span class='adminsay'>" + I18n.T("Unfortunately your interview was denied. Please try submitting another questionnaire.")
                + " " + I18n.T("You may do this in three minutes.") + "</span>", confidential: TRUE);
        }
    }

    /**
     * Forces client to reconnect, used in the callback from approval
     */
    // tg: code/modules/interview/interview.dm:86
    public virtual void reconnect_owner()
    {
        if (owner == null)
            return;
        // winset(owner, null, "command=.reconnect"): BYOND's reconnect, which the host runs (DV1366)
        ClientSeam.Reconnect(owner);
    }

    // tg: code/modules/interview/interview.dm:104
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "Interview");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/interview/interview.dm:110
    public override object ui_state(mob user = null)
    {
        if (Dm.truthy(check_rights_for(user?.client, R_ADMIN)))
            return GLOB.always_state;
        return GLOB.new_player_state;
    }

    // tg: code/modules/interview/interview.dm:115
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;
        dot = null;
        switch (action as string)
        {
            case "update_answer":
                if (!Dm.truthy(read_only))
                {
                    // byond indexing moment: the question's index counts from 1
                    float? qidx = text2num(@params?["qidx"]);
                    if (qidx is float index && index >= 1 && index <= responses.len)
                        responses[index] = copytext_char(@params["answer"], 1, 501);
                    dot = TRUE;
                }
                break;
            case "submit":
                if (!Dm.truthy(read_only))
                {
                    read_only = TRUE;
                    GLOB.interviews.enqueue(this);
                    dot = TRUE;
                }
                break;
            case "approve":
                if (usr?.client?.holder != null && status == INTERVIEW_PENDING)
                {
                    approve(usr);
                    dot = TRUE;
                }
                break;
            case "deny":
                if (usr?.client?.holder != null && status == INTERVIEW_PENDING)
                {
                    deny(usr);
                    dot = TRUE;
                }
                break;
            case "adminpm":
                if (usr?.client?.holder != null && owner != null)
                    await usr.client.cmd_admin_pm(owner, null);
                break;
            case "check_centcom":
                // usr.client?.holder.open_centcom_bans(owner_ckey): the CentCom Galactic Ban DB, an outside HTTP request
                if (usr?.client?.holder != null && owner != null)
                    admin_deferred("code/modules/interview/interview.dm:141", "Check Centcom: open_centcom_bans, the CentCom ban database request (no outside HTTP)");
                break;
        }
        return dot;
    }

    // tg: code/modules/interview/interview.dm:143
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list(
            Dm.kv("welcome_message", welcome_message),
            Dm.kv("questions", Dm.list()),
            Dm.kv("read_only", read_only),
            Dm.kv("queue_pos", pos_in_queue),
            Dm.kv("is_admin", user?.client != null && user.client.holder != null ? TRUE : FALSE),
            Dm.kv("status", status),
            Dm.kv("connected", owner != null ? TRUE : FALSE));
        if (Dm.truthy(config.Get(typeof(datum_config_entry_string_centcom_ban_db))))
        {
            // user.client.holder.check_centcom_permabans(owner_ckey): the CentCom ban database (an outside HTTP request) is not asked
            Dm.Deferred("code/modules/interview/interview.dm:156", "ui_data: check_centcom_permabans, the CentCom ban database request (no outside HTTP)");
            data["centcom_connected"] = TRUE;
            data["has_permabans"] = FALSE;
        }
        else
        {
            data["centcom_connected"] = FALSE;
            data["has_permabans"] = FALSE;
        }
        DmList shown = data["questions"] as DmList;
        for (int i = 1; i <= questions.len; i++)
        {
            DmList entry = Dm.list(
                Dm.kv("qidx", i),
                Dm.kv("question", questions[i]),
                Dm.kv("response", responses.len < i ? null : responses[i]));
            Dm.append(ref shown, Dm.list(entry));
        }
        return data;
    }

    /**
     * Generates a clickable link to open this interview
     */
    // tg: code/modules/interview/interview.dm:174
    public virtual string link_self()
        => Dm.text("<a href='byond://?_src_=holder;[];interview=[]'>Interview #[]</a>", HrefToken(forceGlobal: TRUE), REF(this), id);
}

public partial class mob_dead_new_player
{
    /**
     * Verb for opening the existing interview, or if relevant creating a new interview if possible.
     */
    // tg: code/modules/interview/interview.dm:94  GAME_VERB_PROC(/mob/dead/new_player, open_interview, "Open Interview", "Interview"): the body
    public virtual async DmTask __gvb_open_interview(DmList structured_args = null)
    {
        var M = usr as mob_dead_new_player;
        if (Dm.truthy(M?.client?.interviewee))
        {
            datum_interview I = GLOB.interviews.interview_for_client(M.client);
            if (I != null) // we can be returned nothing if the user is on cooldown
                await I.ui_interact(M);
            else
                to_chat(usr, "<span class='adminsay'>" + I18n.T("You are on cooldown for interviews. Please wait at least 3 minutes before starting a new questionnaire.")
                    + "</span>", confidential: TRUE);
        }
    }

    // tg: code/modules/interview/interview.dm:94  the verb proc's INVOKE_ASYNC(SSverbs, invoke_verb, ...): a detached call of the body; a
    // caller without a client does nothing; the verb has no arguments
    public virtual void open_interview(params object[] __extra)
    {
        mob resolved_caller = usr ?? this;
        if (resolved_caller.client == null)
            return;
        Waiting.Detach(__gvb_open_interview(Dm.list()));
    }
}

public sealed partial class TgState
{
    // tg: code/modules/interview/interview.dm:13  /datum/interview/var/static/atomic_id
    internal float datum_interview__atomic_id;
}
