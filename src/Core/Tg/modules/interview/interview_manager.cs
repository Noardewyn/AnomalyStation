// Translated from tgstation (snapshot 1d99bd7f): code/modules/interview/interview_manager.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The TGS relay of a queued interview (send2tgs_adminless_only's chat line) is the host's missing TGS; its count of the
// admins present is translated, so the player is told when none is online. The var block is generated.

// tg: code/modules/interview/interview_manager.dm:1  GLOBAL_DATUM_INIT(interviews, /datum/interview_manager, new)
public partial class datum_controller_global_vars : datum_controller
{
    // tg: code/modules/interview/interview_manager.dm:1
    public datum_interview_manager interviews;

    // tg: code/modules/interview/interview_manager.dm:1
    public virtual void InitGlobalinterviews()
    {
        interviews = Dm.@new<datum_interview_manager>();
        Dm.append(ref gvars_datum_init_order, "interviews");
    }
}

/**
 * # Interview Manager
 *
 * Handles all interviews in the duration of a round, includes the primary functionality for
 * handling the interview queue.
 */
// tg: code/modules/interview/interview_manager.dm:9
public partial class datum_interview_manager : datum
{
    // tg: code/modules/interview/interview_manager.dm:21
    public override object Destroy(float? force = null)
    {
        QDEL_LIST(open_interviews);
        QDEL_LIST(interview_queue);
        QDEL_LIST(closed_interviews);
        QDEL_LIST(approved_ckeys);
        QDEL_LIST(cooldown_ckeys);
        return base.Destroy(force);
    }

    /**
     * Used in the new client pipeline to catch when clients are reconnecting and need to have their
     * reference re-assigned to the 'owner' variable of an interview
     *
     * Arguments:
     * * C - The client who is logging in
     */
    // tg: code/modules/interview/interview_manager.dm:36
    public virtual void client_login(client C = null)
    {
        foreach (object ckey in Dm.each(open_interviews))
        {
            var I = open_interviews[ckey] as datum_interview;
            if (I != null && I.owner == null && Dm.eq(C.ckey, I.owner_ckey))
                I.owner = C;
        }
    }

    /**
     * Used in the destroy client pipeline to catch when clients are disconnecting and need to have their
     * reference nulled on the 'owner' variable of an interview
     *
     * Arguments:
     * * C - The client who is logging out
     */
    // tg: code/modules/interview/interview_manager.dm:49
    public virtual void client_logout(client C = null)
    {
        foreach (object ckey in Dm.each(open_interviews))
        {
            var I = open_interviews[ckey] as datum_interview;
            if (I?.owner != null && Dm.eq(C.ckey, I.owner_ckey))
                I.owner = null;
        }
    }

    /**
     * Attempts to return an interview for a given client, using an existing interview if found, otherwise
     * a new interview is created; if the user is on cooldown then it will return null.
     *
     * Arguments:
     * * C - The client to get the interview for
     */
    // tg: code/modules/interview/interview_manager.dm:62
    public virtual datum_interview interview_for_client(client C = null)
    {
        if (C == null)
            return null;
        if (Dm.truthy(open_interviews[C.ckey]))
            return open_interviews[C.ckey] as datum_interview;
        else if (!Dm.@in(C.ckey, cooldown_ckeys))
        {
            log_admin_private(Dm.text("New interview created for [].", key_name(C)));
            open_interviews[C.ckey] = Dm.@new<datum_interview>(C);
            return open_interviews[C.ckey] as datum_interview;
        }
        return null;
    }

    /**
     * Attempts to return an interview for a provided ID, will return null if no matching interview is found
     *
     * Arguments:
     * * id - The ID of the interview to find
     */
    // tg: code/modules/interview/interview_manager.dm:78
    public virtual datum_interview interview_by_id(object id = null)
    {
        if (!Dm.truthy(id))
            return null;
        foreach (object ckey in Dm.each(open_interviews))
        {
            var I = open_interviews[ckey] as datum_interview;
            if (I != null && Dm.eq(I.id, id))
                return I;
        }
        foreach (datum_interview I in Dm.each<datum_interview>(closed_interviews))
        {
            if (Dm.eq(I.id, id))
                return I;
        }
        return null;
    }

    /**
     * Enqueues an interview in the interview queue, and notifies admins of the new interview to be
     * reviewed.
     *
     * Arguments:
     * * to_queue - The interview to enqueue
     */
    // tg: code/modules/interview/interview_manager.dm:96
    public virtual void enqueue(datum_interview to_queue = null)
    {
        if (to_queue == null || Dm.@in(to_queue, interview_queue))
            return;
        to_queue.pos_in_queue = interview_queue.len + 1;
        Dm.combine(ref interview_queue, to_queue);

        // Notify admins
        object ckey = to_queue.owner_ckey;
        log_admin_private(Dm.text("Interview for [] has been enqueued for review. Current position in queue: []", ckey, to_queue.pos_in_queue));
        float admins_present = send2tgs_adminless_only("panic-bunker-interview", Dm.text("Interview for [] enqueued for review. Current position in queue: []", ckey, to_queue.pos_in_queue));
        if (admins_present <= 0 && to_queue.owner != null)
            to_chat(to_queue.owner, span_notice(I18n.T("No active admins are online, your interview's submission was sent through TGS to admins who are available. This may use IRC or Discord.")));
        foreach (client X in Dm.each<client>(GLOB.admins))
        {
            if (Dm.truthy(Dm.bitand(X.prefs.toggles, SOUND_ADMINHELP)))
                Dm.output_to(X, sound(Dm.resource("sound/effects/adminhelp.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
            window_flash(X, ignorepref: TRUE);
            to_chat(X, span_adminhelp(Dm.text("[] for [] enqueued for review. Current position in queue: []", to_queue.link_self(), ckey, to_queue.pos_in_queue)), confidential: TRUE);
        }
    }

    /**
     * Removes a ckey from the cooldown list, used for enforcing cooldown after an interview is denied.
     *
     * Arguments:
     * * ckey - The ckey to remove from the cooldown list
     */
    // tg: code/modules/interview/interview_manager.dm:120
    public virtual void release_from_cooldown(object ckey = null)
    {
        Dm.remove(ref cooldown_ckeys, ckey);
    }

    /**
     * Dequeues the first interview from the interview queue, and updates the queue positions of any relevant
     * interviews that follow it.
     */
    // tg: code/modules/interview/interview_manager.dm:127
    public virtual datum_interview dequeue()
    {
        if (interview_queue.len == 0)
            return null;

        // Get the first interview off the front of the queue
        var to_return = interview_queue[1] as datum_interview;
        Dm.remove(ref interview_queue, to_return);

        // Decrement any remaining interview queue positions
        foreach (datum_interview i in Dm.each<datum_interview>(interview_queue))
            i.pos_in_queue = Dm.num(i.pos_in_queue) - 1;

        return to_return;
    }

    /**
     * Dequeues an interview from the interview queue if present, and updates the queue positions of
     * any relevant interviews that follow it.
     *
     * Arguments:
     * * to_dequeue - The interview to dequeue
     */
    // tg: code/modules/interview/interview_manager.dm:148
    public virtual void dequeue_specific(datum_interview to_dequeue = null)
    {
        if (to_dequeue == null)
            return;

        // Decrement all interviews in queue past the interview being removed
        bool found = false;
        foreach (datum_interview i in Dm.each<datum_interview>(interview_queue))
        {
            if (found)
                i.pos_in_queue = Dm.num(i.pos_in_queue) - 1;
            if (i == to_dequeue)
                found = true;
        }

        Dm.remove(ref interview_queue, to_dequeue);
    }

    /**
     * Closes an interview, removing it from the queued interviews as well as adding it to the closed
     * interviews list.
     *
     * Arguments:
     * * to_close - The interview to dequeue
     */
    // tg: code/modules/interview/interview_manager.dm:169
    public virtual void close_interview(datum_interview to_close = null)
    {
        if (to_close == null)
            return;
        dequeue_specific(to_close);
        if (Dm.truthy(open_interviews[to_close.owner_ckey]))
        {
            Dm.remove(ref open_interviews, to_close.owner_ckey);
            Dm.append(ref closed_interviews, to_close);
        }
    }

    // tg: code/modules/interview/interview_manager.dm:177
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "InterviewManager");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/interview/interview_manager.dm:183
    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // tg: code/modules/interview/interview_manager.dm:186
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;
        if (Dm.eq(action, "open"))
        {
            datum_interview I = interview_by_id(text2num(@params?["id"]));
            if (I != null)
                await I.ui_interact(usr);
        }
        return null;
    }

    // tg: code/modules/interview/interview_manager.dm:196
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list(
            Dm.kv("open_interviews", Dm.list()),
            Dm.kv("closed_interviews", Dm.list()));
        DmList open = data["open_interviews"] as DmList;
        foreach (object ckey in Dm.each(open_interviews))
        {
            var I = open_interviews[ckey] as datum_interview;
            if (I != null)
            {
                DmList entry = Dm.list(
                    Dm.kv("id", I.id),
                    Dm.kv("ckey", I.owner_ckey),
                    Dm.kv("status", I.status),
                    Dm.kv("queued", Dm.truthy(I.pos_in_queue) && I.status == INTERVIEW_PENDING ? TRUE : FALSE),
                    Dm.kv("disconnected", I.owner == null ? TRUE : FALSE));
                Dm.append(ref open, Dm.list(entry));
            }
        }
        DmList closed = data["closed_interviews"] as DmList;
        foreach (datum_interview I in Dm.each<datum_interview>(closed_interviews))
        {
            DmList entry = Dm.list(
                Dm.kv("id", I.id),
                Dm.kv("ckey", I.owner_ckey),
                Dm.kv("status", I.status),
                Dm.kv("disconnected", I.owner == null ? TRUE : FALSE));
            Dm.append(ref closed, Dm.list(entry));
        }
        return data;
    }
}
