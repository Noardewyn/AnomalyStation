// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/finales/cheese.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_grand_finale_cheese : datum_grand_finale
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/cheese.dm:10
    public override async DmTask trigger(mob_living invoker)
    {
        message_admins(I18n.T("[] has summoned forth The Wabbajack and cursed the crew with madness!", key_name(invoker)));
        priority_announce(I18n.T("Danger: Extremely potent reality altering object has been summoned on station. Immediate evacuation advised. Brace for impact."),
            I18n.T("[] Higher Dimensional Affairs", command_name()), "sound/effects/glass/glassbr1.ogg");
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.human_list))
            await afflict_crewmate(human, invoker);
        await invoker.apply_status_effect(typeof(datum_status_effect_blessing_of_insanity));
        await invoker.add_mood_event("wizard_ritual_finale", typeof(datum_mood_event_madness_elation));
        var staff = Dm.@new<obj_item_gun_magic_staff_chaos_true_wabbajack>();
        // DEVIATION(DV1007): Deliver Wabbajack to a free hand or the Wizard's tile when both hands are full.
        if (Dm.truthy(await invoker.put_in_hands(staff)))
            to_chat(invoker, span_mind_control(I18n.T("Your every single instinct and rational thought is screaming at you as [] appears in your firm grip...", staff)));
        else
        {
            var floor = get_turf(invoker);
            if (staff.loc != floor)
                await staff.forceMove(floor);
            to_chat(invoker, span_mind_control(I18n.T("[] appears on the ground at your feet.", staff)));
        }
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/cheese.dm:14
    public async DmTask afflict_crewmate(mob_living_carbon_human human, mob_living invoker)
    {
        if (human.mind == null || Dm.eq(human, invoker))
            return;
        if (Dm.truthy(human.has_trauma_type(typeof(datum_brain_trauma_mild_hallucinations))))
        {
            to_chat(human, span_boldwarning(I18n.T("Your surroundings suddenly fill with a cacophony of manic laughter and psychobabble...")));
            to_chat(human, span_nicegreen(I18n.T("...but as the moment passes, you realise that whatever eldritch power behind the event happened to affect you has resonated within the ruins of your already shattered mind, creating a singularity of mental instability! As it collapses unto itself, you feel... at peace, finally.")));
            if (Dm.truthy(human.has_quirk(typeof(datum_quirk_insanity))))
                human.remove_quirk(typeof(datum_quirk_insanity));
            else
                human.cure_trauma_type(typeof(datum_brain_trauma_mild_hallucinations), TRAUMA_RESILIENCE_ABSOLUTE);
            return;
        }
        await create_vendetta(human.mind, invoker.mind);
        to_chat(human, span_boldwarning(I18n.T("Your surroundings suddenly fill with a cacophony of manic laughter and psychobabble. \nYou feel your inner psyche shatter into a myriad pieces of jagged glass of colors unknown to the universe, infinitely reflecting a blinding, maddening light coming from the innermost sanctums of your destroyed mind. \nAfter a brief pause which felt like a millenia, one phrase rebounds ceaselessly in your head, imbued with the false hope of absolution... \n<b>[] must die.</b>", invoker)));
        var trauma = Dm.@new<datum_brain_trauma_mild_hallucinations>();
        trauma.resilience = TRAUMA_RESILIENCE_ABSOLUTE;
        await human.adjust_organ_loss(ORGAN_SLOT_BRAIN, BRAIN_DAMAGE_DEATH - 25, BRAIN_DAMAGE_DEATH - 25);
        await human.gain_trauma(trauma);
        await human.add_mood_event("wizard_ritual_finale", typeof(datum_mood_event_madness_despair));
    }
}
