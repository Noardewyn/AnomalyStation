// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/tag.dm:57 (ADMIN_VERB display_tags); the window's datum is the
// port's own (DV799): it stands for the verb's HTML page.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_tag_menu))]

namespace Anomaly.Core.Tg;

// tg: code/modules/admin/tag.dm:57  ADMIN_VERB(display_tags, R_ADMIN, "View Tags", "Display all of the tagged datums.", ADMIN_CATEGORY_GAME)
public partial class datum_admin_verb_display_tags : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // DEVIATION(DV799): the page (browser "tag", "Tag Menu", 800x480) is the client's ViewTags window; opening it again refreshes it
        user.holder.tag_menu ??= Dm.@new<datum_tag_menu>(user);
        user.holder.tag_menu.owner = user; // the holder outlives a reconnect; the window belongs to the client that opened it
        await user.holder.tag_menu.ui_interact(user.mob);
    }
}

public partial class datum_admins
{
    /// <summary>The admin's View Tags window (DV799), kept so the verb and its Refresh link update one window as tg's browser id does.</summary>
    public datum_tag_menu tag_menu;
}

/// <summary>
/// DEVIATION(DV799): one admin's View Tags window (tgui interface "ViewTags"): tg's rows of the tagged datums as data, and the page's
/// links (Refresh, VV, UNTAG, MARK) as the href_list of tg's Topic procs. The PP, FLW and JMP links come with the player panel and
/// the jumps (AD3).
/// </summary>
[DmPath("/datum/tag_menu")]
public partial class datum_tag_menu : datum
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
            ui = Dm.@new<datum_tgui>(user, this, "ViewTags");
            ui.set_autoupdate(FALSE); // tg's page is drawn once; Refresh draws it again
            await ui.open();
        }
        return null;
    }

    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // tag.dm:58-101: one row per tagged datum
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList rows = Dm.list();
        DmList tagged_datums = owner?.holder?.tagged_datums;
        datum marked_datum = owner?.holder?.marked_datum;
        int index = 0;
        foreach (object item in Dm.each(tagged_datums))
        {
            index++;
            DmList row = Dm.list(Dm.kv("index", index));
            if (item is not datum iter_datum)
            {
                row["null"] = TRUE; // "Null reference - Check runtime logs!"
                stack_trace(Dm.text("Null datum found in tagged datum menu! User: []", owner), "code/modules/admin/tag.dm", 70);
                rows.Add(Dm.list(row));
                continue;
            }
            row["name"] = Dm.text("[]", iter_datum);
            row["ref"] = REF(iter_datum);
            row["type"] = Dm.text("[]", iter_datum.type);
            row["marked"] = ReferenceEquals(iter_datum, marked_datum);
            if (iter_datum is mob_living_carbon resolved_carbon) // TAG_CARBON_HEALTH
            {
                row["health"] = resolved_carbon.health;
                row["losses"] = Dm.list(resolved_carbon.get_brute_loss(), resolved_carbon.get_fire_loss(), resolved_carbon.get_tox_loss(), resolved_carbon.get_oxy_loss());
            }
            else if (iter_datum is mob_living resolved_living) // TAG_SIMPLE_HEALTH
                row["health"] = resolved_living.health;
            if (iter_datum is atom resolved_atom)
                row["coords"] = AREACOORD(resolved_atom);
            else if (iter_datum is datum_controller_subsystem resolved_subsystem)
                row["info"] = Dm.text("[]", resolved_subsystem.stat_entry());
            rows.Add(Dm.list(row));
        }
        await DmTask.CompletedTask;
        return Dm.list(Dm.kv("tags", rows));
    }

    // The page's links: Refresh (show_tags=1), ADMIN_VV (Vars=REF), TAG_DEL (del_tag=REF), TAG_MARK (mark_datum=REF)
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot) || owner?.holder == null)
            return null;

        DmList href_list = Dm.list();
        href_list["admin_token"] = GLOB.href_token; // HrefToken(forceGlobal = TRUE)
        string target = @params?["ref"] as string;
        switch (action as string)
        {
            case "refresh":
                href_list["_src_"] = "holder";
                href_list["show_tags"] = "1";
                break;
            case "vv":
                href_list["_src_"] = "vars";
                href_list["Vars"] = target;
                await owner.view_var_Topic(Dm.list2params(href_list), href_list, null);
                return TRUE;
            case "untag":
                href_list["_src_"] = "holder";
                href_list["del_tag"] = target;
                break;
            case "mark":
                href_list["_src_"] = "holder";
                href_list["mark_datum"] = target;
                break;
            default:
                return null;
        }
        await owner.holder.Topic(Dm.list2params(href_list), href_list);
        return TRUE;
    }
}
