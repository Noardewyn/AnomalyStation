// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/jungle/seedling/seedling.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the seedling (a mobile plant that tends the hydroponics trays with a watering can) and its meanie, with their
// two abilities, the rapid solar energy volley and the solar beam, and the petal overlays of each combat state. Their controllers and
// trees are generated (seedling_ai.cs has the pet commands). The var blocks are generated (D111).

/**
 * A mobile plant with a rapid ranged attack.
 * It can pick up watering cans and look after plants.
 */
// tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:10
public partial class mob_living_basic_seedling : mob_living_basic
{
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:1
    public const float SEEDLING_STATE_NEUTRAL = 0;
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:2
    public const float SEEDLING_STATE_WARMUP = 1;
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:3
    public const float SEEDLING_STATE_ACTIVE = 2;

    ///the colors our petals can have
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:40  var/static/list/possible_colors (rules 10.6)
    private static ref DmList possible_colors => ref TgState.Current.mob_living_basic_seedling__possible_colors;

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:59  var/static/list/innate_actions (rules 10.6)
    private static ref DmList Initialize__innate_actions => ref TgState.Current.mob_living_basic_seedling__Initialize__innate_actions;

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:58
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        grant_actions_by_list(Initialize__innate_actions);

        object petal_color = pick(possible_colors);

        petal_neutral = mutable_appearance(icon, Dm.text("[]_overlay", icon_state)) as mutable_appearance;
        petal_neutral.color = petal_color;

        petal_warmup = mutable_appearance(icon, Dm.text("[]_charging_overlay", icon_state)) as mutable_appearance;
        petal_warmup.color = petal_color;

        petal_active = mutable_appearance(icon, Dm.text("[]_fire_overlay", icon_state)) as mutable_appearance;
        petal_active.color = petal_color;

        petal_dead = mutable_appearance(icon, Dm.text("[]_dead_overlay", icon_state)) as mutable_appearance;
        petal_dead.color = petal_color;

        Waiting.NoSleep(AddElement(typeof(datum_element_wall_tearer), Dm.named("allow_reinforced", FALSE)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_obeys_commands), seedling_commands));
        RegisterSignal(this, COMSIG_KB_MOB_DROPITEM_DOWN, nameof(drop_can));
        update_appearance();
        return result;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:86
    public override async DmTask<object> early_melee_attack(atom target = null, DmList modifiers = null, float? ignore_cooldown = null)
    {
        object dot = await base.early_melee_attack(target, modifiers, ignore_cooldown);
        if (Dm.truthy(dot))
            return dot;

        if (target is obj_machinery_hydroponics hydro)
        {
            await treat_hydro_tray(hydro);
            return BASIC_MOB_END_ATTACK_CHAIN_COOLDOWN;
        }

        if (held_can == null)
            return BASIC_MOB_CONTINUE_ATTACK_CHAIN;

        if (target is obj_structure_sink || target is obj_structure_reagent_dispensers)
        {
            await held_can.melee_attack_chain(this, target);
            return BASIC_MOB_END_ATTACK_CHAIN_COOLDOWN;
        }

        return dot;
    }

    ///seedlings can water trays, remove weeds, or remove dead plants
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:104
    public virtual async DmTask treat_hydro_tray(obj_machinery_hydroponics hydro = null)
    {
        if (hydro.plant_status == HYDROTRAY_PLANT_DEAD)
        {
            balloon_alert(this, I18n.T("dead plant removed"));
            await hydro.set_seed(null);
            return;
        }

        if (hydro.weedlevel > 0)
        {
            balloon_alert(this, I18n.T("weeds uprooted"));
            hydro.set_weedlevel(0);
            return;
        }

        DmList can_reagents = (held_can?.reagents as datum_reagents)?.reagent_list;

        if (!Dm.truthy(length(can_reagents)))
            return;

        if (Dm.locate<datum_reagent_water>(can_reagents) != null && (hydro.waterlevel < hydro.maxwater))
        {
            Waiting.Detach(held_can.melee_attack_chain(this, hydro)); // INVOKE_ASYNC(held_can, TYPE_PROC_REF(/obj/item, melee_attack_chain), src, hydro)
            return;
        }
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:125
    [DmParams("attack_target", "proximity_flag", "modifiers")]
    public override async DmTask<object> UnarmedAttack(atom attack_target = null, object proximity_flag = null, DmList modifiers = null)
    {
        object dot = await base.UnarmedAttack(attack_target, proximity_flag, modifiers);

        if (!Dm.truthy(dot) || !Dm.truthy(proximity_flag) || held_can != null)
            return dot;

        if (attack_target is not obj_item_reagent_containers_cup_watering_can can_target)
            return dot;

        await can_target.forceMove(this);
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:137
    public virtual void change_combatant_state(object state = null)
    {
        combatant_state = Dm.num(state);
        update_appearance();
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:141
    [DmParams("user", "tool", "modifiers")]
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (tool is not obj_item_reagent_containers_cup_watering_can || held_can != null)
            return await base.item_interaction(user, tool, modifiers, __extra);

        await tool.forceMove(this);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:148
    public override async DmTask<object> Entered(atom_movable arrived = null, atom old_loc = null, DmList old_locs = null)
    {
        if (arrived is obj_item_reagent_containers_cup_watering_can can)
        {
            held_can = can;
            update_appearance();
        }

        return await base.Entered(arrived, old_loc, old_locs);
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:155
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        var dot = await base.update_overlays(__extra);
        if (Dm.eq(stat, DEAD))
        {
            Dm.append(ref dot, petal_dead);
            return dot;
        }

        switch (combatant_state)
        {
            case SEEDLING_STATE_NEUTRAL:
                Dm.append(ref dot, petal_neutral);
                if (held_can != null)
                    Dm.append(ref dot, mutable_appearance(icon, "seedling_can_overlay"));
                break;
            case SEEDLING_STATE_WARMUP:
                Dm.append(ref dot, petal_warmup);
                break;
            case SEEDLING_STATE_ACTIVE:
                Dm.append(ref dot, petal_active);
                break;
        }
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:171
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        var dot = await base.update_icon_state(__extra);
        if (Dm.eq(stat, DEAD))
            return dot;
        switch (combatant_state)
        {
            case SEEDLING_STATE_NEUTRAL:
                icon_state = "seedling";
                break;
            case SEEDLING_STATE_WARMUP:
                icon_state = "seedling_charging";
                break;
            case SEEDLING_STATE_ACTIVE:
                icon_state = "seedling_fire";
                break;
        }
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:183
    [SignalHandler]
    public virtual object drop_can(mob_living user = null)
    {
        if (held_can == null)
            return null;
        Waiting.NoSleep(dropItemToGround(held_can));
        return COMSIG_KB_ACTIVATED;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:191
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        object dot = await base.Exited(gone, direction);
        if (gone != held_can)
            return dot;
        held_can = null;
        update_appearance();
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:198
    public override async DmTask<object> death(object gibbed = null, params object[] __extra)
    {
        object dot = await base.death(gibbed, __extra);
        if (held_can == null)
            return dot;
        await held_can.forceMove(drop_location() as atom);
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:204
    public override object Destroy(float? force = null)
    {
        qdel(held_can); // QDEL_NULL(held_can)
        held_can = null;
        return base.Destroy(force);
    }
}

//abilities
// tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:224
public partial class datum_action_cooldown_mob_cooldown_projectile_attack_rapid_fire_seedling : datum_action_cooldown_mob_cooldown_projectile_attack_rapid_fire
{
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:239
    [DmParams("grant_to")]
    public override async DmTask<object> Grant(mob grant_to = null, params object[] __extra)
    {
        object dot = await base.Grant(grant_to, __extra);
        if (owner == null)
            return dot;
        is_seedling = Dm.num(owner is mob_living_basic_seedling);
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:245
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        object dot = await base.IsAvailable(feedback);
        if (!Dm.truthy(dot))
            return FALSE;
        if (!Dm.truthy(is_seedling))
            return TRUE;
        var seed_owner = (mob_living_basic_seedling)owner;
        if (seed_owner.combatant_state != mob_living_basic_seedling.SEEDLING_STATE_NEUTRAL)
        {
            if (Dm.truthy(feedback))
                seed_owner.balloon_alert(seed_owner, I18n.T("charging!"));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:259
    public override async DmTask<object> Activate(atom target = null)
    {
        if (Dm.truthy(is_seedling))
        {
            var seed_owner = (mob_living_basic_seedling)owner;
            seed_owner.change_combatant_state(state: mob_living_basic_seedling.SEEDLING_STATE_WARMUP);
        }
        _addtimer(Dm.@new<datum_callback>(this, nameof(attack_sequence), owner, target), charge_up_timer);
        StartCooldown();
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:267
    public override async DmTask<object> attack_sequence(mob_living firer = null, atom target = null)
    {
        if (Dm.truthy(is_seedling))
        {
            var seed_owner = (mob_living_basic_seedling)owner;
            seed_owner.change_combatant_state(state: mob_living_basic_seedling.SEEDLING_STATE_ACTIVE);
            _addtimer(Dm.@new<datum_callback>(seed_owner, nameof(mob_living_basic_seedling.change_combatant_state), mob_living_basic_seedling.SEEDLING_STATE_NEUTRAL), 4 * SECONDS);
        }

        return await base.attack_sequence(firer, target);
    }
}

// tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:276
public partial class datum_action_cooldown_mob_cooldown_solarbeam : datum_action_cooldown_mob_cooldown
{
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:287
    [DmParams("grant_to")]
    public override async DmTask<object> Grant(mob grant_to = null, params object[] __extra)
    {
        object dot = await base.Grant(grant_to, __extra);
        if (owner == null)
            return dot;
        is_seedling = Dm.num(owner is mob_living_basic_seedling);
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:293
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        object dot = await base.IsAvailable(feedback);
        if (!Dm.truthy(dot))
            return FALSE;
        if (!Dm.truthy(is_seedling))
            return TRUE;
        var seed_owner = (mob_living_basic_seedling)owner;
        if (seed_owner.combatant_state != mob_living_basic_seedling.SEEDLING_STATE_NEUTRAL)
        {
            if (Dm.truthy(feedback))
                seed_owner.balloon_alert(seed_owner, I18n.T("charging!"));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:307
    public override async DmTask<object> Activate(atom target = null)
    {
        if (Dm.truthy(is_seedling))
        {
            var seed_owner = (mob_living_basic_seedling)owner;
            seed_owner.change_combatant_state(state: mob_living_basic_seedling.SEEDLING_STATE_WARMUP);
        }

        turf target_turf = get_turf(target) as turf;
        playsound(owner, Dm.resource("sound/effects/seedling_chargeup.ogg"), 100, FALSE);

        var owner_beam = Dm.@new<obj_effect_temp_visual_solarbeam_killsat>(get_turf(owner));
        Dm.animate(owner_beam, Dm.named("transform", Dm.matrix().Scale(1, 32)), Dm.named("alpha", 255), Dm.named("time", beam_charge_up));

        var target_beam = Dm.@new<obj_effect_temp_visual_solarbeam_killsat>(target_turf);
        Dm.animate(target_beam, Dm.named("transform", Dm.matrix().Scale(2, 1)), Dm.named("alpha", 255), Dm.named("time", beam_charge_up));

        _addtimer(Dm.@new<datum_callback>(this, nameof(launch_beam), owner, target_turf), beam_charge_up);
        StartCooldown();
        return TRUE;
    }

    ///the solarbeam will damage people, otherwise it will heal plants
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:326
    public virtual async DmTask launch_beam(mob_living firer = null, turf target_turf = null)
    {
        foreach (atom target_atom in Dm.each<atom>(target_turf))
        {
            if (target_atom is obj_machinery_hydroponics hydro)
            {
                hydro.adjust_plant_health(10);
                Dm.@new<obj_effect_temp_visual_heal>(target_turf, COLOR_HEALING_CYAN);
            }

            if (target_atom is not mob_living living_target)
                continue;

            await living_target.adjust_fire_stacks(0.2f);
            living_target.ignite_mob();
            await living_target.adjust_fire_loss(30);
        }

        playsound(target_turf, Dm.resource("sound/effects/magic/lightningbolt.ogg"), 50, TRUE);
        if (!Dm.truthy(is_seedling))
            return;
        var seed_firer = (mob_living_basic_seedling)firer;
        seed_firer.change_combatant_state(state: mob_living_basic_seedling.SEEDLING_STATE_NEUTRAL);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:40
    internal DmList mob_living_basic_seedling__possible_colors = Dm.list(COLOR_RED, COLOR_YELLOW, COLOR_OLIVE, COLOR_CYAN);

    // tg: code/modules/mob/living/basic/jungle/seedling/seedling.dm:59
    internal DmList mob_living_basic_seedling__Initialize__innate_actions = Dm.list(
        Dm.kv(typeof(datum_action_cooldown_mob_cooldown_projectile_attack_rapid_fire_seedling), BB_RAPIDSEEDS_ABILITY),
        Dm.kv(typeof(datum_action_cooldown_mob_cooldown_solarbeam), BB_SOLARBEAM_ABILITY));
}
