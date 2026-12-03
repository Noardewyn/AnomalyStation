// Translated from tgstation (snapshot 1d99bd7f): code/modules/library/admin_only.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The admins' library console (LibraryAdmin) and its book viewer (AdminBookViewer): the archive's moderation, hiding and restoring
// uploaded books with a logged reason. The library and library_action tables are the host's archive (LibraryArchiveSeam, D76),
// answering tg's queries (rules 13); without an archive the console's window closes at once (ui_status, tg's own no-connection
// path). The var blocks are generated but the database rows' untyped vars, held here as DM values (the converter typed them as
// paths).

// tg: code/modules/library/admin_only.dm:5
public partial class obj_machinery_computer_libraryconsole_admin_only_do_not_map_in_you_fucker : obj_machinery_computer_libraryconsole
{
    // tg: code/modules/library/admin_only.dm:1-3  the file's own #defines
    private const string BOOK_ADMIN_DELETE = "deleted";
    private const string BOOK_ADMIN_RESTORE = "undeleted";
    private const string BOOK_ADMIN_REPORT = "reported";

    // tg: code/modules/library/admin_only.dm:17
    public override object can_db_request()
    {
        if (Dm.truthy(sending_request))
            return FALSE;
        return TRUE;
    }

    // tg: code/modules/library/admin_only.dm:22
    public override object hash_search_info()
    {
        object dot = base.hash_search_info();
        return Dm.text("[]-[]-[]", dot, ckey, show_deleted);
    }

    // tg: code/modules/library/admin_only.dm:26
    public override async DmTask update_page_contents()
    {
        if (Dm.truthy(sending_request)) //Final defense against nerds spamming db requests
            return;
        sending_request = TRUE;
        search_page = clamp(search_page, 0, page_count);
        // tg: :31-44  the library table's page query with the deleted books and the uploaders' ckeys (SELECT id, author, title,
        // category, ckey, deleted ... ORDER BY id DESC LIMIT :skip, :take): the host's archive
        List<LibraryBookRow> query_library_list_books = LibraryArchiveSeam.Current?.Search(search_terms(), (int)(BOOKS_PER_PAGE * search_page), (int)BOOKS_PER_PAGE);
        await DmTask.CompletedTask;
        sending_request = FALSE;
        page_content.Cut();
        if (query_library_list_books == null)
            return;
        foreach (LibraryBookRow row in query_library_list_books)
        {
            page_content.Add(Dm.list(Dm.list(
                Dm.kv("id", (float)row.Id),
                Dm.kv("author", Dm.html_decode(row.Author)),
                Dm.kv("title", Dm.html_decode(row.Title)),
                Dm.kv("category", row.Category),
                Dm.kv("author_ckey", row.Ckey),
                Dm.kv("deleted", row.Deleted is long deleted ? (float)deleted : null)
            )));
        }
    }

    // The admins' terms: tg's admin queries add the uploader's ckey and, with show_deleted, the hidden books (admin_only.dm:29-34).
    public override LibrarySearch search_terms() => base.search_terms() with { Ckey = Dm.text("[]", ckey), ShowDeleted = Dm.truthy(show_deleted) };

    // tg: code/modules/library/admin_only.dm:62
    public override async DmTask update_page_count()
    {
        float bookcount = 0;
        // tg: :63-72  the library table's admin count query (SELECT COUNT(id) ... with the ckey and show_deleted terms): the host's
        // archive; tg returns on a failed query
        long? query_library_count_books = LibraryArchiveSeam.Current?.Count(search_terms());
        await DmTask.CompletedTask;
        if (query_library_count_books == null)
            return;
        bookcount = query_library_count_books.Value;

        page_count = round(MathF.Max(bookcount - 1, 0) / BOOKS_PER_PAGE); //This is just floor()
        search_page = clamp(search_page, 0, page_count);
    }

    // tg: code/modules/library/admin_only.dm:84
    public override async DmTask<object> ui_status(mob user = null, datum_ui_state state = null)
    {
        if (!Dm.truthy(check_rights_for(user.client, R_BAN)))
            return UI_CLOSE;
        if (!Dm.truthy(library_archive_connect()))
        {
            can_connect = FALSE;
            return UI_CLOSE;
        }
        return UI_INTERACTIVE;
    }

    // tg: code/modules/library/admin_only.dm:92
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
        {
            // We'll always trigger a search attempt if the parent does something, this ensures the ui is v fast to update
            Waiting.Detach(update_db_info()); // INVOKE_ASYNC(src, PROC_REF(update_db_info))
            return dot;
        }
        switch (action)
        {
            case "set_search_ckey":
                ckey = (string)@params["ckey"];
                Waiting.Detach(update_db_info()); // INVOKE_ASYNC(src, PROC_REF(update_db_info))
                return TRUE;
            case "refresh":
                last_search_hash = "";
                Waiting.Detach(update_db_info()); // INVOKE_ASYNC(src, PROC_REF(update_db_info))
                return TRUE;
            case "hide_book":
            {
                object reason = @params["delete_reason"];
                object id = @params["book_id"];
                client actor = ui.user?.client;
                if (actor == null)
                    return dot;
                Waiting.Detach(hide_book(id, reason, actor)); // INVOKE_ASYNC(src, PROC_REF(hide_book), id, reason, actor)
                return TRUE;
            }
            case "unhide_book":
            {
                object reason = @params["free_reason"];
                object id = @params["book_id"];
                client actor = ui.user?.client;
                if (actor == null)
                    return dot;
                Waiting.Detach(unhide_book(id, reason, actor)); // INVOKE_ASYNC(src, PROC_REF(unhide_book), id, reason, actor)
                return TRUE;
            }
            case "get_history":
            {
                object id = @params["book_id"];
                book_history[Dm.text("[]", id)] = await get_book_history(id);
                return TRUE;
            }
            case "view_book":
            {
                object id = @params["book_id"];
                await view_book(id, ui.user);
                return TRUE;
            }
            case "toggle_raw":
                view_raw = Dm.num(!Dm.truthy(view_raw));
                return TRUE;
            case "toggle_deleted":
                show_deleted = Dm.num(!Dm.truthy(show_deleted));
                Waiting.Detach(update_db_info()); // INVOKE_ASYNC(src, PROC_REF(update_db_info))
                return TRUE;
        }
        return dot;
    }

    // tg: code/modules/library/admin_only.dm:137
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList dot = await base.ui_data(user) as DmList;
        dot["view_raw"] = view_raw;
        dot["show_deleted"] = show_deleted;
        DmList histories = Dm.list();
        foreach (object id in Dm.each(book_history))
        {
            DmList insert = Dm.list();
            foreach (datum_book_history_entry entry in Dm.each<datum_book_history_entry>(book_history[id]))
                Dm.append(ref insert, Dm.list(entry.serialize()));
            histories[id] = insert;
        }
        dot["history"] = histories;
        return dot;
    }

    // tg: code/modules/library/admin_only.dm:150
    public virtual async DmTask view_book(object id = null, mob show_to = null)
    {
        if (!Dm.truthy(library_archive_connect()))
        {
            can_connect = FALSE;
            message_admins(I18n.T("Failed to establish database connection."));
            return;
        }

        // tg: :156-159  SELECT * FROM library WHERE id=:id: the host's archive, the hidden books included
        List<LibraryBookRow> query_library_view = LibraryArchiveSeam.Current?.Find(Dm.text("[]", id), withDeleted: true);
        if (query_library_view == null)
            return;
        foreach (LibraryBookRow row in query_library_view)
        {
            datum_admin_book_viewer viewer = Dm.@new<datum_admin_book_viewer>();
            viewer.set_owner(this);
            viewer.id = (float)row.Id;
            viewer.author = row.Author;
            viewer.title = row.Title;
            viewer.content = row.Content;
            viewer.category = row.Category;
            viewer.author_ckey = row.Ckey;
            viewer.creation_time = row.Datetime;
            viewer.deleted = row.Deleted is long deleted ? (float)deleted : null;
            viewer.creation_round = row.RoundIdCreated is long round_id ? (float)round_id : null;
            viewer.history = (DmList)await get_book_history(id);
            await viewer.ui_interact(show_to);
            break;
        }
    }

    // tg: code/modules/library/admin_only.dm:181
    public virtual async DmTask<object> get_book_history(object id = null)
    {
        // tg: :182-187  SELECT id, book, reason, ckey, datetime, action, INET_NTOA(ip_addr) FROM library_action WHERE book=:id: the
        // host's archive; a failed query (or no archive) gives tg's empty list
        List<LibraryActionRow> query_book_history = LibraryArchiveSeam.Current?.History(Dm.text("[]", id));
        await DmTask.CompletedTask;
        if (query_book_history == null)
            return Dm.list();
        DmList full_history = Dm.list();
        foreach (LibraryActionRow row in query_book_history)
        {
            datum_book_history_entry history = Dm.@new<datum_book_history_entry>();
            history.id = (float)row.Id;
            history.book = (float)row.Book;
            history.reason = row.Reason;
            history.ckey = row.Ckey;
            history.datetime = row.Datetime;
            history.action = row.Action;
            history.ip_addr = row.IpAddr;
            full_history.Add(history);
        }
        return full_history;
    }

    // tg: code/modules/library/admin_only.dm:206
    public virtual async DmTask hide_book(object id = null, object reason = null, client admin = null)
    {
        if (!Dm.truthy(library_archive_connect()))
        {
            can_connect = FALSE;
            to_chat(admin, span_danger(I18n.T("Failed to establish database connection.")));
            return;
        }
        if (!Dm.truthy(check_rights_for(admin, R_BAN)))
        {
            log_admin_private(Dm.text("[] tried to hide a book without the required perms", admin.ckey));
            message_admins(Dm.text("[] tried to hide a book without the required perms", admin.ckey));
            return;
        }

        // tg: :217-237  UPDATE library SET deleted = 1, then the library_action row (BOOK_ADMIN_DELETE): the host's archive
        if (LibraryArchiveSeam.Current?.SetDeleted(Dm.text("[]", id), true) != true)
            return;
        if (LibraryArchiveSeam.Current?.LogAction(Dm.text("[]", id), reason == null ? null : Dm.text("[]", reason), admin.ckey, BOOK_ADMIN_DELETE, admin.address == null ? null : Dm.text("[]", admin.address)) != true)
            return;
        string log_reason = Dm.text("([]) hid book #[][]", admin.ckey, id, Dm.truthy(reason) ? Dm.text(": \"[]\"", reason) : "");
        log_admin_private(log_reason);
        library_updated();
        await update_db_info();
    }

    // tg: code/modules/library/admin_only.dm:241
    public virtual async DmTask unhide_book(object id = null, object reason = null, client admin = null)
    {
        if (!Dm.truthy(library_archive_connect()))
        {
            can_connect = FALSE;
            to_chat(admin, span_danger(I18n.T("Failed to establish database connection.")));
            return;
        }
        if (!Dm.truthy(check_rights_for(admin, R_BAN)))
        {
            log_admin_private(Dm.text("[] tried to unhide a book without the required perms", admin.ckey));
            message_admins(Dm.text("[] tried to unhide a book without the required perms", admin.ckey));
            return;
        }

        // tg: :252-271  UPDATE library SET deleted = NULL, then the library_action row (BOOK_ADMIN_RESTORE): the host's archive
        if (LibraryArchiveSeam.Current?.SetDeleted(Dm.text("[]", id), false) != true)
            return;
        if (LibraryArchiveSeam.Current?.LogAction(Dm.text("[]", id), reason == null ? null : Dm.text("[]", reason), admin.ckey, BOOK_ADMIN_RESTORE, admin.address == null ? null : Dm.text("[]", admin.address)) != true)
            return;
        log_admin_private(Dm.text("([]) unhid book #[]", admin.ckey, id));
        library_updated();
        await update_db_info();
    }
}

/// This mostly exists to document the form of the library_action table, since it doesn't do that good a job on its own
// tg: code/modules/library/admin_only.dm:277
public partial class datum_book_history_entry : datum
{
    // tg: code/modules/library/admin_only.dm:278, :288  var/id, var/action: a row's values (a number and a text), not paths
    public object id;
    public object action;

    // tg: code/modules/library/admin_only.dm:292
    public virtual object serialize()
    {
        DmList data = Dm.list();
        data["id"] = id;
        data["book"] = book;
        data["reason"] = reason;
        data["ckey"] = ckey;
        data["datetime"] = datetime;
        data["action"] = action;
        data["address"] = ip_addr;
        return data;
    }
}

/// Weaps around a book's sql data, feeds it into a ui that allows us to at base view the contents of the book
// tg: code/modules/library/admin_only.dm:305
public partial class datum_admin_book_viewer : datum
{
    // tg: code/modules/library/admin_only.dm:310, :318  var/id, var/category: a row's values (a number and a text), not paths
    public object id;
    public object category;

    // tg: code/modules/library/admin_only.dm:330
    public virtual void set_owner(obj_machinery_computer_libraryconsole_admin_only_do_not_map_in_you_fucker owner = null)
    {
        owner_ref = WEAKREF(owner) as datum_weakref;
        view_raw = owner.view_raw;
    }

    // tg: code/modules/library/admin_only.dm:334
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        object dot = await base.ui_interact(user, ui);
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "AdminBookViewer");
            ui.set_autoupdate(FALSE); // Nothing is changing here brother
            await ui.open();
        }
        return dot;
    }

    // tg: code/modules/library/admin_only.dm:342
    public override async DmTask<object> ui_status(mob user = null, datum_ui_state state = null)
    {
        if (!Dm.truthy(check_rights_for(user.client, R_BAN)))
            return UI_CLOSE;
        return UI_INTERACTIVE;
    }

    // tg: code/modules/library/admin_only.dm:347
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["view_raw"] = view_raw;
        data["id"] = id;
        data["author"] = author;
        data["title"] = title;
        data["content"] = content;
        data["category"] = category;
        data["author_ckey"] = author_ckey;
        data["creation_time"] = creation_time;
        data["deleted"] = deleted;
        data["creation_round"] = creation_round;
        data["history"] = Dm.list();
        foreach (datum_book_history_entry entry in Dm.each_cast<datum_book_history_entry>(history))
            Dm.append_at(data, "history", Dm.list(entry.serialize()));

        return data;
    }
}
