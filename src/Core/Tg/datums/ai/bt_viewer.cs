// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/bt_viewer.dm, code/modules/admin/admin_verbs.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (ui_assets is empty: the viewer's grid picture is drawn by the client itself). The viewer is
// held to R_DEBUG at each act and at the pick click. DEVIATION(DV1043): the tree is sent as tg sends it (a flat node list) and the
// client draws it as an indented list; the window lists at most BT_VIEWER_NODES nodes (a window's data has a wire cap); only a mob
// can be picked (tg's viewing_mob is typed /mob but takes any atom with a controller).

// tg: code/datums/ai/bt_viewer.dm:1  GLOBAL_DATUM_INIT(bt_viewer, /datum/bt_viewer, new())
public partial class datum_controller_global_vars : datum_controller
{
    // tg: code/datums/ai/bt_viewer.dm:1
    public datum_bt_viewer bt_viewer;

    // tg: code/datums/ai/bt_viewer.dm:1  (GLOBAL_MANAGED(bt_viewer, new /datum/bt_viewer), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalbt_viewer()
    {
        bt_viewer = Dm.@new<datum_bt_viewer>();
        Dm.append(ref gvars_datum_init_order, "bt_viewer");
    }
}

// tg: code/datums/ai/bt_viewer.dm:3
public partial class datum_bt_viewer : datum
{
    /// The most nodes the window is sent.
    private const int BT_VIEWER_NODES = 2000;

    // tg: code/datums/ai/bt_viewer.dm:14
    public override object Destroy(float? force = null)
    {
        _clear_target();
        _end_pick();
        return base.Destroy(force);
    }

    // tg: code/datums/ai/bt_viewer.dm:19
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "BehaviorTreeViewer", "Behavior Tree Viewer");
            await ui.open();
        }
        return null;
    }

    // tg: code/datums/ai/bt_viewer.dm:25
    public override void ui_close(mob user = null)
    {
        base.ui_close(user);
        if (awaiting_pick_user == user)
            _end_pick();
    }

    // tg: code/datums/ai/bt_viewer.dm:30
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_DEBUG);
    }

    // tg: code/datums/ai/bt_viewer.dm:33  the plane background picture of the tree's plane: the client draws its own
    public override async DmTask<object> ui_assets(mob user = null)
    {
        await DmTask.CompletedTask;
        return Dm.list();
    }

    // tg: code/datums/ai/bt_viewer.dm:36
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["mob_name"] = viewing_mob?.name;
        data["controller_type"] = viewing_controller != null ? Dm.text("[]", viewing_controller.type) : null;
        data["active_execution_index"] = viewing_controller != null ? viewing_controller.active_execution_index : 0;
        if (viewing_controller?.bt_execution_log != null)
        {
            data["fired_indices"] = viewing_controller.bt_execution_log.Copy();
            viewing_controller.bt_execution_log.Cut(); //Clear the list every time we update
        }
        else
            data["fired_indices"] = Dm.list();
        data["awaiting_pick"] = awaiting_pick;
        if (viewing_controller != null)
        {
            DmList root_indices = Dm.list();
            DmList node_list = Dm.list();
            collect_nodes(root_indices, node_list);
            data["roots"] = root_indices;
            data["nodes"] = node_list;
            DmList bb_entries = Dm.list();
            DmList bb = viewing_controller.blackboard;
            foreach (object key in Dm.each(bb))
            {
                object value = bb[key];
                string str_val;
                if (value == null)
                    str_val = "null";
                else if (islist(value))
                    str_val = Dm.text("list([])", length(value));
                else
                    str_val = Dm.text("[]", value);
                Dm.append(ref bb_entries, Dm.list(Dm.list(Dm.kv("key", key), Dm.kv("value", str_val))));
            }
            data["blackboard"] = bb_entries;
        }
        else
        {
            data["roots"] = Dm.list();
            data["nodes"] = Dm.list();
            data["blackboard"] = Dm.list();
        }
        await DmTask.CompletedTask;
        return data;
    }

    // tg: code/datums/ai/bt_viewer.dm:73
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        mob user = ui.user;
        if (!Dm.truthy(check_rights_for(user.client, R_DEBUG)))
            return null;
        switch (Dm.str(action))
        {
            case "pick_target":
                _end_pick();
                awaiting_pick = TRUE;
                awaiting_pick_user = user;
                RegisterSignal(user, COMSIG_MOB_CLICKON, nameof(on_pick_click));
                return TRUE;
            case "clear":
                _clear_target();
                return TRUE;
        }
        return null;
    }

    // tg: code/datums/ai/bt_viewer.dm:88
    [SignalHandler]
    public virtual object on_pick_click(mob source = null, atom clicked = null, DmList modifiers = null)
    {
        _end_pick();

        if (!Dm.truthy(check_rights_for(source?.client, R_DEBUG)))
            return NONE;
        var target = clicked as mob;
        if (target == null || target.ai_controller == null)
            return NONE;
        set_target(target);
        return NONE;
    }

    // tg: code/datums/ai/bt_viewer.dm:96
    public virtual void set_target(mob target = null)
    {
        _clear_target();
        viewing_mob = target;
        viewing_controller = target.ai_controller as datum_ai_controller;
        viewing_controller.bt_execution_log = Dm.list();
        RegisterSignal(viewing_mob, COMSIG_PREQDELETED, nameof(on_mob_deleted));
    }

    // tg: code/datums/ai/bt_viewer.dm:102
    [SignalHandler]
    public virtual void on_mob_deleted(datum source = null)
    {
        _clear_target();
    }

    // tg: code/datums/ai/bt_viewer.dm:106
    public virtual void _clear_target()
    {
        if (viewing_mob != null)
            UnregisterSignal(viewing_mob, COMSIG_PREQDELETED);
        if (viewing_controller != null)
            viewing_controller.bt_execution_log = null;
        viewing_mob = null;
        viewing_controller = null;
    }

    // tg: code/datums/ai/bt_viewer.dm:114
    public virtual void _end_pick()
    {
        awaiting_pick = FALSE;
        if (awaiting_pick_user != null)
        {
            UnregisterSignal(awaiting_pick_user, COMSIG_MOB_CLICKON);
            awaiting_pick_user = null;
        }
    }

    // tg: code/datums/ai/bt_viewer.dm:121
    public virtual void collect_nodes(DmList root_indices = null, DmList node_list = null)
    {
        float priority = 1;
        foreach (datum_bt_node root in Dm.each_cast<datum_bt_node>(viewing_controller.behavior_nodes))
        {
            Dm.append(ref root_indices, root.execution_index);
            _collect_node(root, node_list, priority++);
        }
    }

    // Recursively adds node and all descendants to node_list as flat entries.
    // Each entry has exec_index as its unique key, with children as a flat list of child exec_indices.
    // tg: code/datums/ai/bt_viewer.dm:129
    public virtual void _collect_node(datum_bt_node node = null, DmList node_list = null, float priority_index = 0)
    {
        if (node_list.len >= BT_VIEWER_NODES)
            return;
        float exec = node.execution_index;
        float last = node.last_execution_index;

        DmList node_data = Dm.list(
            Dm.kv("exec_index", exec),
            Dm.kv("label", node.label),
            Dm.kv("node_type", node.node_type),
            Dm.kv("priority", priority_index));
        if (last != exec)
            node_data["last_exec_index"] = last;

        if (Dm.eq(node.node_type, BT_NODE_DECORATOR))
        {
            var dec = node as datum_bt_node_decorator;
            if (Dm.truthy(dec.observer_abort))
                node_data["observer_abort"] = dec.observer_abort;
            if (Dm.truthy(dec.invert))
                node_data["invert"] = TRUE;
        }

        DmList children = node.get_children() as DmList;
        if (Dm.truthy(length(children)))
        {
            DmList child_indices = Dm.list();
            for (float i = 1, i__end = length(children); i <= i__end; i++)
            {
                var child = children[i] as datum_bt_node;
                if (child == null)
                    continue;
                Dm.append(ref child_indices, child.execution_index);
                _collect_node(child, node_list, i);
            }
            node_data["children"] = child_indices;
        }

        Dm.append(ref node_list, Dm.list(node_data));
    }
}

// tg: code/modules/admin/admin_verbs.dm:779  ADMIN_VERB(view_behavior_tree, R_DEBUG, "View Behavior Tree", "Inspect the AI behavior tree of a mob.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_view_behavior_tree : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await GLOB.bt_viewer.ui_interact(user.mob);
    }
}
