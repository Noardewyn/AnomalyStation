// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/slaughter_antag.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/slaughter_antag.dm:1
public partial class datum_antagonist_slaughter : datum_antagonist
{
    public override async DmTask on_gain()
    {
        await forge_objectives();
        await base.on_gain();
    }

    public override async DmTask greet()
    {
        await base.greet();
        await owner.announce_objectives();
        to_chat(owner, span_warning(I18n.T("You have a powerful alt-attack that slams people backwards that you can activate by right-clicking your target!")));
    }

    public override DmTask forge_objectives(params object[] __extra)
    {
        if (summoner != null)
        {
            var target = Dm.@new<datum_objective_assassinate>();
            target.owner = owner;
            target.target = summoner;
            target.explanation_text = I18n.T("[] [], the one who summoned you.", objective_verb, summoner.name);
            objectives.Add(target);
        }
        var everyone = Dm.@new<datum_objective>();
        everyone.owner = owner;
        everyone.no_failure = TRUE;
        everyone.explanation_text = summoner != null ? I18n.T("[] everyone else while you're at it.", objective_verb) : I18n.T("[] everyone.", objective_verb);
        objectives.Add(everyone);
        return DmTask.CompletedTask;
    }

    public override DmTask<object> ui_static_data(mob user = null) => DmTask<object>.FromResult(
        Dm.list(Dm.kv("fluff", fluff), Dm.kv("objectives", get_objectives()), Dm.kv("explain_attack", TRUE)));
}
