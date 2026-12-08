// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/view_variables/filterrific.dm, code/modules/client/client_procs.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the View Variables filter editor. DEVIATION(DV1047): the window sends values a client typed, so the filter type must be
// one of GLOB.master_filter_info, the keys of an edit must be that type's own (a forged key would reach filter()), the values are
// numbers, short texts or lists of numbers, an atom holds at most FILTERRIFIC_MAX_FILTERS filters, and the icon file of a filter is
// not set (tg asks BYOND's file prompt, which the port does not have); a renamed filter keeps its priority (tg's rename reads
// `filter_data["priority"]`, the atom's whole list, which gives null).

public partial class datum_filter_editor : datum
{
    /// The most filters an atom takes through the window.
    private const int FILTERRIFIC_MAX_FILTERS = 24;

    /// The largest priority a filter may be given (light_debug_number takes any finite number).
    private const float FILTERRIFIC_MAX_PRIORITY = 1000;

    /// The longest text of a filter's parameter or name.
    private const int FILTERRIFIC_MAX_TEXT = 128;

    // tg: code/modules/admin/view_variables/filterrific.dm:4
    [DmParams("target")]
    public override async DmTask New(params object[] __extra)
    {
        target = Dm.arg<atom>(__extra, 0);
    }

    // tg: code/modules/admin/view_variables/filterrific.dm:7
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_VAREDIT);
    }

    // tg: code/modules/admin/view_variables/filterrific.dm:10
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "Filterrific");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/view_variables/filterrific.dm:16
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        DmList data = Dm.list();
        // a matrix in the defaults (the colour filter's) goes to the window as its list of six numbers, as ui_data does for a filter's own
        data["filter_info"] = plain(GLOB.master_filter_info);
        await DmTask.CompletedTask;
        return data;
    }

    // tg: code/modules/admin/view_variables/filterrific.dm:20
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["target_name"] = target.name;
        DmList target_filter_data = Dm.list();
        foreach (DmList source_info in Dm.each_cast<DmList>(target.filter_data))
        {
            var filter_info = deep_copy_list(source_info) as DmList;
            // a matrix goes as its six numbers, a thing that is no number or text as its text (the window cannot show an icon)
            foreach (object key in Dm.each(filter_info).ToList())
                filter_info[key] = plain(filter_info[key]);
            Dm.append(ref target_filter_data, Dm.list(filter_info));
        }
        data["target_filter_data"] = target_filter_data;
        await DmTask.CompletedTask;
        return data;
    }

    // a value of the window's data: numbers and texts as they are, a matrix as list(a to f), lists and their values recursively, the rest as text
    private static object plain(object value)
    {
        switch (value)
        {
            case null:
            case string:
            case float:
            case int:
            case double:
                return value;
            case matrix m:
                return Dm.list(Dm.kv("a", m.a), Dm.kv("b", m.b), Dm.kv("c", m.c), Dm.kv("d", m.d), Dm.kv("e", m.e), Dm.kv("f", m.f));
            case DmList list:
            {
                DmList copy = list.Copy();
                for (float i = 1; i <= length(copy); i++)
                {
                    object key = copy[i];
                    if (key is float || key is int)
                        continue;
                    object item = copy[key];
                    object shown_key = plain(key);
                    if (item != null)
                        copy[shown_key] = plain(item);
                    else
                        copy[i] = shown_key;
                }
                return copy;
            }
            default:
                return Dm.text("[]", value);
        }
    }

    // the name of the filter the window names: a text of the atom's filters
    private DmList filter_named(object name) => name is string ? get_filter_data_of(name) : null;

    private DmList get_filter_data_of(object name) => target.get_filter_data(name) as DmList;

    // a value a window may write: a number, a short text, or a list of numbers (a colour matrix)
    private static bool clean_value(object value, out object clean)
    {
        clean = null;
        switch (value)
        {
            case float or int or double:
                clean = Convert.ToSingle(value);
                return true;
            case string text when text.Length <= FILTERRIFIC_MAX_TEXT:
                clean = text;
                return true;
            case DmList list when length(list) <= 20:
                DmList numbers = Dm.list();
                foreach (object item in Dm.each(list))
                {
                    if (item is not (float or int or double))
                        return false;
                    Dm.append(ref numbers, Convert.ToSingle(item));
                }
                clean = numbers;
                return true;
        }
        return false;
    }

    // a priority a window sent, within the bound, or null
    private static float? light_debug_priority(object value)
    {
        float? number = light_debug_number(value);
        return number != null ? clamp(number.Value, -FILTERRIFIC_MAX_PRIORITY, FILTERRIFIC_MAX_PRIORITY) : null;
    }

    // the parameters a window may set on a filter of the type: the type's own keys but the icon file
    private static DmList clean_params(object type, object raw)
    {
        if (type is not string kind || GLOB.master_filter_info[kind] is not DmList info || info["defaults"] is not DmList defaults || raw is not DmList data)
            return null;
        DmList clean = Dm.list();
        foreach (object key in Dm.each(data))
        {
            if (key is not string name || name == "icon" || name == "transform" || defaults[name] == null && !Dm.@in(name, defaults))
                continue;
            if (clean_value(data[key], out object value))
                clean[name] = value;
        }
        return clean;
    }

    // tg: code/modules/admin/view_variables/filterrific.dm:35
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        // the state checks the rights when the window updates, not at an act that comes after a deadmin
        if (!Dm.truthy(check_rights_for(ui.user.client, R_VAREDIT)) || QDELETED(target))
            return null;

        switch (Dm.str(action))
        {
            case "add_filter":
            {
                object target_name = @params["name"];
                if (target_name is not string name_text || name_text.Length > FILTERRIFIC_MAX_TEXT || @params["type"] is not string type || GLOB.master_filter_info[type] == null)
                    return null;
                float? priority = light_debug_priority(@params["priority"]);
                if (priority == null || length(target.filter_data) >= FILTERRIFIC_MAX_FILTERS)
                    return null;
                while (Dm.truthy(target.get_filter(name_text)))
                    name_text = Dm.str(Dm.text("[]-dupe", name_text));
                target.add_filter(name_text, priority.Value, Dm.list(Dm.kv("type", type)));
                return TRUE;
            }
            case "remove_filter":
                target.remove_filter(@params["name"]);
                return TRUE;
            case "rename_filter":
            {
                DmList filter_info = filter_named(@params["name"]);
                if (filter_info == null || @params["new_name"] is not string new_name || new_name.Length == 0 || new_name.Length > FILTERRIFIC_MAX_TEXT || Dm.truthy(target.get_filter(new_name)))
                    return null;
                target.remove_filter(@params["name"]);
                target.add_filter(new_name, filter_info["priority"], filter_info);
                return TRUE;
            }
            case "edit_filter":
            {
                DmList old = filter_named(@params["name"]);
                DmList new_filter = old == null ? null : clean_params(old["type"], @params["new_filter"]);
                float? priority = light_debug_priority(@params["priority"]);
                if (old == null || new_filter == null || priority == null)
                    return null;
                new_filter["type"] = old["type"];
                target.remove_filter(@params["name"]);
                target.add_filter(@params["name"], priority.Value, new_filter);
                return TRUE;
            }
            case "change_priority":
            {
                float? new_priority = light_debug_priority(@params["new_priority"]);
                if (new_priority == null)
                    return null;
                target.change_filter_priority(@params["name"], new_priority.Value);
                return TRUE;
            }
            case "transition_filter_value":
            case "modify_filter_value":
            {
                DmList old = filter_named(@params["name"]);
                DmList new_data = old == null ? null : clean_params(old["type"], @params["new_data"]);
                if (new_data == null)
                    return null;
                if (Dm.str(action) == "transition_filter_value")
                    target.transition_filter(@params["name"], new_data, 4);
                else
                    target.modify_filter(@params["name"], new_data);
                return TRUE;
            }
            case "modify_color_value":
            {
                if (filter_named(@params["name"]) == null)
                    return null;
                object new_color = await tgui_color_picker(ui.user, "Pick new filter color", "Filterrific Colors!");
                // the picker took time: the rights and the filter are checked again
                if (Dm.truthy(new_color) && Dm.truthy(check_rights_for(ui.user.client, R_VAREDIT)) && !QDELETED(target) && filter_named(@params["name"]) != null)
                {
                    target.transition_filter(@params["name"], Dm.list(Dm.kv("color", new_color)), 4);
                    return TRUE;
                }
                return null;
            }
            case "modify_icon_value":
                // tg asks BYOND's file prompt (input as icon): the port has none (file header)
                Dm.Deferred("code/modules/admin/view_variables/filterrific.dm:92", "modify_icon_value: BYOND's file prompt for an icon");
                to_chat(ui.user, span_warning("A filter's icon file cannot be picked here."), confidential: TRUE);
                return null;
            case "modify_transform_value":
            {
                DmList filter_info = filter_named(@params["name"]);
                if (filter_info == null)
                    return null;
                // the transform of a filter that has one (the layer filter's), the keys a to f
                if (@params["field_name"] is not "transform" || @params["transform_key"] is not string key || key.Length != 1 || !"abcdef".Contains(key, StringComparison.Ordinal))
                    return null;
                float? value = light_debug_number(@params["transform_value"]);
                if (value == null)
                    return null;
                var old_transform = filter_info["transform"] as matrix ?? new matrix();
                var new_transform = new matrix { a = old_transform.a, b = old_transform.b, c = old_transform.c, d = old_transform.d, e = old_transform.e, f = old_transform.f };
                switch (key)
                {
                    case "a": new_transform.a = clamp(value.Value, -500, 500); break;
                    case "b": new_transform.b = clamp(value.Value, -500, 500); break;
                    case "c": new_transform.c = clamp(value.Value, -500, 500); break;
                    case "d": new_transform.d = clamp(value.Value, -500, 500); break;
                    case "e": new_transform.e = clamp(value.Value, -500, 500); break;
                    default: new_transform.f = clamp(value.Value, -500, 500); break;
                }
                target.modify_filter(@params["name"], Dm.list(Dm.kv("transform", new_transform)));
                return TRUE;
            }
            case "mass_apply":
            {
                if (!Dm.truthy(check_rights_for(ui.user.client, R_FUN)))
                {
                    to_chat(ui.user, span_userdanger("Stay in your lane, jannie."));
                    return null;
                }
                Type target_path = @params["path"] is string path_text ? text2path(path_text) : null;
                // an atom type: the loop below is over the world's atoms
                if (target_path == null || !ispath(target_path, typeof(atom)))
                    return null;
                DmList filter_data_to_copy = target.filter_data;
                float count = 0;
                foreach (atom thing_at in Dm.each<atom>().ToList())
                {
                    if (!istype(thing_at, target_path))
                        continue;
                    thing_at.filter_data = deep_copy_list(filter_data_to_copy) as DmList;
                    await thing_at.update_filters();
                    count += 1;
                }
                message_admins(Dm.text("LOCAL CLOWN [] JUST MASS FILTER EDITED [] WITH PATH OF []!", ui.user.ckey, count, @params["path"]));
                log_admin(Dm.text("LOCAL CLOWN [] JUST MASS FILTER EDITED [] WITH PATH OF []!", ui.user.ckey, count, @params["path"]));
                return null;
            }
        }
        return null;
    }
}

public partial class client
{
    // tg: code/modules/client/client_procs.dm:1169
    public virtual async DmTask open_filter_editor(atom in_atom = null)
    {
        if (holder != null)
        {
            holder.filterrific = Dm.@new<datum_filter_editor>(in_atom);
            await holder.filterrific.ui_interact(mob);
        }
    }
}
