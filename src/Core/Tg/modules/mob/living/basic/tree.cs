// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/tree.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the walking pine tree (a hydroponics tray's mutation, a gold slime's hostile spawn) that turns the carbon dioxide
// around it into oxygen and knocks down whoever it bites, more often one holding a chainsaw, a hatchet or wood. Its AI controller
// and the var blocks are generated.

// tg: code/modules/mob/living/basic/tree.dm:1
public partial class mob_living_basic_tree : mob_living_basic
{
    // tg: code/modules/mob/living/basic/tree.dm:56
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_seethrough_mob)));
        Waiting.NoSleep(AddElement(typeof(datum_element_swabable), CELL_LINE_TABLE_PINE, CELL_VIRUS_TABLE_GENERIC_MOB, 1, 5));
        Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), typeof(obj_item_stack_sheet_mineral_wood)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_aggro_emote), Dm.named("emote_list", string_list(Dm.list("growls"))), Dm.named("emote_chance", 20)));
        return dot;
    }

    // tg: code/modules/mob/living/basic/tree.dm:63
    public override object Life(object seconds_per_tick = null, params object[] __extra)
    {
        seconds_per_tick ??= SSMOBS_DT();
        object dot = base.Life(seconds_per_tick, __extra);
        if (!Dm.truthy(dot)) //dead or deleted
            return dot;

        if (!isopenturf(loc))
            return dot;
        turf_open our_turf = (turf_open)loc;
        if (our_turf.air == null || !Dm.truthy(our_turf.air.moles[typeof(datum_gas_carbon_dioxide)]))
            return dot;

        datum_gas_mixture our_air = our_turf.air;
        float co2 = Dm.num(our_air.moles[typeof(datum_gas_carbon_dioxide)]);
        if (co2 > 0 && SPT_PROB(13, seconds_per_tick))
        {
            float amt = min(co2, 9);
            our_air.adjust_gas(typeof(datum_gas_carbon_dioxide), -amt);
            our_turf.atmos_spawn_air(Dm.text("[]=[]", GAS_O2, amt));
        }
        return dot;
    }

    // tg: code/modules/mob/living/basic/tree.dm:79
    public override async DmTask<object> melee_attack(atom target = null, DmList modifiers = null, float? ignore_cooldown = null)
    {
        object dot = await base.melee_attack(target, modifiers, ignore_cooldown);
        if (!Dm.truthy(dot))
            return dot;

        if (target is not mob_living victim)
            return dot;
        float boost = 0;
        if (iscarbon(victim))
        {
            foreach (object item_path in Dm.each(infuriating_objects))
            {
                if (Dm.locate_type(item_path as Type, victim.held_items) != null)
                {
                    boost = anger_boost;
                    break;
                }
            }
        }
        if (prob(paralyze_prob + boost))
        {
            await victim.Paralyze(paralyze_value + boost);
            victim.visible_message(
                span_danger(I18n.T("[] knocks down []!", this, victim)),
                span_userdanger(I18n.T("[] knocks you down!", this))
            );
        }
        return dot;
    }
}
