// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/view_variables/debug_variables.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but the matrix's table and the icon's inline image (VARSICON is not defined in tg's build). DEVIATION(DV799): a
// variable's line is a row the client's View Variables window draws, not an <li>: "name", "value" (the text tg prints), "ref" (the
// Vars= link: what clicking the value opens), "name_ref" (a datum or list key's link), "items" (an expanded list's rows), "resolve"
// (a weakref's Resolve link) and "edit": "datum" (the E, C and M links, "name" the var), "list" (E, C and -, "index" the
// position) or "alist" (read only). Text is not HTML-encoded: the window draws it as text.

public static partial class GlobalProcs
{
    /// Get displayed variable in VV variable list
    // tg: code/modules/admin/view_variables/debug_variables.dm:3
    public static DmList debug_variable(object name, object value, object level, object owner, object sanitize = null, object display_flags = null)
    {
        sanitize ??= TRUE;
        display_flags ??= NONE;
        DmList row = Dm.list();
        if (Dm.truthy(owner))
        {
            if (isalist(owner))
            {
                row["edit"] = "alist";
            }
            else if (Dm.islist(owner))
            {
                var list_owner = (DmList)owner;
                object index = name;
                if (value == null)
                    value = list_owner[name];
                else
                    name = list_owner[name]; //name is really the index until this line
                row["edit"] = "list";
                row["index"] = index;
            }
            else
            {
                row["edit"] = "datum";
            }
        }

        string name_part = Dm.text("[]", name);
        if (Dm.num(level) > 0 || Dm.islist(owner)) //handling keys in assoc lists
        {
            if (name is datum)
            {
                name_part = Dm.text("[] []", name, Dm.@ref(name));
                row["name_ref"] = Dm.@ref(name);
            }
            else if (name is DmList list_value)
            {
                name_part = Dm.text(" /list ([]) []", Dm.length(list_value), Dm.@ref(name));
                row["name_ref"] = Dm.@ref(name);
            }
        }
        row["name"] = name_part;

        DmList item = _debug_variable_value(name, value, level, owner, sanitize, display_flags);
        foreach (object key in Dm.each(item))
            row[key] = item[key];
        return row;
    }

    // This is split into a separate proc mostly to make errors that happen not break things too much
    // tg: code/modules/admin/view_variables/debug_variables.dm:35
    public static DmList _debug_variable_value(object name, object value, object level, object owner, object sanitize, object display_flags)
    {
        // isappearance(value): get_vv_appearance is the appearance debugger's mirror (debug_variable_appearance.dm), BYOND's appearances (rules 13)

        // Make sure this line can never runtime (the port's REF() refuses a number or text, so only a datum or list prints one)
        DmList dot = Dm.list(Dm.kv("value", Dm.text("DISPLAY_ERROR: ([] [])", value, value is datum or DmList ? Dm.@ref(value) : "")));
        try
        {
            if (value == null)
                return Dm.list(Dm.kv("value", "null"));

            if (Dm.istext(value))
                return Dm.list(Dm.kv("value", Dm.text("\"[]\"", value)));

            if (Dm.isicon(value))
                return Dm.list(Dm.kv("value", Dm.text("/icon ([])", value)));

            if (value is dm_filter filter_value)
                return Dm.list(Dm.kv("value", Dm.text("/filter ([] [])", filter_value.type, Dm.@ref(filter_value))));

            if (Dm.isfile(value))
                return Dm.list(Dm.kv("value", Dm.text("'[]'", value)));

            if (value is datum datum_value)
                return datum_value.debug_variable_value(name, level, owner, sanitize, display_flags);

            if (isalist(value))
            {
                var alist_value = (DmList)value;
                var items = Dm.list();
                DmList alist_row = Dm.list(Dm.kv("value", Dm.text("/alist ([])", Dm.length(alist_value))), Dm.kv("ref", Dm.@ref(value)));
                if (!Dm.truthy(Dm.bitand(display_flags, VV_ALWAYS_CONTRACT_LIST)) && Dm.length(alist_value) > 0 && Dm.length(alist_value) <= VV_NORMAL_LIST_NO_EXPAND_THRESHOLD)
                {
                    foreach (object key in Dm.each(alist_value))
                        items.Add(Dm.list(debug_variable(key, alist_value[key], Dm.num(level) + 1, null, sanitize)));
                    alist_row["items"] = items;
                }
                return alist_row;
            }

            if (Dm.islist(value) || Dm.@in(name, GLOB.vv_special_lists)) // Some special lists aren't detectable as a list through istype
            {
                var list_value = value as DmList;
                var items = Dm.list();

                // This is because some lists either don't count as lists or a locate on their ref will return null
                DmList list_row = Dm.list(Dm.kv("value", Dm.text("/list ([])", Dm.length(list_value))), Dm.kv("ref", Dm.@ref(value)));
                if (Dm.@in(name, GLOB.vv_special_lists))
                {
                    list_row["ref"] = Dm.@ref(owner);
                    list_row["special_varname"] = name;
                }

                if (list_value != null && !Dm.truthy(Dm.bitand(display_flags, VV_ALWAYS_CONTRACT_LIST)) && Dm.length(list_value) > 0
                    && Dm.length(list_value) <= (IS_NORMAL_LIST(list_value) ? VV_NORMAL_LIST_NO_EXPAND_THRESHOLD : VV_SPECIAL_LIST_NO_EXPAND_THRESHOLD))
                {
                    for (int i = 1; i <= Dm.length(list_value); i++)
                    {
                        object key = list_value[i];
                        object val = null;
                        if (IS_NORMAL_LIST(list_value) && !Dm.isnum(key))
                            val = list_value[key];
                        if (val == null) // we still want to display non-null false values, such as 0 or ""
                        {
                            val = key;
                            key = i;
                        }

                        items.Add(Dm.list(debug_variable(key, val, Dm.num(level) + 1, null, sanitize)));
                    }
                    list_row["items"] = items;
                }
                return list_row;
            }

            // if it's a number, is it a bitflag?
            DmList matching_bitflags = get_matching_bitflags(name, value) as DmList;

            if (matching_bitflags != null)
            {
                if (Dm.truthy(Dm.length(matching_bitflags)))
                    return Dm.list(Dm.kv("value", Dm.jointext(matching_bitflags, ", ")));
                return Dm.list(Dm.kv("value", "NONE"));
            }

            return Dm.list(Dm.kv("value", Dm.text("[]", value)));
        }
        catch (Exception e) { World.Current.ReportRuntime(e); return dot; } // DM: a runtime ends only this proc and returns '.'
    }
}

public partial class datum
{
    // tg: code/modules/admin/view_variables/debug_variables.dm:115
    public virtual DmList debug_variable_value(object name, object level, object owner, object sanitize, object display_flags)
    {
        if (Dm.text("[]", this) != Dm.text("[]", type)) // If we have a name var, let's use it.
            return Dm.list(Dm.kv("value", Dm.text("[] [] []", this, type, Dm.@ref(this))), Dm.kv("ref", Dm.@ref(this)));
        else
            return Dm.list(Dm.kv("value", Dm.text("[] []", type, Dm.@ref(this))), Dm.kv("ref", Dm.@ref(this)));
    }
}

public partial class datum_weakref
{
    // tg: code/modules/admin/view_variables/debug_variables.dm:121
    public override DmList debug_variable_value(object name, object level, object owner, object sanitize, object display_flags)
    {
        DmList dot = base.debug_variable_value(name, level, owner, sanitize, display_flags);
        dot["resolve"] = reference;
        return dot;
    }
}
