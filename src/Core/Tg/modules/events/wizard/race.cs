// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/race.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/race.dm:9
public partial class datum_round_event_wizard_race : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/race.dm:9
    public override async DmTask<object> start()
    {
        float all_the_same = FALSE;
        DmList all_species = Dm.list();
        foreach (Type stype in Dm.each<Type>(subtypesof(typeof(datum_species))))
            if (Dm.truthy(Dm.bitand(Dm.initial(stype, (datum_species s) => s.changesource_flags), RACE_SWAP)))
                all_species.Add(stype);
        object new_species = pick(all_species);
        if (prob(50))
            all_the_same = TRUE;
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.human_list))
        {
            human.set_species(new_species);
            human.dna.unique_enzymes = human.dna.generate_unique_enzymes();
            to_chat(human, span_notice(I18n.T("You feel somehow... different?")));
            if (!Dm.truthy(all_the_same))
                new_species = pick(all_species);
        }
        return null;
    }
}
