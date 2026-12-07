// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/ruin_defender/flesh.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the living limb flesh, a small abomination that tears off a hurt limb, attaches itself in its place, and then
// feeds on its host, making the limb grab, punch or walk on its own, until the host dies, is shocked or loses the limb. The var
// blocks and the AI controller are generated.

// tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:14
public partial class mob_living_basic_living_limb_flesh : mob_living_basic
{
    /// Chance per second to print a warning text
    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:2  #define LIVING_FLESH_WARN_CHANCE (file-local)
    private const float LIVING_FLESH_WARN_CHANCE = 3;
    /// Chance per second to perform an unwanted interaction
    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:4  #define LIVING_FLESH_INTERFERENCE_CHANCE (file-local)
    private const float LIVING_FLESH_INTERFERENCE_CHANCE = 1.5f;
    /// Chance to caress instead of grab something nearby without combat mode
    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:6  #define LIVING_FLESH_TOUCH_CHANCE (file-local)
    private const float LIVING_FLESH_TOUCH_CHANCE = 30;
    /// Chance to punch instead of grab something nearby in combat mode
    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:8  #define LIVING_FLESH_COMBAT_TOUCH_CHANCE (file-local)
    private const float LIVING_FLESH_COMBAT_TOUCH_CHANCE = 70;

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:39
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        obj_item_bodypart limb = Dm.arg(__extra, 0) as obj_item_bodypart;
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_swarming), Dm.named("max_x", 8), Dm.named("max_y", 8)));
        Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), typeof(obj_effect_gibspawner_generic)));
        if (limb != null)
            register_to_limb(limb);
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:46
    public override void apply_target_randomisation()
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_attack_zone_randomiser), GLOB.limb_zones));
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:49
    public override object Destroy(float? force = null)
    {
        object dot = base.Destroy(force);
        if (Dm.truthy(current_bodypart))
        {
            obj_item_bodypart bodypart = current_bodypart;
            unregister_from_limb(current_bodypart.owner);
            if (!QDELETED(bodypart))
                qdel(bodypart);
        }
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:57
    public override object Life(object seconds_per_tick = null, params object[] __extra)
    {
        seconds_per_tick ??= SSMOBS_DT();
        object dot = base.Life(seconds_per_tick, __extra);
        if (stat == DEAD)
            return dot;
        if (current_bodypart == null || current_bodypart.owner == null)
            return dot;
        mob_living_carbon_human victim = current_bodypart.owner as mob_living_carbon_human;
        if (SPT_PROB(LIVING_FLESH_WARN_CHANCE, SSMOBS_DT()))
            to_chat(victim, span_warning(I18n.T("The skin on your [] crawls.", current_bodypart.plaintext_zone)));

        Waiting.NoSleep(victim.adjust_nutrition(-1.5f));

        if (!SPT_PROB(LIVING_FLESH_INTERFERENCE_CHANCE, SSMOBS_DT()))
            return dot;

        if (istype(current_bodypart, typeof(obj_item_bodypart_leg)))
        {
            if (HAS_TRAIT(victim, TRAIT_IMMOBILIZED))
                return dot;
            Waiting.NoSleep(step(victim, Dm.num(pick(GLOB.cardinals))));
            to_chat(victim, span_warning(I18n.T("Your [] moves on its own!", current_bodypart.plaintext_zone)));
            return dot;
        }

        DmList candidates = Dm.list();
        foreach (atom_movable movable in Dm.each<atom_movable>(orange(victim, 1)))
        {
            if (movable == victim)
                continue;
            if (!Dm.truthy(Waiting.NoSleep(movable.IsReachableBy(victim))) || Dm.num(movable.invisibility) > Dm.num(victim.see_invisible))
                continue;
            Dm.append(ref candidates, movable);
        }
        if (!Dm.truthy(length(candidates)))
            return dot;
        atom_movable candidate = pick(candidates) as atom_movable;
        if (candidate == null)
            return dot;

        if (!prob(Dm.truthy(victim.combat_mode) ? LIVING_FLESH_COMBAT_TOUCH_CHANCE : LIVING_FLESH_TOUCH_CHANCE) && Dm.truthy(candidate.can_be_pulled(victim, victim.pull_force)))
        {
            victim.visible_message(span_warning(I18n.T("[]'s [] suddenly fastens around []!", victim, current_bodypart.plaintext_zone, candidate)));
            Waiting.Detach(victim.start_pulling(candidate, supress_message: TRUE)); // INVOKE_ASYNC
            return dot;
        }

        victim.visible_message(span_warning(I18n.T("[]'s [] suddenly spasms towards []!", victim, current_bodypart.plaintext_zone, candidate)));
        object active_hand = victim.active_hand_index;
        float new_index = (Dm.eq(current_bodypart.body_zone, BODY_ZONE_L_ARM)) ? LEFT_HANDS : RIGHT_HANDS;
        if (!Dm.eq(active_hand, new_index))
            victim.swap_hand(new_index, TRUE);
        Waiting.NoSleep(victim.resolve_unarmed_attack(candidate));
        if (!Dm.eq(active_hand, victim.active_hand_index)) // Different check in case we failed to swap hands previously due to holding a bulky item
            victim.swap_hand(active_hand, TRUE);
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:101
    public override async DmTask<object> melee_attack(atom target = null, DmList modifiers = null, float? ignore_cooldown = null)
    {
        object dot = await base.melee_attack(target, modifiers, ignore_cooldown);
        mob_living_carbon_human human_target = target as mob_living_carbon_human;
        if (!ishuman(target) || human_target.stat == DEAD || HAS_TRAIT(human_target, TRAIT_NODISMEMBER))
            return dot;

        DmList zone_candidates = human_target.get_missing_limbs() as DmList;
        foreach (obj_item_bodypart bodypart in Dm.each<obj_item_bodypart>(human_target.get_bodyparts()))
        {
            if (Dm.eq(bodypart.body_zone, BODY_ZONE_HEAD) || Dm.eq(bodypart.body_zone, BODY_ZONE_CHEST))
                continue;
            if (HAS_TRAIT(bodypart, TRAIT_IGNORED_BY_LIVING_FLESH))
                continue;
            if (Dm.truthy(Dm.bitand(bodypart.bodypart_flags, BODYPART_UNREMOVABLE)))
                continue;
            if (Dm.num(bodypart.brute_dam) < 20)
                continue;
            Dm.append(ref zone_candidates, bodypart.body_zone);
        }

        if (!Dm.truthy(length(zone_candidates)))
            return dot;

        string target_zone = Dm.str(pick(zone_candidates));
        obj_item_bodypart target_part = human_target.get_bodypart(target_zone) as obj_item_bodypart;
        if (target_part == null)
            Waiting.NoSleep(human_target.emote("scream")); // dismember already makes them scream so only do this if we aren't doing that
        else
            await target_part.dismember();

        Type part_type = null;
        switch (target_zone)
        {
            case BODY_ZONE_L_ARM:
                part_type = typeof(obj_item_bodypart_arm_left_flesh);
                break;
            case BODY_ZONE_R_ARM:
                part_type = typeof(obj_item_bodypart_arm_right_flesh);
                break;
            case BODY_ZONE_L_LEG:
                part_type = typeof(obj_item_bodypart_leg_left_flesh);
                break;
            case BODY_ZONE_R_LEG:
                part_type = typeof(obj_item_bodypart_leg_right_flesh);
                break;
        }

        if (target_part != null)
            human_target.visible_message(span_danger(I18n.T("[] tears off []'s [] and attaches itself in [] place!", this, human_target, target_part.plaintext_zone, target_part.p_their())), span_userdanger(I18n.T("[] tears off your [] and attaches itself in [] place!", this, target_part.plaintext_zone, target_part.p_their())));
        else
            human_target.visible_message(span_danger(I18n.T("[] attaches itself to where []'s [] used to be!", this, human_target, human_target.parse_zone_with_bodypart(target_zone))), span_userdanger(I18n.T("[] attaches itself to where your [] used to be!", this, human_target.parse_zone_with_bodypart(target_zone))));

        obj_item_bodypart new_bodypart = Dm.@new(part_type) as obj_item_bodypart;
        await forceMove(new_bodypart);
        await new_bodypart.replace_limb(human_target);
        register_to_limb(new_bodypart);
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:152
    [SignalHandler]
    public virtual void owner_shocked(datum source = null, object shock_damage = null, object shock_source = null, object siemens_coeff = null, object flags = null)
    {
        if (Dm.num(shock_damage) < 10)
            return;
        mob_living_carbon_human part_owner = current_bodypart.owner as mob_living_carbon_human;
        object zone = current_bodypart.plaintext_zone; // read before detaching, which clears current_bodypart (tg reads it after, a runtime)
        if (!detach_self())
            return;
        turf our_location = get_turf(this) as turf;
        our_location.visible_message(span_warning(I18n.T("[][] [] begins to convulse wildly!", part_owner, part_owner.p_s(), zone)));
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:161
    [SignalHandler]
    public virtual void owner_died(datum source = null, object gibbed = null)
    {
        if (Dm.truthy(gibbed))
            return;
        _addtimer(Dm.@new<datum_callback>(this, nameof(detach_self)), 1 * SECONDS, file: "code/modules/mob/living/basic/ruin_defender/flesh.dm", line: 164); //we need new hosts, dead people suck!
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:166
    public virtual bool detach_self()
    {
        if (current_bodypart == null)
            return false;
        Waiting.NoSleep(current_bodypart.dismember());
        return true; //on_limb_lost should be called after that
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:172
    [SignalHandler]
    public virtual void on_limb_lost(atom_movable source = null, mob_living_carbon old_owner = null, object special = null, object dismembered = null)
    {
        unregister_from_limb(old_owner);
        _addtimer(Dm.@new<datum_callback>(this, nameof(wake_up), source), 2 * SECONDS, Dm.bitor(TIMER_STOPPABLE, TIMER_DELETE_ME), file: "code/modules/mob/living/basic/ruin_defender/flesh.dm", line: 174);
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:176
    public virtual void register_to_limb(obj_item_bodypart part = null)
    {
        current_bodypart = part;
        Waiting.NoSleep((ai_controller as datum_ai_controller).force_ai_off());
        RegisterSignal(current_bodypart, COMSIG_BODYPART_REMOVED, nameof(on_limb_lost));
        if (Dm.truthy(current_bodypart.owner))
        {
            RegisterSignal(current_bodypart.owner, COMSIG_LIVING_DEATH, nameof(owner_died));
            RegisterSignal(current_bodypart.owner, COMSIG_LIVING_ELECTROCUTE_ACT, nameof(owner_shocked)); //detach if we are shocked, not beneficial for the host but hey its a sideeffect
        }
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:184
    public virtual void unregister_from_limb(mob_living_carbon removing_owner = null)
    {
        UnregisterSignal(current_bodypart, COMSIG_BODYPART_REMOVED);
        if (Dm.truthy(removing_owner))
        {
            UnregisterSignal(removing_owner, COMSIG_LIVING_ELECTROCUTE_ACT);
            UnregisterSignal(removing_owner, COMSIG_LIVING_DEATH);
        }
        current_bodypart = null;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/flesh.dm:192
    public virtual void wake_up(atom limb = null)
    {
        if (QDELETED(this))
            return;
        visible_message(span_warning(I18n.T("[] begins flailing around!", this)));
        Shake(6, 6, 0.5f * SECONDS);
        Waiting.NoSleep((ai_controller as datum_ai_controller).clear_forced_off());
        Waiting.NoSleep(forceMove(limb.drop_location() as atom));
        qdel(limb);
    }
}
