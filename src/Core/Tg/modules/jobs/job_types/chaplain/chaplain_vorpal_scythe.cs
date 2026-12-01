// Translated from tgstation (snapshot 1d99bd7f): code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the sinister shard (an arm implant) and the vorpal scythe it conjures, with the death knell. The var blocks are
// generated.

/*Vorpal Scythe, or the implant null rod that isn't as strong as other null rods up until you use it to behead someone with the special death knell attack.
If the scythe isn't empowered when you sheath it, you take a heap of damage and probably a wound!*/

// tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:8
public partial class obj_item_organ_cyberimp_arm_toolkit_shard_scythe : obj_item_organ_cyberimp_arm_toolkit_shard
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:14
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        // DEVIATION(DV840): items_list holds weak references; the trait goes on the scythe they point at, not on the reference
        foreach (datum_weakref scythe_ref in Dm.each_cast<datum_weakref>(items_list))
        {
            if (scythe_ref.resolve() is obj_item scythe)
                ADD_TRAIT(scythe, TRAIT_NULLROD_ITEM, INNATE_TRAIT);
        }
        return dot;
    }

    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:19
    public override async DmTask<object> Retract()
    {
        obj_item_vorpalscythe scythe = active_item as obj_item_vorpalscythe;
        if (scythe == null)
            return FALSE;
        if (scythe.empowerment >= obj_item_vorpalscythe.SCYTHE_SATED)
            return await base.Retract();

        to_chat(owner, span_userdanger(I18n.T("[] tears into you for your unworthy display of arrogance!", scythe)));
        playsound(owner, Dm.resource("sound/effects/magic/demon_attack1.ogg"), 50, TRUE);
        await owner.apply_damage(25, BRUTE, hand, wound_bonus: 10, sharpness: SHARP_EDGED);
        return await base.Retract();
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:31
public partial class obj_item_vorpalscythe : obj_item
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:4-6 (file-local #defines)
    public const float SCYTHE_WEAK = 0;
    public const float SCYTHE_SATED = 1;
    public const float SCYTHE_EMPOWERED = 2;

    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:65
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        Dm.append(ref dot, span_notice(I18n.T("You can perform a death knell using [] on a human with Right-Click. If they were sentient (whether currently or at some point), [] is empowered on a successful death knell.", this, this)));
        Dm.append(ref dot, span_notice(I18n.T("[] seems to have quite a bit of reach. You might be able to hit things from further away.", this)));

        float current_empowerment = empowerment;
        if (current_empowerment == SCYTHE_EMPOWERED)
            Dm.append(ref dot, span_notice(I18n.T("[] is empowered and humming with energy.", this)));
        else if (current_empowerment == SCYTHE_SATED)
            Dm.append(ref dot, span_notice(I18n.T("[] is sated, but still demands more. Perform the death knell!", this)));
        else
            Dm.append(ref dot, span_notice(I18n.T("[] is still. Anticipating the strike. Best not anger it by denying it the opportuntiy to taste blood.", this)));
        return dot;
    }

    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:79
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_nullrod_core), Dm.named("chaplain_spawnable", FALSE), Dm.named("rune_remove_line", "TO DUST WITH YE!! AWAY!!"))); // The implant is the actual item the chappie can select
        Waiting.NoSleep(AddComponent(typeof(datum_component_bane), Dm.named("affected_biotypes", MOB_PLANT), Dm.named("damage_multiplier", 1.5f))); //also good at killing plants
        Waiting.NoSleep(AddComponent(typeof(datum_component_butchering), Dm.named("speed", 3 * SECONDS), Dm.named("effectiveness", 125)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_walking_aid)));
        return dot;
    }

    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:86
    public override async DmTask<object> attack__proc(mob_living target_mob = null, mob_living user = null, DmList modifiers = null, object attack_modifiers = null, params object[] __extra)
    {
        if (HAS_TRAIT(target_mob, TRAIT_LESSER_HUMANOID) && target_mob.mind == null) //Don't empower from hitting monkeys. Hit a corgi or something, I don't know.
            return await base.attack__proc(target_mob, user, modifiers, attack_modifiers, __extra);

        if (!Dm.eq(target_mob.stat, DEAD) && target_mob != user)
            scythe_empowerment(SCYTHE_SATED);

        return await base.attack__proc(target_mob, user, modifiers, attack_modifiers, __extra);
    }

    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:95
    public override async DmTask<object> pre_attack(atom target = null, mob_living user = null, DmList modifiers = null, DmList attack_modifiers = null)
    {
        if (empowerment == SCYTHE_EMPOWERED)
        {
            // MODIFY_ATTACK_FORCE_MULTIPLIER(attack_modifiers, bonus_force_multiplier) (__DEFINES/combat.dm:427)
            if (!islist(attack_modifiers)) { attack_modifiers = Dm.list(); }
            if (!Dm.@in(FORCE_MULTIPLIER, attack_modifiers)) { attack_modifiers[FORCE_MULTIPLIER] = 1; }
            attack_modifiers[FORCE_MULTIPLIER] = Dm.mul(attack_modifiers[FORCE_MULTIPLIER], bonus_force_multiplier);
        }

        return await base.pre_attack(target, user, modifiers, attack_modifiers);
    }

    //Borrows some amputation shear code, but much more specific
    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:102
    public override async DmTask<object> attack_secondary(mob_living victim = null, mob_living user = null, DmList modifiers = null, DmList attack_modifiers = null)
    {
        if (!iscarbon(victim) || Dm.truthy(user.combat_mode))
            return SECONDARY_ATTACK_CALL_NORMAL;

        if (!Dm.eq(user.zone_selected, BODY_ZONE_HEAD))
            return SECONDARY_ATTACK_CALL_NORMAL;

        mob_living_carbon potential_reaping = victim as mob_living_carbon;

        if (HAS_TRAIT(potential_reaping, TRAIT_NODISMEMBER))
        {
            to_chat(user, span_warning(I18n.T("You do not think you can behead this creature...")));
            return SECONDARY_ATTACK_CANCEL_ATTACK_CHAIN;
        }

        object head_name;
        obj_item_bodypart_head reaped_head;

        reaped_head = potential_reaping.get_bodypart(check_zone(user.zone_selected) as string) as obj_item_bodypart_head;
        if (reaped_head == null)
        {
            to_chat(user, span_warning(I18n.T("There is no head to reap.")));
            return SECONDARY_ATTACK_CANCEL_ATTACK_CHAIN;
        }
        head_name = reaped_head.name;

        //We're tracking this separately from empowerment so that we can use it to determine whether or not we haunt the heads we cut off.
        float potential_empowerment = SCYTHE_EMPOWERED;

        if (potential_reaping.mind == null) //We put this here juuuust in case there is something funky with ling checks
        {
            if (HAS_TRAIT(potential_reaping, TRAIT_LESSER_HUMANOID))
            {
                to_chat(user, span_warning(I18n.T("A pointless existence. You'll get no benefit from this death knell beyond the satisfaction of beheading this foul thing.")));
                potential_empowerment = SCYTHE_WEAK;
            }
            else
            {
                to_chat(user, span_warning(I18n.T("This soul is almost nonexistent. But [] can still gain something from this sacrifice. A puppet.", this)));
                potential_empowerment = SCYTHE_SATED;
            }
        }

        float death_knell_speed_mod = 1;

        potential_reaping.visible_message(span_danger(I18n.T("[] begins to raise [] above []'s [].", user, this, potential_reaping, head_name)), span_userdanger(I18n.T("[] begins to raise [], aiming to slice off your []!", user, this, head_name)));
        if (IS_UNCONSCIOUS(potential_reaping) || HAS_TRAIT(potential_reaping, TRAIT_INCAPACITATED)) //if the victim is incapacitated (due to paralysis, a stun, being in staminacrit, etc.), critted, unconscious, or dead, it's much easier to properly behead
            death_knell_speed_mod *= 0.5f;
        if (!Dm.eq(potential_reaping.stat, DEAD) && Dm.truthy(potential_reaping.has_status_effect(typeof(datum_status_effect_jitter)))) //jittering will make it harder to perform the death knell, even if they're still
            death_knell_speed_mod *= 1.5f; //Staminacritting someone who's jittering (from, say, a stun baton) won't give you enough time to slice their head off, but staminacritting someone who isn't jittering will
        if (empowerment == SCYTHE_EMPOWERED) //That said, if heads are already rolling, why stop here?
            death_knell_speed_mod *= 0.5f;
        if (Dm.truthy(Dm.bitand(potential_reaping.mob_biotypes, MOB_PLANT)) || HAS_TRAIT(potential_reaping, TRAIT_LESSER_HUMANOID)) //And if they're a podperson/mushperson or monkey, they can just die.
            death_knell_speed_mod *= 0.5f;

        log_combat(user, potential_reaping, Dm.text("prepared to use [] to decapitate", this));

        if (Dm.truthy(await do_after(user, 15 * SECONDS * death_knell_speed_mod, target: potential_reaping)))
        {
            playsound(get_turf(potential_reaping), Dm.resource("sound/items/weapons/bladeslice.ogg"), 250, TRUE);
            await reaped_head.dismember();
            user.visible_message(span_danger(I18n.T("[] swings [] down, slicing []'s [] clean off! You think [] may have grown stronger!", user, this, potential_reaping, head_name, this)), span_notice(I18n.T("As you perform the death knell on [], [] gains power! For a time...", potential_reaping, this)));
            if (potential_empowerment == SCYTHE_SATED) //We don't want actual player heads to go wandering off, but it'll be funny if a bunch of monkeyhuman heads started floating around
            {
                await reaped_head.AddComponent(typeof(datum_component_haunted_item),
                    Dm.named("haunt_color", "#7be595"),
                    Dm.named("haunt_duration", 1 * MINUTES),
                    Dm.named("aggro_radius", null),
                    Dm.named("spawn_message", span_revenwarning(I18n.T("[] shudders and rises up into the air in a pale green nimbus!", reaped_head))),
                    Dm.named("despawn_message", span_revenwarning(I18n.T("[] falls back to the ground, stationary once more.", reaped_head))),
                    Dm.named("throw_force_bonus", 0),
                    Dm.named("throw_force_max", 0));
            }

            scythe_empowerment(potential_empowerment);
            log_combat(user, potential_reaping, Dm.text("used [] to decapitate", this));

            if (HAS_MIND_TRAIT(user, TRAIT_MORBID)) //You feel good about yourself, pal?
                await user.add_mood_event("morbid_dismemberment", typeof(datum_mood_event_morbid_dismemberment));
        }

        return SECONDARY_ATTACK_CANCEL_ATTACK_CHAIN;
    }

    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:172
    public virtual void scythe_empowerment(float potential_empowerment = SCYTHE_WEAK)
    {
        //Determines if we are entitled to setting/resetting our timer.
        //Only reset SCYTHE_EMPOWERED with an empowerment that would grant that.
        //Only reset SCTHE_SATED if hitting at least simple mobs or nonmonkey carbons.

        if (empowerment > potential_empowerment) //If the new is weaker than the old, don't reset the timer and don't change our power
            return;

        empowerment = potential_empowerment;
        if (potential_empowerment != SCYTHE_WEAK) //And finally, if it wasn't too weak to get an empowerment, we set/reset our timer
            _addtimer(Dm.@new<datum_callback>(this, nameof(scythe_empowerment_end)), 4 * MINUTES / empowerment, Dm.bitor(TIMER_UNIQUE, TIMER_OVERRIDE), file: "code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm", line: 182);
    }

    // tg: code/modules/jobs/job_types/chaplain/chaplain_vorpal_scythe.dm:184
    public virtual void scythe_empowerment_end()
    {
        empowerment = SCYTHE_WEAK;
    }
}
