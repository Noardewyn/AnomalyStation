// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/beakerpanel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The types the window sends back are checked to be reagent containers and reagents (tg takes any typepath).

// tg: code/modules/admin/verbs/beakerpanel.dm:3
public partial class datum_beaker_panel : datum
{
    // tg: code/modules/admin/verbs/beakerpanel.dm:5
    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // tg: code/modules/admin/verbs/beakerpanel.dm:8
    public override void ui_close(mob user = null)
    {
        qdel(this);
    }

    // tg: code/modules/admin/verbs/beakerpanel.dm:11
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "BeakerPanel");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/beakerpanel.dm:17
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        mob user = ui.user;
        switch (Dm.str(action))
        {
            case "spawn":
            {
                obj created = await spawn_container_from_data(user, @params["spawn_info"] as DmList);
                if (created == null)
                    return TRUE;
                user.log_message(Dm.text("spawned a [] containing []", created, pretty_string_from_reagent_list(((datum_reagents)created.reagents).reagent_list)), LOG_ADMIN);
                return TRUE;
            }
            case "spawngrenade":
            {
                obj_item_grenade_chem_grenade grenade = await spawn_grenade_from_data(user, @params["spawn_info"] as DmList, @params["grenade_info"] as DmList);
                if (grenade == null)
                    return TRUE;
                DmList log_string = Dm.list();
                foreach (obj beaker in Dm.each_cast<obj>(grenade.beakers))
                    Dm.append(log_string, pretty_string_from_reagent_list(((datum_reagents)beaker.reagents).reagent_list));
                user.log_message(Dm.text("spawned a [] containing []", grenade, english_list(log_string)), LOG_ADMIN);
                return TRUE;
            }
        }
        return null;
    }

    // tg: code/modules/admin/verbs/beakerpanel.dm:35
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        DmList data = Dm.list();

        data["reagents"] = Dm.list();
        data["containers"] = Dm.list();

        foreach (Type reagent_type in Dm.each_cast<Type>(subtypesof(typeof(datum_reagent))))
        {
            string reagent_name = Dm.str(Dm.initial(reagent_type, (datum_reagent p) => p.name));
            if (string.IsNullOrEmpty(reagent_name))
                continue;
            Dm.append_at(data, "reagents", Dm.list(Dm.list(Dm.kv("id", Dm.text("[]", reagent_type)), Dm.kv("text", reagent_name))));
        }

        foreach (Type container_type in Dm.each_cast<Type>(subtypesof(typeof(obj_item_reagent_containers))))
        {
            string container_name = Dm.str(Dm.initial(container_type, (obj_item_reagent_containers p) => p.name));
            if (string.IsNullOrEmpty(container_name))
                continue;
            Dm.append_at(data, "containers", Dm.list(Dm.list(Dm.kv("id", Dm.text("[]", container_type)), Dm.kv("text", container_name), Dm.kv("volume", Dm.initial(container_type, (obj_item_reagent_containers p) => p.volume)))));
        }

        return data;
    }

    // tg: code/modules/admin/verbs/beakerpanel.dm:51
    public virtual async DmTask<obj> spawn_container_from_data(mob user = null, DmList spawn_info = null)
    {
        Type container_type = spawn_info?["container"] is string container_text ? text2path(container_text) : null;
        if (container_type == null || !typeof(obj_item_reagent_containers).IsAssignableFrom(container_type))
            return null;
        DmList container_reagents = Dm.list();
        DmList wanted = spawn_info["reagents"] as DmList;
        foreach (object reagent_string in Dm.each(wanted))
        {
            Type reagent_type = reagent_string is string reagent_text ? text2path(reagent_text) : null;
            if (reagent_type == null || !typeof(datum_reagent).IsAssignableFrom(reagent_type))
                continue;
            container_reagents[reagent_type] = text2num(wanted[reagent_string]);
        }

        return await spawn_container(user, container_type, container_reagents);
    }

    // tg: code/modules/admin/verbs/beakerpanel.dm:58
    public virtual async DmTask<obj> spawn_container(mob user = null, Type container_type = null, DmList container_reagents = null)
    {
        var container = await Dm.new_async(container_type, user.drop_location()) as obj_item_reagent_containers;
        var holder = (datum_reagents)container.reagents;
        holder.maximum_volume = INFINITY;
        await holder.clear_reagents();
        await holder.add_reagent_list(container_reagents);
        holder.maximum_volume = max(holder.total_volume, Dm.num(Dm.initial(container_type, (obj_item_reagent_containers p) => p.volume)));
        return container;
    }

    // tg: code/modules/admin/verbs/beakerpanel.dm:65
    public virtual async DmTask<obj_item_grenade_chem_grenade> spawn_grenade_from_data(mob user = null, DmList all_spawn_info = null, DmList grenade_info = null)
    {
        // the window sends two containers; every one is checked before any is made, so a refused request leaves nothing behind
        if (all_spawn_info == null || Dm.length(all_spawn_info) < 1 || Dm.length(all_spawn_info) > 2)
            return null;
        foreach (object container_info in Dm.each(all_spawn_info))
        {
            Type container_type = (container_info as DmList)?["container"] is string container_text ? text2path(container_text) : null;
            if (container_type == null || !typeof(obj_item_reagent_containers).IsAssignableFrom(container_type))
                return null;
        }

        DmList containers = Dm.list();
        foreach (DmList container_info in Dm.each_cast<DmList>(all_spawn_info))
        {
            obj container = await spawn_container_from_data(user, container_info);
            if (container == null)
                return null;
            Dm.append(containers, container);
        }

        return await spawn_grenade(user, containers, grenade_info);
    }

    // tg: code/modules/admin/verbs/beakerpanel.dm:72
    public virtual async DmTask<obj_item_grenade_chem_grenade> spawn_grenade(mob user = null, DmList beakers = null, DmList grenade_info = null)
    {
        var grenade = await Dm.new_async<obj_item_grenade_chem_grenade>(user.drop_location());
        grenade.beakers = beakers;
        grenade.stage_change(GRENADE_READY);

        foreach (obj beaker in Dm.each_cast<obj>(grenade.beakers))
            await beaker.forceMove(grenade);

        switch (Dm.str(grenade_info["detonation_type"]))
        {
            case "normal":
            {
                float det_time = Dm.num(text2num(grenade_info["detonation_timer"])) * 1 * SECONDS;
                if (det_time != 0)
                    grenade.det_time = det_time;
                break;
            }
        }

        return grenade;
    }
}

// tg: code/modules/admin/verbs/beakerpanel.dm:92  ADMIN_VERB(beaker_panel, R_SPAWN, "Spawn Reagent Container", "Spawn a reagent container.", ADMIN_CATEGORY_EVENTS)
public partial class datum_admin_verb_beaker_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var panel = Dm.@new<datum_beaker_panel>();
        await panel.ui_interact(user.mob);
    }
}
