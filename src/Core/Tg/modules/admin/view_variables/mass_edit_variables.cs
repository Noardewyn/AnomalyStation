// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/view_variables/mass_edit_variables.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class client
{
    // tg: code/modules/admin/view_variables/mass_edit_variables.dm:1
    public virtual async DmTask cmd_mass_modify_object_variables(datum target, object var_name)
    {
        if (!Dm.eq(await tgui_alert(this, Dm.text("Are you sure you'd like to mass-modify every instance of the [] variable? This can break everything if you do not know what you are doing.", var_name), "Slow down, chief!", Dm.list("Yes", "No"), 60 * SECONDS), "Yes"))
            return;

        if (!Dm.truthy(check_rights(R_VAREDIT)))
            return;

        /// if false get only the strict type, get all subtypes too otherwise
        object strict_type = FALSE;
        if (target?.type != null)
            strict_type = await vv_subtype_prompt(target.type);

        await massmodify_variables(target, var_name, strict_type);
        // BLACKBOX_LOG_ADMIN_VERB("Mass Edit Variables"): the blackbox is not translated
    }

    // tg: code/modules/admin/view_variables/mass_edit_variables.dm:16
    public virtual async DmTask massmodify_variables(datum target, object var_name = null, object strict_type = null)
    {
        var_name ??= "";
        strict_type ??= FALSE;
        if (!Dm.truthy(check_rights(R_VAREDIT)))
            return;
        if (target == null)
            return;

        object variable = "";
        if (!Dm.truthy(var_name))
        {
            DmList names = sort_list(Dm.var_names(target)) as DmList;
            variable = await tgui_input_list(this, "Which var?", "Var", names);
        }
        else
            variable = var_name;

        if (!Dm.truthy(variable) || !Dm.truthy(target.can_vv_get(variable)))
            return;
        object @default;
        object var_value = Dm.get_var(target, Dm.str(variable));

        if (Dm.@in(variable, GLOB.VVckey_edit))
        {
            to_chat(this, "It's forbidden to mass-modify ckeys. It'll crash everyone's client you dummy.", confidential: TRUE);
            return;
        }
        if (Dm.@in(variable, GLOB.VVlocked))
        {
            if (!Dm.truthy(check_rights(R_DEBUG)))
                return;
        }
        if (Dm.@in(variable, GLOB.VVicon_edit_lock))
        {
            if (!Dm.truthy(check_rights(R_FUN | R_DEBUG)))
                return;
        }
        if (Dm.@in(variable, GLOB.VVpixelmovement))
        {
            if (!Dm.truthy(check_rights(R_DEBUG)))
                return;
            object prompt = await tgui_alert(this, "Editing this var may irreparably break tile gliding for the rest of the round. THIS CAN'T BE UNDONE", "DANGER", Dm.list("ABORT ", "Continue", " ABORT"));
            if (!Dm.eq(prompt, "Continue"))
                return;
        }

        @default = vv_get_class(variable, var_value);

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

        DmList value = await vv_get_value(default_class: @default);
        object new_value = value["value"];
        object @class = value["class"];

        // tg's second test is `!new_value == null`, which is always false in DM; only a missing class returns
        if (!Dm.truthy(@class))
            return;

        if (Dm.eq(@class, VV_MESSAGE))
            @class = VV_TEXT;

        if (Dm.truthy(value["type"]))
            @class = VV_NEW_TYPE;

        string original_name = Dm.text("[]", target);

        int rejected = 0;
        int accepted = 0;

        switch (@class)
        {
            case VV_RESTORE_DEFAULT:
            {
                to_chat(this, "Finding items...", confidential: TRUE);
                DmList items = get_all_of_type(target.type, strict_type);
                to_chat(this, Dm.text("Changing [] items...", Dm.length(items)), confidential: TRUE);
                foreach (object thing in Dm.each(items))
                {
                    if (!Dm.truthy(thing))
                        continue;
                    var D = (datum)thing;
                    if (!Dm.eq(await D.vv_edit_var(variable, Dm.initial(D, Dm.str(variable))), FALSE))
                        accepted++;
                    else
                        rejected++;
                    CHECK_TICK();
                }
                break;
            }

            case VV_TEXT:
            {
                DmList varsvars = await vv_parse_text(target, new_value);
                object pre_processing = new_value;
                bool unique = false;
                if (Dm.truthy(Dm.length(varsvars)))
                {
                    unique = Dm.eq(await tgui_alert(this, "Process vars unique to each instance, or same for all?", "Variable Association", Dm.list("Unique", "Same")), "Unique");
                    if (!unique)
                        new_value = vv_replace_vars(target, new_value, varsvars);
                }

                to_chat(this, "Finding items...", confidential: TRUE);
                DmList items = get_all_of_type(target.type, strict_type);
                to_chat(this, Dm.text("Changing [] items...", Dm.length(items)), confidential: TRUE);
                foreach (object thing in Dm.each(items))
                {
                    if (!Dm.truthy(thing))
                        continue;
                    var D = (datum)thing;
                    if (unique)
                        new_value = vv_replace_vars(D, pre_processing, varsvars);

                    if (!Dm.eq(await D.vv_edit_var(variable, new_value), FALSE))
                        accepted++;
                    else
                        rejected++;
                    CHECK_TICK();
                }
                break;
            }

            case VV_NEW_TYPE:
            {
                object many_answer = await tgui_alert(this, Dm.text("Create only one [] and assign each or a new one for each thing", value["type"]), "How Many", Dm.list("One", "Many", "Cancel"));
                if (Dm.eq(many_answer, "Cancel"))
                    return;
                bool many = Dm.eq(many_answer, "Many");

                object type = value["type"];
                to_chat(this, "Finding items...", confidential: TRUE);
                DmList items = get_all_of_type(target.type, strict_type);
                to_chat(this, Dm.text("Changing [] items...", Dm.length(items)), confidential: TRUE);
                foreach (object thing in Dm.each(items))
                {
                    if (!Dm.truthy(thing))
                        continue;
                    var D = (datum)thing;
                    if (many && !Dm.truthy(new_value))
                        new_value = type is System.Type T ? await Dm.new_async<object>(T) : Dm.list(); // "/list" is vv_get_value's list type

                    if (!Dm.eq(await D.vv_edit_var(variable, new_value), FALSE))
                        accepted++;
                    else
                        rejected++;
                    new_value = null;
                    CHECK_TICK();
                }
                break;
            }

            default:
            {
                to_chat(this, "Finding items...", confidential: TRUE);
                DmList items = get_all_of_type(target.type, strict_type);
                to_chat(this, Dm.text("Changing [] items...", Dm.length(items)), confidential: TRUE);
                foreach (object thing in Dm.each(items))
                {
                    if (!Dm.truthy(thing))
                        continue;
                    var D = (datum)thing;
                    if (!Dm.eq(await D.vv_edit_var(variable, new_value), FALSE))
                        accepted++;
                    else
                        rejected++;
                    CHECK_TICK();
                }
                break;
            }
        }

        int count = rejected + accepted;
        if (count == 0)
        {
            to_chat(this, "No objects found", confidential: TRUE);
            return;
        }
        if (accepted == 0)
        {
            to_chat(this, "Every object rejected your edit", confidential: TRUE);
            return;
        }
        if (rejected != 0)
            to_chat(this, Dm.text("[] out of [] objects rejected your edit", rejected, count), confidential: TRUE);

        object edited_value = Dm.get_var(target, Dm.str(variable));
        log_world(Dm.text("### MassVarEdit by []: [] (A/R []/[]) []=[]([])", this, target.type, accepted, rejected, variable, html_encode(Dm.text("[]", edited_value)), list2params(value)));
        log_admin(Dm.text("[] mass modified []'s [] to [] ([] objects modified)", key_name(this), original_name, variable, edited_value, accepted));
        message_admins(Dm.text("[] mass modified []'s [] to [] ([] objects modified)", key_name_admin(this), original_name, variable, edited_value, accepted));
    }
}

public static partial class GlobalProcs
{
    //not using global lists as vv is a debug function and debug functions should rely on as less things as possible.
    // tg: code/modules/admin/view_variables/mass_edit_variables.dm:200
    public static DmList get_all_of_type(object T = null, object subtypes = null)
    {
        subtypes ??= TRUE;
        DmList typecache = Dm.list();
        typecache[T] = 1;
        if (Dm.truthy(subtypes))
            typecache = typecacheof(typecache) as DmList;
        DmList dot = Dm.list();
        if (ispath(T, typeof(mob)))
        {
            foreach (mob thing in Dm.each<mob>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(obj_machinery_door)))
        {
            foreach (obj_machinery_door thing in Dm.each<obj_machinery_door>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(obj_machinery)))
        {
            foreach (obj_machinery thing in Dm.each<obj_machinery>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(obj_item)))
        {
            foreach (obj_item thing in Dm.each<obj_item>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(obj)))
        {
            foreach (obj thing in Dm.each<obj>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(atom_movable)))
        {
            foreach (atom_movable thing in Dm.each<atom_movable>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(turf)))
        {
            foreach (turf thing in Dm.each<turf>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(atom)))
        {
            foreach (atom thing in Dm.each<atom>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(client)))
        {
            foreach (client thing in Dm.each<client>(GLOB.clients))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(datum)))
        {
            foreach (datum thing in Dm.each<datum>())
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else
        {
            foreach (datum thing in Dm.each<datum>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        return dot;
    }
}
