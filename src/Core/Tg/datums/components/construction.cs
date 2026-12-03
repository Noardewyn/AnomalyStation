// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/construction.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// A step-by-step construction on an atom: each step names the key (an item type or a tool behaviour) that moves it forward and
// the key that undoes the step before; the last step spawns the result. The exosuit chassis is built this way.

// tg: code/datums/components/construction.dm:1
public partial class datum_component_construction : datum_component
{
    // tg: code/datums/components/construction.dm:7
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        if (!isatom(parent))
            return COMPONENT_INCOMPATIBLE;

        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(examine));
        RegisterSignal(parent, COMSIG_ATOM_ATTACKBY, nameof(action));
        update_parent(index);
        return null;
    }

    // tg: code/datums/components/construction.dm:15
    [SignalHandler]
    public virtual void examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        // SIGNAL_HANDLER

        if (Dm.truthy(desc))
            Dm.append(ref examine_list, desc);
    }

    // tg: code/datums/components/construction.dm:21
    public virtual async DmTask on_step()
    {
        if (Dm.num(index) > steps.len)
            await spawn_result();
        else
            update_parent(index);
    }

    // tg: code/datums/components/construction.dm:27
    [SignalHandler]
    public virtual object action(datum source = null, obj_item I = null, mob_living user = null)
    {
        // SIGNAL_HANDLER
        // ASYNC: this never actually sleeps, it calls do_after with a time of 0.
        return Waiting.Detach(check_step(I, user));
    }

    // tg: code/datums/components/construction.dm:33
    public virtual async DmTask update_index(object diff = null)
    {
        index += Dm.num(diff);
        await on_step();
    }

    // tg: code/datums/components/construction.dm:37
    public virtual async DmTask<object> check_step(obj_item I = null, mob_living user = null)
    {
        object diff = is_right_key(I);
        if (Dm.truthy(diff) && Dm.truthy(await custom_action(I, user, diff)))
        {
            await update_index(diff);
            return TRUE;
        }
        return FALSE;
    }

    // tg: code/datums/components/construction.dm:44
    public virtual object is_right_key(obj_item I = null) // returns index step
    {
        DmList L = steps[index] as DmList;
        if (check_used_item(I, L["key"]))
            return FORWARD; //to the first step -> forward
        else if (check_used_item(I, L["back_key"]))
            return BACKWARD; //to the last step -> backwards
        return FALSE;
    }

    // tg: code/datums/components/construction.dm:52
    public virtual bool check_used_item(obj_item I = null, object key = null)
    {
        if (!Dm.truthy(key))
            return false;

        if (ispath(key) && istype(I, (Type)key))
            return true;

        else if (Dm.eq(I.tool_behaviour, key))
            return true;

        return false;
    }

    // tg: code/datums/components/construction.dm:64
    public virtual async DmTask<object> custom_action(obj_item I = null, mob_living user = null, object diff = null)
    {
        float target_index = Dm.num(index) + Dm.num(diff);
        DmList current_step = steps[index] as DmList;
        DmList target_step = null;

        if (target_index > 0 && target_index <= steps.len)
            target_step = steps[target_index] as DmList;

        object dot = TRUE;

        if (Dm.truthy(I.tool_behaviour))
            dot = await I.use_tool(parent as atom, user, 0, volume: 50);

        else if (Dm.eq(diff, FORWARD))
        {
            switch (current_step["action"])
            {
                case ITEM_DELETE:
                    dot = await user.transferItemToLoc(I, parent);
                    if (Dm.truthy(dot))
                        qdel(I);
                    break;

                case ITEM_MOVE_INSIDE:
                    dot = await user.transferItemToLoc(I, parent);
                    break;

                // Using stacks
                default:
                    if (isstack(I))
                        dot = await I.use_tool(parent as atom, user, 0, volume: 50, amount: Dm.num(current_step["amount"]));
                    break;
            }
        }

        // Going backwards? Undo the last action. Drop/respawn the items used in last action, if any.
        if (Dm.truthy(dot) && Dm.eq(diff, BACKWARD) && target_step != null && !Dm.truthy(target_step["no_refund"]))
        {
            object target_step_key = target_step["key"];

            switch (target_step["action"])
            {
                case ITEM_DELETE:
                    Dm.@new((Type)target_step_key, drop_location());
                    break;

                case ITEM_MOVE_INSIDE:
                    obj_item located_item = Dm.locate_type((Type)target_step_key, parent) as obj_item;
                    if (located_item != null)
                        await located_item.forceMove(drop_location());
                    break;

                default:
                    if (ispath(target_step_key, typeof(obj_item_stack)))
                        Dm.@new((Type)target_step_key, drop_location(), target_step["amount"]);
                    break;
            }
        }
        return dot;
    }

    // tg: code/datums/components/construction.dm:108
    public virtual async DmTask spawn_result()
    {
        // Some constructions result in new components being added.
        if (ispath(result, typeof(datum_component)))
        {
            await parent.AddComponent(result);
            qdel(this);
        }

        else if (ispath(result, typeof(atom)))
        {
            Dm.@new(result, drop_location());
            qdel(parent);
        }
    }

    // tg: code/datums/components/construction.dm:118
    public virtual void update_parent(object step_index = null)
    {
        DmList step = steps[step_index] as DmList;
        atom parent_atom = parent as atom;

        if (Dm.truthy(step["desc"]))
            desc = step["desc"];

        if (Dm.truthy(step["icon_state"]))
            parent_atom.icon_state = step["icon_state"] as string;
    }

    // tg: code/datums/components/construction.dm:128
    public virtual atom drop_location()
    {
        atom parent_atom = parent as atom;
        return parent_atom.drop_location() as atom;
    }
}

// Unordered construction.
// Takes a list of part types, to be added in any order, as steps.
// Calls spawn_result() when every type has been added.
// tg: code/datums/components/construction.dm:139
public partial class datum_component_construction_unordered : datum_component_construction
{
    // tg: code/datums/components/construction.dm:139
    public override async DmTask<object> check_step(obj_item I = null, mob_living user = null)
    {
        foreach (Type typepath in Dm.each<Type>(steps))
        {
            if (istype(I, typepath) && Dm.truthy(await custom_action(I, user, typepath)))
            {
                steps.Remove(typepath);
                await on_step();
                return TRUE;
            }
        }
        return FALSE;
    }

    // tg: code/datums/components/construction.dm:147
    public override async DmTask on_step()
    {
        if (!Dm.truthy(steps.len))
            await spawn_result();
        else
            update_parent(steps.len);
    }

    // tg: code/datums/components/construction.dm:153
    public override void update_parent(object steps_left = null)
    {
        return;
    }

    // tg: code/datums/components/construction.dm:156
    public override DmTask<object> custom_action(obj_item I = null, mob_living user = null, object typepath = null) => DmTask<object>.FromResult(TRUE);
}
