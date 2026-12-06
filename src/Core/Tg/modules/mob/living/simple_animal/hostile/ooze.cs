// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/simple_animal/hostile/ooze.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the oozes a vat grows from their cell lines. The gelatinous cube eats what it pulls (consume) and speeds up
// (metabolic boost); the Sholean grapes fire mending globules that embed and heal a limb, and wrap a pulled carbon in a gel cocoon
// that feeds it atropine, saline glucose and milk. Both have their own nutrition, shown on their HUD. The var blocks are generated.

///Oozes are slime-esque creatures, they are highly gluttonous creatures primarily intended for player controll.
// tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:2
public partial class mob_living_simple_animal_hostile_ooze : mob_living_simple_animal_hostile
{
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:37
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        create_reagents(300);
        Waiting.NoSleep(add_cell_sample());
        ADD_TRAIT(this, TRAIT_VENTCRAWLER_ALWAYS, INNATE_TRAIT);
        Waiting.NoSleep(AddElement(typeof(datum_element_content_barfer)));

        grant_actions_by_list(get_innate_actions() as DmList);
        return dot;
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:46
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (Dm.truthy(eat_atom(tool, TRUE)))
            return ITEM_INTERACT_SUCCESS;
        return await base.item_interaction(user, tool, modifiers, __extra);
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:51
    public override async DmTask<object> resolve_unarmed_attack(atom attack_target = null, DmList modifiers = null, params object[] __extra)
    {
        if (Dm.truthy(eat_atom(attack_target)))
            return ITEM_INTERACT_SUCCESS;
        return await base.resolve_unarmed_attack(attack_target, modifiers, __extra);
    }

    ///Handles nutrition gain/loss of mob and also makes it take damage if it's too low on nutrition, only happens for sentient mobs.
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:57
    public override object Life(object seconds_per_tick = null, params object[] __extra)
    {
        seconds_per_tick ??= SSMOBS_DT();
        object dot = base.Life(seconds_per_tick, __extra);

        if (!Dm.truthy(dot)) //dead or deleted
            return dot;

        if (mind == null && Dm.num(stat) != DEAD) //no mind no change
            return dot;

        float nutrition_change = ooze_nutrition_loss;

        //Eat a bit of all the reagents we have. Gaining nutrition for actual nutritional ones.
        var holder = reagents as datum_reagents;
        foreach (datum_reagent reagent in Dm.each<datum_reagent>(holder?.reagent_list))
        {
            float consumption_amount = Math.Min(Dm.num(holder.get_reagent_amount(reagent.type)), ooze_metabolism_modifier * REAGENTS_METABOLISM * Dm.num(seconds_per_tick));
            if (reagent is datum_reagent_consumable consumable)
                nutrition_change += consumption_amount * Dm.num(consumable.get_nutriment_factor(null)); // tg passes the ooze, no carbon: the factor reads no eater
            Waiting.NoSleep(holder.remove_reagent(reagent.type, consumption_amount));
        }
        adjust_ooze_nutrition(nutrition_change);

        if (ooze_nutrition <= 0)
            Waiting.NoSleep(adjust_brute_loss(0.25f * Dm.num(seconds_per_tick)));
        return dot;
    }

    /// Returns an applicable list of actions to grant to the mob. Will return a list or null.
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:82
    public virtual object get_innate_actions() => null;

    ///Does ooze_nutrition + supplied amount and clamps it within 0 and 500
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:86
    public virtual void adjust_ooze_nutrition(float amount)
    {
        ooze_nutrition = Math.Clamp(ooze_nutrition + amount, 0, 500);
        if (hud_used?.screen_objects[HUD_OOZE_NUTRITION_DISPLAY] is atom_movable_screen display)
            display.maptext = MAPTEXT(Dm.text("<div align='center' valign='middle' style='position:relative; top:0px; left:6px'><font color='green'>[]</font></div>", round(ooze_nutrition)));
    }

    ///Tries to transfer the atoms reagents then delete it
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:93
    public virtual object eat_atom(atom eat_target = null, object silent = null)
    {
        if (eat_target == null)
            return FALSE;
        if (Dm.truthy(Dm.bitand(eat_target._SendSignal(COMSIG_OOZE_EAT_ATOM, Dm.list(eat_target, this, edible_food_types)), COMPONENT_ATOM_EATEN)))
            return TRUE;
        if (Dm.truthy(silent) || !isitem(eat_target)) //Don't bother reporting it for everything
            return FALSE;
        to_chat(this, span_warning(I18n.T("[] cannot be eaten!", eat_target)));
        return FALSE;
    }
}

///* Gelatinious Ooze code below *\\

///Its good stats and high mobility makes this a good assasin type creature. It's vulnerabilites against cold, shotguns and
// tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:107
public partial class mob_living_simple_animal_hostile_ooze_gelatinous : mob_living_simple_animal_hostile_ooze
{
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:127  var/static/list/innate_actions (a proc-level static, rules 10.6)
    private static ref DmList gelatinous_innate_actions => ref TgState.Current.mob_living_simple_animal_hostile_ooze_gelatinous__innate_actions;

    ///Initializes the mobs abilities and gives them to the mob
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:121
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        consume = Dm.@new<datum_action_consume>();
        Waiting.NoSleep(consume.Grant(this));
        return dot;
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:126
    public override object get_innate_actions()
        => gelatinous_innate_actions ??= Dm.list(typeof(datum_action_cooldown_metabolicboost));

    ///If this mob gets resisted by something, its trying to escape consumption.
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:133
    public override async DmTask<object> container_resist_act(mob_living user = null, params object[] __extra)
    {
        object dot = await base.container_resist_act(user, __extra);
        if (!Dm.truthy(await do_after(user, 6 * SECONDS))) //6 second struggle
            return FALSE;
        consume.stop_consuming();
        return dot;
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:139
    public override async DmTask add_cell_sample()
    {
        await AddElement(typeof(datum_element_swabable), CELL_LINE_TABLE_GELATINOUS, CELL_VIRUS_TABLE_GENERIC_MOB, 1, 5);
    }
}

///This ability lets the gelatinious ooze speed up for a little bit
// tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:143
public partial class datum_action_cooldown_metabolicboost : datum_action_cooldown
{
    ///Mob needs to have enough nutrition
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:157
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        object dot = await base.IsAvailable(feedback);
        var ooze = owner as mob_living_simple_animal_hostile_ooze;
        if (!Dm.truthy(dot))
            return FALSE;
        return ooze.ooze_nutrition >= nutrition_cost && !Dm.truthy(active) ? TRUE : FALSE;
    }

    ///Give the mob a speed boost, heat it up every second, and end the ability in 6 seconds
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:165
    public override async DmTask<object> Activate(atom target = null)
    {
        StartCooldown(10 * SECONDS);
        await trigger_boost();
        StartCooldown();
        return TRUE;
    }

    /*
     * Actually trigger the boost.
     */
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:174
    public virtual async DmTask trigger_boost()
    {
        var ooze = (mob_living_simple_animal_hostile_ooze)owner;
        await ooze.add_movespeed_modifier(typeof(datum_movespeed_modifier_metabolicboost));
        object timerid = _addtimer(Dm.@new<datum_callback>(this, nameof(HeatUp)), 1 * SECONDS, Dm.bitor(TIMER_STOPPABLE, TIMER_LOOP), file: "code/modules/mob/living/simple_animal/hostile/ooze.dm", line: 177); //Heat up every second
        _addtimer(Dm.@new<datum_callback>(this, nameof(FinishSpeedup), timerid), 6 * SECONDS, file: "code/modules/mob/living/simple_animal/hostile/ooze.dm", line: 178);
        to_chat(ooze, span_notice(I18n.T("You start feel a lot quicker.")));
        active = TRUE;
        ooze.adjust_ooze_nutrition(-10);
    }

    ///Heat up the mob a little
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:184
    public virtual void HeatUp()
    {
        var ooze = (mob_living_simple_animal_hostile_ooze)owner;
        ooze.adjust_bodytemperature(50);
    }

    ///Remove the speed modifier and delete the timer for heating up
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:189
    public virtual void FinishSpeedup(object timerid = null)
    {
        var ooze = (mob_living_simple_animal_hostile_ooze)owner;
        ooze.remove_movespeed_modifier(typeof(datum_movespeed_modifier_metabolicboost));
        to_chat(ooze, span_notice(I18n.T("You start slowing down again.")));
        deltimer(timerid);
        active = FALSE;
        StartCooldown();
    }
}

///This action lets you consume the mob you're currently pulling. I'M GONNA CONSUUUUUME (this is considered one of the funny memes in the 2019-2020 era)
// tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:199
public partial class datum_action_consume : datum_action
{
    ///Register for owner death
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:215
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        // tg registers on the owner, which the gelatinous cube's `consume = new` has not set yet (a runtime there), so the
        // death signal never lands: a dying cube does not drop its meal through it, as in tg.
        if (owner != null)
            RegisterSignal(owner, COMSIG_LIVING_DEATH, nameof(stop_consuming));
    }

    ///Try to consume the pulled mob
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:220
    public override async DmTask<object> Trigger(mob clicker = null, object trigger_flags = null, params object[] __extra)
    {
        object dot = await base.Trigger(clicker, trigger_flags, __extra);
        if (!Dm.truthy(dot))
            return dot;
        var ooze = owner as mob_living; // tg's typed var is the gelatinous ooze, but the fleshblob uses this action too
        if (vored_mob != null) //one happy meal at a time, buddy
        {
            stop_consuming();
            return FALSE;
        }
        if (!isliving(ooze.pulling))
        {
            to_chat(this, span_warning(I18n.T("You need to be pulling a creature for this to work!")));
            return FALSE;
        }
        var eat_target = (mob_living)ooze.pulling;
        owner.visible_message(span_warning(I18n.T("[] starts attempting to [] []!", ooze, devour_verb, eat_target)), span_notice(I18n.T("You start attempting to [] [].", devour_verb, eat_target)));
        if (!Dm.truthy(await do_after(ooze, devour_time, eat_target)))
            return FALSE;

        if (!Dm.truthy(Dm.bitand(eat_target.mob_biotypes, MOB_ORGANIC)) || Dm.num(eat_target.stat) == DEAD)
        {
            to_chat(this, span_warning(I18n.T("This creature isn't to my tastes!")));
            return FALSE;
        }
        await start_consuming(eat_target);
        return dot;
    }

    ///Start allowing this datum to process to handle the damage done to  this mob.
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:242
    public virtual async DmTask start_consuming(mob_living target = null)
    {
        vored_mob = target;
        await vored_mob.forceMove(owner); ///AAAAAAAAAAAAAAAAAAAAAAHHH!!!
        RegisterSignal(vored_mob, COMSIG_QDELETING, nameof(stop_consuming));
        playsound(owner, Dm.resource("sound/items/eatfood.ogg"), rand(30, 50), TRUE);
        owner.visible_message(span_warning(I18n.T("[] []s []!", owner, devour_verb, target)), span_notice(I18n.T("You [] [].", devour_verb, target)));
        START_PROCESSING(SSprocessing, this);
        await build_all_button_icons(Dm.bitor(UPDATE_BUTTON_NAME, UPDATE_BUTTON_ICON));
    }

    ///Stop consuming the mob; dump them on the floor
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:252
    [SignalHandler]
    public virtual void stop_consuming()
    {
        STOP_PROCESSING(SSprocessing, this);
        if (vored_mob == null)
            return;
        Waiting.NoSleep(vored_mob.forceMove(get_turf(owner)));
        playsound(get_turf(owner), Dm.resource("sound/effects/splat.ogg"), 50, TRUE);
        owner.visible_message(span_warning(I18n.T("[] pukes out []!", owner, vored_mob)), span_notice(I18n.T("You puke out [].", vored_mob)));
        UnregisterSignal(vored_mob, COMSIG_QDELETING);
        vored_mob = null;
        Waiting.Detach(build_all_button_icons(Dm.bitor(UPDATE_BUTTON_NAME, UPDATE_BUTTON_ICON)));
    }

    ///Gain health for the consumption and dump some brute loss on the target.
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:265
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        var ooze = owner as mob_living;
        Waiting.NoSleep(vored_mob.adjust_brute_loss(5));
        Waiting.NoSleep(ooze.heal_ordered_damage(Dm.num(ooze.maxHealth) * 0.03f, Dm.list(BRUTE, BURN, OXY))); ///Heal 6% of these specific damage types each process
        if (ooze is mob_living_simple_animal_hostile_ooze_gelatinous gelatinous_ooze)
            gelatinous_ooze.adjust_ooze_nutrition(3);

        ///Dump 'em if they're dead.
        if (Dm.num(vored_mob.stat) == DEAD)
            stop_consuming();
        return null;
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:276
    public override async DmTask Remove(mob remove_from = null)
    {
        stop_consuming();
        await base.Remove(remove_from);
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:280
    public override void update_button_name(atom_movable_screen_movable_action_button button = null, float? force = null, params object[] __extra)
    {
        if (vored_mob != null)
        {
            name = I18n.T("Eject Mob");
            desc = I18n.T("Eject the mob you're currently consuming.");
        }
        else
        {
            name = I18n.T("Consume");
            desc = I18n.T("Consume a mob that you are dragging to gain nutrition from them.");
        }
        base.update_button_name(button, force, __extra);
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:289
    public override void apply_button_icon(atom_movable_screen_movable_action_button current_button = null, float? force = null)
    {
        button_icon_state = vored_mob != null ? "eject" : "consume";
        base.apply_button_icon(current_button, force);
    }
}

///* Gelatinious Grapes code below *\\

///Child of the ooze mob which is orientated at being a healer type creature.
// tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:296
public partial class mob_living_simple_animal_hostile_ooze_grapes : mob_living_simple_animal_hostile_ooze
{
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:313  var/static/list/innate_actions (a proc-level static, rules 10.6)
    private static ref DmList grapes_innate_actions => ref TgState.Current.mob_living_simple_animal_hostile_ooze_grapes__innate_actions;

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:312
    public override object get_innate_actions()
        => grapes_innate_actions ??= Dm.list(typeof(datum_action_cooldown_globules), typeof(datum_action_cooldown_gel_cocoon));

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:319
    public override async DmTask add_cell_sample()
    {
        await AddElement(typeof(datum_element_swabable), CELL_LINE_TABLE_GRAPE, CELL_VIRUS_TABLE_GENERIC_MOB, 1, 5);
    }
}

///Ability that allows the owner to fire healing globules at mobs, targeting specific limbs.
// tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:323
public partial class datum_action_cooldown_globules : datum_action_cooldown
{
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:334
    public override async DmTask<object> set_click_ability(mob on_who = null)
    {
        var oozy_owner = owner as mob_living_simple_animal_hostile_ooze;
        if (oozy_owner != null && oozy_owner.ooze_nutrition < 5)
        {
            to_chat(oozy_owner, span_warning(I18n.T("You need at least 5 nutrition to launch a mending globule.")));
            return null;
        }
        object dot = await base.set_click_ability(on_who);
        if (!Dm.truthy(dot))
            return dot;

        oozy_owner?.adjust_ooze_nutrition(-5);
        to_chat(on_who, span_notice(I18n.T("You prepare to launch a mending globule. <B>Left-click to fire at a target!</B>")));
        return dot;
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:347
    public override async DmTask<object> unset_click_ability(mob on_who = null, float? refund_cooldown = null)
    {
        refund_cooldown ??= TRUE;
        object dot = await base.unset_click_ability(on_who, refund_cooldown);
        if (!Dm.truthy(dot))
            return dot;

        if (Dm.truthy(refund_cooldown))
        {
            var oozy_owner = owner as mob_living_simple_animal_hostile_ooze;
            oozy_owner?.adjust_ooze_nutrition(5);
            to_chat(on_who, span_notice(I18n.T("You stop preparing your mending globules.")));
        }
        return dot;
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:357
    public override async DmTask<object> InterceptClickOn(mob_living clicker = null, object @params = null, atom target = null)
    {
        object dot = await base.InterceptClickOn(clicker, @params, target);
        if (!Dm.truthy(dot))
            return FALSE;

        // Why is this in InterceptClickOn() and not Activate()?
        // Well, we need to use the params of the click intercept
        // for passing into aim_projectile, so we'll handle it here instead.
        // We just need to make sure Pre-activate and Activate return TRUE so we make it this far
        clicker.visible_message(
            span_nicegreen(I18n.T("[] launches a mending globule!", clicker)),
            span_notice(I18n.T("You launch a mending globule.")));

        (clicker as mob_living_simple_animal_hostile_ooze)?.adjust_ooze_nutrition(-5);

        DmList modifiers = params2list(@params) as DmList;
        var globule = Dm.@new<obj_projectile_globule>(clicker.loc);
        await globule.aim_projectile(target, clicker, modifiers);
        globule.def_zone = clicker.zone_selected;
        await globule.fire();

        StartCooldown();

        return TRUE;
    }

    // Needs to return TRUE otherwise PreActivate() will fail, see above
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:386
    public override async DmTask<object> Activate(atom target = null)
    {
        await DmTask.CompletedTask;
        return TRUE;
    }
}

// This already processes, zero logic to add additional tracking to the item
// tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:405
public partial class datum_embedding_mending_globule : datum_embedding
{
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:413
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        object dot = base.process(seconds_per_tick, __extra);
        var globule = (obj_item_mending_globule)parent;
        Waiting.NoSleep(owner_limb.heal_damage(0.5f * Dm.num(seconds_per_tick), 0.5f * Dm.num(seconds_per_tick)));
        globule.heals_left--;
        if (globule.heals_left <= 0)
            qdel(globule);
        return dot;
    }
}

///This action lets you put a mob inside of a cacoon that will inject it with some chemicals.
// tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:422
public partial class datum_action_cooldown_gel_cocoon : datum_action_cooldown
{
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:432
    public override async DmTask<object> Activate(atom target = null)
    {
        StartCooldown(10 * SECONDS);
        await gel_cocoon();
        StartCooldown();
        return null;
    }

    ///Try to put the pulled mob in a cocoon
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:438
    public virtual async DmTask<object> gel_cocoon()
    {
        var ooze = owner as mob_living_simple_animal_hostile_ooze_grapes;
        if (!iscarbon(ooze.pulling))
        {
            to_chat(this, span_warning(I18n.T("You need to be pulling an intelligent enough creature to assist it with a cocoon!")));
            return FALSE;
        }
        // tg names the action's own target (the ooze) here, not the pulled mob
        owner.visible_message(span_nicegreen(I18n.T("[] starts attempting to put [] into a gel cocoon!", ooze, target)), span_notice(I18n.T("You start attempting to put [] into a gel cocoon.", target)));
        if (!Dm.truthy(await do_after(ooze, 1.5f * SECONDS, target: ooze.pulling)))
            return FALSE;

        await put_in_cocoon(ooze.pulling as mob_living_carbon);
        ooze.adjust_ooze_nutrition(-30);
        return null;
    }

    ///Mob needs to have enough nutrition
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:451
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        object dot = await base.IsAvailable(feedback);
        if (!Dm.truthy(dot))
            return dot;
        var ooze = owner as mob_living_simple_animal_hostile_ooze;
        return ooze.ooze_nutrition >= 30 ? TRUE : FALSE;
    }

    ///Puts the mob in the new cocoon
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:459
    public virtual async DmTask put_in_cocoon(mob_living_carbon target = null)
    {
        var cocoon = Dm.@new<obj_structure_gel_cocoon>(get_turf(target));
        await cocoon.insert_target(target);
        owner.visible_message(span_nicegreen(I18n.T("[] has put [] into a gel cocoon!", owner, target)), span_notice(I18n.T("You put [] into a gel cocoon.", target)));
    }
}

// tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:464
public partial class obj_structure_gel_cocoon : obj_structure
{
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:472
    public override object Destroy(float? force = null)
    {
        if (inhabitant != null)
            Waiting.NoSleep(dump_inhabitant(FALSE));
        return base.Destroy(force);
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:477
    public override async DmTask<object> container_resist_act(mob_living user = null, params object[] __extra)
    {
        object dot = await base.container_resist_act(user, __extra);
        user.visible_message(span_notice(I18n.T("You see [] breaking out of []!", user, this)),
            span_notice(I18n.T("You start tearing the soft tissue of the gel cocoon")));
        if (!Dm.truthy(await do_after(user, 1.5f * SECONDS, target: this)))
            return FALSE;
        await dump_inhabitant();
        return dot;
    }

    ///This proc handles the insertion of a person into the cocoon
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:486
    public virtual async DmTask insert_target(mob_living_carbon target = null)
    {
        inhabitant = target;
        await inhabitant.forceMove(this);
        START_PROCESSING(SSobj, this);
    }

    ///This proc dumps the mob and handles associated audiovisual feedback
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:492
    public virtual async DmTask dump_inhabitant(float? destroy_after = null)
    {
        destroy_after ??= TRUE;
        await inhabitant.forceMove(get_turf(this));
        playsound(get_turf(inhabitant), Dm.resource("sound/effects/splat.ogg"), 50, TRUE);
        await inhabitant.Paralyze(10);
        inhabitant.visible_message(span_warning(I18n.T("[] falls out of []!", inhabitant, this)), span_notice(I18n.T("You fall out of [].", this)));
        if (Dm.truthy(destroy_after))
            qdel(this);
    }

    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:501
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        var chems = inhabitant.reagents as datum_reagents;
        if (Dm.num(chems.get_reagent_amount(typeof(datum_reagent_medicine_atropine))) < 5)
            Waiting.NoSleep(chems.add_reagent(typeof(datum_reagent_medicine_atropine), 0.5f));

        if (Dm.num(chems.get_reagent_amount(typeof(datum_reagent_medicine_salglu_solution))) < 15)
            Waiting.NoSleep(chems.add_reagent(typeof(datum_reagent_medicine_salglu_solution), 1.5f));

        if (Dm.num(chems.get_reagent_amount(typeof(datum_reagent_consumable_milk))) < 20)
            Waiting.NoSleep(chems.add_reagent(typeof(datum_reagent_consumable_milk), 2));
        return null;
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob/living/simple_animal/hostile/ooze.dm:127, :313 (the gelatinous cube's and the grapes' innate actions)
    internal DmList mob_living_simple_animal_hostile_ooze_gelatinous__innate_actions;
    internal DmList mob_living_simple_animal_hostile_ooze_grapes__innate_actions;
}
