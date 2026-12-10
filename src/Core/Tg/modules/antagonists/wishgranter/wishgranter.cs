// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wishgranter/wishgranter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The wish granter's avatar: one objective, to hijack the shuttle, and the hulk's strength, X-ray sight, pressure adaptation and
// telekinesis to do it with.

// tg: code/modules/antagonists/wishgranter/wishgranter.dm:1
public partial class datum_antagonist_wishgranter : datum_antagonist
{
    // tg: code/modules/antagonists/wishgranter/wishgranter.dm:8
    public override async DmTask forge_objectives(params object[] __extra)
    {
        var hijack = Dm.@new<datum_objective_hijack>();
        hijack.owner = owner;
        Dm.combine(ref objectives, hijack);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/antagonists/wishgranter/wishgranter.dm:13
    public override async DmTask on_gain()
    {
        await forge_objectives();
        await base.on_gain();
        await give_powers();
    }

    // tg: code/modules/antagonists/wishgranter/wishgranter.dm:18
    public override async DmTask greet()
    {
        await base.greet();
        to_chat(owner, I18n.T("<B>Your inhibitions are swept away, the bonds of loyalty broken, you are free to murder as you please!</B>"));
        await owner.announce_objectives();
    }

    // tg: code/modules/antagonists/wishgranter/wishgranter.dm:23
    public virtual async DmTask give_powers()
    {
        if (owner.current is not mob_living_carbon_human H)
            return;
        await H.dna.add_mutation(typeof(datum_mutation_hulk), MUTATION_SOURCE_WISHGRANTER);
        await H.dna.add_mutation(typeof(datum_mutation_xray), MUTATION_SOURCE_WISHGRANTER);
        await H.dna.add_mutation(typeof(datum_mutation_adaptation_pressure), MUTATION_SOURCE_WISHGRANTER);
        await H.dna.add_mutation(typeof(datum_mutation_telekinesis), MUTATION_SOURCE_WISHGRANTER);
    }
}
