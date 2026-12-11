// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/mission_code/Cabin.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the firepit (lit by a flame, put out by hand or by water, its light and its two states), the cabin's lumbermill,
// its teleportation rune ladder and its snowy map generator's modules. The var blocks are generated.

// tg: code/modules/awaymissions/mission_code/Cabin.dm:36
public partial class obj_structure_firepit : obj_structure
{
    // tg: code/modules/awaymissions/mission_code/Cabin.dm:44
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(toggleFirepit());
        return dot;
    }

    // tg: code/modules/awaymissions/mission_code/Cabin.dm:48
    public override async DmTask<object> interact(mob user = null, params object[] __extra)
    {
        if (Dm.truthy(active))
        {
            active = FALSE;
            await toggleFirepit();
        }
        return null;
    }

    // tg: code/modules/awaymissions/mission_code/Cabin.dm:53
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (Dm.truthy(active))
        {
            await tool.fire_act();
            return ITEM_INTERACT_SUCCESS;
        }

        object msg = await tool.ignition_effect(this, user);
        if (!Dm.truthy(msg))
            return NONE;

        visible_message(msg);
        await toggleFirepit();
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/awaymissions/mission_code/Cabin.dm:67
    public virtual async DmTask toggleFirepit()
    {
        active = Dm.truthy(active) ? FALSE : TRUE;
        if (Dm.truthy(active))
        {
            await set_light(8);
            icon_state = "firepit-active";
        }
        else
        {
            await set_light(0);
            icon_state = "firepit";
        }
    }

    // tg: code/modules/awaymissions/mission_code/Cabin.dm:76
    public override async DmTask<object> extinguish()
    {
        object dot = await base.extinguish();
        if (Dm.truthy(active))
        {
            active = FALSE;
            await toggleFirepit();
        }
        return dot;
    }

    // tg: code/modules/awaymissions/mission_code/Cabin.dm:82
    public override async DmTask<object> fire_act(object exposed_temperature = null, object exposed_volume = null)
    {
        if (!Dm.truthy(active))
        {
            active = TRUE;
            await toggleFirepit();
        }
        return null;
    }
}

//other Cabin Stuff//

// tg: code/modules/awaymissions/mission_code/Cabin.dm:92
public partial class obj_machinery_recycler_lumbermill : obj_machinery_recycler
{
    // tg: code/modules/awaymissions/mission_code/Cabin.dm:98
    [DmParams("L")]
    public override async DmTask<bool> recycle_item(obj_item target = null)
    {
        if (target is not obj_item_grown_log L)
            return false;
        float potency = Dm.num(((obj_item_seeds)L.seed).potency);
        await base.recycle_item(target);
        Dm.@new(L.plank_type, loc, 1 + round(potency / 25));
        return false;
    }
}

// tg: code/modules/awaymissions/mission_code/Cabin.dm:106
public partial class obj_structure_ladder_unbreakable_rune : obj_structure_ladder_unbreakable
{
    // tg: code/modules/awaymissions/mission_code/Cabin.dm:113
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_update_icon_blocker)));
        return base.Initialize(mapload, __extra);
    }

    // tg: code/modules/awaymissions/mission_code/Cabin.dm:117
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        if (Dm.truthy(up))
            context[SCREENTIP_CONTEXT_LMB] = "Warp up";
        if (Dm.truthy(down))
            context[SCREENTIP_CONTEXT_RMB] = "Warp down";
        return CONTEXTUAL_SCREENTIP_SET;
    }

    // tg: code/modules/awaymissions/mission_code/Cabin.dm:124
    public override void show_initial_fluff_message(mob user = null, object going_up = null)
    {
        user.balloon_alert_to_viewers("activating...");
    }

    // tg's override names its second argument going_up, though the ladder passes the destination there.
    // tg: code/modules/awaymissions/mission_code/Cabin.dm:127
    public override void show_final_fluff_message(mob user = null, obj_structure_ladder destination = null, object going_up = null)
    {
        visible_message(span_notice(I18n.T("[] activates [] and teleports away.", user, this)));
        user.balloon_alert_to_viewers("warped in");
    }

    // tg: code/modules/awaymissions/mission_code/Cabin.dm:131
    public override async DmTask use(mob user = null, float? going_up = null)
    {
        going_up ??= TRUE;
        if (!Dm.truthy(IS_WIZARD(user)))
            await base.use(user, going_up);
    }
}

/*Cabin's forest. Removed in the new cabin map since it was buggy and I prefer manual placement.*/
// tg: code/modules/awaymissions/mission_code/Cabin.dm:143
public partial class datum_map_generator_module_snow : datum_map_generator_module
{
    // tg: code/modules/awaymissions/mission_code/Cabin.dm:143
    public override object checkPlaceAtom(turf T = null)
    {
        if (T is turf_open_misc_asteroid_snow)
            return base.checkPlaceAtom(T);
        return FALSE;
    }
}
