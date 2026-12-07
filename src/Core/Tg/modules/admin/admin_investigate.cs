// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/admin_investigate.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Collections.Immutable;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but browse_messages (the Investigate pick list's "notes, memos, watchlist" entry): the notes are in the database, which is
// not ported (the entry is on the list and says so when picked).

// tg: code/modules/admin/admin_investigate.dm:25  ADMIN_VERB(investigate_show, R_NONE, "Investigate", "Browse various detailed logs.", ADMIN_CATEGORY_GAME)
public partial class datum_admin_verb_investigate_show : datum_admin_verb
{
    // the logs an admin can pick; tg: the static list of the verb body
    private static readonly ImmutableArray<string> investigates = ImmutableArray.Create(
        INVESTIGATE_ACCESSCHANGES, INVESTIGATE_ATMOS, INVESTIGATE_BOTANY, INVESTIGATE_CARGO, INVESTIGATE_CRAFTING, INVESTIGATE_DEATHS, INVESTIGATE_ENGINE,
        INVESTIGATE_EXPERIMENTOR, INVESTIGATE_GRAVITY, INVESTIGATE_HALLUCINATIONS, INVESTIGATE_HYPERTORUS, INVESTIGATE_PORTAL, INVESTIGATE_PRESENTS,
        INVESTIGATE_RADIATION, INVESTIGATE_RECORDS, INVESTIGATE_RESEARCH, INVESTIGATE_WIRES);

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList logs_present = Dm.list("notes, memos, watchlist");
        DmList logs_missing = Dm.list("---");

        foreach (string subject in investigates)
        {
            object temp_file = Dm.file(Dm.text("[]/[].html", GLOB.log_directory, subject));
            if (Dm.truthy(fexists(temp_file)))
                logs_present.Add(subject);
            else
                logs_missing.Add(Dm.text("[] (empty)", subject));
        }

        DmList combined = ((DmList)sort_list(logs_present)).Copy();
        foreach (object missing in Dm.each((DmList)sort_list(logs_missing)))
            combined.Add(missing);

        object selected = await tgui_input_list(user, "Investigate what?", "Investigation", combined);
        if (selected == null)
            return;
        if (!Dm.@in(selected, combined) || Dm.eq(selected, "---"))
            return;

        string subject_name = Dm.str(replacetext(selected, " (empty)", ""));

        // a prompt's answer can be any text a forged window sends: only the names offered above reach the file path
        if (!investigates.Contains(subject_name) && subject_name != "notes, memos, watchlist")
            return;

        if (subject_name == "notes, memos, watchlist" && Dm.truthy(check_rights_for(user, R_ADMIN)))
        {
            // browse_messages(): the admin notes, messages and watchlist (sql_message_system.dm:370; the database)
            Dm.Deferred("code/modules/admin/admin_investigate.dm:56", "investigate_show: browse_messages, the notes, memos and watchlist page (the database)");
            to_chat(user, span_danger("The notes, memos and watchlist need the database, which this server does not have."), confidential: TRUE);
            return;
        }

        object F = Dm.file(Dm.text("[]/[].html", GLOB.log_directory, subject_name));
        if (!Dm.truthy(fexists(F)))
        {
            to_chat(user, span_danger(Dm.text("No [] logfile was found.", subject_name)), confidential: TRUE);
            return;
        }

        var browser = Dm.@new<datum_browser>(user.mob, Dm.text("investigate[]", subject_name), Dm.text("Investigation of []", subject_name), 800, 300);
        browser.set_content(file2text(F));
        browser.open();
    }
}

// tg: code/modules/admin/admin_investigate.dm:1
public partial class atom : datum
{
    // tg: code/modules/admin/admin_investigate.dm:1
    public virtual void investigate_log(object message = null, object subject = null)
    {
        if (!Dm.truthy(message))
            return;
        if (!Dm.truthy(subject))
            throw Dm.CRASH("No subject provided for investigate_log", "code/modules/admin/admin_investigate.dm", 5);
        // a world that never set a log folder (the test rooms) keeps no log, a server always has one
        if (GLOB.log_directory == null)
            return;
        object F = Dm.text("[]/[].html", GLOB.log_directory, subject);
        string source = Dm.text("[]", this);

        if (isliving(this))
        {
            mob_living source_mob = this as mob_living;
            source += Dm.text(" ([])", Dm.truthy(source_mob.ckey) ? source_mob.ckey : "*no key*");
        }

        Dm.text2file(Dm.text("[] [] ([],[],[]) || [] []<br>", server_timestamp(format: "YYYY-MM-DD hh:mm:ss"), REF(this), x, y, z, source, message), F);
    }
}
