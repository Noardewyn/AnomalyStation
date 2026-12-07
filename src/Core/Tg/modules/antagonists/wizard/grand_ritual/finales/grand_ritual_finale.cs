// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/finales/grand_ritual_finale.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_grand_finale : datum
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:313,347
    public object available_after(float round_time_passed) => minimum_time >= round_time_passed ? FALSE : TRUE;

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/grand_ritual_finale.dm:26
    public datum_radial_menu_choice get_radial_choice()
    {
        if (!Dm.truthy(name) || !Dm.truthy(desc) || !Dm.truthy(icon) || !Dm.truthy(icon_state))
            return null;
        var choice = Dm.@new<datum_radial_menu_choice>();
        choice.name = name as string;
        choice.image = Dm.image(icon: icon, icon_state: icon_state);
        choice.info = Dm.text("[]", desc);
        // DEVIATION(DV1020): the countdown is minimum_time less the time the round has run.
        if (minimum_time >= STATION_TIME_PASSED())
            choice.info += I18n.T(" <i>This ritual will be available to begin invoking in []</i>", DisplayTimeText(minimum_time - STATION_TIME_PASSED()));
        return choice;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/grand_ritual_finale.dm:43
    public virtual DmTask trigger(mob_living invoker) => DmTask.CompletedTask;

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/grand_ritual_finale.dm:47
    protected async DmTask equip_to_slot_then_hands(mob_living_carbon_human user, int slot, obj_item item)
    {
        if (item != null && !Dm.truthy(await user.equip_to_slot_if_possible(item, slot, disable_warning: TRUE)))
            await user.put_in_hands(item);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/grand_ritual_finale.dm:54
    protected async DmTask create_vendetta(datum_mind crewmate, datum_mind wizard)
    {
        await crewmate.add_antag_datum(typeof(datum_antagonist_wizard_prank_vendetta));
        var vendetta = (datum_antagonist)crewmate.has_antag_datum(typeof(datum_antagonist_wizard_prank_vendetta));
        var goal = Dm.@new<datum_objective_assassinate>();
        goal.owner = crewmate;
        goal.target = wizard;
        goal.explanation_text = I18n.T("Kill [], the one who did this.", wizard.current.name);
        vendetta.objectives.Add(goal);
        to_chat(crewmate.current, span_warning(I18n.T("No! This isn't right!")));
        await crewmate.announce_objectives();
    }

    // tg: code/__DEFINES/antagonists.dm:338
    internal static object is_human_invader(mob victim) => victim?.mind?.has_antag_datum_in_list(Dm.list(
        typeof(datum_antagonist_abductor), typeof(datum_antagonist_fugitive), typeof(datum_antagonist_fugitive_hunter),
        typeof(datum_antagonist_ninja), typeof(datum_antagonist_nukeop), typeof(datum_antagonist_pirate), typeof(datum_antagonist_wizard)));
}

public partial class datum_grand_finale_magic : datum_grand_finale
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/grand_ritual_finale.dm:89
    public override DmTask trigger(mob_living invoker)
    {
        message_admins(I18n.T("[] summoned magic", key_name(invoker)));
        summon_magic(survivor_probability: 20);
        return DmTask.CompletedTask;
    }
}
