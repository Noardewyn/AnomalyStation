// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/survivalist/survivalist.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/survivalist/survivalist.dm:1
public partial class datum_antagonist_survivalist
{
    // tg: code/modules/antagonists/survivalist/survivalist.dm:11,16,20
    public override DmTask forge_objectives(params object[] __extra)
    {
        var survive = Dm.@new<datum_objective_survive>();
        survive.owner = owner;
        objectives.Add(survive);
        return DmTask.CompletedTask;
    }

    // tg: code/modules/antagonists/survivalist/survivalist.dm:16
    public override async DmTask on_gain()
    {
        await forge_objectives();
        await base.on_gain();
    }

    // tg: code/modules/antagonists/survivalist/survivalist.dm:20
    public override async DmTask greet()
    {
        await base.greet();
        to_chat(owner, span_bold(greet_message));
        if (Dm.truthy(announce_objectives)) await owner.announce_objectives();
    }
}

// tg: code/modules/antagonists/survivalist/survivalist.dm:26
public partial class datum_antagonist_survivalist_guns
{
    // tg: code/modules/antagonists/survivalist/survivalist.dm:30
    public override async DmTask forge_objectives(params object[] __extra)
    {
        var objective = Dm.@new<datum_objective_steal_n_of_type_summon_guns>();
        objective.owner = owner;
        objectives.Add(objective);
        await base.forge_objectives(__extra);
    }
}

// tg: code/modules/antagonists/survivalist/survivalist.dm:36
public partial class datum_antagonist_survivalist_magic
{
    // tg: code/modules/antagonists/survivalist/survivalist.dm:46
    public override async DmTask forge_objectives(params object[] __extra)
    {
        var objective = Dm.@new<datum_objective_steal_n_of_type_summon_magic>();
        objective.owner = owner;
        objectives.Add(objective);
        await base.forge_objectives(__extra);
    }

    // tg: code/modules/antagonists/survivalist/survivalist.dm:41
    public override async DmTask greet()
    {
        await base.greet();
        to_chat(owner, span_notice(I18n.T("As a wonderful magician, you should remember that spellbooks don't mean anything if they are used up.")));
    }

    // tg: code/modules/antagonists/survivalist/survivalist.dm:51
    public override async DmTask on_gain()
    {
        await base.on_gain();
        owner.add_traits(Dm.list(TRAIT_MAGICALLY_GIFTED, TRAIT_SEE_BLESSED_TILES), REF(this));
        foreach (var hud in Dm.each<datum_atom_hud_alternate_appearance_basic_blessed_aware>(GLOB.active_alternate_appearances))
            hud.check_hud(owner.current);
    }

    // tg: code/modules/antagonists/survivalist/survivalist.dm:57
    public override async DmTask on_removal()
    {
        owner.remove_traits(Dm.list(TRAIT_MAGICALLY_GIFTED, TRAIT_SEE_BLESSED_TILES), REF(this));
        await base.on_removal();
    }
}
