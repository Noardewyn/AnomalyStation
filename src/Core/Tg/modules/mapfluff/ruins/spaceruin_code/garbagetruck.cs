// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/garbagetruck.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the portable eyeball extractor (tg keeps it in the garbage truck ruin's file), a one-use tool that pierces a
// target's skull and takes their eyes. The var block is generated.

// tg: code/modules/mapfluff/ruins/spaceruin_code/garbagetruck.dm:1
public partial class obj_item_eyesnatcher : obj_item
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/garbagetruck.dm:17
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        object dot = await base.update_icon_state(__extra);
        icon_state = Dm.text("[][]", base_icon_state, Dm.truthy(used) ? "-used" : "");
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/garbagetruck.dm:21
    public override async DmTask<object> attack__proc(mob_living target_mob = null, mob_living user = null, DmList modifiers = null, object attack_modifiers = null, params object[] __extra)
    {
        mob_living_carbon_human target = target_mob as mob_living_carbon_human;
        if (Dm.truthy(used) || target == null || !Dm.truthy(await target.Adjacent(user))) //Works only once, no TK use
            return await base.attack__proc(target_mob, user, modifiers, attack_modifiers, __extra);

        obj_item_organ_eyes eyeballies = target.get_organ_slot(ORGAN_SLOT_EYES) as obj_item_organ_eyes;
        obj_item_bodypart_head head = target.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart_head;

        if (head == null || eyeballies == null || Dm.truthy(target.is_eyes_covered()))
            return await base.attack__proc(target_mob, user, modifiers, attack_modifiers, __extra);
        float eye_snatch_enthusiasm = 5 * SECONDS;
        if (HAS_MIND_TRAIT(user, TRAIT_MORBID))
            eye_snatch_enthusiasm *= 0.7f;

        await user.do_attack_animation(target, used_item: this);
        target.visible_message(
            span_warning(I18n.T("[] presses [] against []'s skull!", user, this, target)),
            span_userdanger(I18n.T("[] presses [] against your skull!", user, this)));
        if (!Dm.truthy(await do_after(user, eye_snatch_enthusiasm, target: target, extra_checks: Dm.@new<datum_callback>(this, nameof(eyeballs_exist), eyeballies, head, target))))
            return null;

        to_chat(target, span_userdanger(I18n.T("You feel something forcing its way into your skull!")));
        balloon_alert(user, "applying pressure...");
        if (!Dm.truthy(await do_after(user, eye_snatch_enthusiasm, target: target, extra_checks: Dm.@new<datum_callback>(this, nameof(eyeballs_exist), eyeballies, head, target))))
            return null;

        float min_wound = Dm.num(head.get_wound_threshold_of_wound_type(WOUND_BLUNT, WOUND_SEVERITY_SEVERE, return_value_if_no_wound: 30, wound_source: this));
        float max_wound = Dm.num(head.get_wound_threshold_of_wound_type(WOUND_BLUNT, WOUND_SEVERITY_CRITICAL, return_value_if_no_wound: 50, wound_source: this));

        await target.apply_damage(20, BRUTE, BODY_ZONE_HEAD, wound_bonus: rand(min_wound, max_wound + 10), attacking_item: this);
        target.visible_message(
            span_danger(I18n.T("[] pierces through []'s skull, horribly mutilating their eyes!", this, target)),
            span_userdanger(I18n.T("Something penetrates your skull, horribly mutilating your eyes! Holy fuck!")),
            span_hear(I18n.T("You hear a sickening sound of metal piercing flesh!")));
        await eyeballies.apply_organ_damage(eyeballies.maxHealth);
        await target.emote("scream");
        playsound(target, Dm.resource("sound/effects/wounds/crackandbleed.ogg"), 100);
        log_combat(user, target, "cracked the skull of (eye snatching)", this);

        if (!Dm.truthy(await do_after(user, eye_snatch_enthusiasm, target: target, extra_checks: Dm.@new<datum_callback>(this, nameof(eyeballs_exist), eyeballies, head, target))))
            return null;

        if (!Dm.truthy(target.is_blind()))
            to_chat(target, span_userdanger(I18n.T("You suddenly go blind!")));
        if (prob(1))
        {
            to_chat(target, span_notice(I18n.T("At least you got a new pirate-y look out of it...")));
            obj_item_clothing_glasses_eyepatch new_patch = Dm.@new<obj_item_clothing_glasses_eyepatch>(target.loc);
            await target.equip_to_slot_if_possible(new_patch, ITEM_SLOT_EYES, disable_warning: TRUE);
        }

        to_chat(user, span_notice(I18n.T("You successfully extract []'s eyeballs.", target)));
        playsound(target, Dm.resource("sound/items/handling/surgery/retractor2.ogg"), 100, TRUE);
        playsound(target, Dm.resource("sound/effects/pop.ogg"), 100, TRAIT_MUTE);
        await eyeballies.Remove(target);
        await eyeballies.forceMove(get_turf(target));
        notify_ghosts(
            Dm.text("[] has just had their eyes snatched!", target.real_name),
            source: target,
            header: "Ouch!");
        await target.emote("scream");
        if (prob(20))
            await target.emote("cry");
        used = TRUE;
        update_appearance(UPDATE_ICON);
        return null;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/garbagetruck.dm:85
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        if (Dm.truthy(used))
            Dm.append(ref dot, span_notice(I18n.T("It has been used up.")));
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/garbagetruck.dm:90
    public virtual object eyeballs_exist(obj_item_organ_eyes eyeballies = null, obj_item_bodypart_head head = null, mob_living_carbon_human target = null)
    {
        if (eyeballies == null || QDELETED(eyeballies))
            return FALSE;
        if (head == null || QDELETED(head))
            return FALSE;

        if (eyeballies.owner != target)
            return FALSE;
        obj_item_organ_eyes eyes = target.get_organ_slot(ORGAN_SLOT_EYES) as obj_item_organ_eyes;
        //got different eyes or doesn't own the head... somehow
        if (head.owner != target || eyes != eyeballies)
            return FALSE;

        return TRUE;
    }
}
