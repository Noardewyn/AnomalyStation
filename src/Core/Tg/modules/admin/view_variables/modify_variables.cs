// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/view_variables/modify_variables.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV217): BYOND's input() and alert() prompts are tgui's list and alert prompts. The var names of a datum
// are Dm.var_names, its vars Dm.get_var (rules 10.7).

public partial class datum_controller_global_vars
{
    // tg: code/modules/admin/view_variables/modify_variables.dm:1  GLOBAL_LIST_INIT(VVlocked, ...) //Requires DEBUG
    public DmList VVlocked;

    // tg: code/modules/admin/view_variables/modify_variables.dm:1
    public void InitGlobalVVlocked__d0()
    {
        VVlocked = Dm.list("vars", "datum_flags", "client", "mob");
        Dm.append(ref gvars_datum_init_order, "VVlocked");
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:2  GLOBAL_PROTECT(VVlocked)
    public virtual void InitGlobalVVlocked()
    {
        InitGlobalVVlocked__d0();
        gvars_datum_protected_varlist["VVlocked"] = TRUE;
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:3  GLOBAL_LIST_INIT(VVicon_edit_lock, ...) //Requires DEBUG or FUN
    public DmList VVicon_edit_lock;

    // tg: code/modules/admin/view_variables/modify_variables.dm:3
    public void InitGlobalVVicon_edit_lock__d0()
    {
        VVicon_edit_lock = Dm.list("icon", "icon_state", "overlays", "underlays");
        Dm.append(ref gvars_datum_init_order, "VVicon_edit_lock");
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:4  GLOBAL_PROTECT(VVicon_edit_lock)
    public virtual void InitGlobalVVicon_edit_lock()
    {
        InitGlobalVVicon_edit_lock__d0();
        gvars_datum_protected_varlist["VVicon_edit_lock"] = TRUE;
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:5  GLOBAL_LIST_INIT(VVckey_edit, ...) //Requires DEBUG or SPAWN
    public DmList VVckey_edit;

    // tg: code/modules/admin/view_variables/modify_variables.dm:5
    public void InitGlobalVVckey_edit__d0()
    {
        VVckey_edit = Dm.list("key", "ckey");
        Dm.append(ref gvars_datum_init_order, "VVckey_edit");
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:6  GLOBAL_PROTECT(VVckey_edit)
    public virtual void InitGlobalVVckey_edit()
    {
        InitGlobalVVckey_edit__d0();
        gvars_datum_protected_varlist["VVckey_edit"] = TRUE;
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:7  GLOBAL_LIST_INIT(VVpixelmovement, ...) //No editing ever.
    public DmList VVpixelmovement;

    // tg: code/modules/admin/view_variables/modify_variables.dm:7
    public void InitGlobalVVpixelmovement__d0()
    {
        VVpixelmovement = Dm.list("bound_x", "bound_y", "step_x", "step_y", "step_size", "bound_height", "bound_width", "bounds");
        Dm.append(ref gvars_datum_init_order, "VVpixelmovement");
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:8  GLOBAL_PROTECT(VVpixelmovement)
    public virtual void InitGlobalVVpixelmovement()
    {
        InitGlobalVVpixelmovement__d0();
        gvars_datum_protected_varlist["VVpixelmovement"] = TRUE;
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/admin/view_variables/modify_variables.dm:280
    public static bool vv_varname_lockcheck(object param_var_name)
    {
        if (Dm.@in(param_var_name, GLOB.VVlocked))
        {
            if (!Dm.truthy(check_rights(R_DEBUG)))
                return false;
        }
        if (Dm.@in(param_var_name, GLOB.VVckey_edit))
        {
            if (!Dm.truthy(check_rights(R_SPAWN | R_DEBUG)))
                return false;
        }
        if (Dm.@in(param_var_name, GLOB.VVicon_edit_lock))
        {
            if (!Dm.truthy(check_rights(R_FUN | R_DEBUG)))
                return false;
        }
        return true;
    }
}

public partial class client
{
    // tg: code/modules/admin/view_variables/modify_variables.dm:10
    public virtual async DmTask<DmList> vv_parse_text(object O, object new_var)
    {
        DmList dot = null;
        if (Dm.truthy(O) && Dm.truthy(Dm.findtext(new_var, "[")))
        {
            object process_vars = await tgui_alert(usr, "[] detected in string, process as variables?", "Process Variables?", Dm.list("Yes", "No"));
            if (Dm.eq(process_vars, "Yes"))
                dot = string2listofvars(new_var, O as datum) as DmList;
        }
        return dot;
    }

    // "[name]" in the text becomes the var's value (mod_list_add_ass :76, mod_list_add :91, mod_list :252, modify_variables :378)
    private static object vv_replace_vars(object O, object text, DmList varsvars)
    {
        foreach (object V in Dm.each(varsvars))
            text = Dm.replacetext(text, Dm.text("[[]]", V), Dm.text("[]", Dm.get_var(O, Dm.str(V))));
        return text;
    }

    //do they want you to include subtypes?
    //FALSE = no subtypes, strict exact type pathing (or the type doesn't have subtypes)
    //TRUE = Yes subtypes
    //NULL = User cancelled at the prompt or invalid type given
    // tg: code/modules/admin/view_variables/modify_variables.dm:20
    public virtual async DmTask<object> vv_subtype_prompt(object type)
    {
        if (!Dm.ispath(type))
            return null;
        DmList subtypes = subtypesof(type);
        if (subtypes == null || !Dm.truthy(Dm.length(subtypes)))
            return FALSE;
        object sw = await tgui_alert(usr, "Strict object type detection?", "Type detection", Dm.list("Strictly this type", "This type and subtypes", "Cancel"));
        if (Dm.eq(sw, "Strictly this type"))
            return FALSE;
        if (Dm.eq(sw, "This type and subtypes"))
            return TRUE;
        return null;
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:35
    public virtual DmList vv_reference_list(object type, object subtypes)
    {
        DmList dot = Dm.list();
        DmList types = Dm.list(type);
        if (Dm.truthy(subtypes))
            types = typesof(type);

        var fancytypes = make_types_fancy(types) as DmList;

        foreach (object fancytype in Dm.each(fancytypes)) //swap the assoication
            types[fancytypes[fancytype]] = fancytype;

        DmList things = get_all_of_type(type, subtypes);

        int i = 0;
        foreach (object thing in Dm.each(things))
        {
            var D = (datum)thing;
            i++;
            //try one of 3 methods to shorten the type text:
            // fancy type,
            // fancy type with the base type removed from the begaining,
            // the type with the base type removed from the begaining
            object fancytype = types[D.type];
            if (Dm.truthy(Dm.findtext(fancytype, types[type])))
                fancytype = Dm.copytext(fancytype, Dm.length(types[type]) + 1);
            object shorttype = Dm.copytext(Dm.text("[]", D.type), Dm.length(Dm.text("[]", type)) + 1);
            if (Dm.length_char(shorttype) > Dm.length_char(fancytype))
                shorttype = fancytype;
            if (!Dm.truthy(Dm.length(shorttype)))
                shorttype = "/";

            dot[Dm.text("[]([])[]#[]", D, shorttype, Dm.@ref(D), i)] = D;
        }
        return dot;
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:67
    public virtual async DmTask<object> mod_list_add_ass(object O) //hehe
    {
        DmList L = await vv_get_value(restricted_classes: Dm.list(VV_RESTORE_DEFAULT));
        object @class = L["class"];
        if (!Dm.truthy(@class))
            return null;
        object var_value = L["value"];

        if (Dm.eq(@class, VV_TEXT) || Dm.eq(@class, VV_MESSAGE))
            var_value = vv_replace_vars(O, var_value, await vv_parse_text(O, var_value));

        return var_value;
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:82
    public virtual async DmTask mod_list_add(DmList L, datum O, object original_name, object objectvar)
    {
        DmList LL = await vv_get_value(restricted_classes: Dm.list(VV_RESTORE_DEFAULT));
        object @class = LL["class"];
        if (!Dm.truthy(@class))
            return;
        object var_value = LL["value"];

        if (Dm.eq(@class, VV_TEXT) || Dm.eq(@class, VV_MESSAGE))
            var_value = vv_replace_vars(O, var_value, await vv_parse_text(O, var_value));

        if (O != null)
            L = L.Copy();

        L.Add(Dm.list(var_value)); //var_value could be a list

        if (Dm.eq(await tgui_alert(usr, "Would you like to associate a value with the list entry?", null, Dm.list("Yes", "No")), "Yes"))
            L[var_value] = await mod_list_add_ass(O); //hehe
        if (O != null)
        {
            if (Dm.eq(await O.vv_edit_var(objectvar, L), FALSE))
            {
                to_chat(this, "Your edit was rejected by the object.", confidential: TRUE);
                return;
            }
        }
        log_world(Dm.text("### ListVarEdit by []: [] []: ADDED=[]", this, O != null ? O.type : "/list", objectvar, var_value));
        log_admin(Dm.text("[] modified []'s []: ADDED=[]", key_name(this), original_name, objectvar, var_value));
        message_admins(Dm.text("[] modified []'s []: ADDED=[]", key_name_admin(this), original_name, objectvar, var_value));
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:110
    public virtual async DmTask mod_list(object list_value, datum O, object original_name, object objectvar, object index = null, object autodetect_class = null)
    {
        autodetect_class ??= FALSE;
        if (!Dm.truthy(check_rights(R_VAREDIT)))
            return;
        if (list_value is not DmList L)
        {
            to_chat(this, "Not a List.", confidential: TRUE);
            return;
        }
        if (isalist(L))
        {
            to_chat(this, "alists are currently unsupported", confidential: TRUE);
            return;
        }

        if (Dm.length(L) > 1000)
        {
            object confirm = await tgui_alert(usr, "The list you're trying to edit is very long, continuing may crash the server.", "Warning", Dm.list("Continue", "Abort"));
            if (!Dm.eq(confirm, "Continue"))
                return;
        }

        bool is_normal_list = IS_NORMAL_LIST(L);
        DmList names = Dm.list();
        for (int i = 1; i <= Dm.length(L); i++)
        {
            object key = L[i];
            object value = null;
            if (is_normal_list && !Dm.isnum(key))
                value = L[key];
            if (value == null)
                value = "null";
            names[Dm.text("#[] [] = []", i, key, value)] = i;
        }
        if (!Dm.truthy(index))
        {
            DmList choices = names.Copy(); // names + "(ADD VAR)" + "(CLEAR NULLS)" + "(CLEAR DUPES)" + "(SHUFFLE)"
            choices.Add("(ADD VAR)");
            choices.Add("(CLEAR NULLS)");
            choices.Add("(CLEAR DUPES)");
            choices.Add("(SHUFFLE)");
            object variable = await tgui_input_list(usr, "Which var?", "Var", choices);

            if (variable == null)
                return;

            if (Dm.eq(variable, "(ADD VAR)"))
            {
                await mod_list_add(L, O, original_name, objectvar);
                return;
            }

            if (Dm.eq(variable, "(CLEAR NULLS)"))
            {
                L = L.Copy();
                list_clear_nulls(L);
                if (!Dm.truthy(await O.vv_edit_var(objectvar, L)))
                {
                    to_chat(this, "Your edit was rejected by the object.", confidential: TRUE);
                    return;
                }
                log_world(Dm.text("### ListVarEdit by []: [] []: CLEAR NULLS", this, O.type, objectvar));
                log_admin(Dm.text("[] modified []'s []: CLEAR NULLS", key_name(this), original_name, objectvar));
                message_admins(Dm.text("[] modified []'s list []: CLEAR NULLS", key_name_admin(this), original_name, objectvar));
                return;
            }

            if (Dm.eq(variable, "(CLEAR DUPES)"))
            {
                L = unique_list(L) as DmList;
                if (!Dm.truthy(await O.vv_edit_var(objectvar, L)))
                {
                    to_chat(this, "Your edit was rejected by the object.", confidential: TRUE);
                    return;
                }
                log_world(Dm.text("### ListVarEdit by []: [] []: CLEAR DUPES", this, O.type, objectvar));
                log_admin(Dm.text("[] modified []'s []: CLEAR DUPES", key_name(this), original_name, objectvar));
                message_admins(Dm.text("[] modified []'s list []: CLEAR DUPES", key_name_admin(this), original_name, objectvar));
                return;
            }

            if (Dm.eq(variable, "(SHUFFLE)"))
            {
                L = shuffle(L) as DmList;
                if (!Dm.truthy(await O.vv_edit_var(objectvar, L)))
                {
                    to_chat(this, "Your edit was rejected by the object.", confidential: TRUE);
                    return;
                }
                log_world(Dm.text("### ListVarEdit by []: [] []: SHUFFLE", this, O.type, objectvar));
                log_admin(Dm.text("[] modified []'s []: SHUFFLE", key_name(this), original_name, objectvar));
                message_admins(Dm.text("[] modified []'s list []: SHUFFLE", key_name_admin(this), original_name, objectvar));
                return;
            }

            index = names[variable];
        }

        object assoc_key = null;
        if (index == null)
            return;
        int assoc = 0;
        object prompt = await tgui_alert(usr, "Do you want to edit the key or its assigned value?", "Associated List", Dm.list("Key", "Assigned Value", "Cancel"));
        if (Dm.eq(prompt, "Cancel"))
            return;
        if (Dm.eq(prompt, "Assigned Value"))
        {
            assoc = 1;
            assoc_key = L[index];
        }
        object @default;
        object variable2 = null;
        object old_assoc_value = null; //EXPERIMENTAL - Keep old associated value while modifying key, if any
        if (is_normal_list)
        {
            if (assoc != 0)
            {
                variable2 = L[assoc_key];
            }
            else
            {
                variable2 = L[index];
                //EXPERIMENTAL - Keep old associated value while modifying key, if any
                if (IS_VALID_ASSOC_KEY(variable2))
                {
                    object found = L[variable2];
                    if (found != null)
                        old_assoc_value = found;
                }
            }
        }

        @default = vv_get_class(objectvar, variable2);

        to_chat(this, Dm.text("Variable appears to be <b>[]</b>.", Dm.uppertext(@default)), confidential: TRUE);

        to_chat(this, Dm.text("Variable contains: []", variable2), confidential: TRUE);

        if (Dm.eq(@default, VV_NUM))
        {
            string dir_text = vv_dir_text(variable2);
            if (Dm.truthy(dir_text))
                to_chat(usr, Dm.text("If a direction, direction is: []", dir_text), confidential: TRUE);
        }

        object original_var = variable2;

        if (O != null)
            L = L.Copy();
        object @class;
        if (Dm.truthy(autodetect_class))
        {
            if (Dm.eq(@default, VV_TEXT))
                @default = VV_MESSAGE;
            @class = @default;
        }
        DmList LL = await vv_get_value(default_class: @default, current_value: original_var, restricted_classes: Dm.list(VV_RESTORE_DEFAULT), extra_classes: Dm.list(VV_LIST, "DELETE FROM LIST"));
        @class = LL["class"];
        if (!Dm.truthy(@class))
            return;
        object new_var = LL["value"];

        if (Dm.eq(@class, VV_MESSAGE))
            @class = VV_TEXT;

        switch (@class) //Spits a runtime error if you try to modify an entry in the contents list. Dunno how to fix it, yet.
        {
            case VV_LIST:
                await mod_list(variable2, O, original_name, objectvar);
                break;

            case "DELETE FROM LIST":
                L.Cut(Dm.num(index), Dm.num(index) + 1);
                if (O != null)
                {
                    if (Dm.truthy(await O.vv_edit_var(objectvar, L)))
                    {
                        to_chat(this, "Your edit was rejected by the object.", confidential: TRUE);
                        return;
                    }
                }
                log_world(Dm.text("### ListVarEdit by []: [] []: REMOVED=[]", this, O?.type, objectvar, html_encode(Dm.text("[]", original_var))));
                log_admin(Dm.text("[] modified []'s []: REMOVED=[]", key_name(this), original_name, objectvar, original_var));
                message_admins(Dm.text("[] modified []'s []: REMOVED=[]", key_name_admin(this), original_name, objectvar, original_var));
                return;

            case VV_TEXT:
                new_var = vv_replace_vars(O, new_var, await vv_parse_text(O, new_var));
                break;
        }

        if (is_normal_list)
        {
            if (assoc != 0)
            {
                L[assoc_key] = new_var;
            }
            else
            {
                L[index] = new_var;
                if (old_assoc_value != null && IS_VALID_ASSOC_KEY(new_var))
                    L[new_var] = old_assoc_value;
            }
        }
        if (O != null)
        {
            if (Dm.eq(await O.vv_edit_var(objectvar, L), FALSE))
            {
                to_chat(this, "Your edit was rejected by the object.", confidential: TRUE);
                return;
            }
        }
        log_world(Dm.text("### ListVarEdit by []: [] []: []=[]", this, O != null ? O.type : "/list", objectvar, original_var, new_var));
        log_admin(Dm.text("[] modified []'s []: []=[]", key_name(this), original_name, objectvar, original_var, new_var));
        message_admins(Dm.text("[] modified []'s varlist []: []=[]", key_name_admin(this), original_name, objectvar, original_var, new_var));
    }

    // modify_variables.dm:200-211 and 334-345: the direction names of a number from 1 to 15
    private static string vv_dir_text(object value)
    {
        string dir_text = "";
        float tdir = Dm.num(value);
        if (tdir > 0 && tdir < 16)
        {
            int bits = (int)tdir;
            if ((bits & 1) != 0)
                dir_text += "NORTH";
            if ((bits & 2) != 0)
                dir_text += "SOUTH";
            if ((bits & 4) != 0)
                dir_text += "EAST";
            if ((bits & 8) != 0)
                dir_text += "WEST";
        }
        return dir_text;
    }

    // tg: code/modules/admin/view_variables/modify_variables.dm:292
    public virtual async DmTask<object> modify_variables(datum O, object param_var_name = null, object autodetect_class = null)
    {
        autodetect_class ??= 0;
        if (!Dm.truthy(check_rights(R_VAREDIT)))
            return null;

        object @class = null;
        object variable;
        object var_value;

        if (Dm.truthy(param_var_name))
        {
            if (!Dm.has_var(O, Dm.str(param_var_name)))
            {
                to_chat(this, Dm.text("A variable with this name ([]) doesn't exist in this datum ([])", param_var_name, O), confidential: TRUE);
                return null;
            }
            variable = param_var_name;
        }
        else
        {
            DmList names = sort_list(Dm.var_names(O)) as DmList;

            variable = await tgui_input_list(usr, "Which var?", "Var", names);
            if (!Dm.truthy(variable))
                return null;
        }

        if (!Dm.truthy(O.can_vv_get(variable)))
            return null;

        var_value = Dm.get_var(O, Dm.str(variable));
        if (!vv_varname_lockcheck(variable))
            return null;

        object @default = vv_get_class(variable, var_value);

        if (@default == null)
            to_chat(this, "Unable to determine variable type.", confidential: TRUE);
        else
            to_chat(this, Dm.text("Variable appears to be <b>[]</b>.", Dm.uppertext(@default)), confidential: TRUE);

        to_chat(this, Dm.text("Variable contains: []", var_value), confidential: TRUE);

        if (Dm.eq(@default, VV_NUM))
        {
            string dir_text = vv_dir_text(var_value);
            if (Dm.truthy(dir_text))
                to_chat(this, Dm.text("If a direction, direction is: []", dir_text), confidential: TRUE);
        }

        if (Dm.truthy(autodetect_class) && !Dm.eq(@default, VV_NULL))
        {
            if (Dm.eq(@default, VV_TEXT))
                @default = VV_MESSAGE;
            @class = @default;
        }

        DmList value = await vv_get_value(@class, @default, var_value, extra_classes: Dm.list(VV_LIST), var_name: variable);
        @class = value["class"];

        if (!Dm.truthy(@class))
            return null;
        object var_new = value["value"];

        if (Dm.eq(@class, VV_MESSAGE))
            @class = VV_TEXT;

        string original_name = Dm.text("[]", O);

        switch (@class)
        {
            case VV_LIST:
                if (!Dm.islist(var_value))
                    await mod_list(Dm.list(), O, original_name, variable);

                await mod_list(var_value, O, original_name, variable);
                return null;

            case VV_RESTORE_DEFAULT:
                var_new = Dm.initial(O, Dm.str(variable));
                break;

            case VV_TEXT:
                var_new = vv_replace_vars(O, var_new, await vv_parse_text(O, var_new));
                break;
        }

        if (Dm.eq(await O.vv_edit_var(variable, var_new), FALSE))
        {
            to_chat(this, "Your edit was rejected by the object.", confidential: TRUE);
            return null;
        }
        await vv_update_display(O, "varedited", VV_MSG_EDITED);
        if (Dm.truthy(SSdcs._listen_lookup?[COMSIG_GLOB_VAR_EDIT])) // SEND_GLOBAL_SIGNAL(COMSIG_GLOB_VAR_EDIT, args)
            SSdcs._SendSignal(COMSIG_GLOB_VAR_EDIT, Dm.list(SSdcs, Dm.list(O, param_var_name, autodetect_class)));
        log_world(Dm.text("### VarEdit by []: [] []=[] => []", key_name(this), O.type, variable, var_value, var_new));
        log_admin(Dm.text("[] modified []'s [] from [] to []", key_name(this), original_name, variable, html_encode(Dm.text("[]", var_value)), html_encode(Dm.text("[]", var_new))));
        string msg = Dm.text("[] modified []'s [] from [] to []", key_name_admin(this), original_name, variable, var_value, var_new);
        message_admins(msg);
        admin_ticket_log(O, msg);
        return TRUE;
    }
}
