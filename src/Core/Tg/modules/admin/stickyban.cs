// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/stickyban.dm, code/controllers/subsystem/stickyban.dm (the cache and the database's sync)
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The Sticky Ban Panel over the stickyban, stickyban_matched_ckey, stickyban_matched_ip and stickyban_matched_cid tables of the host's database
// (AdminSqlSeam, rules 13). tg leaves the matching of a connecting key, address and computer id against these bans to BYOND's own sticky ban
// engine (world.SetConfig("ban"), IsBanned's `..()`); the port has no such engine, so the host's login check (ServerHost.Admin.cs) runs the
// documented behaviour on the same tables, and this file is the panel and what the panel and the check share. DEVIATION(DV1065): SSstickyban is
// not a live subsystem (its Initialize imports the engine's config, which the port does not have): the bans are read from the database on each
// use, so tg's dbcache and its expiry are not needed, and what the subsystem's cache holds for the round (the matches, the bans put on
// timeout) is the world's StickyBanState; the engine's config and `revert` (the no-database path) have no counterpart, so a world without
// a database has no sticky bans; the keys an admin types are encoded before they are kept and shown; the admin exemptions of
// client_procs.dm:395 (an admin's connection takes the engine's bans away for a moment) are not needed, an admin is let through without
// being recorded (tg records the admin's key and address too), though the admins a ban matched are still counted for tg's
// STICKYBAN_MAX_ADMIN_MATCHES rogue signal. The login check matches and records only after the connection is accepted (the key is
// proven and the address is the one that answered), so a Hello that fails the key's checks never records or counts anything.

/// <summary>What tg's SSstickyban cache keeps for the round: the keys each ban caught since the round began and the bans put on timeout.</summary>
public sealed class StickyBanState
{
    /// <summary>The bans on timeout until the next round (the cache's <c>timeout</c>).</summary>
    public readonly HashSet<string> TimedOut = new(StringComparer.Ordinal);

    /// <summary>The keys a ban caught this round that it did not hold before (the cache's <c>matches_this_round</c>), by the ban's ckey.</summary>
    public readonly Dictionary<string, HashSet<string>> Matches = new(StringComparer.Ordinal);

    /// <summary>The admins a ban matched this round that it did not hold before (the cache's <c>admin_matches_this_round</c>), by the ban's ckey.</summary>
    public readonly Dictionary<string, HashSet<string>> AdminMatches = new(StringComparer.Ordinal);

    /// <summary>The world's state (the round's).</summary>
    public static StickyBanState Current => World.Current.GetExtension(static _ => new StickyBanState());
}

public static partial class GlobalProcs
{
    /// The ckeys of the sticky bans, in order.
    // tg: code/modules/admin/stickyban.dm:456
    public static DmList sticky_banned_ckeys(StickyBanTables tables = null)
    {
        DmList bans = Dm.list();
        tables ??= admin_sql()?.LoadStickyBans();
        if (tables == null)
            return bans;
        foreach (StickyBanRow row in tables.Bans)
            bans.Add(row.Ckey);
        return bans;
    }

    /// The sticky ban of a ckey as a list (message, admin, datetime, keys, whitelist, IP, computer_id, timeout, fromdb), null when there is none.
    // tg: code/modules/admin/stickyban.dm:464
    public static DmList get_stickyban_from_ckey(object ckey, StickyBanTables tables = null)
    {
        if (!Dm.truthy(ckey))
            return null;
        tables ??= admin_sql()?.LoadStickyBans(); // a page that shows every ban reads the tables once and passes them down
        if (tables == null)
            return null;
        string key = Dm.str(ckey);
        StickyBanRow row = tables.Bans.FirstOrDefault(b => b.Ckey == key);
        if (row == null)
            return null;
        DmList ban = Dm.list();
        ban["ckey"] = row.Ckey;
        ban["message"] = row.Reason;
        ban["reason"] = Dm.text("(InGameBan)([])", row.Admin);
        ban["admin"] = row.Admin;
        ban["datetime"] = row.Date;
        ban["type"] = Dm.list("sticky");
        DmList keys = Dm.list();
        DmList whitelist = Dm.list();
        foreach (StickyMatchedCkeyRow match in tables.Ckeys?.Where(m => m.Ban == key) ?? Enumerable.Empty<StickyMatchedCkeyRow>())
        {
            DmList entry = Dm.list();
            entry["stickyban"] = match.Ban;
            entry["matched_ckey"] = match.Ckey;
            entry["first_matched"] = match.First;
            entry["last_matched"] = match.Last;
            entry["exempt"] = match.Exempt ? 1 : 0;
            (match.Exempt ? whitelist : keys)[match.Ckey] = entry;
        }
        if (Dm.truthy(length(keys)))
            ban["keys"] = keys;
        if (Dm.truthy(length(whitelist)))
            ban["whitelist"] = whitelist;
        DmList computer_ids = Dm.list();
        foreach (StickyMatchedRow match in tables.Cids?.Where(m => m.Ban == key) ?? Enumerable.Empty<StickyMatchedRow>())
        {
            DmList entry = Dm.list();
            entry["stickyban"] = match.Ban;
            entry["matched_cid"] = match.Value;
            entry["first_matched"] = match.First;
            entry["last_matched"] = match.Last;
            computer_ids[match.Value] = entry;
        }
        if (Dm.truthy(length(computer_ids)))
            ban["computer_id"] = computer_ids;
        DmList ips = Dm.list();
        foreach (StickyMatchedRow match in tables.Ips?.Where(m => m.Ban == key) ?? Enumerable.Empty<StickyMatchedRow>())
        {
            DmList entry = Dm.list();
            entry["stickyban"] = match.Ban;
            entry["matched_ip"] = match.Value;
            entry["first_matched"] = match.First;
            entry["last_matched"] = match.Last;
            ips[match.Value] = entry;
        }
        if (Dm.truthy(length(ips)))
            ban["IP"] = ips;
        ban["timeout"] = StickyBanState.Current.TimedOut.Contains(key) ? TRUE : FALSE;
        ban["fromdb"] = TRUE;
        return ban;
    }
}

public partial class datum_admins
{
    // the Add action's reason and a ckey are kept to the database's column
    private const int STICKYBAN_REASON_MAX = 2048;

    private static bool still_banner(mob user) => user != null && Dm.truthy(check_rights_for(user.client, R_BAN));

    /// The Sticky Ban Panel's actions.
    // tg: code/modules/admin/stickyban.dm:1
    public virtual async DmTask stickyban(object action = null, DmList data = null)
    {
        if (!Dm.truthy(check_rights(R_BAN)))
            return;
        IAdminSql sql = admin_sql();
        mob user = usr;
        data ??= Dm.list();
        switch (Dm.str(action))
        {
            case "show":
                stickyban_show();
                break;
            case "add":
            {
                DmList ban = Dm.list();
                object ckey;
                ban["admin"] = usr.ckey;
                ban["type"] = Dm.list("sticky");
                ban["reason"] = Dm.text("(InGameBan)([])", usr.key); //this will be displayed in dd only

                if (Dm.truthy(data["ckey"]))
                    ckey = Dm.ckey(data["ckey"]);
                else
                {
                    ckey = await tgui_input_text(usr, "Ckey", "Ckey", "", 32, encode: FALSE);
                    if (!Dm.truthy(ckey))
                        return;
                    ckey = Dm.ckey(ckey);
                }
                if (!Dm.truthy(ckey))
                    return;
                ban["ckey"] = ckey;

                if (get_stickyban_from_ckey(ckey) != null)
                {
                    to_chat(usr, span_adminnotice("Error: Can not add a stickyban: User already has a current sticky ban"), confidential: TRUE);
                    return;
                }

                if (Dm.truthy(data["reason"]))
                    ban["message"] = html_encode(Dm.str(data["reason"]));
                else
                {
                    object reason = await tgui_input_text(usr, "Reason", "Reason", "Ban Evasion", STICKYBAN_REASON_MAX);
                    if (!Dm.truthy(reason))
                        return;
                    ban["message"] = Dm.text("[]", reason);
                }
                // the admin who answered is still allowed to
                if (!still_banner(user) || !ReferenceEquals(user, usr) && !still_banner(usr))
                    return;
                if (sql == null)
                {
                    // DEVIATION(DV1065): a sticky ban lives in the database, the port has no engine of its own to keep one
                    to_chat(usr, span_adminnotice("Error: Can not add a stickyban: no database"), confidential: TRUE);
                    return;
                }
                if (Dm.num(length(ban["message"])) > STICKYBAN_REASON_MAX)
                {
                    to_chat(usr, span_adminnotice("Error: Can not add a stickyban: the reason is too long"), confidential: TRUE);
                    return;
                }
                if (get_stickyban_from_ckey(ckey) != null)
                {
                    to_chat(usr, span_adminnotice("Error: Can not add a stickyban: User already has a current sticky ban"), confidential: TRUE);
                    return;
                }
                if (!sql.AddStickyBan(Dm.str(ckey), Dm.str(ban["message"]), Dm.str(usr.ckey)))
                {
                    to_chat(usr, span_adminnotice("Error: Can not add a stickyban: the database refused it"), confidential: TRUE);
                    return;
                }

                log_admin_private(Dm.text("[] has stickybanned [].\nReason: []", key_name(usr), ckey, ban["message"]));
                message_admins(span_adminnotice(Dm.text("[] has stickybanned [].\nReason: []", key_name_admin(usr), ckey, ban["message"])));
                break;
            }
            case "remove":
            {
                if (!Dm.truthy(data["ckey"]))
                    return;
                object ckey = data["ckey"];

                object ban = get_stickyban_from_ckey(ckey);
                if (ban == null)
                {
                    to_chat(usr, span_adminnotice(Dm.text("Error: No sticky ban for [] found!", ckey)), confidential: TRUE);
                    return;
                }
                if (Dm.eq(await tgui_alert(usr, Dm.text("Are you sure you want to remove the sticky ban on []?", ckey), "Are you sure", Dm.list("Yes", "No")), "No"))
                    return;
                if (!still_banner(user) || sql == null)
                    return;
                if (get_stickyban_from_ckey(ckey) == null)
                {
                    to_chat(usr, span_adminnotice("Error: The ban disappeared."), confidential: TRUE);
                    return;
                }
                StickyBanState.Current.TimedOut.Remove(Dm.str(ckey));
                StickyBanState.Current.Matches.Remove(Dm.str(ckey));
                StickyBanState.Current.AdminMatches.Remove(Dm.str(ckey));
                sql.RemoveStickyBan(Dm.str(ckey));

                log_admin_private(Dm.text("[] removed []'s stickyban", key_name(usr), ckey));
                message_admins(span_adminnotice(Dm.text("[] removed []'s stickyban", key_name_admin(usr), ckey)));
                break;
            }
            case "remove_alt":
            {
                if (!Dm.truthy(data["ckey"]))
                    return;
                object ckey = data["ckey"];
                if (!Dm.truthy(data["alt"]))
                    return;
                object alt = Dm.ckey(data["alt"]);
                DmList ban = get_stickyban_from_ckey(ckey);
                if (ban == null)
                {
                    to_chat(usr, span_adminnotice(Dm.text("Error: No sticky ban for [] found!", ckey)), confidential: TRUE);
                    return;
                }

                if (!Dm.truthy((ban["keys"] as DmList)?[alt]) || Dm.eq(alt, ckey))
                {
                    to_chat(usr, span_adminnotice(Dm.text("Error: [] is not linked to []'s sticky ban!", alt, ckey)), confidential: TRUE);
                    return;
                }

                if (Dm.eq(await tgui_alert(usr, Dm.text("Are you sure you want to disassociate [] from []'s sticky ban? \nNote: Nothing stops byond from re-linking them, Use [E] to exempt them", alt, ckey), "Are you sure", Dm.list("Yes", "No")), "No"))
                    return;
                if (!still_banner(user) || sql == null)
                    return;

                //we have to do this again incase something changes
                ban = get_stickyban_from_ckey(ckey);
                if (ban == null)
                {
                    to_chat(usr, span_adminnotice("Error: The ban disappeared."), confidential: TRUE);
                    return;
                }
                if (!Dm.truthy((ban["keys"] as DmList)?[alt]))
                {
                    to_chat(usr, span_adminnotice(Dm.text("Error: [] link to []'s sticky ban disappeared.", alt, ckey)), confidential: TRUE);
                    return;
                }
                sql.RemoveStickyAlt(Dm.str(ckey), Dm.str(alt));

                log_admin_private(Dm.text("[] has disassociated [] from []'s sticky ban", key_name(usr), alt, ckey));
                message_admins(span_adminnotice(Dm.text("[] has disassociated [] from []'s sticky ban", key_name_admin(usr), alt, ckey)));
                break;
            }
            case "edit":
            {
                if (!Dm.truthy(data["ckey"]))
                    return;
                object ckey = data["ckey"];
                DmList ban = get_stickyban_from_ckey(ckey);
                if (ban == null)
                {
                    to_chat(usr, span_adminnotice(Dm.text("Error: No sticky ban for [] found!", ckey)), confidential: TRUE);
                    return;
                }
                object oldreason = ban["message"];
                // the old reason is shown as it was typed
                object reason = await tgui_input_text(usr, "Reason", "Reason", html_decode(Dm.str(ban["message"])), STICKYBAN_REASON_MAX);
                if (!Dm.truthy(reason) || Dm.eq(reason, oldreason))
                    return;
                if (!still_banner(user) || sql == null)
                    return;
                //we have to do this again incase something changed while we waited for input
                ban = get_stickyban_from_ckey(ckey);
                if (ban == null)
                {
                    to_chat(usr, span_adminnotice("Error: The ban disappeared."), confidential: TRUE);
                    return;
                }
                if (!sql.EditStickyReason(Dm.str(ckey), Dm.str(reason)))
                {
                    to_chat(usr, span_adminnotice("Error: Can not edit the reason: the database refused it"), confidential: TRUE);
                    return;
                }

                log_admin_private(Dm.text("[] has edited []'s sticky ban reason from [] to []", key_name(usr), ckey, oldreason, reason));
                message_admins(span_adminnotice(Dm.text("[] has edited []'s sticky ban reason from [] to []", key_name_admin(usr), ckey, oldreason, reason)));
                break;
            }
            case "exempt":
            case "unexempt":
            {
                bool exempting = Dm.eq(action, "exempt");
                if (!Dm.truthy(data["ckey"]))
                    return;
                object ckey = data["ckey"];
                if (!Dm.truthy(data["alt"]))
                    return;
                object alt = Dm.ckey(data["alt"]);
                DmList ban = get_stickyban_from_ckey(ckey);
                if (ban == null)
                {
                    to_chat(usr, span_adminnotice(Dm.text("Error: No sticky ban for [] found!", ckey)), confidential: TRUE);
                    return;
                }

                string list_name = exempting ? "keys" : "whitelist";
                if (!Dm.truthy((ban[list_name] as DmList)?[alt]) || exempting && Dm.eq(alt, ckey))
                {
                    to_chat(usr, span_adminnotice(exempting ? Dm.text("Error: [] is not linked to []'s sticky ban!", alt, ckey) : Dm.text("Error: [] is not exempt from []'s sticky ban!", alt, ckey)), confidential: TRUE);
                    return;
                }

                if (Dm.eq(await tgui_alert(usr, Dm.text(exempting ? "Are you sure you want to exempt [] from []'s sticky ban?" : "Are you sure you want to unexempt [] from []'s sticky ban?", alt, ckey), "Are you sure", Dm.list("Yes", "No")), "No"))
                    return;
                if (!still_banner(user) || sql == null)
                    return;

                //we have to do this again incase something changes
                ban = get_stickyban_from_ckey(ckey);
                if (ban == null)
                {
                    to_chat(usr, span_adminnotice("Error: The ban disappeared."), confidential: TRUE);
                    return;
                }
                if (!Dm.truthy((ban[list_name] as DmList)?[alt]))
                {
                    to_chat(usr, span_adminnotice(exempting ? Dm.text("Error: []'s link to []'s sticky ban disappeared.", alt, ckey) : Dm.text("Error: []'s exemption from []'s sticky ban disappeared.", alt, ckey)), confidential: TRUE);
                    return;
                }
                sql.SetStickyExempt(Dm.str(ckey), Dm.str(alt), exempting);

                log_admin_private(Dm.text("[] has [] [] from []'s sticky ban", key_name(usr), exempting ? "exempted" : "unexempted", alt, ckey));
                message_admins(span_adminnotice(Dm.text("[] has [] [] from []'s sticky ban", key_name_admin(usr), exempting ? "exempted" : "unexempted", alt, ckey)));
                break;
            }
            case "timeout":
            {
                if (!Dm.truthy(data["ckey"]))
                    return;
                if (sql == null)
                {
                    to_chat(usr, span_adminnotice("No database connection!"), confidential: TRUE);
                    return;
                }

                object ckey = data["ckey"];

                if (Dm.eq(await tgui_alert(usr, Dm.text("Are you sure you want to put []'s stickyban on timeout until next round (or removed)?", ckey), "Are you sure", Dm.list("Yes", "No")), "No"))
                    return;
                if (!still_banner(user))
                    return;
                if (get_stickyban_from_ckey(ckey) == null)
                {
                    to_chat(usr, span_adminnotice(Dm.text("Error: No sticky ban for [] found!", ckey)), confidential: TRUE);
                    return;
                }

                StickyBanState.Current.TimedOut.Add(Dm.str(ckey));

                log_admin_private(Dm.text("[] has put []'s sticky ban on timeout.", key_name(usr), ckey));
                message_admins(span_adminnotice(Dm.text("[] has put []'s sticky ban on timeout.", key_name_admin(usr), ckey)));
                break;
            }
            case "untimeout":
            {
                if (!Dm.truthy(data["ckey"]))
                    return;
                if (sql == null)
                {
                    to_chat(usr, span_adminnotice("No database connection!"), confidential: TRUE);
                    return;
                }
                object ckey = data["ckey"];

                if (Dm.eq(await tgui_alert(usr, Dm.text("Are you sure you want to lift the timeout on []'s stickyban?", ckey), "Are you sure", Dm.list("Yes", "No")), "No"))
                    return;
                if (!still_banner(user))
                    return;

                if (get_stickyban_from_ckey(ckey) == null)
                {
                    to_chat(usr, span_adminnotice(Dm.text("Error: No sticky ban for [] found!", ckey)), confidential: TRUE);
                    return;
                }
                StickyBanState.Current.TimedOut.Remove(Dm.str(ckey));

                log_admin_private(Dm.text("[] has taken []'s sticky ban off of timeout.", key_name(usr), ckey));
                message_admins(span_adminnotice(Dm.text("[] has taken []'s sticky ban off of timeout.", key_name_admin(usr), ckey)));
                break;
            }
            case "revert":
                // the no-database link: it restores the engine's config to the round's start (the port has no engine, and a database)
                admin_deferred("code/modules/admin/stickyban.dm:338", "stickyban revert: the engine's config restored to its roundstart state (the port's bans are the database's)");
                break;
        }
    }

    /// The panel's block of a sticky ban.
    // tg: code/modules/admin/stickyban.dm:372
    public virtual string stickyban_gethtml(object ckey, StickyBanTables tables = null)
    {
        DmList ban = get_stickyban_from_ckey(ckey, tables);
        if (ban == null)
            return null;
        string timeout = Dm.text("<a href='byond://?_src_=holder;[];stickyban=[]&ckey=[]'>[[]]</a>", HrefToken(), Dm.truthy(ban["timeout"]) ? "untimeout" : "timeout", ckey, Dm.truthy(ban["timeout"]) ? "untimeout" : "timeout");
        DmList output = Dm.list(Dm.text("\n\t\t<a href='byond://?_src_=holder;[];stickyban=remove&ckey=[]'>[-]</a>\n\t\t[]\n\t\t<b>[]</b>\n\t\t<br />\"\n\t\t[] <b><a href='byond://?_src_=holder;[];stickyban=edit&ckey=[]'>[Edit]</a></b><br />\n\t",
            HrefToken(), ckey, timeout, ckey, ban["message"], HrefToken(), ckey));
        if (Dm.truthy(ban["admin"]))
            output.Add(Dm.text("[]<br>", ban["admin"]));
        else
            output.Add("LEGACY<br>");
        output.Add("Caught keys<br>\n<ol>");
        foreach (object key in Dm.each(ban["keys"]))
        {
            if (Dm.eq(Dm.ckey(key), ckey))
                continue;
            output.Add(Dm.text("<li><a href='byond://?_src_=holder;[];stickyban=remove_alt&ckey=[]&alt=[]'>[-]</a>[]<a href='byond://?_src_=holder;[];stickyban=exempt&ckey=[]&alt=[]'>[E]</a></li>",
                HrefToken(), ckey, Dm.ckey(key), key, HrefToken(), ckey, Dm.ckey(key)));
        }

        foreach (object key in Dm.each(ban["whitelist"]))
        {
            if (Dm.eq(Dm.ckey(key), ckey))
                continue;
            output.Add(Dm.text("<li><a href='byond://?_src_=holder;[];stickyban=remove_alt&ckey=[]&alt=[]'>[-]</a>[]<a href='byond://?_src_=holder;[];stickyban=unexempt&ckey=[]&alt=[]'>[UE]</a></li>",
                HrefToken(), ckey, Dm.ckey(key), key, HrefToken(), ckey, Dm.ckey(key)));
        }

        output.Add("</ol>\n");
        return output.Join("");
    }

    /// The Sticky Ban Panel's page.
    // tg: code/modules/admin/stickyban.dm:430
    public virtual void stickyban_show()
    {
        if (!Dm.truthy(check_rights(R_BAN)))
            return;
        StickyBanTables tables = admin_sql()?.LoadStickyBans();
        DmList bans = sticky_banned_ckeys(tables);
        DmList banhtml = Dm.list();
        foreach (object key in Dm.each(bans))
        {
            object ckey = Dm.ckey(key);
            banhtml.Add("<br /><hr />\n");
            banhtml.Add(stickyban_gethtml(ckey, tables));
        }

        string html = Dm.text("\n\t<head>\n\t\t<title>Sticky Bans</title>\n\t</head>\n\t<body>\n\t\t<h2>All Sticky Bans:</h2> <a href='byond://?_src_=holder;[];stickyban=add'>[+]</a><br>\n\t\t[]\n\t</body>\n\t", HrefToken(), banhtml.Join(""));
        ClientSeam.Browse(usr, html, "window=stickybans;size=700x400"); // usr << browse(html, "window=stickybans;size=700x400")
    }
}

// tg: code/modules/admin/stickyban.dm:484  ADMIN_VERB(panel_sticky_ban, R_BAN, "Sticky Ban Panel", "List and manage sticky bans.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_panel_sticky_ban : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.stickyban_show();
        await DmTask.CompletedTask;
    }
}
