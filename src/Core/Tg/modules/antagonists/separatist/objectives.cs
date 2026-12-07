// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/separatist/objectives.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/separatist/objectives.dm:7
public partial class datum_objective_destroy_nation : datum_objective
{
    // tg: code/modules/antagonists/separatist/objectives.dm:7
    [DmParams("text", "target_department")]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        target_team = Dm.arg(__extra, 1) as datum_team_nation;
        update_explanation_text();
    }

    // tg: code/modules/antagonists/separatist/objectives.dm:12
    public override object Destroy(float? force = null)
    {
        target_team = null;
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/separatist/objectives.dm:17
    public override void update_explanation_text()
    {
        base.update_explanation_text();
        explanation_text = target_team != null ? I18n.T("Make sure no member of [] ([]) nation escapes alive!", target_team, target_team.department.department_name) : I18n.T("Free Objective");
    }

    // tg: code/modules/antagonists/separatist/objectives.dm:24
    public override object check_completion()
    {
        if (target_team == null)
            return TRUE;
        foreach (var separatist in Dm.each<datum_antagonist_separatist>(GLOB.antagonists))
        {
            if (separatist.nation.department != target_team.department)
                continue;
            var target = separatist.owner;
            if (target != null && Dm.truthy(considered_alive(target)) && (Dm.truthy(target.current.onCentCom()) || Dm.truthy(target.current.onSyndieBase())))
                return FALSE;
        }
        return TRUE;
    }
}

// tg: code/modules/antagonists/separatist/objectives.dm:38
public partial class datum_objective_separatist_fluff : datum_objective
{
    // tg: code/modules/antagonists/separatist/objectives.dm:38
    [DmParams("text", "nation_name")]
    public override async DmTask New(params object[] __extra)
    {
        object nation_name = Dm.arg(__extra, 1);
        explanation_text = Dm.str(pick(Dm.list(
            I18n.T("The rest of the station must be taxed for their use of []'s services.", nation_name),
            I18n.T("Make statues everywhere of your glorious leader of []. If you have nobody, crown one amongst yourselves!", nation_name),
            I18n.T("[] must be absolutely blinged out.", nation_name),
            I18n.T("Damage as much of the station as you can, keep it in disrepair. [] must be the untouched paragon!", nation_name),
            I18n.T("Heavily reinforce [] against the dangers of the outside world.", nation_name),
            I18n.T("Make sure [] is fully off the grid, not requiring power or any other services from other departments!", nation_name),
            I18n.T("Use a misaligned teleporter to make you and your fellow citizens of [] flypeople. Bring toxin medication!", nation_name),
            I18n.T("Save the station when it needs you most. [] will be remembered as the protectors.", nation_name),
            I18n.T("Arm up. The citizens of [] have a right to bear arms.", nation_name))));
        await base.New(__extra);
    }

    // tg: code/modules/antagonists/separatist/objectives.dm:52
    public override object check_completion() => TRUE;
}

// tg: code/modules/antagonists/separatist/objectives.dm:57
public partial class datum_objective_united_nations : datum_objective
{
    // tg: code/modules/antagonists/separatist/objectives.dm:59
    public override object check_completion()
    {
        var all = Dm.list();
        var alive = Dm.list();
        foreach (var nation in Dm.each<datum_team_nation>(GLOB.antagonist_teams))
        {
            Dm.combine(all, nation.department);
            foreach (var member in Dm.each<datum_mind>(nation.members))
            {
                if (!Dm.truthy(considered_escaped(member)))
                    continue;
                Dm.combine(alive, nation.department);
                break;
            }
        }
        return all.len == alive.len ? TRUE : FALSE;
    }
}
