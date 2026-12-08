// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/sql_message_system.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Text;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but convert_notes_sql (the import of BYOND's old player_notes.sav, which the port never had): the notes, memos, watchlist
// entries and messages of the messages table. tg's SSdbcore queries are the host's database's (AdminSqlSeam, rules 13), each with tg's
// columns and conditions, and the page of browse_messages is tg's HTML in the browse window.
//
// DEVIATION(DV1062): what an admin types is taken by tgui_input_text, which encodes it (tg's input() as message returns raw text that
// browse_messages then writes into the page unescaped); the text is stored encoded and shown as stored; a text to edit is shown to the admin
// decoded. A text is at most 2048 characters (tg's column). The admin's rights are checked again when a prompt returns (a deadmin during it
// stops the write). The notes page's search box (an HTML form that the client's page cannot hold) is a Search link that asks for the text;
// a search is a literal prefix, not a regular expression. The severity picture of a note is its name in text (the asset cache is not
// ported), and a message is marked read only by its own player and only while it is a 'message'.

// tg: code/modules/admin/sql_message_system.dm:635  /datum/admin_message: a message stored in the db
public partial class datum_admin_message : datum
{
    /// <summary>The uid of this message</summary>
    public object id;
    /// <summary>The admin who left this message</summary>
    public object admin_key;
    /// <summary>The text of this message</summary>
    public object text;
    /// <summary>The time this message was first created</summary>
    public object timestamp;
    /// <summary>The admin who last edited this message</summary>
    public object editor_key;
}

public static partial class GlobalProcs
{
    /// <summary>The admin panels' database: the host's SQLite tables (AdminSqlSeam), standing in for tg's SSdbcore connection; null without one (tg's failed Connect).</summary>
    public static IAdminSql admin_sql() => AdminSqlSeam.Current;

    private const int MESSAGE_TEXT_MAX = 2048;
    private const string NOTE_SEVERITIES = "High|Medium|Minor|None";

    private static bool message_type_has_target(object type) => Dm.eq(type, "note") || Dm.eq(type, "message") || Dm.eq(type, "watchlist entry");

    // the admin who confirmed or typed something is still an admin when the answer arrives (a deadmin during the prompt)
    private static bool still_admin(mob user) => user != null && Dm.truthy(check_rights_for(user.client, R_ADMIN));

    // tg: code/modules/admin/sql_message_system.dm:1
    public static async DmTask create_message(object type = null, object target_key = null, object admin_ckey = null, object text = null, object timestamp = null,
        object server = null, object secret = null, object logged = null, object browse = null, object expiry = null, object note_severity = null)
    {
        logged ??= 1;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        if (!Dm.truthy(type))
            return;
        bool prompted = false;
        object target_ckey = ckey(target_key);
        if (!Dm.truthy(target_key) && message_type_has_target(type))
        {
            prompted = true;
            object new_key = await tgui_input_text(usr, Dm.text("Who would you like to create a [] for?", type), "Enter a key or ckey", max_length: 64, encode: FALSE);
            if (!Dm.truthy(new_key))
                return;
            object new_ckey = ckey(new_key);
            bool? known = sql.PlayerKnown(Dm.str(new_ckey));
            if (known == null)
                return;
            if (known == false)
            {
                if (!Dm.eq(await tgui_alert(usr, Dm.text("[]/([]) has not been seen before, are you sure you want to create a [] for them?", html_encode(new_key), new_ckey, type), "Unknown ckey", Dm.list("Yes", "No", "Cancel")), "Yes"))
                    return;
            }
            target_ckey = new_ckey;
            target_key = new_key;
        }
        if (QDELETED(usr))
            return;
        if (!Dm.truthy(target_key))
            target_key = target_ckey;
        if (!Dm.truthy(admin_ckey))
        {
            admin_ckey = usr.ckey;
            if (!Dm.truthy(admin_ckey))
                return;
        }
        if (!Dm.truthy(target_ckey))
            target_ckey = admin_ckey;
        if (!Dm.truthy(text))
        {
            prompted = true;
            text = await tgui_input_text(usr, Dm.text("Write your []", type), Dm.text("Create []", type), max_length: MESSAGE_TEXT_MAX, multiline: TRUE);
            if (!Dm.truthy(text))
                return;
        }
        if (!Dm.truthy(server))
        {
            object ssqlname = config.Get(typeof(datum_config_entry_string_serversqlname));
            if (Dm.truthy(ssqlname))
                server = ssqlname;
        }
        if (secret == null)
        {
            prompted = true;
            switch (Dm.str(await tgui_alert(usr, "Hide note from being viewed by players?", "Secret note?", Dm.list("Yes", "No", "Cancel"))))
            {
                case "Yes":
                    secret = 1;
                    break;
                case "No":
                    secret = 0;
                    break;
                default:
                    return;
            }
        }
        if (expiry == null)
        {
            prompted = true;
            if (Dm.eq(await tgui_alert(usr, "Set an expiry time? Expired messages are hidden like deleted ones.", "Expiry time?", Dm.list("Yes", "No", "Cancel")), "Yes"))
            {
                object expire_time = await tgui_input_text(usr, "Set expiry time for [type] as format YYYY-MM-DD HH:MM:SS. All times in server time. HH:MM:SS is optional and 24-hour. Must be later than current time for obvious reasons.", "Set expiry time", ISOtime(), max_length: 32, encode: FALSE);
                if (!Dm.truthy(expire_time))
                    return;
                string checktime = sql.LaterTime(Dm.str(expire_time));
                if (checktime == null)
                {
                    to_chat(usr, "Datetime entered is improperly formatted or not later than current server time.", confidential: TRUE);
                    return;
                }
                expiry = checktime;
            }
        }
        if (Dm.eq(type, "note") && note_severity == null)
        {
            prompted = true;
            note_severity = await tgui_input_list(usr, "Set the severity of the note.", "Severity", Dm.list(NOTE_SEVERITIES.Split('|')));
            if (!Dm.truthy(note_severity))
                return;
        }
        // DEVIATION(DV1062): the admin who answered the prompts is still an admin
        if (prompted && !still_admin(usr))
            return;

        string target_key_html = html_encode(target_key);
        string pm = Dm.text("[] has created a [][][]: []", key_name(usr), Dm.truthy(secret) ? "secret " : "", type, message_type_has_target(type) ? Dm.text(" for []", target_key_html) : "", text);
        string header = Dm.text("[] has created a [][][]", key_name_admin(usr), Dm.truthy(secret) ? "secret " : "", type, message_type_has_target(type) ? Dm.text(" for []", target_key_html) : "");
        long? created = sql.CreateMessage(new AdminMessageNew(Dm.str(type), Dm.str(target_ckey), Dm.str(admin_ckey), Dm.str(text), timestamp as string, server as string,
            GLOB.round_id == null ? null : Dm.str(GLOB.round_id), Dm.truthy(secret), expiry as string, note_severity as string));
        if (created == null)
        {
            sql_failed();
            return;
        }
        if (Dm.truthy(logged))
        {
            log_admin_private(pm);
            message_admins(Dm.text("[]:<br>[]", header, text));
            admin_ticket_log(target_ckey, Dm.text("<font color='blue'>[]</font><br>[]", header, text));
            if (Dm.truthy(browse))
                browse_messages(Dm.text("[]", type));
            else
                browse_messages(target_ckey: target_ckey, agegate: TRUE);
        }
    }

    // tg's warn_execute tells the user a query failed
    private static void sql_failed() => to_chat(usr, span_danger("A SQL error occurred during this operation, check the server logs."), confidential: TRUE);

    // tg: code/modules/admin/sql_message_system.dm:110
    public static void delete_message(object message_id = null, object logged = null, object browse = null)
    {
        logged ??= 1;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        message_id = text2num(message_id);
        if (!Dm.truthy(message_id))
            return;
        string user_key_name = Dm.str(key_name(usr));
        string user_name_admin = Dm.str(key_name_admin(usr));
        string deleted_by_ckey = usr.ckey;
        AdminMessageRow row = sql.FindAdminMessage((long)Dm.num(message_id));
        if (row == null)
            return;
        string type = row.Type;
        string target_key = html_encode(row.TargetKey);
        string text = row.Text;
        if (!sql.DeleteMessage(row.Id, deleted_by_ckey))
        {
            sql_failed();
            return;
        }
        if (Dm.truthy(logged))
        {
            string m1 = Dm.text("[] has deleted a [][] []: []", user_key_name, type, message_type_has_target(type) ? " for" : " made by", target_key, text);
            string m2 = Dm.text("[] has deleted a [][] []:<br>[]", user_name_admin, type, message_type_has_target(type) ? " for" : " made by", target_key, text);
            log_admin_private(m1);
            message_admins(m2);
            if (Dm.truthy(browse))
                browse_messages(Dm.text("[]", type));
            else
                browse_messages(target_ckey: ckey(row.TargetKey), agegate: TRUE);
        }
    }

    // tg: code/modules/admin/sql_message_system.dm:142
    public static async DmTask edit_message(object message_id = null, object browse = null)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        message_id = text2num(message_id);
        if (!Dm.truthy(message_id))
            return;
        string editor_ckey = usr.ckey;
        object editor_key = usr.key;
        object kn = key_name(usr);
        object kna = key_name_admin(usr);
        AdminMessageRow row = sql.FindAdminMessage((long)Dm.num(message_id));
        if (row == null)
            return;
        string type = row.Type;
        string target_key = row.TargetKey;
        string admin_key = row.AdminKey;
        string target_key_html = html_encode(target_key);
        string admin_key_html = html_encode(admin_key);
        string old_text = row.Text;
        // DEVIATION(DV1062): the stored text is encoded; the admin edits what they typed
        object new_text = await tgui_input_text(usr, Dm.text("Input new []", type), Dm.text("New []", type), html_decode(old_text), max_length: MESSAGE_TEXT_MAX, multiline: TRUE);
        if (!Dm.truthy(new_text) || !still_admin(usr))
            return;
        string edit_text = Dm.text("Edited by [] on [] from<br>[]<br>to<br>[]<hr>", html_encode(editor_key), ISOtime(), old_text, new_text);
        if (!sql.EditMessageText(row.Id, Dm.str(new_text), editor_ckey, edit_text))
        {
            sql_failed();
            return;
        }
        log_admin_private(Dm.text("[] has edited a [] [] made by [] from [] to []", kn, type, message_type_has_target(type) ? Dm.text(" for []", target_key_html) : "", admin_key_html, old_text, new_text));
        message_admins(Dm.text("[] has edited a [] [] made by [] from<br>[]<br>to<br>[]", kna, type, message_type_has_target(type) ? Dm.text(" for []", target_key_html) : "", admin_key_html, old_text, new_text));
        if (Dm.truthy(browse))
            browse_messages(Dm.text("[]", type));
        else
            browse_messages(target_ckey: ckey(target_key), agegate: TRUE);
    }

    // tg: code/modules/admin/sql_message_system.dm:189
    public static async DmTask edit_message_expiry(object message_id = null, object browse = null)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        message_id = text2num(message_id);
        if (!Dm.truthy(message_id))
            return;
        string editor_ckey = usr.ckey;
        object editor_key = usr.key;
        object kn = key_name(usr);
        object kna = key_name_admin(usr);
        AdminMessageRow row = sql.FindAdminMessage((long)Dm.num(message_id));
        if (row == null)
            return;
        string type = row.Type;
        string target_key = row.TargetKey;
        string admin_key = row.AdminKey;
        string target_key_html = html_encode(target_key);
        string admin_key_html = html_encode(admin_key);
        string old_expiry = row.ExpireTimestamp;
        string new_expiry = null;
        object expire_time = await tgui_input_text(usr, "Set expiry time for [type] as format YYYY-MM-DD HH:MM:SS. All times in server time. HH:MM:SS is optional and 24-hour. Must be later than current time for obvious reasons. Enter -1 to remove expiry time.", "Set expiry time", old_expiry, max_length: 32, encode: FALSE);
        if (!Dm.truthy(expire_time) || !still_admin(usr))
            return;
        if (Dm.eq(expire_time, "-1"))
            new_expiry = "non-expiring";
        else
        {
            string checktime = sql.LaterTime(Dm.str(expire_time));
            if (checktime == null)
            {
                to_chat(usr, "Datetime entered is improperly formatted or not later than current server time.", confidential: TRUE);
                return;
            }
            new_expiry = checktime;
        }
        string edit_text = Dm.text("Expiration time edited by [] on [] from [] to []<hr>", html_encode(editor_key), ISOtime(), old_expiry != null ? old_expiry : "no expiration date", new_expiry);
        if (!sql.EditMessageExpiry(row.Id, Dm.eq(expire_time, "-1") ? null : new_expiry, editor_ckey, edit_text))
        {
            sql_failed();
            return;
        }
        log_admin_private(Dm.text("[] has edited the expiration time of a [] [] made by [] from [] to []", kn, type, message_type_has_target(type) ? Dm.text(" for []", target_key_html) : "", admin_key_html, old_expiry != null ? old_expiry : "no expiration date", new_expiry));
        message_admins(Dm.text("[] has edited the expiration time of a [] [] made by [] from [] to []", kna, type, message_type_has_target(type) ? Dm.text(" for []", target_key_html) : "", admin_key_html, old_expiry != null ? old_expiry : "no expiration date", new_expiry));
        if (Dm.truthy(browse))
            browse_messages(Dm.text("[]", type));
        else
            browse_messages(target_ckey: ckey(target_key), agegate: TRUE);
    }

    // tg: code/modules/admin/sql_message_system.dm:251
    public static async DmTask edit_message_severity(object message_id = null)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        message_id = text2num(message_id);
        if (!Dm.truthy(message_id))
            return;
        object kn = key_name(usr);
        object kna = key_name_admin(usr);
        AdminMessageRow row = sql.FindAdminMessage((long)Dm.num(message_id));
        if (row == null)
            return;
        string type = row.Type;
        string target_key = row.TargetKey;
        string admin_key = row.AdminKey;
        string target_key_html = html_encode(target_key);
        string admin_key_html = html_encode(admin_key);
        string old_severity = row.Severity;
        if (!Dm.truthy(old_severity))
            old_severity = "NA";
        object editor_key = usr.key;
        string editor_ckey = usr.ckey;
        object new_severity = await tgui_input_list(usr, "Set the severity of the note.", "Severity", Dm.list("high", "medium", "minor", "none")); //lowercase for edit log consistency
        if (!Dm.truthy(new_severity) || !still_admin(usr))
            return;
        string edit_text = Dm.text("Note severity edited by [] on [] from [] to []<hr>", html_encode(editor_key), ISOtime(), old_severity, new_severity);
        if (!sql.EditMessageSeverity(row.Id, Dm.str(new_severity), editor_ckey, edit_text))
        {
            sql_failed();
            return;
        }
        log_admin_private(Dm.text("[] has edited the severity of a [] for [] made by [] from [] to []", kn, type, target_key_html, admin_key_html, old_severity, new_severity));
        message_admins(Dm.text("[] has edited the severity time of a [] for [] made by [] from [] to []", kna, type, target_key_html, admin_key_html, old_severity, new_severity));
        browse_messages(target_ckey: ckey(target_key), agegate: TRUE);
    }

    // tg: code/modules/admin/sql_message_system.dm:299
    public static void toggle_message_secrecy(object message_id = null)
    {
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }
        message_id = text2num(message_id);
        if (!Dm.truthy(message_id))
            return;
        string editor_ckey = usr.ckey;
        object editor_key = usr.key;
        object kn = key_name(usr);
        object kna = key_name_admin(usr);
        AdminMessageRow row = sql.FindAdminMessage((long)Dm.num(message_id));
        if (row == null)
            return;
        string type = row.Type;
        string target_key = row.TargetKey;
        string admin_key = row.AdminKey;
        string target_key_html = html_encode(target_key);
        string admin_key_html = html_encode(admin_key);
        bool secret = row.Secret;
        string edit_text = Dm.text("Made [] by [] on []<hr>", secret ? "not secret" : "secret", html_encode(editor_key), ISOtime());
        if (!sql.ToggleMessageSecret(row.Id, editor_ckey, edit_text))
        {
            sql_failed();
            return;
        }
        log_admin_private(Dm.text("[] has toggled []'s [] made by [] to []", kn, target_key_html, type, admin_key_html, secret ? "not secret" : "secret"));
        message_admins(Dm.text("[] has toggled []'s [] made by [] to []", kna, target_key_html, type, admin_key_html, secret ? "not secret" : "secret"));
        browse_messages(target_ckey: ckey(target_key), agegate: TRUE);
    }

    // The page of the notes. type: "memo" or "watchlist entry" lists that type; target_ckey lists one key's messages; index (a number: 1 all
    // keys, 2 keys that start with a non-letter; or the text a key starts with) lists the keys that have messages.
    // tg: code/modules/admin/sql_message_system.dm:370
    public static void browse_messages(object type = null, object target_ckey = null, object index = null, object linkless = null, object filter = null, object agegate = null)
    {
        linkless ??= FALSE;
        agegate ??= FALSE;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return;
        }

        var output = new List<string>();
        string ruler = "<hr style='background:#000000; border:0; height:3px'>";
        string token = HrefToken();
        var navbar = new List<string> { Dm.text("<a href='byond://?_src_=holder;[];nonalpha=1'>All</a><a href='byond://?_src_=holder;[];nonalpha=2'>#</a>", token, token) };
        foreach (string letter in Dm.each<string>(GLOB.alphabet))
            navbar.Add(Dm.text("<a href='byond://?_src_=holder;[];showmessages=[]'>[]</a>", token, letter, letter));
        navbar.Add(Dm.text("<a href='byond://?_src_=holder;[];showmemo=1'>Memos</a><a href='byond://?_src_=holder;[];showwatch=1'>Watchlist</a>", token, token));
        // DEVIATION(DV1062): the search form is a link that asks for the text
        navbar.Add(Dm.text("<br><a href='byond://?_src_=holder;[];searchmessagesprompt=1'>Search</a>", token));
        if (!Dm.truthy(linkless))
            output = navbar;
        if (Dm.eq(type, "memo") || Dm.eq(type, "watchlist entry"))
        {
            if (Dm.eq(type, "memo"))
            {
                output.Add("<h2><center>Admin memos</h2>");
                output.Add(Dm.text("<a href='byond://?_src_=holder;[];addmemo=1'>Add memo</a></center>", token));
            }
            else if (Dm.eq(type, "watchlist entry"))
            {
                output.Add("<h2><center>Watchlist entries</h2>");
                output.Add(Dm.text("<a href='byond://?_src_=holder;[];addwatchempty=1'>Add watchlist entry</a>", token));
                if (Dm.truthy(filter))
                    output.Add(Dm.text("<a href='byond://?_src_=holder;[];showwatch=1'>Unfilter clients</a></center>", token));
                else
                    output.Add(Dm.text("<a href='byond://?_src_=holder;[];showwatchfilter=1'>Filter offline clients</a></center>", token));
            }
            output.Add(ruler);
            List<AdminMessageRow> type_messages = sql.MessagesOfType(Dm.str(type));
            if (type_messages == null)
                return;
            foreach (AdminMessageRow m in type_messages)
            {
                if (QDELETED(usr))
                    return;
                if (Dm.eq(type, "watchlist entry") && Dm.truthy(filter) && !Dm.@in(m.TargetCkey, GLOB.directory))
                    continue;
                output.Add("<b>");
                if (Dm.eq(type, "watchlist entry"))
                    output.Add(Dm.text("[] | ", html_encode(m.TargetKey)));
                output.Add(Dm.text("[] | [] | Round [] | []", m.Timestamp, html_encode(m.Server), m.RoundId, html_encode(m.AdminKey)));
                if (Dm.eq(type, "watchlist entry"))
                    output.Add(Dm.text(" | [] Living Playtime", get_exp_format(m.Playtime ?? 0)));
                if (Dm.truthy(m.ExpireTimestamp))
                    output.Add(Dm.text(" | Expires []", m.ExpireTimestamp));
                output.Add("</b>");
                output.Add(Dm.text(" <a href='byond://?_src_=holder;[];editmessageexpiryempty=[]'>Change Expiry Time</a>", token, m.Id));
                output.Add(Dm.text(" <a href='byond://?_src_=holder;[];deletemessageempty=[]'>Delete</a>", token, m.Id));
                output.Add(Dm.text(" <a href='byond://?_src_=holder;[];editmessageempty=[]'>Edit</a>", token, m.Id));
                if (Dm.truthy(m.EditorKey))
                    output.Add(Dm.text(" <font size='2'>Last edit by [] <a href='byond://?_src_=holder;[];messageedits=[]'>(Click here to see edit log)</a></font>", html_encode(m.EditorKey), token, m.Id));
                output.Add(Dm.text("<br>[]<hr style='background:#000000; border:0; height:1px'>", m.Text));
            }
        }
        if (Dm.truthy(target_ckey))
        {
            string target_key = null;
            List<AdminMessageRow> key_messages = sql.MessagesOfKey(Dm.str(target_ckey));
            if (key_messages == null)
                return;
            var messagedata = new List<string>();
            var watchdata = new List<string>();
            var notedata = new List<string>();
            float skipped = 0;
            foreach (AdminMessageRow m in key_messages)
            {
                if (QDELETED(usr))
                    return;
                type = m.Type;
                if (Dm.eq(type, "memo"))
                    continue;
                if (Dm.truthy(linkless) && m.Secret)
                    continue;
                target_key = m.TargetKey;
                string alphatext = "";
                object nsd = config.Get(typeof(datum_config_entry_number_note_stale_days));
                object nfd = config.Get(typeof(datum_config_entry_number_note_fresh_days));
                if (Dm.truthy(agegate) && Dm.eq(type, "note") && isnum(nsd) && isnum(nfd) && Dm.num(nsd) > Dm.num(nfd))
                {
                    float alpha = clamp(100 - (m.Age - Dm.num(nfd)) * (85 / (Dm.num(nsd) - Dm.num(nfd))), 15, 100);
                    if (alpha < 100)
                    {
                        if (alpha <= 15)
                        {
                            if (skipped != 0)
                            {
                                skipped++;
                                continue;
                            }
                            alpha = 10;
                            skipped = 1;
                        }
                        alphatext = Dm.text("filter: alpha(opacity=[]); opacity: [];", alpha, alpha / 100);
                    }
                }
                var data = new List<string> { Dm.text("<div style='margin:0px;[]'><p class='severity'>", alphatext) };
                if (Dm.truthy(m.Severity))
                    data.Add(Dm.text("<b>[[]]</b> ", capitalize(m.Severity))); // DEVIATION(DV1062): the severity's name in place of its picture
                data.Add(Dm.text("<b>[] | [] | Round [] | []", m.Timestamp, html_encode(m.Server), m.RoundId, html_encode(m.AdminKey)));
                if (m.Secret)
                    data.Add(" | <i>- Secret</i>");
                data.Add(Dm.text(" | [] Living Playtime", get_exp_format(m.Playtime ?? 0)));
                if (Dm.truthy(m.ExpireTimestamp))
                    data.Add(Dm.text(" | Expires []", m.ExpireTimestamp));
                data.Add("</b></p><center>");
                if (!Dm.truthy(linkless))
                {
                    if (Dm.eq(type, "note"))
                    {
                        if (Dm.truthy(m.Severity))
                            data.Add(Dm.text("<a href='byond://?_src_=holder;[];editmessageseverity=[]'>[] Severity</a>", token, m.Id, m.Severity == "none" ? "No" : Dm.str(capitalize(m.Severity))));
                        else
                            data.Add(Dm.text("<a href='byond://?_src_=holder;[];editmessageseverity=[]'>N/A Severity</a>", token, m.Id));
                    }
                    data.Add(Dm.text(" <a href='byond://?_src_=holder;[];editmessageexpiry=[]'>Change Expiry Time</a>", token, m.Id));
                    data.Add(Dm.text(" <a href='byond://?_src_=holder;[];deletemessage=[]'>Delete</a>", token, m.Id));
                    if (Dm.eq(type, "note"))
                        data.Add(Dm.text(" <a href='byond://?_src_=holder;[];secretmessage=[]'>[]</a>", token, m.Id, m.Secret ? "<b>Secret</b>" : "Not secret"));
                    if (Dm.eq(type, "message sent"))
                    {
                        data.Add(" <font size='2'>Message has been sent</font>");
                        if (Dm.truthy(m.EditorKey))
                            data.Add("|");
                    }
                    else
                        data.Add(Dm.text(" <a href='byond://?_src_=holder;[];editmessage=[]'>Edit</a>", token, m.Id));
                    if (Dm.truthy(m.EditorKey))
                        data.Add(Dm.text(" <font size='2'>Last edit by [] <a href='byond://?_src_=holder;[];messageedits=[]'>(Click here to see edit log)</a></font>", html_encode(m.EditorKey), token, m.Id));
                }
                data.Add("</div></center>");
                data.Add(Dm.text("<p style='[]'>[]</p><hr style='background:#000000; border:0; height:1px; []'>", alphatext, m.Text, alphatext));
                switch (Dm.str(type))
                {
                    case "message":
                    case "message sent":
                        messagedata.AddRange(data);
                        break;
                    case "watchlist entry":
                        watchdata.AddRange(data);
                        break;
                    case "note":
                        notedata.AddRange(data);
                        break;
                }
            }
            if (target_key == null)
            {
                target_key = sql.PlayerKey(Dm.str(target_ckey));
            }
            output.Add(Dm.text("<h2><center>[]</center></h2><center>", html_encode(target_key)));
            if (!Dm.truthy(linkless))
            {
                output.Add(Dm.text("<a href='byond://?_src_=holder;[];addnote=[]'>Add note</a>", token, url_encode(target_key)));
                output.Add(Dm.text(" <a href='byond://?_src_=holder;[];addmessage=[]'>Add message</a>", token, url_encode(target_key)));
                output.Add(Dm.text(" <a href='byond://?_src_=holder;[];addwatch=[]'>Add to watchlist</a>", token, url_encode(target_key)));
                output.Add(Dm.text(" <a href='byond://?_src_=holder;[];showmessageckey=[]'>Refresh page</a></center>", token, target_ckey));
            }
            else
                output.Add(Dm.text(" <a href='byond://?_src_=holder;[];showmessageckeylinkless=[]'>Refresh page</a></center>", token, target_ckey));
            output.Add(ruler);
            output.Add("<h2>Messages</h2>");
            output.AddRange(messagedata);
            output.Add("<h2>Watchlist</h2>");
            output.AddRange(watchdata);
            output.Add("<h2>Notes</h2>");
            output.AddRange(notedata);
            if (!Dm.truthy(linkless))
            {
                if (Dm.truthy(agegate))
                {
                    if (skipped != 0) //the first skipped message is still shown so that we can put this link over it.
                        output.Add(Dm.text("<center><a href='byond://?_src_=holder;[];showmessageckey=[];showall=1' style='position: relative; top: -3em;'>Show [] hidden messages</a></center>", token, target_ckey, skipped));
                    else
                        output.Add(Dm.text("<center><a href='byond://?_src_=holder;[];showmessageckey=[];showall=1'>Show All</a></center>", token, target_ckey));
                }
                else
                    output.Add(Dm.text("<center><a href='byond://?_src_=holder;[];showmessageckey=[]'>Hide Old</a></center>", token, target_ckey));
            }
        }
        if (Dm.truthy(index))
        {
            output.Add(Dm.text("<center><a href='byond://?_src_=holder;[];addmessageempty=1'>Add message</a><a href='byond://?_src_=holder;[];addwatchempty=1'>Add watchlist entry</a><a href='byond://?_src_=holder;[];addnoteempty=1'>Add note</a></center>", token, token, token));
            output.Add(ruler);
            // the search kinds of tg's REGEXP: 1 every key, 2 a key that starts with a non-letter, else the text the key starts with
            MessageKeySearch kind = Dm.eq(index, 1) ? MessageKeySearch.All : Dm.eq(index, 2) ? MessageKeySearch.NonAlpha : MessageKeySearch.Prefix;
            string prefix = Dm.str(index) ?? "";
            if (prefix.Length > 32)
                prefix = prefix.Substring(0, 32);
            List<MessageKeyRow> keys = sql.MessageKeys(kind, prefix);
            if (keys == null)
                return;
            foreach (MessageKeyRow index_row in keys)
            {
                if (QDELETED(usr))
                    return;
                output.Add(Dm.text("<a href='byond://?_src_=holder;[];showmessageckey=[]'>[]</a><br>", token, index_row.Ckey, html_encode(index_row.Key ?? index_row.Ckey)));
            }
        }
        else if (!Dm.truthy(type) && !Dm.truthy(target_ckey) && !Dm.truthy(index))
        {
            output.Add(Dm.text("<center><a href='byond://?_src_=holder;[];addmessageempty=1'>Add message</a><a href='byond://?_src_=holder;[];addwatchempty=1'>Add watchlist entry</a><a href='byond://?_src_=holder;[];addnoteempty=1'>Add note</a></center>", token, token, token));
            output.Add(ruler);
        }
        // notes_assets.send(usr.client): the asset cache's pictures are not ported
        datum_browser browser = Dm.@new<datum_browser>(usr, "Note panel", "Manage player notes", 1000, 500);
        browser.set_content(string.Concat(output));
        browser.open();
    }

    // tg: code/modules/admin/sql_message_system.dm:652
    public static DmList get_message_output(object type = null, object target_ckey = null, object show_secret = null, object after_timestamp = null)
    {
        show_secret ??= TRUE;
        IAdminSql sql = admin_sql();
        if (sql == null)
        {
            to_chat(usr, span_danger("Failed to establish database connection."), confidential: TRUE);
            return null;
        }
        if (!Dm.truthy(type))
            return null;
        List<AdminMessageRow> rows = sql.MessageOutput(Dm.str(type), Dm.str(target_ckey), Dm.truthy(show_secret), Dm.truthy(after_timestamp) ? Dm.str(after_timestamp) : null);
        if (rows == null)
            return null;
        DmList messages = Dm.list();
        foreach (AdminMessageRow row in rows)
        {
            var message = Dm.@new<datum_admin_message>();
            message.id = row.Id;
            message.admin_key = row.AdminKey;
            message.text = row.Text;
            message.timestamp = row.Timestamp;
            message.editor_key = row.EditorKey;
            messages.Add(message);
        }
        if (!Dm.truthy(length(messages)))
            return null;
        return messages;
    }

    // tg: code/modules/admin/sql_message_system.dm:691
    public static void display_admin_messages(client display_to = null)
    {
        DmList text = Dm.list();
        foreach (datum_admin_message message in Dm.each<datum_admin_message>(get_message_output("message", display_to.ckey)))
        {
            text.Add(Dm.text("<font color='[]' size='3'><b>Admin message left by [] on []</b></font>", COLOR_RED, span_prefix(html_encode(message.admin_key)), message.timestamp));
            text.Add(Dm.text("<br><font color='[]'>[] <A href='byond://?messageread=[]'>(Click here to verify you have read this message)</A></font><br>", COLOR_RED, message.text, message.id));
        }
        if (Dm.truthy(length(text)))
            to_chat(display_to, text.Join(""));
    }

    // tg: code/modules/admin/sql_message_system.dm:700
    public static void display_unread_notes(client display_to = null, object show_after = null)
    {
        DmList text = Dm.list();
        foreach (datum_admin_message message in Dm.each<datum_admin_message>(get_message_output("note", display_to.ckey, FALSE, show_after)))
        {
            text.Add(Dm.text("<font color='[]' size='3'><b>Note left by [] on []</b></font>", COLOR_RED, span_prefix(html_encode(message.admin_key)), message.timestamp));
            text.Add(Dm.text("<br><font color='[]'>[]</font><br>", COLOR_RED, message.text));
        }
        if (Dm.truthy(length(text)))
            to_chat(display_to, text.Join(""));
    }

    // tg: code/modules/admin/sql_message_system.dm:708
    public static void display_admin_memos(client display_to = null)
    {
        DmList text = Dm.list();
        foreach (datum_admin_message message in Dm.each<datum_admin_message>(get_message_output("memo", display_to.ckey)))
        {
            text.Add(Dm.text("[] on []", span_memo(Dm.text("Memo by <span class='prefix'>[]", html_encode(message.admin_key))), message.timestamp));
            if (Dm.truthy(message.editor_key))
                text.Add(Dm.text("<br>[]", span_memoedit(Dm.text("Last edit by [] <A href='byond://?_src_=holder;[];messageedits=[]'>(Click here to see edit log)</A>", html_encode(message.editor_key), HrefToken(), message.id))));
            text.Add(Dm.text("<br>[]</span><br>", message.text));
        }
        if (Dm.truthy(length(text)))
            to_chat(display_to, text.Join(""));
    }

    // tg: code/modules/admin/sql_message_system.dm:719
    public static void scream_about_watchlists(client read_from = null)
    {
        foreach (datum_admin_message message in Dm.each<datum_admin_message>(get_message_output("watchlist entry", read_from.ckey)))
        {
            message_admins(Dm.text("<font color='[]'><B>Notice: </B></font><font color='[]'>[] has been on the watchlist since [] and has just connected - Reason: []</font>", COLOR_RED, COLOR_ADMIN_PINK, key_name_admin(read_from.ckey), message.timestamp, message.text));
            send2tgs_adminless_only("Watchlist", Dm.text("[] is on the watchlist and has just connected - Reason: []", key_name(read_from.ckey), message.text));
        }
    }
}
