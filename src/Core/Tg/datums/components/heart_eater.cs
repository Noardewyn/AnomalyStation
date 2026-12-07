// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/heart_eater.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/components/heart_eater.dm:1
public partial class datum_component_heart_eater : datum_component
{
    // tg: code/datums/components/heart_eater.dm:28
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        var result = await base.Initialize(__extra);
        if (parent is not mob_living_carbon_human eater)
            return COMPONENT_INCOMPATIBLE;
        prepare_species(eater);
        return result;
    }

    // tg: code/datums/components/heart_eater.dm:34
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_SPECIES_GAIN, nameof(on_species_change));
        RegisterSignal(parent, COMSIG_LIVING_FINISH_EAT, nameof(eat_eat_eat));
        RegisterSignal(parent, COMSIG_LIVING_UNARMED_ATTACK, nameof(try_rip_heart));
    }

    // tg: code/datums/components/heart_eater.dm:40
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        UnregisterSignal(parent, Dm.list(COMSIG_LIVING_FINISH_EAT, COMSIG_SPECIES_GAIN, COMSIG_LIVING_UNARMED_ATTACK));
    }

    // tg: code/datums/components/heart_eater.dm:46
    private void prepare_species(mob_living_carbon_human eater)
    {
        if (Dm.truthy(Dm.bitand(eater.get_liked_foodtypes(), GORE)) ||
            eater.get_organ_slot(ORGAN_SLOT_TONGUE) is not obj_item_organ_tongue tongue)
            return;
        tongue.disliked_foodtypes = Dm.bitand(tongue.disliked_foodtypes, Dm.bitnot(GORE));
        tongue.liked_foodtypes = Dm.bitor(tongue.liked_foodtypes, GORE);
    }

    // tg: code/datums/components/heart_eater.dm:55
    [SignalHandler]
    public void on_species_change(mob_living_carbon_human eater)
    {
        if (eater.dna?.species is datum_species species)
            species.damage_modifier += remember_modifier;
        prepare_species(eater);
    }

    // tg: code/datums/components/heart_eater.dm:62
    [SignalHandler]
    public void eat_eat_eat(mob_living_carbon_human eater, datum what_we_ate)
    {
        if (get_area(eater) == GLOB.areas_by_type[typeof(area_centcom_wizard_station)] ||
            what_we_ate is not obj_item_organ_heart heart || heart == last_heart_we_ate?.resolve())
            return;
        if (!HAS_TRAIT(heart, TRAIT_ORGAN_USED_BY_PLAYER))
        {
            to_chat(eater, span_warning(I18n.T("This heart is utterly lifeless, you won't receive any boons from consuming it!")));
            return;
        }
        bites_taken = 0;
        last_heart_we_ate = WEAKREF(heart) as datum_weakref;
        bites_taken++;
        if (bites_taken < ((datum_reagents)heart.reagents).total_volume / 2)
            return;
        if (Dm.truthy(prob(50)))
            Waiting.NoSleep(perfect_heart(eater));
        else
            Waiting.NoSleep(not_perfect_heart(eater));
    }

    // tg: code/datums/components/heart_eater.dm:88
    public async DmTask perfect_heart(mob_living_carbon_human eater)
    {
        if (eater.dna?.species is datum_species species && species.damage_modifier >= 80)
        {
            await healing_heart(eater);
            return;
        }
        if (eater.dna?.species is datum_species current)
            current.damage_modifier += 10;
        remember_modifier += 10;
        await healing_heart(eater);
        to_chat(eater, span_warning(I18n.T("This heart is perfect. You feel a surge of vital energy.")));
    }

    // tg: code/datums/components/heart_eater.dm:98
    public async DmTask not_perfect_heart(mob_living_carbon_human eater)
    {
        var mutations = Dm.list(
            typeof(datum_mutation_adaptation_cold), typeof(datum_mutation_adaptation_heat), typeof(datum_mutation_adaptation_pressure),
            typeof(datum_mutation_adaptation_thermal), typeof(datum_mutation_chameleon), typeof(datum_mutation_cryokinesis),
            typeof(datum_mutation_pyrokinesis), typeof(datum_mutation_dwarfism), typeof(datum_mutation_cindikinesis),
            typeof(datum_mutation_insulated), typeof(datum_mutation_telekinesis), typeof(datum_mutation_telepathy),
            typeof(datum_mutation_thermal), typeof(datum_mutation_tongue_spike), typeof(datum_mutation_webbing),
            typeof(datum_mutation_xray));
        foreach (var mutation in Dm.each<Type>(shuffle(mutations)))
        {
            // DEVIATION(DV1022): a mutation the eater already has is skipped.
            if (Dm.locate_type(mutation, eater.dna.mutations) != null)
                continue;
            await eater.dna.add_mutation(mutation, MUTATION_SOURCE_HEART_EATER);
            await healing_heart(eater);
            to_chat(eater, span_warning(I18n.T("This heart is not right for you. You now have [] mutation.",
                Dm.initial(mutation, (datum_mutation m) => m.name))));
            return;
        }
        await healing_heart(eater);
    }

    // tg: code/datums/components/heart_eater.dm:114
    public async DmTask healing_heart(mob_living_carbon_human eater)
    {
        foreach (var organ in Dm.each(eater.organs))
            await eater.adjust_organ_loss(organ, -50);
        foreach (var wound in Dm.each<datum_wound>(eater.all_wounds))
            await wound.remove_wound();
        await eater.adjust_brute_loss(-50);
        await eater.adjust_fire_loss(-50);
        await eater.adjust_tox_loss(-50);
        await eater.adjust_oxy_loss(-50);
        await eater.adjust_stamina_loss(-50);
    }

    // tg: code/datums/components/heart_eater.dm:125
    [SignalHandler]
    public object try_rip_heart(mob_living source, atom attack_target)
    {
        if (attack_target is not mob_living_carbon target || !Dm.truthy(target.incapacitated) ||
            !Dm.truthy(source.combat_mode) || !Dm.eq(source.zone_selected, BODY_ZONE_CHEST) ||
            !Dm.truthy(can_rip_heart(source, target, source.active_hand_index)))
            return null;
        if (target.get_bodypart(BODY_ZONE_CHEST) is not obj_item_bodypart chest ||
            (Dm.truthy(chest.get_wound_type(typeof(datum_wound_blunt_bone_critical))) && target.get_organ_slot(ORGAN_SLOT_HEART) == null))
            return null;
        Waiting.Detach(do_rip_heart(source, target));
        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    // tg: code/datums/components/heart_eater.dm:143
    public object can_rip_heart(mob_living user, mob_living_carbon target, object hand_index) =>
        Dm.truthy(target.incapacitated) && Dm.truthy(user.has_hand_for_held_index(hand_index)) &&
        user.get_item_for_held_index(hand_index) == null ? TRUE : FALSE;

    // tg: code/datums/components/heart_eater.dm:152
    public async DmTask do_rip_heart(mob_living user, mob_living_carbon target)
    {
        playsound(target, Dm.resource("sound/items/weapons/slice.ogg"), 50, TRUE);
        var hand_index = user.active_hand_index;
        if (!Dm.truthy(await do_after(user, 3 * SECONDS, target, timed_action_flags: IGNORE_HELD_ITEM,
            extra_checks: Dm.@new<datum_callback>(this, nameof(can_rip_heart), user, target, hand_index),
            interaction_key: Dm.text("[]_[]", DOAFTER_SOURCE_RIP_HEART, hand_index), max_interact_count: 1)))
        {
            user.balloon_alert(user, I18n.T("interrupted!"));
            return;
        }
        if (target.get_bodypart(BODY_ZONE_CHEST) is obj_item_bodypart chest)
            await chest.force_wound_upwards(typeof(datum_wound_blunt_bone_critical), wound_source: "heart ripped");
        if (target.get_organ_slot(ORGAN_SLOT_HEART) is not obj_item_organ heart)
        {
            target.balloon_alert(user, I18n.T("no heart!?"));
            return;
        }
        await heart.Remove(target);
        to_chat(user, span_warning(I18n.T("You rip []'s [] out of [] chest!", target, heart.name, target.p_their())));
        target.visible_message(span_warning(I18n.T("[] rips []'s [] out of [] chest!", user, target, heart.name, target.p_their())),
            span_userdanger(I18n.T("[] rips your [] out of your chest!", user, heart.name)),
            span_userdanger(I18n.T("You feel something being torn out of your chest!")), ignored_mobs: Dm.list(user));
        if (!Dm.truthy(await user.put_in_hand(heart, hand_index)))
            await heart.forceMove(user.drop_location() as atom);
    }
}
