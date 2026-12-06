// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/minebots/minebot_remote_control.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the minebot's remote control, a stratagem beacon that is primed in hand and then marks a turf for a rocket
// strike, and the target marker. The var blocks are generated.

// tg: code/modules/mob/living/basic/minebots/minebot_remote_control.dm:2
public partial class obj_item_minebot_remote_control : obj_item
{
    // tg: code/modules/mob/living/basic/minebots/minebot_remote_control.dm:1  #define BOMB_COOLDOWN 20 SECONDS (file-local)
    private const float BOMB_COOLDOWN = 20 * SECONDS;

    // tg: code/modules/mob/living/basic/minebots/minebot_remote_control.dm:12
    public override async DmTask<object> Moved(atom old_loc = null, object movement_dir = null, object forced = null, DmList old_locs = null, float? momentum_change = null)
    {
        momentum_change ??= TRUE;
        object dot = await base.Moved(old_loc, movement_dir, forced, old_locs, momentum_change);
        clear_priming();
        return dot;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_remote_control.dm:16
    public virtual void clear_priming()
    {
        mob_living living_user = (last_user as datum_weakref)?.resolve() as mob_living;
        last_user = null;
        primed = FALSE;
        if (living_user == null)
            return;
        if (living_user.client != null)
            living_user.client.mouse_override_icon = null; // initial(living_user.client?.mouse_override_icon)
        living_user.update_mouse_pointer();
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_remote_control.dm:25
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_self(user, modifiers, __extra);
        if (Dm.truthy(dot))
            return dot;

        if (!(bomb_timer <= world.time)) // !COOLDOWN_FINISHED(src, bomb_timer)
        {
            balloon_alert(user, I18n.T("on cooldown!"));
            return TRUE;
        }

        prime_bomb(user);
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_remote_control.dm:36
    public virtual void prime_bomb(mob user = null)
    {
        primed = TRUE;
        last_user = WEAKREF(user) as datum_weakref;
        if (user.client != null)
            user.client.mouse_override_icon = Dm.resource("icons/effects/mouse_pointers/weapon_pointer.dmi");
        user.update_mouse_pointer();
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_remote_control.dm:42
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        if (HAS_TRAIT(interacting_with, TRAIT_COMBAT_MODE_SKIP_INTERACTION))
            return NONE;
        return await ranged_interact_with_atom(interacting_with, user, modifiers);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_remote_control.dm:47
    public override async DmTask<object> ranged_interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        await DmTask.CompletedTask;
        if (!Dm.truthy(primed))
        {
            user.balloon_alert(user, I18n.T("not primed!"));
            return ITEM_INTERACT_BLOCKING;
        }
        turf target_turf = get_turf(interacting_with) as turf;
        if (target_turf == null || isclosedturf(target_turf) || isgroundlessturf(target_turf))
        {
            user.balloon_alert(user, I18n.T("invalid target!"));
            return ITEM_INTERACT_BLOCKING;
        }
        playsound(this, Dm.resource("sound/machines/beep/beep.ogg"), 30);
        clear_priming();
        Dm.@new<obj_effect_temp_visual_minebot_target>(target_turf);
        bomb_timer = world.time + BOMB_COOLDOWN; // COOLDOWN_START(src, bomb_timer, BOMB_COOLDOWN)
        return ITEM_INTERACT_SUCCESS;
    }
}
