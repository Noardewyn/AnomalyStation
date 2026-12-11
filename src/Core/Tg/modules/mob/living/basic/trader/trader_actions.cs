// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/trader/trader_actions.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the trader's action that puts down its seat and its sign. The var block is generated.

// tg: code/modules/mob/living/basic/trader/trader_actions.dm:1
public partial class datum_action_setup_shop : datum_action
{
    // tg: code/modules/mob/living/basic/trader/trader_actions.dm:19
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        feedback ??= FALSE;
        object dot = await base.IsAvailable(feedback);
        if (!Dm.truthy(dot))
            return FALSE;
        if (shop_spot_ref?.resolve() != null)
        {
            if (Dm.truthy(feedback))
                owner.balloon_alert(owner, "already set up!");
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/trader/trader_actions.dm:29
    [DmParams("Target", "shop_spot_type", "sign_type", "sell_sound", "opening_lines")]
    public override async DmTask New(params object[] __extra)
    {
        Type shop_spot_type = Dm.arg<Type>(__extra, 1) ?? typeof(obj_structure_chair_plastic);
        Type sign_type = Dm.arg<Type>(__extra, 2) ?? typeof(obj_structure_trader_sign);
        object sell_sound = Dm.arg(__extra, 3) ?? Dm.resource("sound/effects/cashregister.ogg");
        object opening_lines = Dm.arg(__extra, 4) ?? Dm.list("Welcome to my shop, friend!");
        await base.New(__extra);

        this.shop_spot_type = shop_spot_type;
        this.sign_type = sign_type;
        this.shop_sound = sell_sound;
        this.opening_lines = opening_lines;
    }

    // tg: code/modules/mob/living/basic/trader/trader_actions.dm:37
    public override async DmTask<object> Trigger(mob clicker = null, object trigger_flags = null, params object[] __extra)
    {
        object dot = await base.Trigger(clicker, trigger_flags, __extra);
        if (!Dm.truthy(dot))
            return dot;

        await owner.say(pick(opening_lines));
        obj shop_spot = Dm.@new(shop_spot_type, owner.loc) as obj;
        shop_spot.dir = owner.dir;
        shop_spot_ref = WEAKREF(shop_spot) as datum_weakref;
        (owner.ai_controller as datum_ai_controller)?.set_blackboard_key(BB_SHOP_SPOT, shop_spot);

        playsound(owner, shop_sound, 50, TRUE);

        turf sign_turf;

        sign_turf = try_find_valid_spot(owner.loc, turn(shop_spot.dir, -90));
        if (sign_turf == null) //No space to my left, lets try right
            sign_turf = try_find_valid_spot(owner.loc, turn(shop_spot.dir, 90));

        if (sign_turf == null)
            return dot;

        obj sign = sign_ref?.resolve() as obj;
        if (QDELETED(sign))
        {
            obj new_sign = Dm.@new(sign_type, sign_turf) as obj;
            sign_ref = WEAKREF(sign) as datum_weakref; // tg keeps the old (deleted) sign's ref here, so the next setup makes a new sign again
            do_sparks(3, FALSE, new_sign);
        }
        else
            await do_teleport(sign, sign_turf);
        return dot;
    }

    ///Look for a spot we can place our sign on
    // tg: code/modules/mob/living/basic/trader/trader_actions.dm:68
    public virtual turf try_find_valid_spot(object origin_turf = null, object direction_to_check = null)
    {
        turf sign_turf = get_step(origin_turf, Dm.num(direction_to_check));
        if (sign_turf != null && !isgroundlessturf(sign_turf) && !isclosedturf(sign_turf) && !Dm.truthy(Waiting.NoSleep(sign_turf.is_blocked_turf())))
            return sign_turf;
        return null;
    }
}
