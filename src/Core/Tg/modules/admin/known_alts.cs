// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/known_alts.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Text;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the Known Alts panel over the known_alts table of the host's database (AdminSqlSeam, rules 13). DEVIATION(DV1063): the
// ban panel that tg offers after an alt is added (sql_ban_system.dm's ban_panel) is not ported: the question is asked and a yes points to
// the console's ban command; a key that the server's bans already hold is not asked about. What an admin types is encoded and bounded,
// and the admin's rights are checked again after each prompt.

public partial class datum_controller_global_vars
{
    // tg: code/modules/admin/known_alts.dm:1  GLOBAL_DATUM_INIT(known_alts, /datum/known_alts, new)
    public datum_known_alts known_alts;

    // tg: code/modules/admin/known_alts.dm:1
    public virtual void InitGlobalknown_alts()
    {
        known_alts = Dm.@new<datum_known_alts>();
        Dm.append(ref gvars_datum_init_order, "known_alts");
    }
}

// tg: code/modules/admin/known_alts.dm:3
[DmPath("/datum/known_alts")]
public partial class datum_known_alts : datum
{
    public DmList cached_known_alts;

    // COOLDOWN_DECLARE(cache_cooldown)
    public float cache_cooldown = 0;

    // tg: code/modules/admin/known_alts.dm:7
    public override async DmTask<object> Topic(object href = null, DmList href_list = null)
    {
        await base.Topic(href, href_list);
        if (!Dm.truthy(check_rights(R_ADMIN)))
            return null;

        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_warning("Couldn't connect to the database."));
            return null;
        }

        datum_admins holder = usr.client?.holder;
        if (holder == null)
            return null;

        if (!holder.CheckAdminHref(href, href_list))
            return null;

        switch (Dm.str(href_list["action"]))
        {
            case "add":
            {
                object ckey1 = await tgui_input_text(usr, "Put in the name of the main ckey", "Known alts", max_length: 64, encode: FALSE);
                if (!Dm.truthy(ckey1))
                    return null;

                object ckey2 = await tgui_input_text(usr, "Put in the name of their alt", "Known alts", max_length: 64, encode: FALSE);
                if (!Dm.truthy(ckey2))
                    return null;

                // DEVIATION(DV1063): the admin who answered is still an admin
                if (!Dm.truthy(check_rights(R_ADMIN)))
                    return null;

                ckey1 = ckey(ckey1);
                ckey2 = ckey(ckey2);
                if (!Dm.truthy(ckey1) || !Dm.truthy(ckey2))
                    return null;

                bool? already_exists_row = sql.KnownAltExists(Dm.str(ckey1), Dm.str(ckey2));
                if (already_exists_row == null)
                    return null;

                if (already_exists_row == true)
                {
                    await tgui_alert(usr, "Those two are already in the list of known alts!");
                    return null;
                }

                if (sql.AddKnownAlt(Dm.str(ckey1), Dm.str(ckey2), usr.ckey))
                {
                    string message = Dm.text("[] has added a new known alt connection between [] and [].", key_name(usr), ckey1, ckey2);
                    message_admins(message);
                    log_admin_private(message);

                    cached_known_alts = null;
                    load_known_alts();
                }
                else
                    to_chat(usr, span_danger("A SQL error occurred during this operation, check the server logs."), confidential: TRUE);

                show_panel(usr.client);

                if (!Dm.truthy(is_banned_from(ckey2, "Server")) && sql.IsServerBanned(Dm.str(ckey2)) != true)
                {
                    object ban_choice = await tgui_alert(usr, Dm.text("[] is not banned from the server. Do you want to open up the ban panel as well?", ckey2), "Known alts", Dm.list("Yes", "No"));
                    if (Dm.eq(ban_choice, "Yes") && Dm.truthy(check_rights(R_ADMIN)))
                    {
                        // holder.ban_panel(ckey2, role = "Server", duration = BAN_PANEL_PERMANENT): the ban panel (not ported)
                        Dm.Deferred("code/modules/admin/known_alts.dm:78", "known alts: the ban panel offered after adding an alt (sql_ban_system.dm's ban_panel); the console's ban command bans a key");
                        to_chat(usr, span_notice(Dm.text("The ban panel is not available: use the console's ban command for []. ", ckey2)), confidential: TRUE);
                    }
                }
                break;
            }
            case "delete":
            {
                float id = Dm.num(text2num(href_list["id"]));
                if (id == 0)
                {
                    log_admin_private(Dm.text("[] tried to delete an invalid known alt ID: []", key_name(usr), href_list["id"]));
                    return null;
                }

                KnownAltRow result = sql.FindKnownAlt((long)id);
                if (result == null)
                {
                    await tgui_alert(usr, Dm.text("Couldn't find the known alt with the ID []", id));
                    return null;
                }

                if (!Dm.eq(await tgui_alert(usr, Dm.text("Are you sure you want to delete the alt connection between [] and []?", result.Ckey1, result.Ckey2), "Known alts", Dm.list("Yes", "No")), "Yes"))
                    return null;

                // DEVIATION(DV1063): the admin who answered is still an admin
                if (!Dm.truthy(check_rights(R_ADMIN)))
                    return null;

                if (sql.DeleteKnownAlt(result.Id))
                {
                    string message = Dm.text("[] has deleted the known alt connection between [] and [].", key_name(usr), result.Ckey1, result.Ckey2);
                    message_admins(message);
                    log_admin_private(message);

                    cached_known_alts = null;
                    load_known_alts();
                }
                else
                    to_chat(usr, span_danger("A SQL error occurred during this operation, check the server logs."), confidential: TRUE);

                show_panel(usr.client);
                break;
            }
        }
        return null;
    }

    /// Returns the list of known alts, will return an empty list if the DB could not be connected to.
    /// This proc can block.
    // tg: code/modules/admin/known_alts.dm:123
    public virtual DmList load_known_alts()
    {
        if (cached_known_alts != null && !(world.time >= cache_cooldown)) // COOLDOWN_FINISHED
            return cached_known_alts;

        IAdminSql sql = admin_sql();
        if (sql == null)
            return cached_known_alts ?? Dm.list();

        List<KnownAltRow> query_known_alts = sql.KnownAlts();
        if (query_known_alts == null)
            return cached_known_alts ?? Dm.list();

        cached_known_alts = Dm.list();

        foreach (KnownAltRow row in query_known_alts)
        {
            cached_known_alts.Add(Dm.list(Dm.list(
                row.Ckey1,
                row.Ckey2,
                row.AdminCkey,

                // The ID
                row.Id)));
        }

        cache_cooldown = world.time + 10 * SECONDS; // COOLDOWN_START(src, cache_cooldown, 10 SECONDS)

        return cached_known_alts;
    }

    // tg: code/modules/admin/known_alts.dm:152
    public virtual void show_panel(client client = null)
    {
        if (!Dm.truthy(check_rights_for(client, R_ADMIN)))
            return;

        if (admin_sql() == null)
        {
            to_chat(usr, span_warning("Couldn't connect to the database."));
            return;
        }

        DmList known_alts_html = Dm.list();

        foreach (DmList known_alt in Dm.each<DmList>(load_known_alts()))
            known_alts_html.Add(Dm.text("<a href='byond://?src=[];[];action=delete;id=[]'>[-] Delete</a> <b>[]</b> is an alt of <b>[]</b> (added by <b>[]</b>).",
                REF(this), HrefToken(), known_alt[4], html_encode(known_alt[1]), html_encode(known_alt[2]), html_encode(known_alt[3])));

        string html = Dm.text("""
                <p>Any two ckeys in this panel will not show in "banned connection history".</p>
                <p>Sometimes players switch account, and it's customary to perma-ban the old one.</p>

                <h2>All Known Alts:</h2> <a href='byond://?src=[];[];action=add'>[+] Add</a><hr>

                []
            """, REF(this), HrefToken(), known_alts_html.Join("<br />"));

        ClientSeam.Browse(client, HTML_SKELETON_TITLE("Known Alts", html), "window=known_alts;size=700x400"); // client << browse(...)
    }

    // tg: code/__DEFINES/html_assistant.dm:4  HTML_SKELETON_TITLE(title, body), with HTML_SKELETON_INTERNAL expanded
    private static string HTML_SKELETON_TITLE(string title, string body)
        => Dm.text("<!DOCTYPE html><html><head><meta http-equiv='Content-Type' content='text/html; charset=UTF-8'><meta http-equiv='X-UA-Compatible' content='IE=edge'><title>[]</title></head><body>[]</body></html>", title, body);
}

// tg: code/modules/admin/known_alts.dm:184  ADMIN_VERB(known_alts_panel, R_ADMIN, "Known Alts Panel", "View a panel of known alts.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_known_alts_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        GLOB.known_alts.show_panel(user);
        await DmTask.CompletedTask;
    }
}
