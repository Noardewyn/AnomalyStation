// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/view_variables/view_variables.dm, and GLOB.admin_notice and
// GLOB.vv_special_lists (code/_globalvars/admin.dm:14-31)
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// DEVIATION(DV912): tg builds an HTML page and browses it to the window "variables[REF]"; here debug_variables opens (or refreshes)
// the client's View Variables window for the thing, datum_vv_panel (vv_panel.cs), which gathers the same header, flags, dropdown and
// var rows. Left out: the vv asset and the cookie offset (the page's styles and search box), the sprite (getFlatIcon: the window
// names the icon and icon_state instead), the 1 tick sleep before the page is built (it only spread the HTML's cost).

public partial class datum_controller_global_vars
{
    // tg: code/_globalvars/admin.dm:14  GLOBAL_VAR_INIT(admin_notice, "") // Admin notice that all clients see when joining the server
    public object admin_notice;

    // tg: code/_globalvars/admin.dm:14
    public virtual void InitGlobaladmin_notice()
    {
        admin_notice = "";
        Dm.append(ref gvars_datum_init_order, "admin_notice");
    }

    // A list of all the special byond lists that need to be handled different by vv
    // tg: code/_globalvars/admin.dm:17  GLOBAL_LIST_INIT(vv_special_lists, init_special_list_names())
    public DmList vv_special_lists;

    // tg: code/_globalvars/admin.dm:17
    public virtual void InitGlobalvv_special_lists()
    {
        vv_special_lists = init_special_list_names();
        Dm.append(ref gvars_datum_init_order, "vv_special_lists");
    }
}

public static partial class GlobalProcs
{
    // tg: code/_globalvars/admin.dm:22  The vars of an /obj whose list locate(REF()) cannot find, or that are list-like but not lists
    // (BYOND's contents, overlays, verbs...). Every list var of the port is a DmList that locate finds by its ref, so the walk tg does
    // over a new obj's vars finds none; the port skips building that obj while GLOB is set up.
    public static DmList init_special_list_names() => Dm.list();
}

// tg: code/modules/admin/view_variables/view_variables.dm:4  ADMIN_VERB_ONLY_CONTEXT_MENU(debug_variables, R_NONE, "View Variables", /datum)
public partial class datum_admin_verb_debug_variables : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_debug_variables), "/datum/admin_verb/debug_variables/proc/__avd_do_verb", "thing", VERB_ARG_TYPE_DATUM, typeof(datum), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.debug_variables(structured_args["thing"]);
    }
}

public partial class client
{
    /// The client's open View Variables windows by their thing's REF() (tg names a browser window "variables[REF]").
    public DmList vv_panels;

    // This is kept as a separate proc because admins are able to show VV to non-admins
    // tg: code/modules/admin/view_variables/view_variables.dm:9
    public virtual async DmTask debug_variables(object thing)
    {
        if (usr?.client == null || usr.client.holder == null) //This is usr because admins can call the proc on other clients, even if they're not admins, to show them VVs.
        {
            to_chat(usr, span_danger("You need to be an administrator to access this."), confidential: TRUE);
            return;
        }

        if (!Dm.truthy(thing))
            return;

        bool islist = Dm.islist(thing);
        if (!islist && thing is not datum)
            return;

        string refid = Dm.@ref(thing);
        vv_panels ??= Dm.list();
        if (vv_panels[refid] is not datum_vv_panel panel)
        {
            panel = Dm.@new<datum_vv_panel>(this, thing);
            vv_panels[refid] = panel;
        }
        else
        {
            await panel.update_static_data(mob);
        }
        await panel.ui_interact(mob);
    }

    // tg: code/modules/admin/view_variables/view_variables.dm:352  pushes content into a span of the thing's open window; the
    // window recomputes its flags and rows from the thing instead, so this refreshes it (DV912)
    public virtual async DmTask vv_update_display(object thing, object span, object content)
    {
        if (thing == null || vv_panels?[Dm.@ref(thing)] is not datum_vv_panel panel)
            return;
        await panel.update_static_data(mob);
    }
}
