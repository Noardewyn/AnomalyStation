// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/living.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/mob/living/living.dm:1489
public partial class mob_living
{
    // DEVIATION(DV1074): a random form whose type is inert (its procs are not translated yet) is left out of the pick.
    public virtual async DmTask<object> wabbajack(object what_to_randomize = null, float? change_flags = null)
    {
        var kind = what_to_randomize;
        change_flags ??= WABBAJACK;
        if (Dm.eq(stat, DEAD) || HAS_TRAIT(this, TRAIT_GODMODE) || HAS_TRAIT(this, TRAIT_NO_TRANSFORM))
            return null;
        if (Dm.truthy(Dm.bitand(SEND_SIGNAL(COMSIG_LIVING_PRE_WABBAJACKED, Dm.list(this, kind)), STOP_WABBAJACK)))
            return null;
        add_traits(Dm.list(TRAIT_IMMOBILIZED, TRAIT_HANDS_BLOCKED, TRAIT_NO_TRANSFORM), MAGIC_TRAIT);
        icon = null;
        cut_overlays();
        SetInvisibility(INVISIBILITY_ABSTRACT);
        var items = Dm.list();
        if (this is mob_living_silicon_robot robot)
        {
            robot.connected_ai?.disconnect_shell();
            QDEL_NULL(ref robot.mmi);
            robot.notify_ai(AI_NOTIFICATION_NEW_BORG);
        }
        else
            foreach (var item in Dm.each<obj_item>(contents.Copy()))
            {
                if (Dm.truthy(await dropItemToGround(item)))
                    items.Add(item);
                else if (!Dm.truthy(Dm.bitand(item.item_flags, ABSTRACT)))
                    qdel(item);
            }
        if (!Dm.truthy(kind))
            kind = pick(WABBAJACK_MONKEY, WABBAJACK_CLOWN, WABBAJACK_ROBOT, WABBAJACK_SLIME, WABBAJACK_XENO, WABBAJACK_HUMAN, WABBAJACK_ANIMAL);
        mob_living body;
        switch (kind)
        {
            case WABBAJACK_MONKEY:
                body = Dm.@new<mob_living_carbon_human_species_monkey>(loc);
                break;
            case WABBAJACK_CLOWN:
                body = (mob_living)Dm.@new(wabbajack_pick(typesof(typeof(mob_living_basic_clown))), loc);
                break;
            case WABBAJACK_ROBOT:
                body = (mob_living)Dm.@new(wabbajack_pick_weight(Dm.list(
                    Dm.kv(typeof(mob_living_silicon_robot), 200),
                    Dm.kv(typeof(mob_living_basic_drone_polymorphed), 200),
                    Dm.kv(typeof(mob_living_silicon_robot_model_syndicate), 100),
                    Dm.kv(typeof(mob_living_silicon_robot_model_syndicate_medical), 100),
                    Dm.kv(typeof(mob_living_silicon_robot_model_syndicate_saboteur), 100),
                    Dm.kv(typeof(mob_living_basic_hivebot_strong), 50),
                    Dm.kv(typeof(mob_living_basic_hivebot_mechanic), 50),
                    Dm.kv(typeof(mob_living_basic_bot_dedbot), 25),
                    Dm.kv(typeof(mob_living_basic_bot_cleanbot), 25),
                    Dm.kv(typeof(mob_living_basic_bot_firebot), 25),
                    Dm.kv(typeof(mob_living_basic_bot_secbot_honkbot), 25),
                    Dm.kv(typeof(mob_living_basic_bot_hygienebot), 25),
                    Dm.kv(typeof(mob_living_basic_bot_vibebot), 25),
                    Dm.kv(typeof(mob_living_basic_bot_medbot), 13),
                    Dm.kv(typeof(mob_living_basic_bot_medbot_mysterious), 12),
                    Dm.kv(typeof(mob_living_basic_netguardian), 1))), loc);
                if (body is mob_living_silicon_robot borg)
                {
                    borg.gender = gender;
                    borg.SetInvisibility(INVISIBILITY_NONE);
                    borg.job = JOB_CYBORG;
                    borg.lawupdate = FALSE;
                    await borg.set_connected_ai(null);
                    await borg.mmi.transfer_identity(this);
                    borg.laws.clear_inherent_laws();
                    borg.laws.clear_zeroth_law();
                }
                break;
            case WABBAJACK_SLIME:
                body = Dm.@new<mob_living_basic_slime_random>(loc);
                break;
            case WABBAJACK_XENO:
                body = (mob_living)Dm.@new(wabbajack_pick(Dm.list(typeof(mob_living_carbon_alien_adult_hunter),
                    Dm.truthy(ckey) ? typeof(mob_living_carbon_alien_adult_sentinel) : typeof(mob_living_basic_alien_sentinel),
                    typeof(mob_living_basic_alien_maid))), loc);
                break;
            case WABBAJACK_ANIMAL:
                body = (mob_living)Dm.@new(wabbajack_pick(Dm.list(
                    typeof(mob_living_basic_ant),
                    typeof(mob_living_basic_axolotl),
                    typeof(mob_living_basic_bat),
                    typeof(mob_living_basic_bear),
                    typeof(mob_living_basic_bear_butter),
                    typeof(mob_living_basic_bear_snow),
                    typeof(mob_living_basic_bear_russian),
                    typeof(mob_living_basic_blob_minion_blobbernaut),
                    typeof(mob_living_basic_blob_minion_spore),
                    typeof(mob_living_basic_blood_worm_hatchling_polymorph),
                    typeof(mob_living_basic_butterfly),
                    typeof(mob_living_basic_carp),
                    typeof(mob_living_basic_carp_mega),
                    typeof(mob_living_basic_carp_magic),
                    typeof(mob_living_basic_carp_magic_chaos),
                    typeof(mob_living_basic_chick),
                    typeof(mob_living_basic_chick_permanent),
                    typeof(mob_living_basic_chicken),
                    typeof(mob_living_basic_cow),
                    typeof(mob_living_basic_cow_moonicorn),
                    typeof(mob_living_basic_crab),
                    typeof(mob_living_basic_crab_evil),
                    typeof(mob_living_basic_crab_kreb),
                    typeof(mob_living_basic_crab_evil_kreb),
                    typeof(mob_living_basic_flesh_spider),
                    typeof(mob_living_basic_frog),
                    typeof(mob_living_basic_deer),
                    typeof(mob_living_basic_eyeball),
                    typeof(mob_living_basic_goat),
                    typeof(mob_living_basic_gorilla),
                    typeof(mob_living_basic_gorilla_lesser),
                    typeof(mob_living_basic_headslug),
                    typeof(mob_living_basic_killer_tomato),
                    typeof(mob_living_basic_lizard),
                    typeof(mob_living_basic_lizard_space),
                    typeof(mob_living_basic_lightgeist),
                    typeof(mob_living_basic_migo),
                    typeof(mob_living_basic_migo_hatsune),
                    typeof(mob_living_basic_mining_basilisk),
                    typeof(mob_living_basic_mining_brimdemon),
                    typeof(mob_living_basic_mining_goldgrub),
                    typeof(mob_living_basic_mining_goldgrub_baby),
                    typeof(mob_living_basic_mining_goliath),
                    typeof(mob_living_basic_mining_goliath_ancient_immortal),
                    typeof(mob_living_basic_mining_gutlunch_warrior),
                    typeof(mob_living_basic_mining_mook),
                    typeof(mob_living_basic_mining_mook_worker),
                    typeof(mob_living_basic_mining_mook_worker_bard),
                    typeof(mob_living_basic_mining_mook_worker_tribal_chief),
                    typeof(mob_living_basic_mining_legion_lesser),
                    typeof(mob_living_basic_mining_legion_lesser_snow),
                    typeof(mob_living_basic_mining_lobstrosity),
                    typeof(mob_living_basic_mining_lobstrosity_lava),
                    typeof(mob_living_basic_mining_ice_demon),
                    typeof(mob_living_basic_mining_ice_whelp),
                    typeof(mob_living_basic_mining_watcher),
                    typeof(mob_living_basic_mining_watcher_icewing),
                    typeof(mob_living_basic_mining_watcher_magmawing),
                    typeof(mob_living_basic_mining_wolf),
                    typeof(mob_living_basic_morph),
                    typeof(mob_living_basic_mothroach),
                    typeof(mob_living_basic_mothroach_bar),
                    typeof(mob_living_basic_mouse),
                    typeof(mob_living_basic_mushroom),
                    typeof(mob_living_basic_parrot),
                    typeof(mob_living_basic_pet_cat),
                    typeof(mob_living_basic_pet_cat_cak),
                    typeof(mob_living_basic_pet_dog_breaddog),
                    typeof(mob_living_basic_pet_dog_bullterrier),
                    typeof(mob_living_basic_pet_dog_corgi),
                    typeof(mob_living_basic_pet_dog_corgi_exoticcorgi),
                    typeof(mob_living_basic_pet_dog_corgi_narsie),
                    typeof(mob_living_basic_pet_dog_pug),
                    typeof(mob_living_basic_pet_gondola),
                    typeof(mob_living_basic_pet_fox),
                    typeof(mob_living_basic_pet_penguin_baby),
                    typeof(mob_living_basic_pet_penguin_baby_permanent),
                    typeof(mob_living_basic_pet_penguin_emperor),
                    typeof(mob_living_basic_pet_penguin_emperor_shamebrero),
                    typeof(mob_living_basic_pony),
                    typeof(mob_living_basic_pony_syndicate),
                    typeof(mob_living_basic_rabbit),
                    typeof(mob_living_basic_rabbit_easter),
                    typeof(mob_living_basic_rabbit_easter_space),
                    typeof(mob_living_basic_regal_rat),
                    typeof(mob_living_basic_seedling),
                    typeof(mob_living_basic_seedling_meanie),
                    typeof(mob_living_basic_sheep),
                    typeof(mob_living_basic_snake),
                    typeof(mob_living_basic_snake_banded),
                    typeof(mob_living_basic_snake_banded_harmless),
                    typeof(mob_living_basic_spider_giant_tangle),
                    typeof(mob_living_basic_spider_giant_breacher),
                    typeof(mob_living_basic_spider_giant_tank),
                    typeof(mob_living_basic_spider_giant_ambush),
                    typeof(mob_living_basic_spider_maintenance),
                    typeof(mob_living_basic_statue),
                    typeof(mob_living_basic_statue_frosty),
                    typeof(mob_living_basic_statue_mannequin_suspicious),
                    typeof(mob_living_basic_stickman),
                    typeof(mob_living_basic_stickman_dog),
                    typeof(mob_living_basic_stickman_ranged),
                    typeof(mob_living_basic_living_limb_flesh),
                    typeof(mob_living_simple_animal_hostile_megafauna_dragon_lesser))), loc);
                break;
            case WABBAJACK_HUMAN:
                var human = Dm.@new<mob_living_carbon_human>(loc);
                if (prob(50))
                {
                    var races = Dm.list();
                    foreach (var type in Dm.each<Type>(subtypesof(typeof(datum_species))))
                        if (Dm.truthy(Dm.bitand(Dm.initial(type, (datum_species race) => race.changesource_flags), change_flags)))
                            races.Add(type);
                    if (races.len > 0)
                        human.set_species(pick(races));
                }
                await human.randomize_human_appearance(~RANDOMIZE_SPECIES);
                await human.update_body(TRUE);
                human.dna.update_dna_identity();
                body = human;
                break;
            default:
                stack_trace(Dm.text("wabbajack() was called without an invalid randomization choice. ([])", kind), "code/modules/mob/living/living.dm", 1722);
                return null;
        }
        to_chat(this, span_hypnophrase(span_big(I18n.T("Your form morphs into that of a []!", kind))));
        var policy = get_policy(POLICY_POLYMORPH);
        if (Dm.truthy(policy))
            to_chat(this, policy);
        foreach (var item in Dm.each<obj_item>(items))
            await body.equip_to_appropriate_slot(item);
        body.set_combat_mode(TRUE);
        await on_wabbajacked(body);
        if (Dm.truthy(Dm.bitand(change_flags, WABBAJACK | MIRROR_MAGIC | MIRROR_PRIDE | RACE_SWAP)) &&
            !Dm.eq(SSshuttle.shuttle_purchase_requirements_met[SHUTTLE_UNLOCK_WABBAJACK], TRUE))
        {
            to_chat(body, span_revennotice(I18n.T("You have the strangest feeling, for a moment. A fragile, dizzying memory wanders into your mind.. all you can make out is-")));
            to_chat(body, span_hypnophrase(I18n.T("You sleep so it may wake. You wake so it may sleep. It wakes. Do not sleep.")));
            SSshuttle.shuttle_purchase_requirements_met[SHUTTLE_UNLOCK_WABBAJACK] = TRUE;
        }
        qdel(this);
        return body;
    }

    // wabbajack's random forms leave out the inert types (DV1074)
    private static Type wabbajack_pick(DmList types)
    {
        var live = Dm.list();
        foreach (var type in Dm.each_cast<Type>(types))
            if (!Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false))
                live.Add(type);
        return pick(live) as Type;
    }

    private static Type wabbajack_pick_weight(DmList weighted_types)
    {
        var live = Dm.alist();
        foreach (var type in Dm.each_cast<Type>(weighted_types))
            if (!Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false))
                live[type] = weighted_types[type];
        return pick_weight(live) as Type;
    }

    // tg: code/modules/mob/living/living.dm:1757
    public virtual async DmTask on_wabbajacked(mob_living new_mob = null)
    {
        log_message(Dm.text("became [] ([])", new_mob.name, new_mob.GetType()), LOG_ATTACK, color: "orange");
        SEND_SIGNAL(COMSIG_LIVING_ON_WABBAJACKED, Dm.list(this, new_mob));
        new_mob.name = Dm.str(real_name);
        new_mob.real_name = real_name;
        if (mind != null)
            await mind.transfer_to(new_mob);
        else if (Dm.truthy(key))
            new_mob.PossessByPlayer(key);
    }
}
