// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/view_variables/mark_datum.dm, tag_datum.dm, admin_delete.dm and
// code/modules/admin/tag.dm (but the View Tags verb, an HTML panel, which comes with the later admin slices)
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class client
{
    // tg: code/modules/admin/view_variables/mark_datum.dm:1
    public virtual async DmTask mark_datum(datum D)
    {
        if (holder == null)
            return;
        if (!Dm.truthy(D.allow_mark_datum()))
            return;
        if (holder.marked_datum != null)
        {
            holder.UnregisterSignal(holder.marked_datum, COMSIG_QDELETING);
            await vv_update_display(holder.marked_datum, "marked", "");
        }
        holder.marked_datum = D;
        holder.RegisterSignal(holder.marked_datum, COMSIG_QDELETING, nameof(datum_admins.handle_marked_del));
        await vv_update_display(D, "marked", VV_MSG_MARKED);
    }

    // tg: code/modules/admin/view_variables/tag_datum.dm:1
    public virtual void tag_datum(datum target_datum)
    {
        if (holder == null || QDELETED(target_datum))
            return;
        holder.add_tagged_datum(target_datum);
    }

    // tg: code/modules/admin/view_variables/tag_datum.dm:6
    public virtual void toggle_tag_datum(datum target_datum)
    {
        if (holder == null || target_datum == null)
            return;

        if (Dm.truthy(LAZYFIND(holder.tagged_datums, target_datum)))
            holder.remove_tagged_datum(target_datum);
        else
            holder.add_tagged_datum(target_datum);
    }

    // tg: code/modules/admin/view_variables/admin_delete.dm:1
    public virtual async DmTask admin_delete(datum D)
    {
        var A = D as atom;
        string coords = "";
        string jmp_coords = "";
        if (A != null)
        {
            turf T = get_turf(A);
            if (T != null)
            {
                atom a_loc = A.loc;
                bool is_turf = isturf(a_loc);
                coords = Dm.text("[] []", is_turf ? "at" : Dm.text("from [] at", a_loc), AREACOORD(T));
                jmp_coords = Dm.text("[] []", is_turf ? "at" : Dm.text("from [] at", a_loc), ADMIN_VERBOSEJMP(T));
            }
            else
            {
                jmp_coords = coords = "in nullspace";
            }
        }

        if (Dm.eq(await tgui_alert(usr, Dm.text("Are you sure you want to delete:\n[]\n[]?", D, coords), "Confirmation", Dm.list("Yes", "No")), "Yes"))
        {
            log_admin(Dm.text("[] deleted [] []", key_name(usr), D, coords));
            message_admins(Dm.text("[] deleted [] []", key_name_admin(usr), D, jmp_coords));
            SSblackbox.record_feedback("tally", "admin_verb", 1, "Delete"); // BLACKBOX_LOG_ADMIN_VERB("Delete")
            if (Dm.truthy(D._listen_lookup?[COMSIG_ADMIN_DELETING]))
                D._SendSignal(COMSIG_ADMIN_DELETING, Dm.list(D, this));
            if (D is turf T)
            {
                await T.ScrapeAway();
            }
            else
            {
                await vv_update_display(D, "deleted", VV_MSG_DELETED);
                qdel(D);
                if (!QDELETED(D))
                    await vv_update_display(D, "deleted", "");
            }
        }
    }
}

public partial class datum_admins
{
    // tg: code/modules/admin/view_variables/mark_datum.dm:17
    [SignalHandler]
    public virtual void handle_marked_del(datum source = null)
    {
        UnregisterSignal(marked_datum, COMSIG_QDELETING);
        marked_datum = null;
    }

    /**
     * Inserts the target_datum into [/datum/admins/var/tagged_datums], for later reference.
     *
     * Arguments:
     * * target_datum - The datum you want to create a tag for
     */
    // tg: code/modules/admin/tag.dm:7
    public virtual void add_tagged_datum(datum target_datum)
    {
        if (Dm.truthy(LAZYFIND(tagged_datums, target_datum)))
        {
            to_chat(owner, span_warning(Dm.text("[] is already tagged!", target_datum)));
            return;
        }

        if (!Dm.truthy(target_datum.allow_mark_datum()))
            return;

        LAZYADD(ref tagged_datums, target_datum);
        RegisterSignal(target_datum, COMSIG_QDELETING, nameof(handle_tagged_del), @override: TRUE);
        to_chat(owner, span_notice(Dm.text("[] has been tagged.", target_datum)));
    }

    /// Get ahead of the curve with deleting
    // tg: code/modules/admin/tag.dm:21
    [SignalHandler]
    public virtual void handle_tagged_del(datum source = null)
    {
        if (owner != null)
            to_chat(owner, span_boldnotice(Dm.text("Tagged datum [] ([]) has been deleted.", source, source.type)));
        remove_tagged_datum(source, silent: TRUE);
    }

    /**
     * Attempts to remove the specified datum from [/datum/admins/var/tagged_datums] if it exists
     *
     * Arguments:
     * * target_datum - The datum you want to remove from the tagged_datums list
     * * silent - If TRUE, won't print messages to the owner's chat
     */
    // tg: code/modules/admin/tag.dm:34
    public virtual void remove_tagged_datum(datum target_datum, object silent = null)
    {
        silent ??= FALSE;
        if (target_datum == null)
            return;

        if (Dm.truthy(LAZYFIND(tagged_datums, target_datum)))
        {
            LAZYREMOVE(ref tagged_datums, target_datum);
            if (!Dm.truthy(silent))
                to_chat(owner, span_notice(Dm.text("[] has been untagged.", target_datum)));
        }
        else if (!Dm.truthy(silent))
        {
            to_chat(owner, span_warning(Dm.text("[] was not already tagged.", target_datum)));
        }
    }
}

public partial class datum
{
    /// Will this datum allow itself to be marked by vv?
    // tg: code/modules/admin/view_variables/mark_datum.dm:23
    public virtual object allow_mark_datum() => TRUE;
}

// tg: code/modules/admin/view_variables/mark_datum.dm:13  ADMIN_VERB_ONLY_CONTEXT_MENU(mark_datum, R_NONE, "Mark Object", /datum)
public partial class datum_admin_verb_mark_datum : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_mark_datum), "/datum/admin_verb/mark_datum/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB | VERB_ARG_TYPE_OBJ | VERB_ARG_TYPE_TURF | VERB_ARG_TYPE_AREA, typeof(datum), VERB_ARG_SOURCE_VIEW);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.mark_datum(structured_args["target"] as datum);
    }
}

// tg: code/modules/admin/view_variables/tag_datum.dm:15  ADMIN_VERB_ONLY_CONTEXT_MENU(tag_datum, R_NONE, "Tag Datum", /datum)
public partial class datum_admin_verb_tag_datum : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_tag_datum), "/datum/admin_verb/tag_datum/proc/__avd_do_verb", "target_datum", VERB_ARG_TYPE_MOB | VERB_ARG_TYPE_OBJ | VERB_ARG_TYPE_TURF | VERB_ARG_TYPE_AREA, typeof(datum), VERB_ARG_SOURCE_VIEW);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.tag_datum(structured_args["target_datum"] as datum);
        await DmTask.CompletedTask;
    }
}
