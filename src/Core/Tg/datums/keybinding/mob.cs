// Translated from tgstation (snapshot 1d99bd7f): code/datums/keybinding/mob.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var blocks are generated (types-converter.md 3.2).

// tg: code/datums/keybinding/mob.dm:12  (pulling, 2026-10-15)
public partial class datum_keybinding_mob_stop_pulling : datum_keybinding_mob
{
    // tg: code/datums/keybinding/mob.dm:12
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = null;
        dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        mob M = user.mob;
        if (!Dm.truthy(M.pulling))
            to_chat(user, span_notice(I18n.T("You are not pulling anything.")));
        else
            await M.stop_pulling();
        return TRUE;
    }
}

// tg: code/datums/keybinding/mob.dm:30
public partial class datum_keybinding_mob_swap_hands : datum_keybinding_mob
{
    // tg: code/datums/keybinding/mob.dm:30
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = null;
        dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        mob M = user.mob;
        M.swap_hand();
        return TRUE;
    }
}

// tg: code/datums/keybinding/mob.dm:55
public partial class datum_keybinding_mob_select_hand : datum_keybinding_mob
{
    // tg: code/datums/keybinding/mob.dm:55
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = null;
        dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        mob user_mob = user.mob;
        float active_hand_set = ceil(user_mob.active_hand_index / 2) - 1; //offset
        float desired_hand_index = Dm.num(hand_index) + (2 * active_hand_set);
        user_mob.swap_hand(desired_hand_index);
        return TRUE;
    }
}

// tg: code/datums/keybinding/mob.dm:75
public partial class datum_keybinding_mob_activate_inhand : datum_keybinding_mob
{
    // tg: code/datums/keybinding/mob.dm:75
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = null;
        dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        mob M = user.mob;
        M.mode__proc();
        return TRUE;
    }
}

// tg: code/datums/keybinding/mob.dm:90
public partial class datum_keybinding_mob_drop_item : datum_keybinding_mob
{
    // tg: code/datums/keybinding/mob.dm:90
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = null;
        dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        if (iscyborg(user.mob)) //cyborgs can't drop items
            return FALSE;
        mob user_mob = user.mob;
        obj_item item_dropped = user_mob.get_active_held_item() as obj_item;
        if (!Dm.truthy(item_dropped))
        {
            to_chat(user, span_warning(I18n.T("You have nothing to drop in your hand!")));
            return TRUE;
        }
        await user.mob.dropItemToGround(item_dropped);
        return TRUE;
    }
}

// tg: code/datums/keybinding/mob.dm:111
public partial class datum_keybinding_mob_drop_item_specific : datum_keybinding_mob
{
    // tg: code/datums/keybinding/mob.dm:111
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        if (iscyborg(user.mob)) //cyborgs can't drop items
            return FALSE;
        mob user_mob = user.mob;
        obj_item item_dropped = user_mob.get_active_held_item() as obj_item;
        if (!Dm.truthy(item_dropped))
        {
            to_chat(user, span_warning(I18n.T("You have nothing to drop in your hand!")));
            return TRUE;
        }
        if (!Dm.truthy(await user_mob.Adjacent(target)) || Dm.truthy(await target.is_blocked_turf(source_atom: item_dropped)))
            return TRUE;
        float x_value = Dm.num(mousepos_x) >= 0 ? Dm.num(mousepos_x) - ICON_SIZE_X / 2 : Dm.num(mousepos_x) + ICON_SIZE_X / 2;
        float y_value = Dm.num(mousepos_y) >= 0 ? Dm.num(mousepos_y) - ICON_SIZE_Y / 2 : Dm.num(mousepos_y) + ICON_SIZE_Y / 2;
        await user_mob.transfer_item_to_turf(item_dropped, target, x_value, y_value);
        return TRUE;
    }
}

// tg: code/datums/keybinding/mob.dm:129
public partial class datum_keybinding_mob_target : datum_keybinding_mob
{
    // tg: code/datums/keybinding/mob.dm:129
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;

        object original = user.mob.zone_selected;
        object sw__1 = keybind_signal;
        if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETCYCLEHEAD_DOWN))
            user.body_toggle_head();
        else if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETHEAD_DOWN))
            user.body_head();
        else if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETEYES_DOWN))
            user.body_eyes();
        else if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETMOUTH_DOWN))
            user.body_mouth();
        else if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETRIGHTARM_DOWN))
            user.body_r_arm();
        else if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETBODYCHEST_DOWN))
            user.body_chest();
        else if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETLEFTARM_DOWN))
            user.body_l_arm();
        else if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETRIGHTLEG_DOWN))
            user.body_r_leg();
        else if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETBODYGROIN_DOWN))
            user.body_groin();
        else if (Dm.eq(sw__1, COMSIG_KB_MOB_TARGETLEFTLEG_DOWN))
            user.body_l_leg();
        else
        {
            stack_trace(Dm.text("Target keybind pressed but not implemented! '[]'", keybind_signal), "code/datums/keybinding/mob.dm", 157);
            return FALSE;
        }
        // tg: :159  user.mob.log_manual_zone_selected_update("keybind", old_target = original)
        Dm.Deferred("code/datums/keybinding/mob.dm:159", "target down: log_manual_zone_selected_update (logging)");
        return dot;
    }
}

// tg: code/datums/keybinding/mob.dm:238
public partial class datum_keybinding_mob_prevent_movement : datum_keybinding_mob
{
    // tg: code/datums/keybinding/mob.dm:238
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        user.movement_locked = TRUE;
        return dot;
    }

    // tg: code/datums/keybinding/mob.dm:244
    public override async DmTask<object> up(client user = null, turf target = null)
    {
        object dot = await base.up(user, target);
        if (Dm.truthy(dot))
            return dot;
        user.movement_locked = FALSE;
        return dot;
    }
}
