// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/finales/clown.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (gaps MS1): the clown world mood event's add_effects; the clown finale of the grand ritual comes with the wizard. The var
// blocks are generated (D111).

/**
 * Clown enjoyers who are effected by this become ecstatic, they have achieved their life's dream.
 * This moodlet is equivalent to the one for simply being a traitor.
 */
// tg: code/modules/antagonists/wizard/grand_ritual/finales/clown.dm:46
public partial class datum_mood_event_clown_world : datum_mood_event
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/clown.dm:49
    [DmParams("param")]
    public override async DmTask add_effects(params object[] __extra)
    {
        description = I18n.T("I LOVE working at Clown Research Station []!!", station_name());
    }
}

public partial class datum_grand_finale_clown : datum_grand_finale
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/clown.dm:10
    public override async DmTask trigger(mob_living invoker)
    {
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.human_list))
        {
            await human.Unconscious(3 * SECONDS);
            if (Dm.eq(human, invoker))
            {
                if (Dm.locate_type(typeof(datum_action_cooldown_spell_pointed_untie_shoes), human.actions) != null)
                    continue;
                var spell = Dm.@new<datum_action_cooldown_spell_pointed_untie_shoes>(human);
                await spell.Grant(human);
                for (int i = 0; i < spell.spell_max_level; i++)
                    await spell.level_spell();
                spell.invocation_type = INVOCATION_SHOUT;
                continue;
            }
            if (human.mind == null || Dm.truthy(is_human_invader(human)))
                continue;
            if (HAS_TRAIT(human, TRAIT_CLOWN_ENJOYER))
                await human.add_mood_event("clown_world", typeof(datum_mood_event_clown_world));
            to_chat(human, span_notice(I18n.T("The world spins and dissolves. Your past flashes before your eyes, backwards.\nLife strolls back into the ocean and shrinks into nothingness, planets explode into storms of solar dust, the stars rush back to greet each other at the beginning of things and then... you snap back to the present. \nEverything is just as it was and always has been. \n\nA stray thought sticks in the forefront of your mind. \n[] \nIs... that right?",
                span_hypnophrase(I18n.T("I'm so glad that I work at Clown Research Station []!", station_name())))));
            if (is_clown_job(human.mind.assigned_role))
            {
                await Dm.@new<datum_action_cooldown_spell_conjure_item_clown_pockets>(human).Grant(human);
                await Dm.@new<datum_action_cooldown_spell_pointed_untie_shoes>(human).Grant(human);
                continue;
            }
            await dress_as_magic_clown(human);
            if (prob(15))
                await create_vendetta(human.mind, invoker.mind);
        }
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/clown.dm:53
    private async DmTask dress_as_magic_clown(mob_living_carbon_human human)
    {
        Dm.@new<obj_effect_particle_effect_fluid_smoke>(get_turf(human)).lifetime = 2 * SECONDS;
        var tank = human.@internal;
        var left = human.get_item_by_slot(ITEM_SLOT_LPOCKET) as obj_item;
        var right = human.get_item_by_slot(ITEM_SLOT_RPOCKET) as obj_item;
        var id = human.get_item_by_slot(ITEM_SLOT_ID) as obj_item;
        var belt = human.get_item_by_slot(ITEM_SLOT_BELT) as obj_item;
        qdel(human.get_item_by_slot(ITEM_SLOT_ICLOTHING) as datum);
        qdel(human.get_item_by_slot(ITEM_SLOT_MASK) as datum);
        var uniform = isplasmaman(human) ? typeof(obj_item_clothing_under_plasmaman_clown_magic) : typeof(obj_item_clothing_under_rank_civilian_clown_magic);
        var mask = isplasmaman(human) ? typeof(obj_item_clothing_mask_gas_clown_hat_plasmaman) : typeof(obj_item_clothing_mask_gas_clown_hat);
        await human.equip_to_slot_if_possible((obj_item)Dm.@new(uniform), ITEM_SLOT_ICLOTHING, disable_warning: TRUE);
        await human.equip_to_slot_if_possible((obj_item)Dm.@new(mask), ITEM_SLOT_MASK, disable_warning: TRUE);
        if (human.get_item_by_slot(ITEM_SLOT_MASK) is obj_item_clothing_mask_gas_clown_hat hat)
        {
            hat.icon_state = GLOB.clown_mask_options[Dm.pick(hat.clownmask_designs)] as string;
            await human.update_worn_mask();
            await hat.update_item_action_buttons();
        }
        await equip_to_slot_then_hands(human, ITEM_SLOT_LPOCKET, left);
        await equip_to_slot_then_hands(human, ITEM_SLOT_RPOCKET, right);
        await equip_to_slot_then_hands(human, ITEM_SLOT_ID, id);
        await equip_to_slot_then_hands(human, ITEM_SLOT_BELT, belt);
        human.@internal = tank;
    }
}
