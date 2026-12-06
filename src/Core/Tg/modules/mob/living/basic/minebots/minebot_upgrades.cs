// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/minebots/minebot_upgrades.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the minebot's upgrades (melee, armor, the AI potion, the regenerative shield) and the shield's overlays. The var
// blocks are generated.

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:78  var/static/list/shield_layers (a proc-level static, rules 10.6)
    internal DmList obj_item_mine_bot_upgrade_regnerative_shield__upgrade_bot__shield_layers;
}

// tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:1
public partial class obj_item_mine_bot_upgrade : obj_item
{
    // tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:8
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        if (!istype(interacting_with, typeof(mob_living_basic_mining_drone)))
            return NONE;
        await upgrade_bot(interacting_with as mob_living_basic_mining_drone, user);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:13
    public virtual async DmTask upgrade_bot(mob_living_basic_mining_drone minebot = null, mob user = null)
    {
        await DmTask.CompletedTask;
        if (!Dm.eq(minebot.melee_damage_upper, Dm.initial(minebot, (mob_living_basic_mining_drone p) => p.melee_damage_upper)))
        {
            user.balloon_alert(user, I18n.T("already has armor!"));
            return;
        }
        minebot.melee_damage_lower += 7;
        minebot.melee_damage_upper += 7;
        to_chat(user, span_notice(I18n.T("You increase the close-quarter combat abilities of [].", minebot)));
        qdel(this);
    }
}

//Health

// tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:23
public partial class obj_item_mine_bot_upgrade_health : obj_item_mine_bot_upgrade
{
    // tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:26
    public override async DmTask upgrade_bot(mob_living_basic_mining_drone minebot = null, mob user = null)
    {
        if (!Dm.eq(minebot.maxHealth, Dm.initial(minebot, (mob_living_basic_mining_drone p) => p.maxHealth)))
        {
            to_chat(user, span_warning(I18n.T("[] already has reinforced armor!", minebot)));
            return;
        }
        minebot.maxHealth += 45;
        await minebot.updatehealth();
        to_chat(user, span_notice(I18n.T("You reinforce the armor of [].", minebot)));
        qdel(this);
    }
}

//AI

// tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:39
public partial class obj_item_slimepotion_sentience_mining : obj_item_slimepotion_sentience
{
    // tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:54
    public override async DmTask after_success(mob_living user = null, mob_living basic_mob = null)
    {
        await DmTask.CompletedTask;
        if (!istype(basic_mob, typeof(mob_living_basic_mining_drone)))
            return;
        mob_living_basic_mining_drone minebot = basic_mob as mob_living_basic_mining_drone;
        minebot.maxHealth = Dm.num(Dm.initial(minebot, (mob_living_basic_mining_drone p) => p.maxHealth)) + base_health_add;
        minebot.melee_damage_lower = Dm.num(Dm.initial(minebot, (mob_living_basic_mining_drone p) => p.melee_damage_lower)) + base_damage_add;
        minebot.melee_damage_upper = Dm.num(Dm.initial(minebot, (mob_living_basic_mining_drone p) => p.melee_damage_upper)) + base_damage_add;
        if (minebot.stored_gun != null)
            minebot.stored_gun.recharge_time += base_cooldown_add;
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:63
public partial class obj_item_mine_bot_upgrade_regnerative_shield : obj_item_mine_bot_upgrade
{
    // tg: code/modules/mob/living/basic/minebots/minebot_upgrades.dm:68
    public override async DmTask upgrade_bot(mob_living_basic_mining_drone minebot = null, mob user = null)
    {
        if (HAS_TRAIT(minebot, TRAIT_REGEN_SHIELD))
        {
            user.balloon_alert(minebot, I18n.T("already has it!"));
            return;
        }
        DmList shield_layers = TgState.Current.obj_item_mine_bot_upgrade_regnerative_shield__upgrade_bot__shield_layers ??= Dm.list(
            typeof(obj_effect_overlay_minebot_top_shield),
            typeof(obj_effect_overlay_minebot_bottom_shield));
        await minebot.AddComponent(typeof(datum_component_regenerative_shield), Dm.named("shield_overlays", shield_layers));
        qdel(this);
    }
}
