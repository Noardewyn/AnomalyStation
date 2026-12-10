// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/space_fauna/morph.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the morph, its disguise (the Assume Form action, assume_form.cs) and its eating. Its AI controller and tree
// (morph.bt.json) are generated. The var block is generated (D111).
// DEVIATION(DV1185): while disguised, the clients draw the morph as the thing it copied (IShownAsType, as the chameleon projector's
// dummy, DV376): BYOND draws an atom by its appearance, the 3D client picks a thing's model and scale by its type.

// tg: code/modules/mob/living/basic/space_fauna/morph.dm:3
public partial class mob_living_basic_morph : mob_living_basic, IShownAsType
{
    Type IShownAsType.ShownType => form_typepath;

    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:51
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_VENTCRAWLER_ALWAYS, INNATE_TRAIT);
        RegisterSignal(this, COMSIG_CLICK_SHIFT, nameof(trigger_ability));
        RegisterSignal(this, COMSIG_ACTION_DISGUISED_APPEARANCE, nameof(on_disguise));
        RegisterSignal(this, SIGNAL_REMOVETRAIT(TRAIT_DISGUISED), nameof(on_undisguise));

        Waiting.NoSleep(AddElement(typeof(datum_element_ai_retaliate)));
        Waiting.NoSleep(AddElement(typeof(datum_element_content_barfer)));

        disguise_ability = Dm.@new<datum_action_cooldown_mob_cooldown_assume_form>(this);
        Waiting.NoSleep(disguise_ability.Grant(this));
        return result;
    }

    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:64
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        if (!HAS_TRAIT(this, TRAIT_DISGUISED))
            return await base.examine(user, __extra);

        object dot = null;
        atom_movable form_reference = form_weakref?.resolve() as atom_movable;
        if (form_reference != null)
            dot = await form_reference.examine(user);

        // always add this because if the form_reference somehow nulls out we still want to have something look "weird" about an
        // item when someone is close
        if (get_dist(user, this) <= 3)
            dot = Dm.add(dot ?? Dm.list(), span_warning(I18n.T("It doesn't look quite right...")));
        return dot;
    }

    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:75
    public override void med_hud_set_health()
    {
        if (isliving(form_typepath))
        {
            base.med_hud_set_health();
            return;
        }

        //we hide medical hud while in regular state or an item
        set_hud_image_state(HEALTH_HUD, hud_state: null);
    }

    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:82
    public override object med_hud_set_status()
    {
        if (isliving(form_typepath))
            return base.med_hud_set_status();

        //we hide medical hud while in regular state or an item
        set_hud_image_state(STATUS_HUD, hud_state: null);
        return null;
    }

    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:89
    public override async DmTask<object> death(object gibbed = null, params object[] __extra)
    {
        if (HAS_TRAIT(this, TRAIT_DISGUISED))
        {
            visible_message(
                span_warning(I18n.T("[] twists and dissolves into a pile of green flesh!", this)),
                span_userdanger(I18n.T("Your skin ruptures! Your flesh breaks apart! No disguise can ward off de--")));
        }

        return await base.death(gibbed, __extra);
    }

    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:98
    public override object can_track(mob_living user = null)
    {
        if (!HAS_TRAIT(this, TRAIT_DISGUISED))
            return FALSE;
        return base.can_track(user);
    }

    /// Do some more logic for the morph when we disguise through the action.
    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:104
    [SignalHandler]
    public virtual void on_disguise(mob_living_basic user = null, atom_movable target = null)
    {
        // We are now weaker
        melee_damage_lower = melee_damage_disguised;
        melee_damage_upper = melee_damage_disguised;
        Waiting.NoSleep(add_movespeed_modifier(typeof(datum_movespeed_modifier_morph_disguised)));

        med_hud_set_health();
        med_hud_set_status(); //we're an object honest

        visible_message(
            span_warning(I18n.T("[] suddenly twists and changes shape, becoming a copy of []!", this, target)),
            span_notice(I18n.T("You twist your body and assume the form of [].", target)));

        form_weakref = WEAKREF(target) as datum_weakref;
        form_typepath = target.GetType();
    }

    /// Do some more logic for the morph when we undisguise through the action.
    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:123
    [SignalHandler]
    public virtual void on_undisguise()
    {
        visible_message(
            span_warning(I18n.T("[] suddenly collapses in on itself, dissolving into a pile of green flesh!", this)),
            span_notice(I18n.T("You reform to your normal body.")));

        //Baseline stats
        melee_damage_lower = Dm.initial(this, (mob_living_basic p) => p.melee_damage_lower);
        melee_damage_upper = Dm.initial(this, (mob_living_basic p) => p.melee_damage_upper);
        remove_movespeed_modifier(typeof(datum_movespeed_modifier_morph_disguised));

        med_hud_set_health();
        med_hud_set_status(); //we are no longer an object

        form_weakref = null;
        form_typepath = null;
    }

    /// Alias for the disguise ability to be used as a keybind.
    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:142
    [SignalHandler]
    public virtual object trigger_ability(mob_living_basic source = null, atom target = null)
    {
        // linters hate this if it's not async for some reason even though nothing blocks
        Waiting.Detach(disguise_ability.InterceptClickOn(clicker: source, target: target)); // INVOKE_ASYNC(disguise_ability, InterceptClickOn)
        return COMSIG_MOB_CANCEL_CLICKON;
    }

    /// Handles the logic for attacking anything.
    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:150
    public override async DmTask<object> early_melee_attack(atom target = null, DmList modifiers = null, float? ignore_cooldown = null)
    {
        object dot = await base.early_melee_attack(target, modifiers, ignore_cooldown);
        if (Dm.truthy(dot))
            return dot;

        if (HAS_TRAIT(this, TRAIT_DISGUISED) && (melee_damage_disguised <= 0))
        {
            balloon_alert(this, I18n.T("can't attack while disguised!"));
            return BASIC_MOB_END_ATTACK_CHAIN_COOLDOWN;
        }

        if (target is mob_living living_target) //Eat Corpses to regen health
        {
            if (!Dm.eq(living_target.stat, DEAD))
                return BASIC_MOB_CONTINUE_ATTACK_CHAIN;

            await eat(eatable: living_target, delay: 3 * SECONDS, update_health: -50);
            return BASIC_MOB_END_ATTACK_CHAIN_COOLDOWN;
        }

        if (target is not obj_item item_target) //Eat items just to be annoying
            return BASIC_MOB_CONTINUE_ATTACK_CHAIN;

        if (Dm.truthy(item_target.anchored))
            return BASIC_MOB_CONTINUE_ATTACK_CHAIN;
        await eat(eatable: item_target, delay: 2 * SECONDS);
        return BASIC_MOB_END_ATTACK_CHAIN_COOLDOWN;
    }

    /// Eat stuff. Delicious. Return TRUE if we ate something, FALSE otherwise.
    /// Required: `eatable` is the thing (item or mob) that we are going to eat.
    /// Optional: `delay` is the applicable time-based delay to pass into `do_after()` before the logic is ran.
    /// Optional: `update_health` is an integer that will be added (or maybe subtracted if you're cruel) to our health after we eat
    /// something. Passed into `adjust_health()` so make sure what you pass in is accurate.
    // tg: code/modules/mob/living/basic/space_fauna/morph.dm:180
    public virtual async DmTask<object> eat(atom_movable eatable = null, float delay = 0, float update_health = 0)
    {
        if (QDELETED(eatable) || eatable.loc == this)
            return FALSE;

        if (HAS_TRAIT(this, TRAIT_DISGUISED) && !Dm.truthy(eat_while_disguised))
        {
            balloon_alert(this, I18n.T("can't eat while disguised!"));
            return FALSE;
        }

        balloon_alert(this, I18n.T("eating..."));
        if ((delay > 0) && !Dm.truthy(await do_after(this, delay, target: eatable)))
            return FALSE;

        log_combat(this, eatable, "ate", addition: "as morph");
        visible_message(span_warning(I18n.T("[] swallows [] whole!", this, eatable)));
        await eatable.forceMove(this);
        if (update_health != 0)
            await adjust_brute_loss(update_health);

        return TRUE;
    }
}
