// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/admin_verb_panel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but ui_assets (the spawn menu's JSON asset, the typepath arguments' autocompletion: tgui assets, rules 13; the client
// window asks for a typepath as text). The var block is generated.

// tg: code/modules/admin/admin_verb_panel.dm:1  ADMIN_VERB(admin_verb_panel, R_NONE, "Admin Verb Panel", ...)
public partial class datum_admin_verb_admin_verb_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (user.admin_verb_panel != null)
        {
            var existing = SStgui.get_open_ui(user.mob, user.admin_verb_panel) as datum_tgui;
            if (existing != null)
            {
                existing.close();
                user.admin_verb_panel = null;
                return;
            }
        }
        var panel = Dm.@new<datum_admin_verb_panel>(user);
        user.admin_verb_panel = panel;
        await panel.ui_interact(user.mob);
    }
}

// tg: code/modules/admin/admin_verb_panel.dm:12
public partial class datum_admin_verb_panel : datum
{
    // tg: code/modules/admin/admin_verb_panel.dm:16
    [DmParams("user")]
    public override async DmTask New(params object[] __extra)
    {
        owner = Dm.arg<client>(__extra, 0);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/admin_verb_panel.dm:19
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "AdminVerbPanel");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/admin_verb_panel.dm:25
    public override object ui_state(mob user = null) => ADMIN_STATE(R_NONE);

    // tg: code/modules/admin/admin_verb_panel.dm:33
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        DmList data = Dm.list();
        DmList verbs_data = Dm.list();
        DmList categories = Dm.list();

        foreach (object verb_type in Dm.each(SSadmin_verbs.admin_verbs_by_type))
        {
            var verb = SSadmin_verbs.admin_verbs_by_type[verb_type] as datum_admin_verb;
            if (!SSadmin_verbs.verify_visibility(owner, verb))
                continue;
            if (!Dm.truthy(owner.holder.check_for_rights(verb.permissions)))
                continue;

            DmList verb_entry = Dm.list(
                Dm.kv("type", Dm.text("[]", verb_type)),
                Dm.kv("name", verb.name),
                Dm.kv("description", verb.description),
                Dm.kv("category", verb.category ?? "Unsorted"),
                Dm.kv("arguments", Dm.list()));

            foreach (object item in Dm.each(verb.arguments))
            {
                if (item is not datum_verb_arg_metadata arg)
                    continue;
                DmList arg_entry = Dm.list(
                    Dm.kv("name", arg.name),
                    Dm.kv("arg_type", arg.arg_type),
                    Dm.kv("type_path", Dm.text("[]", arg.type_path)),
                    Dm.kv("source", arg.source));
                if (Dm.truthy(Dm.length(arg.options)))
                    arg_entry["options"] = arg.options;
                ((DmList)verb_entry["arguments"]).Add(Dm.list(arg_entry));
            }

            verbs_data.Add(Dm.list(verb_entry));
            Dm.combine(categories, Dm.list(verb.category ?? "Unsorted"));
        }

        data["verbs"] = verbs_data;
        data["categories"] = categories;
        await DmTask.CompletedTask;
        return data;
    }

    // tg: code/modules/admin/admin_verb_panel.dm:71
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["targets"] = build_target_list();
        await DmTask.CompletedTask;
        return data;
    }

    // tg: code/modules/admin/admin_verb_panel.dm:76
    public virtual DmList build_target_list()
    {
        if (!Dm.truthy(selected_verb_type))
            return Dm.list();

        var verb = SSadmin_verbs.admin_verbs_by_type[selected_verb_type] as datum_admin_verb;
        if (verb == null || !Dm.truthy(Dm.length(verb.arguments)))
            return Dm.list();

        datum_verb_arg_metadata entity_arg = null;
        foreach (object item in Dm.each(verb.arguments))
        {
            if (item is datum_verb_arg_metadata arg && Dm.truthy(Dm.bitand(arg.arg_type, VERB_ARG_TYPE_ENTITY)))
            {
                entity_arg = arg;
                break;
            }
        }

        if (entity_arg == null)
            return Dm.list();

        DmList source_atoms = entity_arg.get_targets(owner);

        DmList targets = Dm.list();
        foreach (object item in Dm.each(source_atoms))
        {
            if (item is not atom target)
                continue;
            DmList entry = Dm.list(Dm.kv("ref", REF(target)));
            if (ismob(target))
            {
                var mob_target = (mob)target;
                entry["name"] = mob_target.name;
                entry["ckey"] = mob_target.ckey ?? "";
                entry["job"] = (mob_target.mind?.assigned_role as datum_job)?.title ?? "";
            }
            else if (isturf(target))
            {
                var turf_target = (turf)target;
                var turf_area = get_area(turf_target) as area;
                entry["name"] = Dm.text("[] ([],[],[])", turf_area?.name ?? turf_target.name, turf_target.x, turf_target.y, turf_target.z);
            }
            else if (isarea(target))
                entry["name"] = target.name;
            else
                entry["name"] = Dm.text("[] ([])", target.name, target.type);
            targets.Add(Dm.list(entry));
        }
        return targets;
    }

    // tg: code/modules/admin/admin_verb_panel.dm:116
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;

        object sw__1 = action;
        if (Dm.eq(sw__1, "select_verb"))
        {
            selected_verb_type = text2path(@params["verb_type"] as string);
            return TRUE;
        }
        if (Dm.eq(sw__1, "invoke"))
        {
            Type verb_type = text2path(@params["verb_type"] as string);
            if (verb_type == null)
                return null;
            var raw_args = @params["args"] as DmList ?? Dm.list();
            DmList resolved_args = Dm.alist();
            foreach (object key in Dm.each(raw_args))
            {
                object value = raw_args[key];
                if (istext(value))
                {
                    object located = Dm.locate_ref(value);
                    if (located != null)
                        value = located;
                }
                resolved_args[key] = value;
            }
            if (SSadmin_verbs.admin_verbs_by_type[verb_type] is datum_admin_verb named_verb && SSadmin_verbs.verb_hidden_from(owner, named_verb))
                return TRUE;
            await SSadmin_verbs.dynamic_invoke_verb(owner, verb_type, resolved_args);
            return TRUE;
        }
        return null;
    }
}
