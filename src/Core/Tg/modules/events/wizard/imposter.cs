// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/imposter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/imposter.dm:11
public partial class datum_round_event_wizard_imposter : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/imposter.dm:11
    public override async DmTask<object> start()
    {
        foreach (var mind in Dm.each<datum_mind>(get_antag_minds(typeof(datum_antagonist_wizard))))
        {
            if (mind.current is not mob_living_carbon_human wizard)
                continue;
            var master = mind.has_antag_datum(typeof(datum_antagonist_wizard)) as datum_antagonist_wizard;
            var chosen_one = await SSpolling.poll_ghost_candidates(I18n.T("Would you like to be an []?", span_notice(I18n.T("imposter wizard"))),
                check_jobban: ROLE_WIZARD, alert_pic: typeof(obj_item_clothing_head_wizard), jump_target: wizard, role_name_text: "imposter wizard", amount_to_pick: 1) as mob_dead_observer;
            if (chosen_one == null)
                return null;
            // DEVIATION(DV1021): the wizard, the candidate and the copy are checked again after the poll and the copy.
            if (!StillEligible())
                continue;
            Dm.@new<obj_effect_particle_effect_fluid_smoke>(wizard.loc);
            var copy = Dm.@new<mob_living_carbon_human>(wizard.loc);
            await wizard.dna.copy_dna(copy.dna, COPY_DNA_SE | COPY_DNA_SPECIES);
            copy.real_name = copy.dna.real_name;
            copy.name = Dm.str(copy.dna.real_name);
            await copy.updateappearance(mutcolor_update: 1);
            await copy.domutcheck();
            if (!StillEligible() || QDELETED(copy))
            {
                if (!QDELETED(copy))
                    qdel(copy);
                continue;
            }
            copy.PossessByPlayer(chosen_one.key);
            if (master.wiz_team == null)
                master.create_wiz_team();
            var imposter = Dm.@new<datum_antagonist_wizard_apprentice_imposter>();
            imposter.master = mind;
            imposter.wiz_team = master.wiz_team;
            // DEVIATION(DV1021): tg's wiz_team.add_member(imposter) is left out; it passes the antagonist datum, not a mind.
            await copy.mind.add_antag_datum(imposter);
            copy.log_message("is an imposter!", LOG_ATTACK, color: "red");
            Dm.output_to(copy, Dm.sound(Dm.resource("sound/effects/magic.ogg")));
            announce_to_ghosts(copy);

            bool StillEligible() =>
                !QDELETED(mind) && mind.current == wizard && !QDELETED(wizard) && wizard.mind == mind &&
                !QDELETED(wizard.loc) && !QDELETED(wizard.dna) && !QDELETED(master) && master.owner == mind &&
                mind.has_antag_datum(typeof(datum_antagonist_wizard)) == master &&
                !QDELETED(chosen_one) && !QDELETED(chosen_one.client) && Dm.truthy(chosen_one.key);
        }
        return null;
    }
}
