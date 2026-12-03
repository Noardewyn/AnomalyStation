// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/butchering.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The butchering of corpses (gaps package C4); a person's limbs and the neck slice came with the bodies and species leftovers. The
// mecha's drill and the recycler's are rows.

// tg: code/datums/components/butchering.dm:1
public partial class datum_component_butchering : datum_component
{
    // tg: code/datums/components/butchering.dm:18
    [DmParams("speed", "effectiveness", "bonus_modifier", "butcher_sound", "disabled", "can_be_blunt", "butcher_callback")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        this.speed = Dm.num(Dm.arg(__extra, 0) ?? (8 * SECONDS));
        this.effectiveness = Dm.num(Dm.arg(__extra, 1) ?? 100f);
        this.bonus_modifier = Dm.num(Dm.arg(__extra, 2) ?? 0f);
        this.butcher_sound = Dm.arg(__extra, 3) ?? Dm.resource("sound/effects/butcher.ogg");
        if (Dm.truthy(Dm.arg(__extra, 4)))
            this.butchering_enabled = FALSE;
        this.can_be_blunt = Dm.num(Dm.arg(__extra, 5) ?? FALSE);
        this.butcher_callback = Dm.arg(__extra, 6) as datum_callback;
        return null;
    }

    // tg: code/datums/components/butchering.dm:36
    public override object Destroy(float? force = null)
    {
        butcher_callback = null;
        return base.Destroy(force);
    }

    // tg: code/datums/components/butchering.dm:40
    public override async DmTask RegisterWithParent()
    {
        if (!isitem(parent))
            return;
        obj_item item_parent = parent as obj_item;
        item_parent.item_flags = Dm.num(Dm.bitor(item_parent.item_flags, ITEM_HAS_CONTEXTUAL_SCREENTIPS));
        RegisterSignal(parent, COMSIG_ITEM_ATTACK, nameof(on_item_attack));
        RegisterSignal(parent, COMSIG_ITEM_INTERACTING_WITH_ATOM, nameof(on_item_interaction));
        RegisterSignal(parent, COMSIG_ITEM_REQUESTING_CONTEXT_FOR_TARGET, nameof(add_item_context));
    }

    // tg: code/datums/components/butchering.dm:50
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_ITEM_ATTACK, COMSIG_ITEM_INTERACTING_WITH_ATOM));
    }

    // tg: code/datums/components/butchering.dm:53
    [SignalHandler]
    public virtual object on_item_attack(obj_item source = null, mob_living victim = null, mob_living user = null, DmList modifiers = null)
    {
        if (!Dm.truthy(source.get_sharpness()) && !Dm.truthy(can_be_blunt))
            return null;

        if (!Dm.truthy(user.combat_mode))
            return null;

        if (victim.stat == DEAD && (victim.butcher_results != null || victim.guaranteed_butcher_results != null) && Dm.truthy(butchering_enabled))
        {
            Waiting.Detach(start_butcher(source, victim, user));
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }

        if (!ishuman(victim) || !Dm.truthy(source.force))
            return null;

        if (Dm.truthy(LAZYACCESS(modifiers, RIGHT_CLICK)) && Dm.truthy(butchering_enabled))
        {
            Waiting.Detach(butcher_human(source, victim as mob_living_carbon_human, user));
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }

        if (user.pulling != victim || Dm.num(user.grab_state) < GRAB_AGGRESSIVE || !Dm.eq(user.zone_selected, BODY_ZONE_HEAD))
            return null;

        if (HAS_TRAIT(user, TRAIT_PACIFISM))
        {
            to_chat(user, span_warning("You don't want to harm other living beings!"));
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }

        if (Dm.truthy(victim.has_status_effect(typeof(datum_status_effect_neck_slice))))
            return null;

        Waiting.Detach(start_neck_slice(source, victim as mob_living_carbon_human, user));
        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    // tg: code/datums/components/butchering.dm:88
    [SignalHandler]
    public virtual object on_item_interaction(obj_item source = null, mob_living user = null, atom target = null)
    {
        if (!Dm.truthy(source.get_sharpness()) && !Dm.truthy(can_be_blunt))
            return null;

        if (!Dm.truthy(user.combat_mode) || !Dm.truthy(butchering_enabled))
            return null;

        if (target is obj_item_bodypart limb)
        {
            Waiting.Detach(butcher_limb(source, limb, user));
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }
        return null;
    }

    // tg: code/datums/components/butchering.dm:99
    [SignalHandler]
    public virtual object add_item_context(obj_item source = null, DmList context = null, atom target = null, mob_living user = null)
    {
        if (!Dm.truthy(source.get_sharpness()) && !Dm.truthy(can_be_blunt))
            return NONE;

        if (!Dm.truthy(butchering_enabled))
            return NONE;

        if (isbodypart(target))
        {
            context[SCREENTIP_CONTEXT_LMB] = "(Combat Mode) Butcher limb";
            return CONTEXTUAL_SCREENTIP_SET;
        }

        if (!isliving(target))
            return NONE;

        mob_living victim = (mob_living)target;
        if (!Dm.eq(victim.stat, DEAD) && (Dm.truthy(victim.butcher_results) || Dm.truthy(victim.guaranteed_butcher_results)))
        {
            context[SCREENTIP_CONTEXT_LMB] = "(Combat Mode) Butcher";
            return CONTEXTUAL_SCREENTIP_SET;
        }

        if (ishuman(victim))
        {
            context[SCREENTIP_CONTEXT_RMB] = "(Combat Mode) Butcher";
            return CONTEXTUAL_SCREENTIP_SET;
        }

        return NONE;
    }

    // tg: code/datums/components/butchering.dm:126
    public virtual async DmTask butcher_limb(obj_item source = null, obj_item_bodypart target = null, mob_living user = null)
    {
        target.add_fingerprint(user);
        if (Dm.truthy(LIMB_HAS_SKIN(target)) && !Dm.truthy(HAS_ANY_SURGERY_STATE(target.surgery_state, Dm.bitor(SURGERY_SKIN_CUT, SURGERY_SKIN_OPEN))))
        {
            to_chat(user, span_warning(I18n.T("[]'s skin is still intact!", target)));
            return;
        }

        if (Dm.truthy(LIMB_HAS_BONES(target)) && !Dm.truthy(HAS_ANY_SURGERY_STATE(target.surgery_state, Dm.bitor(SURGERY_BONE_DRILLED, SURGERY_BONE_SAWED))))
        {
            // We need to gut the limb before turning it into meat, otherwise just cut around the bone I guess
            if (Dm.truthy(length(target.contents)))
            {
                to_chat(user, span_warning(I18n.T("[]'s bones are still intact!", target)));
                return;
            }
        }

        float speed_modifier = 1;
        if (target.owner == null)
            speed_modifier = 0.5f;
        else if (!IS_UNCONSCIOUS(target)) // tg checks the limb, which never carries the trait, so an attached limb is always the slow case
            speed_modifier = 1.5f; // yeowch

        object limb_descriptor = target.owner != null ? I18n.T("[]'s []", target.owner, target.plaintext_zone) : target;
        // Okay *hopefully* they're already dead at this point
        if (Dm.eq(target.body_zone, BODY_ZONE_CHEST) && target.owner != null)
        {
            // Butchering the chest gibs the victim
            limb_descriptor = target.owner;
        }

        if (target.owner != null)
            log_combat(user, target.owner, "attempted to butcher", source);

        if (Dm.truthy(length(target.contents)))
        {
            user.visible_message(span_warning(I18n.T("[] begins to gut []!", user, limb_descriptor)), span_notice(I18n.T("You begin to gut []...", limb_descriptor)), ignored_mobs: target.owner);
            if (target.owner != null)
                to_chat(target.owner, span_warning(I18n.T("[] begins to gut your []!", user, target.plaintext_zone)));

            playsound(target.loc, butcher_sound, 50, TRUE, -1);
            if (!Dm.truthy(await do_after(user, speed * speed_modifier, (atom)target.owner ?? target)))
                return;
            await target.drop_organs(user, TRUE);
            return;
        }

        DmList target_butcher_drops = target.get_butcher_drops() as DmList;
        if (!Dm.truthy(LAZYLEN(target_butcher_drops)))
        {
            to_chat(user, span_warning(I18n.T("There is nothing left inside []!", limb_descriptor)));
            return;
        }

        if (Dm.eq(target.body_zone, BODY_ZONE_CHEST) && target.owner != null)
        {
            // Cannot butcher the chest until we hack off all the other limbs
            foreach (obj_item_bodypart limb in Dm.each_cast<obj_item_bodypart>(target.owner.get_bodyparts()))
            {
                if (limb == target)
                    continue;
                if (Dm.truthy(LAZYLEN(limb.get_butcher_drops() as DmList)) && limb.butcher_replacement != null)
                {
                    to_chat(user, span_warning(I18n.T("You need to butcher all other limbs first!")));
                    return;
                }
            }
        }

        user.visible_message(span_warning(I18n.T("[] begins to cut [] apart!", user, limb_descriptor)), span_notice(I18n.T("You begin to cut [] apart...", limb_descriptor)), ignored_mobs: target.owner);
        if (target.owner != null)
            to_chat(target.owner, span_warning(I18n.T("[] begins to cut your [] apart!", user, target.plaintext_zone)));

        playsound(target.loc, butcher_sound, 50, TRUE, -1);
        if (!Dm.truthy(await do_after(user, speed * speed_modifier, (atom)target.owner ?? target)))
            return;

        DmList results = Dm.list();
        atom drop_loc = (target.owner?.drop_location() ?? target.drop_location()) as atom;
        float bonus_chance = Dm.max(0, (effectiveness - 100) + Dm.num(bonus_modifier)); //so 125 total effectiveness = 25% extra chance

        // tg also gathers the names of the failed and bonus drops here (failures, bonuses), which it never reads.
        foreach (Type drop_type in Dm.each_cast<Type>(target_butcher_drops))
        {
            float amount = Dm.num(target_butcher_drops[drop_type] is var or__1 && Dm.truthy(or__1) ? or__1 : 1);
            bool is_stack = ispath(drop_type, typeof(obj_item_stack));

            for (float i = 1, i__end = amount; i <= i__end; i++)
            {
                if (!prob(effectiveness))
                {
                    amount -= 1;
                    continue;
                }

                if (prob(bonus_chance))
                {
                    if (!is_stack)
                    {
                        if (ispath(drop_type, typeof(obj_item_food_meat)))
                            Dm.append(ref results, Dm.@new(drop_type, drop_loc, target.blood_dna_info?.Copy()));
                        else
                        {
                            obj_item bonus_result = Dm.@new(drop_type, drop_loc) as obj_item;
                            if (Dm.truthy(target.blood_dna_info))
                                await bonus_result.add_blood_DNA(target.blood_dna_info.Copy());
                            Dm.append(ref results, bonus_result);
                        }
                    }
                    amount += 1;
                }

                if (is_stack)
                    continue;

                if (ispath(drop_type, typeof(obj_item_food_meat)))
                {
                    Dm.append(ref results, Dm.@new(drop_type, drop_loc, target.blood_dna_info?.Copy()));
                    continue;
                }

                obj_item butcher_result = Dm.@new(drop_type, drop_loc) as obj_item;
                if (target.blood_dna_info != null) // tg copies it unchecked
                    await butcher_result.add_blood_DNA(target.blood_dna_info.Copy());
                Dm.append(ref results, butcher_result);
            }

            if (is_stack && amount != 0)
            {
                obj_item_stack stack_result;
                if (ispath(drop_type, typeof(obj_item_stack_sheet_animalhide_carbon)))
                    stack_result = Dm.@new(drop_type, drop_loc, amount, /*merge = */TRUE, /*mat_override = */null, /*mat_amount = */1, Dm.truthy(target.skin_tone) ? target.skin_tone : target.species_color) as obj_item_stack;
                else
                    stack_result = Dm.@new(drop_type, drop_loc, amount) as obj_item_stack;
                if (Dm.truthy(target.blood_dna_info))
                    await stack_result.add_blood_DNA(target.blood_dna_info.Copy());
                Dm.append(ref results, stack_result);
            }
        }

        if (target.reagents != null)
        {
            float meat_produced = 0;
            foreach (obj_item_food target_meat in Dm.each<obj_item_food>(results))
                meat_produced += 1;

            foreach (obj_item_food target_meat in Dm.each<obj_item_food>(results))
                await ((datum_reagents)target.reagents).trans_to(target_meat, Dm.num(((datum_reagents)target.reagents).total_volume) / meat_produced, remove_blacklisted: TRUE);
        }

        if (target.owner != null)
        {
            float reagents_in_produced = 0;
            foreach (obj_item result in Dm.each_cast<obj_item>(results))
            {
                if (result.reagents != null)
                    reagents_in_produced += 1;
            }

            DmList diseases = await target.owner.get_static_viruses() as DmList;

            foreach (obj_item result in Dm.each_cast<obj_item>(results))
            {
                if (reagents_in_produced != 0)
                {
                    if (target.owner.reagents != null)
                        await ((datum_reagents)target.owner.reagents).trans_to(result, Dm.num(((datum_reagents)target.owner.reagents).total_volume) / reagents_in_produced / Dm.num(length(target.owner.get_bodyparts())), remove_blacklisted: TRUE);
                    if (result.reagents != null)
                        await ((datum_reagents)result.reagents).add_reagent(typeof(datum_reagent_consumable_nutriment_fat), Dm.div(Dm.div(target.owner.nutrition, Dm.initial(typeof(datum_reagent_consumable_nutriment_fat), (datum_reagent_consumable r) => r.nutriment_factor)), reagents_in_produced));
                }

                if (Dm.truthy(LAZYLEN(diseases)))
                {
                    DmList diseases_to_add = Dm.list();
                    foreach (datum_disease disease in Dm.each_cast<datum_disease>(diseases))
                    {
                        // Admin or special viruses that should not be reproduced
                        if (Dm.truthy(Dm.bitand(disease.spread_flags, Dm.bitor(DISEASE_SPREAD_SPECIAL, DISEASE_SPREAD_NON_CONTAGIOUS))))
                            continue;

                        Dm.append(diseases_to_add, disease);
                    }

                    if (Dm.truthy(LAZYLEN(diseases_to_add)))
                        await result.AddComponent(typeof(datum_component_infective), diseases_to_add);
                }
            }

            foreach (obj_item_food_meat meat in Dm.each<obj_item_food_meat>(results))
            {
                meat.name = I18n.T("[]'s []", target.owner.real_name, meat.name);
                await meat.set_custom_materials(Dm.list(Dm.kv(await SSmaterials.get_material(typeof(datum_material_meat_mob_meat), target.owner), 4 * SHEET_MATERIAL_AMOUNT)));
                meat.subjectname = Dm.str(target.owner.real_name);
                meat.subjectjob = target.owner.job;
            }
        }

        user.visible_message(span_warning(I18n.T("[] butchers []!", user, limb_descriptor)), span_notice(I18n.T("You butcher [].", limb_descriptor)), ignored_mobs: target.owner);
        if (target.owner == null)
        {
            await target.drop_organs(violent_removal: TRUE); // Should not happen, but just in case
            await create_replacement_limb(target, drop_loc);
            qdel(target);
            return;
        }

        object wound_type = null;
        if (Dm.eq(source.damtype, BURN))
            wound_type = WOUND_BURN;
        else
        {
            object sharpness = source.get_sharpness();
            if (Dm.eq(sharpness, SHARP_EDGED))
                wound_type = WOUND_SLASH;
            else if (Dm.eq(sharpness, SHARP_POINTY))
                wound_type = WOUND_PIERCE;
            else
                wound_type = WOUND_BLUNT;
        }

        to_chat(target.owner, span_userdanger(I18n.T("[] hacks the meat off your []!", user, target.plaintext_zone)));
        mob_living_carbon victim = target.owner;

        // tg passes wound_type in dismember()'s silent slot (dam_type, silent, wounding_type): the limb comes off silently,
        // with no wounding type.
        float? dismember_silent = Dm.truthy(wound_type) ? TRUE : FALSE;
        if (target.butcher_replacement == null)
        {
            await target.dismember(Dm.str(source.damtype), dismember_silent);
            await target.drop_organs(violent_removal: TRUE); // Should not happen, but just in case
            qdel(target);
            return;
        }

        obj_item_bodypart replacement = await create_replacement_limb(target, drop_loc) as obj_item_bodypart;
        await target.dismember(Dm.str(source.damtype), dismember_silent);
        await target.drop_organs(violent_removal: TRUE);
        await replacement.replace_limb(victim);
        await replacement.update_limb(is_creating: TRUE);
        qdel(target);
    }

    /// Creates a replacement (usually skeleton) limb for the butchered one
    // tg: code/datums/components/butchering.dm:312
    public virtual async DmTask<object> create_replacement_limb(obj_item_bodypart target = null, object drop_loc = null)
    {
        Type drop_type = target.butcher_replacement;
        obj_item_bodypart replacement = Dm.@new(drop_type, drop_loc) as obj_item_bodypart;
        replacement.bodyshape = target.bodyshape;
        replacement.set_initial_damage(target.brute_dam, target.burn_dam);
        if (Dm.truthy(IS_ORGANIC_LIMB(replacement)) && target.owner != null)
            replacement.blood_dna_info = target.owner.get_blood_dna_list() as DmList;

        foreach (datum_wound wound in Dm.each_cast<datum_wound>(target.wounds))
        {
            await wound.remove_wound();
            await wound.apply_wound(replacement, silent: TRUE);
        }

        target.SEND_SIGNAL(COMSIG_BODYPART_BUTCHERED, Dm.list(target, replacement));
        return replacement;
    }

    // tg: code/datums/components/butchering.dm:274
    public virtual async DmTask start_butcher(obj_item source = null, mob_living target = null, mob_living user = null)
    {
        to_chat(user, span_notice(Dm.text("You begin to butcher []...", target)));
        playsound(target.loc, butcher_sound, 50, TRUE, -1);
        if (Dm.truthy(await do_after(user, Dm.num(speed), target)) && Dm.truthy(await target.Adjacent(source)))
            await on_butchering(user, target);
    }

    // tg: code/datums/components/butchering.dm:280
    public virtual async DmTask butcher_human(obj_item source = null, mob_living_carbon_human victim = null, mob_living user = null)
    {
        if (Dm.truthy(DOING_INTERACTION_WITH_TARGET(user, victim)))
        {
            to_chat(user, span_warning(Dm.text("You're already interacting with []!", victim)));
            return;
        }

        DmList butcher_spots = TgState.Current.datum_component_butchering__butcher_spots ??= (DmList)typecacheof(Dm.list(typeof(obj_structure_table), typeof(obj_structure_bed), typeof(obj_machinery_stasis), typeof(obj_structure_kitchenspike)));

        bool found_spot = false;
        foreach (obj thing in Dm.each<obj>(victim.loc))
        {
            if (Dm.truthy(is_type_in_typecache(thing, butcher_spots)))
            {
                found_spot = true;
                break;
            }
        }

        if (!found_spot)
        {
            to_chat(user, span_warning(Dm.text("You need a better spot to butcher []!", victim)));
            return;
        }

        obj_item_bodypart limb = victim.get_bodypart(deprecise_zone(user.zone_selected) as string) as obj_item_bodypart;
        if (limb == null)
        {
            to_chat(user, span_warning(Dm.text("[] doesn't have a []!", victim, parse_zone(deprecise_zone(user.zone_selected) as string))));
            return;
        }

        await butcher_limb(source, limb, user);
    }

    // tg: code/datums/components/butchering.dm:362
    public virtual async DmTask start_neck_slice(obj_item source = null, mob_living_carbon_human victim = null, mob_living user = null)
    {
        if (Dm.truthy(DOING_INTERACTION_WITH_TARGET(user, victim)))
        {
            to_chat(user, span_warning(I18n.T("You're already interacting with []!", victim)));
            return;
        }

        user.visible_message(span_danger(I18n.T("[] is slitting []'s throat!", user, victim)),
            span_danger(I18n.T("You start slicing []'s throat!", victim)),
            span_hear(I18n.T("You hear a cutting noise!")), ignored_mobs: victim);
        victim.show_message(span_userdanger(I18n.T("Your throat is being slit by []!", user)), MSG_VISUAL,
            span_userdanger(I18n.T("Something is cutting into your neck!")), NONE);
        log_combat(user, victim, "attempted throat slitting", source);

        playsound(victim.loc, butcher_sound, 50, TRUE, -1);
        // As in tg, an interrupted slice still goes on when the victim is out of the blade's reach.
        if (!Dm.truthy(await do_after(user, Dm.clamp(500 / Dm.num(source.force), 30, 100), victim)) && Dm.truthy(await victim.Adjacent(source)))
            return;

        if (Dm.truthy(victim.has_status_effect(typeof(datum_status_effect_neck_slice))))
        {
            user.show_message(span_warning(I18n.T("[]'s neck has already been already cut, you can't make the bleeding any worse!", victim)), MSG_VISUAL,
                span_warning(I18n.T("Their neck has already been already cut, you can't make the bleeding any worse!")));
            return;
        }

        victim.visible_message(span_danger(I18n.T("[] slits []'s throat!", user, victim)),
            span_userdanger(I18n.T("[] slits your throat...", user)));
        log_combat(user, victim, "wounded via throat slitting", source);
        await victim.apply_damage(source.force, BRUTE, BODY_ZONE_HEAD, wound_bonus: CANT_WOUND); // easy tiger, we'll get to that in a sec
        obj_item_bodypart slit_throat = victim.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart;
        if (Dm.truthy(await victim.cause_wound_of_type_and_severity(WOUND_SLASH, slit_throat, WOUND_SEVERITY_CRITICAL)))
            await victim.apply_status_effect(typeof(datum_status_effect_neck_slice));
    }

    /**
     * Handles a user butchering a target
     *
     * Arguments:
     * - [butcher][/mob/living]: The mob doing the butchering
     * - [target][/mob/living]: The mob being butchered
     */
    // tg: code/datums/components/butchering.dm:343
    public virtual async DmTask on_butchering(atom butcher = null, mob_living target = null)
    {
        DmList results = Dm.list();
        atom location = target.drop_location() as atom;
        float final_effectiveness = Dm.num(effectiveness) - Dm.num(target.butcher_difficulty);
        float bonus_chance = Dm.max(0, (final_effectiveness - 100) + Dm.num(bonus_modifier)); //so 125 total effectiveness = 25% extra chance
        if (Dm.truthy(Dm.bitand(target.flags_1, HOLOGRAM_1)))
        {
            butcher.visible_message(span_notice(Dm.text("[] tries to butcher [], but it vanishes.", butcher, target)),
                span_notice(Dm.text("You try to butcher [], but it vanishes.", target)));
            qdel(target);
            return;
        }

        DmList failures = Dm.list();
        DmList bonuses = Dm.list();

        foreach (object remains in Dm.each(target.butcher_results))
        {
            Type remains_type = remains as Type;
            float amount = Dm.truthy(target.butcher_results[remains]) ? Dm.num(target.butcher_results[remains]) : 1;
            bool is_stack = ispath(remains_type, typeof(obj_item_stack));
            float rounds = amount;
            for (int i = 1; i <= rounds; i++)
            {
                if (!prob(final_effectiveness))
                {
                    Dm.combine(ref failures, initial(remains_type, "name"));
                    amount -= 1;
                    continue;
                }
                if (prob(bonus_chance))
                {
                    if (!is_stack)
                        Dm.append(ref results, Dm.@new(remains_type, location));
                    amount += 1;
                    Dm.combine(ref bonuses, initial(remains_type, "name"));
                }
                if (!is_stack)
                    Dm.append(ref results, Dm.@new(remains_type, location));
            }
            if (is_stack && amount > 0)
                Dm.append(ref results, Dm.@new(remains_type, location, amount));
        }
        target.butcher_results?.Cut();

        if (butcher != null)
        {
            if (Dm.length(failures) > 0)
                to_chat(butcher, span_warning(Dm.text("You fail to harvest some of the [] from [].", english_list(failures), target)));
            if (Dm.length(bonuses) > 0)
                to_chat(butcher, span_info(Dm.text("You harvest some extra [] from []!", english_list(bonuses), target)));
        }

        foreach (object guaranteed_remains in Dm.each(target.guaranteed_butcher_results))
        {
            Type remains_type = guaranteed_remains as Type;
            float amount = Dm.num(target.guaranteed_butcher_results[guaranteed_remains]);
            if (ispath(remains_type, typeof(obj_item_stack)))
            {
                Dm.append(ref results, Dm.@new(remains_type, location, amount));
                continue;
            }
            for (int i = 1; i <= amount; i++)
                Dm.append(ref results, Dm.@new(remains_type, location));
        }
        target.guaranteed_butcher_results?.Cut();

        // Transfer delicious reagents to meat
        if (target.reagents is datum_reagents target_reagents)
        {
            float meat_produced = 0;
            foreach (obj_item_food target_meat in Dm.each<obj_item_food>(results))
                meat_produced += 1;
            foreach (obj_item_food target_meat in Dm.each<obj_item_food>(results))
                await target_reagents.trans_to(target_meat, Dm.num(target_reagents.total_volume) / meat_produced, remove_blacklisted: TRUE);
        }

        // Don't forget yummy diseases either! (gaps VI1)
        if (iscarbon(target))
        {
            mob_living_carbon host_target = (mob_living_carbon)target;
            DmList diseases = await host_target.get_static_viruses() as DmList;
            if (Dm.truthy(LAZYLEN(diseases)))
            {
                DmList diseases_to_add = Dm.list();
                foreach (datum_disease disease in Dm.each_cast<datum_disease>(diseases))
                {
                    // admin or special viruses that should not be reproduced
                    if (!Dm.truthy(Dm.bitand(disease.spread_flags, DISEASE_SPREAD_SPECIAL | DISEASE_SPREAD_NON_CONTAGIOUS)))
                        Dm.append(diseases_to_add, disease);
                }

                if (Dm.truthy(LAZYLEN(diseases_to_add)))
                {
                    foreach (obj diseased_remains in Dm.each<obj>(results))
                        await diseased_remains.AddComponent(typeof(datum_component_infective), diseases_to_add);
                }
            }
        }

        if (butcher != null)
            butcher.visible_message(span_notice(Dm.text("[] butchers [].", butcher, target)),
                span_notice(Dm.text("You butcher [].", target)));
        if (butcher_callback != null)
            await butcher_callback.Invoke(butcher, target);
        await target.harvest(butcher as mob_living);
        await target.gib(Dm.bitor(DROP_BRAIN, DROP_ORGANS));
    }
}

public sealed partial class TgState
{
    internal DmList datum_component_butchering__butcher_spots;
}

// tg: code/datums/components/butchering.dm:556
public partial class datum_component_butchering_wearable : datum_component_butchering
{
    // tg: code/datums/components/butchering.dm:558
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_ITEM_EQUIPPED, nameof(worn_enable_butchering));
        RegisterSignal(parent, COMSIG_ITEM_DROPPED, nameof(worn_disable_butchering));
    }

    // tg: code/datums/components/butchering.dm:563
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        UnregisterSignal(parent, Dm.list(
            COMSIG_ITEM_EQUIPPED,
            COMSIG_ITEM_DROPPED));
    }

    /// Same as enable_butchering but for worn items
    // tg: code/datums/components/butchering.dm:571
    [SignalHandler]
    public virtual void worn_enable_butchering(obj_item source = null, mob user = null, object slot = null)
    {
        //check if the item is being not worn
        if (!Dm.truthy(Dm.bitand(slot, source.slot_flags)))
            return;
        butchering_enabled = TRUE;
        RegisterSignal(user, COMSIG_LIVING_UNARMED_ATTACK, nameof(butcher_target));
    }

    /// Same as disable_butchering but for worn items
    // tg: code/datums/components/butchering.dm:580
    [SignalHandler]
    public virtual void worn_disable_butchering(obj_item source = null, mob user = null)
    {
        butchering_enabled = FALSE;
        UnregisterSignal(user, COMSIG_LIVING_UNARMED_ATTACK);
    }

    // tg: code/datums/components/butchering.dm:585
    [SignalHandler]
    public virtual object butcher_target(mob user = null, atom target = null, object proximity = null)
    {
        if (!isliving(target))
            return NONE;
        return on_item_attack(parent as obj_item, target as mob_living, user as mob_living);
    }
}

