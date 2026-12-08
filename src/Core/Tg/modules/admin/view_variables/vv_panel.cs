// The port's own code (DV912): the server half of the client's View Variables window, which stands for the HTML page tg's
// debug_variables builds (code/modules/admin/view_variables/view_variables.dm:9-349). Not a translation; it gathers what that page
// shows with tg's procs (vv_get_header, vv_get_dropdown, can_vv_get, vv_get_var, debug_variable) and turns the window's clicks into
// the href_list view_var_Topic reads (the page's links, __DEFINES/vv.dm:41-56).
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_vv_panel))]

namespace Anomaly.Core.Tg;

/// <summary>
/// DEVIATION(DV912): one client's View Variables window of one datum or list (tgui interface "ViewVariables"). The rows are static
/// data, sent when the window opens and when something refreshes it (the Refresh button, an edit, vv_update_display); the flags
/// (marked, tagged, var edited, deleted) are its data. The window closes when its datum is deleted.
/// </summary>
[DmPath("/datum/vv_panel")]
public partial class datum_vv_panel : datum
{
    /// <summary>The client the window was opened for.</summary>
    public client owner;

    /// <summary>The datum or list the window shows.</summary>
    public object thing;

    /// <summary>The thing's REF() when the window opened: the window's name and the target of its links.</summary>
    public string refid;

    /// <summary>One link of a vv_get_header line (tg's <a href> in the header HTML): its text, the window action it sends and that
    /// action's one parameter. A header line is a string, or a list of strings and links.</summary>
    public static DmList header_link(object text, string action, string param, object value) => Dm.list(Dm.text("[]", text), action, param, value);

    /// <summary>One header line of text parts and links, wrapped once so `. += header_line(...)` adds it as one entry (a list
    /// added to a list is spread into it).</summary>
    public static DmList header_line(params object[] parts) => Dm.list(Dm.list(parts));

    [DmParams("owner", "thing")]
    public override async DmTask New(params object[] __extra)
    {
        owner = Dm.arg<client>(__extra, 0);
        thing = Dm.arg<object>(__extra, 1);
        refid = Dm.@ref(thing);
        if (thing is datum target)
            RegisterSignal(target, COMSIG_QDELETING, nameof(on_thing_deleted));
        await DmTask.CompletedTask;
    }

    public override object Destroy(float? force = null)
    {
        if (thing is datum target)
            UnregisterSignal(target, COMSIG_QDELETING);
        if (owner?.vv_panels != null && ReferenceEquals(owner.vv_panels[refid], this))
            owner.vv_panels.Remove(refid);
        thing = null;
        owner = null;
        return base.Destroy(force);
    }

    [SignalHandler]
    [DmCallable]
    public virtual void on_thing_deleted(datum source = null)
    {
        SStgui.close_uis(this);
        qdel(this);
    }

    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "ViewVariables");
            ui.set_autoupdate(FALSE);
            await ui.open();
        }
        return null;
    }

    // Anyone the window was shown to reads it ("Show VV To Player" opens it for a player); every action is checked by view_var_Topic.
    public override object ui_state(mob user = null) => GLOB.always_state;

    public override void ui_close(mob user = null)
    {
        qdel(this);
    }

    // view_variables.dm:24-140: the title, the header, the dropdown and the var rows
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        DmList data = Dm.list();
        bool islist = Dm.islist(thing);
        bool is_alist = isalist(thing);
        object type = islist ? (is_alist ? "/alist" : "/list") : ((datum)thing).type;

        data["ref"] = refid;
        data["title"] = Dm.text("[] ([]) = []", thing, refid, type);
        data["type"] = Dm.text("[]", type);
        data["ref_line"] = Dm.text("@[]", Dm.copytext(refid, 2, -1)); // get rid of the brackets, add a @ prefix for copy pasting in asay
        data["is_list"] = islist;
        data["is_alist"] = is_alist;
        data["header"] = islist ? Dm.list(is_alist ? "/alist" : "/list") : ((datum)thing).vv_get_header();
        if (thing is atom shown)
        {
            data["icon"] = Dm.text("[]", shown.icon);
            data["icon_state"] = shown.icon_state;
        }

        DmList dropdown;
        if (islist)
        {
            dropdown = Dm.list();
            if (!is_alist)
            {
                VV_DROPDOWN_OPTION(dropdown, VV_HK_LIST_ADD, "Add Item");
                VV_DROPDOWN_OPTION(dropdown, VV_HK_LIST_ERASE_NULLS, "Remove Nulls");
                VV_DROPDOWN_OPTION(dropdown, VV_HK_LIST_ERASE_DUPES, "Remove Dupes");
                VV_DROPDOWN_OPTION(dropdown, VV_HK_LIST_SET_LENGTH, "Set len");
                VV_DROPDOWN_OPTION(dropdown, VV_HK_LIST_SHUFFLE, "Shuffle");
            }
            VV_DROPDOWN_OPTION(dropdown, VV_HK_EXPOSE, "Show VV To Player");
        }
        else
        {
            dropdown = ((datum)thing).vv_get_dropdown() as DmList ?? Dm.list();
        }
        data["dropdown"] = dropdown;

        DmList rows = Dm.list();
        if (is_alist)
        {
            var alist_value = (DmList)thing;
            foreach (object key in Dm.each(alist_value))
                rows.Add(Dm.list(debug_variable(key, alist_value[key], 0, alist_value)));
        }
        else if (islist)
        {
            var list_value = (DmList)thing;
            for (int i = 1; i <= Dm.length(list_value); i++)
            {
                object key = list_value[i];
                object value = null;
                if (IS_NORMAL_LIST(list_value) && IS_VALID_ASSOC_KEY(key))
                    value = list_value[key];
                rows.Add(Dm.list(debug_variable(i, value, 0, list_value)));
            }
        }
        else
        {
            var target = (datum)thing;
            DmList names = sort_list(Dm.var_names(target)) as DmList;
            foreach (object varname in Dm.each(names))
            {
                if (Dm.truthy(target.can_vv_get(varname)))
                    rows.Add(Dm.list(target.vv_get_var(varname)));
            }
        }
        data["vars"] = rows;
        await DmTask.CompletedTask;
        return data;
    }

    // view_variables.dm:75-89: the marked, tagged, var edited and deleted lines
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        datum_admins holder = owner?.holder;
        bool islist = Dm.islist(thing);
        data["marked"] = holder?.marked_datum != null && ReferenceEquals(holder.marked_datum, thing);
        data["tagged"] = holder != null ? LAZYFIND(holder.tagged_datums, thing) ?? 0 : 0;
        data["varedited"] = !islist && thing is datum edited && Dm.truthy(Dm.bitand(edited.datum_flags, DF_VAR_EDITED));
        data["deleted"] = !islist && thing is datum deleted && Dm.truthy(deleted.gc_destroyed);
        await DmTask.CompletedTask;
        return data;
    }

    // The page's links (VV_HREF_TARGET*, the Vars= links, the Refresh link) as the href_list view_var_Topic reads.
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot) || owner == null)
            return null;

        DmList href_list = Dm.list();
        href_list["_src_"] = "vars";
        href_list["admin_token"] = owner.holder?.href_token;
        switch (action as string)
        {
            case "vars": // Vars=REF (;special_varname=name)
                href_list["Vars"] = @params?["ref"] as string;
                if (@params?["special_varname"] is string special_varname)
                    href_list["special_varname"] = special_varname;
                break;
            case "refresh":
                href_list["datumrefresh"] = refid;
                break;
            case "option": // a dropdown option: [href_key]=TRUE;target=REF
                if (@params?["key"] is not string href_key || href_key.Length == 0)
                    return null;
                href_list[href_key] = TRUE;
                href_list[VV_HK_TARGET] = refid;
                break;
            case VV_HK_BASIC_EDIT or VV_HK_BASIC_CHANGE or VV_HK_BASIC_MASSEDIT
                or VV_HK_LIST_EDIT or VV_HK_LIST_CHANGE or VV_HK_LIST_REMOVE: // VV_HREF_TARGET_1V: one var or list index
                href_list[(string)action] = TRUE;
                href_list[VV_HK_TARGET] = refid;
                href_list[VV_HK_VARNAME] = Dm.text("[]", @params?["var"]);
                break;
            // the header links (topic.dm:44-147): rotatedatum=REF;rotatedir=, mobToDamage=REF;adjustDamage=, item_to_tweak=REF;var_tweak=
            case "rotate":
                href_list["rotatedatum"] = refid;
                href_list["rotatedir"] = @params?["dir"] as string;
                break;
            case "damage":
                href_list["mobToDamage"] = refid;
                href_list["adjustDamage"] = @params?["type"] as string;
                break;
            case "tweak":
                href_list["item_to_tweak"] = refid;
                href_list["var_tweak"] = @params?["var"] as string;
                break;
            default:
                return null;
        }
        await owner.view_var_Topic(Dm.list2params(href_list), href_list, null);
        return TRUE;
    }
}
