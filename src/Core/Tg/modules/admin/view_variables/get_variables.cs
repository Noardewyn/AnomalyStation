// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/view_variables/get_variables.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// DEVIATION(DV217): BYOND's input() and alert() prompts are tgui's (text, multiline text, number, list, color and alert); a text
// prompt keeps the text as typed (encode FALSE, as BYOND's input), a number prompt takes any value up to SHORT_REAL_LIMIT either
// way. DEVIATION(DV912): the bitfield editor (input_bitfield, browser.dm: an HTML checkbox page) is the number prompt. Not
// translated: picking a file or an icon (BYOND's upload dialog, rules 13: the class is cancelled). Deferred: the color matrix editor (color_matrix_editor.dm, a tgui window of its own).

public partial class client
{
    // tg: code/modules/admin/view_variables/get_variables.dm:1
    public virtual object vv_get_class(object var_name, object var_value)
    {
        object dot;
        if (var_value == null)
            dot = VV_NULL;

        else if (Dm.isnum(var_value))
        {
            if (Dm.truthy(Dm.length(get_valid_bitflags(var_name))))
                dot = VV_BITFIELD;
            else
                dot = VV_NUM;
        }

        else if (Dm.istext(var_value))
        {
            if (Dm.truthy(Dm.findtext(var_value, "\n")))
                dot = VV_MESSAGE;
            else if (Dm.truthy(Dm.findtext(var_value, GLOB.is_color)))
                dot = VV_COLOR;
            else
                dot = VV_TEXT;
        }

        else if (Dm.isicon(var_value))
            dot = VV_ICON;

        else if (var_value is mob)
            dot = VV_MOB_REFERENCE;

        else if (isloc(var_value))
            dot = VV_ATOM_REFERENCE;

        else if (var_value is client)
            dot = VV_CLIENT;

        else if (isweakref(var_value))
            dot = VV_WEAKREF;

        else if (var_value is datum)
            dot = VV_DATUM_REFERENCE;

        else if (Dm.ispath(var_value))
        {
            if (Dm.ispath(var_value, typeof(atom)))
                dot = VV_ATOM_TYPE;
            else if (Dm.ispath(var_value, typeof(datum)))
                dot = VV_DATUM_TYPE;
            else
                dot = VV_TYPE;
        }

        else if (Dm.islist(var_value))
        {
            if (Dm.@in(var_name, GLOB.color_vars))
                dot = VV_COLOR_MATRIX;
            else
                dot = VV_LIST;
        }

        else if (Dm.isfile(var_value))
            dot = VV_FILE;
        else
            dot = VV_NULL;
        return dot;
    }

    // tg: code/modules/admin/view_variables/get_variables.dm:56
    public virtual async DmTask<DmList> vv_get_value(object @class = null, object default_class = null, object current_value = null, DmList restricted_classes = null, DmList extra_classes = null, DmList classes = null, object var_name = null)
    {
        DmList dot = Dm.list(Dm.kv("class", @class), Dm.kv("value", null));
        if (!Dm.truthy(@class))
        {
            if (classes == null)
            {
                classes = Dm.list(
                    VV_NUM,
                    VV_TEXT,
                    VV_MESSAGE,
                    VV_ICON,
                    VV_COLOR,
                    VV_COLOR_MATRIX,
                    VV_ATOM_REFERENCE,
                    VV_DATUM_REFERENCE,
                    VV_MOB_REFERENCE,
                    VV_CLIENT,
                    VV_ATOM_TYPE,
                    VV_DATUM_TYPE,
                    VV_TYPE,
                    VV_FILE,
                    VV_NEW_ATOM,
                    VV_NEW_DATUM,
                    VV_NEW_TYPE,
                    VV_NEW_LIST,
                    VV_NULL,
                    VV_INFINITY,
                    VV_RESTORE_DEFAULT,
                    VV_TEXT_LOCATE,
                    VV_PROCCALL_RETVAL,
                    VV_WEAKREF);
            }

            string markstring = null;
            if (!Dm.@in(VV_MARKED_DATUM, restricted_classes))
            {
                markstring = Dm.text("[] (CURRENT: [])", VV_MARKED_DATUM, holder?.marked_datum != null ? holder.marked_datum.type : "NULL");
                classes.Add(markstring);
            }

            DmList tagstrings = Dm.list();
            if (!Dm.@in(VV_TAGGED_DATUM, restricted_classes) && holder != null && Dm.truthy(LAZYLEN(holder.tagged_datums)))
            {
                int i = 0;
                foreach (datum iter_tagged_datum in Dm.each_cast<datum>(holder.tagged_datums))
                {
                    i++;
                    string new_tagstring = Dm.text("[] #[]: [])", VV_TAGGED_DATUM, i, iter_tagged_datum.type);
                    tagstrings[new_tagstring] = iter_tagged_datum;
                    classes.Add(new_tagstring);
                }
            }

            if (restricted_classes != null)
                classes.Remove(restricted_classes);

            if (extra_classes != null)
                classes.Add(extra_classes);

            dot["class"] = await tgui_input_list(usr, "What kind of data?", "Variable Type", classes, default_class);
            if (holder?.marked_datum != null && Dm.eq(dot["class"], markstring))
                dot["class"] = VV_MARKED_DATUM;

            if (holder != null && dot["class"] != null && Dm.truthy(tagstrings[dot["class"]]))
            {
                var chosen_datum = tagstrings[dot["class"]] as datum;
                dot["value"] = chosen_datum;
                dot["class"] = VV_TAGGED_DATUM;
            }
        }

        switch (dot["class"] as string)
        {
            case VV_TEXT:
                dot["value"] = await tgui_input_text(usr, "Enter new text:", "Text", current_value, encode: FALSE);
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;
            case VV_MESSAGE:
                dot["value"] = await tgui_input_text(usr, "Enter new text:", "Text", current_value, multiline: TRUE, encode: FALSE);
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;

            case VV_NUM:
                dot["value"] = await vv_input_number("Enter new number:", "Num", current_value);
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;

            case VV_BITFIELD: // input_bitfield(usr, "Editing bitfield: [var_name]", var_name, current_value) (DV912)
                dot["value"] = await vv_input_number(Dm.text("Editing bitfield: []", var_name), Dm.text("[]", var_name), current_value);
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;

            case VV_ATOM_TYPE:
                dot["value"] = await pick_closest_path(FALSE);
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;

            case VV_DATUM_TYPE:
                dot["value"] = await pick_closest_path(FALSE, get_fancy_list_of_datum_types() as DmList);
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;

            case VV_TYPE:
            {
                object type = await vv_input_type(current_value);
                if (!Dm.truthy(type))
                {
                    dot["class"] = null;
                    return dot;
                }
                dot["value"] = type;
                break;
            }

            case VV_ATOM_REFERENCE:
            case VV_DATUM_REFERENCE:
            case VV_MOB_REFERENCE:
            case VV_WEAKREF:
            {
                object type = dot["class"] switch
                {
                    VV_ATOM_REFERENCE => await pick_closest_path(FALSE),
                    VV_MOB_REFERENCE => await pick_closest_path(FALSE, make_types_fancy(typesof(typeof(mob))) as DmList),
                    _ => await pick_closest_path(FALSE, get_fancy_list_of_datum_types() as DmList),
                };
                object subtypes = await vv_subtype_prompt(type);
                if (subtypes == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                DmList things = vv_reference_list(type, subtypes);
                object value = await tgui_input_list(usr, "Select reference:", "Reference", things, current_value);
                if (!Dm.truthy(value))
                {
                    dot["class"] = null;
                    return dot;
                }
                dot["value"] = Dm.eq(dot["class"], VV_WEAKREF) ? WEAKREF(things[value] as datum) : things[value];
                break;
            }

            case VV_CLIENT:
                dot["value"] = await tgui_input_list(usr, "Select reference:", "Reference", GLOB.clients, current_value);
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;

            case VV_FILE:
            case VV_ICON:
                Dm.NotTranslated("code/modules/admin/view_variables/get_variables.dm:217", "picking a file or an icon: BYOND's upload dialog (rules 13)");
                dot["class"] = null;
                return dot;

            case VV_MARKED_DATUM:
                dot["value"] = holder.marked_datum;
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;

            case VV_TAGGED_DATUM:
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;

            case VV_PROCCALL_RETVAL:
            {
                DmList get_retval = Dm.list();
                await callproc_blocking(get_retval);
                dot["value"] = get_retval.Count > 0 ? get_retval[1] : null; //should have been set in proccall!
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;
            }

            case VV_NEW_ATOM:
            {
                object type = await pick_closest_path(FALSE);
                if (!Dm.truthy(type))
                {
                    dot["class"] = null;
                    return dot;
                }
                dot["type"] = type;
                var newguy = await Dm.new_async<atom>((System.Type)type);
                newguy.datum_flags = Dm.bitor(newguy.datum_flags, DF_VAR_EDITED);
                dot["value"] = newguy;
                break;
            }

            case VV_NEW_DATUM:
            {
                object type = await pick_closest_path(FALSE, get_fancy_list_of_datum_types() as DmList);
                if (!Dm.truthy(type))
                {
                    dot["class"] = null;
                    return dot;
                }
                dot["type"] = type;
                var newguy = await Dm.new_async<datum>((System.Type)type);
                newguy.datum_flags = Dm.bitor(newguy.datum_flags, DF_VAR_EDITED);
                dot["value"] = newguy;
                break;
            }

            case VV_NEW_TYPE:
            {
                object type = await vv_input_type(current_value);
                if (!Dm.truthy(type))
                {
                    dot["class"] = null;
                    return dot;
                }
                dot["type"] = type;
                object newguy = await Dm.new_async<object>((System.Type)type);
                if (newguy is datum new_datum)
                    new_datum.datum_flags = Dm.bitor(new_datum.datum_flags, DF_VAR_EDITED);
                dot["value"] = newguy;
                break;
            }

            case VV_NEW_LIST:
            {
                dot["type"] = "/list";
                DmList value = Dm.list();

                object expectation = await tgui_alert(usr, "Would you like to populate the list", "Populate List?", Dm.list("Yes", "No"));
                if (!Dm.truthy(expectation) || Dm.eq(expectation, "No"))
                {
                    dot["value"] = value;
                    return dot;
                }

                while (true)
                {
                    DmList insert = await vv_get_value(restricted_classes: Dm.list(VV_RESTORE_DEFAULT));
                    if (!Dm.truthy(insert["class"]))
                        break;
                    value.Add(LIST_VALUE_WRAP_LISTS(insert["value"]));
                }

                dot["value"] = value;
                break;
            }

            case VV_TEXT_LOCATE:
            {
                datum D = null;
                do
                {
                    object @ref = await tgui_input_text(usr, "Enter reference:", "Reference", encode: FALSE);
                    if (!Dm.truthy(@ref))
                        break;
                    D = Dm.locate_ref(@ref) as datum;
                    if (D == null)
                    {
                        await tgui_alert(usr, "Invalid ref!");
                        continue;
                    }
                    if (!Dm.truthy(D.can_vv_mark()))
                    {
                        await tgui_alert(usr, "Datum can not be marked!");
                        continue; // D is set, so the loop ends here and the datum is returned, as in tg
                    }
                }
                while (D == null);
                if (D == null) // a cancel: tg reads D.type of null, a runtime that ends the prompt with nothing chosen
                {
                    dot["class"] = null;
                    return dot;
                }
                dot["type"] = D.type;
                dot["value"] = D;
                break;
            }

            case VV_COLOR:
                dot["value"] = await tgui_color_picker(usr, "Enter new color:", "Color", current_value);
                if (dot["value"] == null)
                {
                    dot["class"] = null;
                    return dot;
                }
                break;

            case VV_COLOR_MATRIX:
                admin_deferred("code/modules/admin/view_variables/get_variables.dm:323", "the color matrix editor (open_color_matrix_editor) comes with the admin tools' debug windows");
                dot["class"] = null;
                break;

            case VV_INFINITY:
                dot["value"] = INFINITY;
                break;
        }
        return dot;
    }

    // input("...", title, current_value) as null|num (DV217): any number SHORT_REAL_LIMIT either side, not rounded
    private async DmTask<object> vv_input_number(object message, object title, object current_value)
        => await tgui_input_number(usr, message, title, Dm.isnum(current_value) ? current_value : 0, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);

    // get_variables.dm:156-166 and 284-293: the type prompt that asks again until text2path finds the type (or the admin cancels)
    private async DmTask<object> vv_input_type(object current_value)
    {
        object type = current_value;
        string error = "";
        do
        {
            type = await tgui_input_text(usr, Dm.text("Enter type:[]", error), "Type", Dm.text("[]", type), encode: FALSE);
            if (!Dm.truthy(type))
                break;
            type = text2path(type as string);
            error = "\nType not found, Please try again";
        }
        while (!Dm.truthy(type));
        return type;
    }
}
