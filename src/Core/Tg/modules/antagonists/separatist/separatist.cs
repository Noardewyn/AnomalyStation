// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/separatist/separatist.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/separatist/separatist.dm:11
public partial class datum_team_nation : datum_team
{
    // tg: code/modules/antagonists/separatist/separatist.dm:11
    [DmParams("starting_members", "potential_recruits", "department")]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        RegisterSignal(SSdcs, COMSIG_GLOB_CREWMEMBER_JOINED, nameof(new_possible_separatist));
        potential_recruits = Dm.arg(__extra, 1) as DmList;
        department = Dm.arg(__extra, 2) as datum_job_department;
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:17
    public override object Destroy(float? force = null)
    {
        department = null;
        UnregisterSignal(SSdcs, COMSIG_GLOB_CREWMEMBER_JOINED);
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:30
    [SignalHandler]
    public void new_possible_separatist(datum source, mob_living crewmember, object rank)
    {
        if (Dm.@in(rank, potential_recruits))
            Waiting.Detach(crewmember.mind.add_antag_datum(typeof(datum_antagonist_separatist), this));
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:44
    public void generate_nation_objectives(float are_we_hostile = TRUE, datum_team_nation target_nation = null)
    {
        datum_objective fluff;
        if (department is datum_job_department_silicon)
            fluff = Dm.@new<datum_objective_united_nations>();
        else
        {
            dangerous_nation = are_we_hostile;
            if (Dm.truthy(dangerous_nation) && target_nation != null)
            {
                var destroy = Dm.@new<datum_objective_destroy_nation>(null, target_nation);
                destroy.team = this;
                objectives.Add(destroy);
                target_nation.war_declared(this);
            }
            fluff = Dm.@new<datum_objective_separatist_fluff>(null, name);
        }
        fluff.team = this;
        objectives.Add(fluff);
        update_all_member_objectives();
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:64
    public void war_declared(datum_team_nation attacking_nation)
    {
        if (!Dm.truthy(dangerous_nation))
            return;
        var destroy = Dm.@new<datum_objective_destroy_nation>(null, attacking_nation);
        destroy.team = this;
        objectives.Add(destroy);
        update_all_member_objectives(span_danger(I18n.T("The nation of [] has declared the intent to conquer []! You have new objectives.", attacking_nation, this)));
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:73
    public void update_all_member_objectives(object message = null)
    {
        foreach (var member in Dm.each<datum_mind>(members))
        {
            var needs_objectives = (datum_antagonist_separatist)member.has_antag_datum(typeof(datum_antagonist_separatist));
            Dm.combine(ref needs_objectives.objectives, objectives);
            if (Dm.truthy(message))
                to_chat(member.current, message);
            Waiting.NoSleep(needs_objectives.owner.announce_objectives());
        }
    }
}

// tg: code/modules/antagonists/separatist/separatist.dm:91
public partial class datum_antagonist_separatist : datum_antagonist
{
    // tg: code/modules/antagonists/separatist/separatist.dm:92
    public override async DmTask on_gain()
    {
        create_objectives();
        setup_ui_color();
        await base.on_gain();
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:98
    public override async DmTask<object> apply_innate_effects(mob_living mob_override = null)
    {
        object dot = await base.apply_innate_effects(mob_override);
        if ((mob_override ?? owner.current) is mob_living_silicon_ai ai)
        {
            ai.no_law_rack_link = TRUE;
            await ai.replace_law_set(typeof(datum_ai_laws_united_nations));
        }
        return dot;
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:106
    public override async DmTask on_removal()
    {
        remove_objectives();
        await base.on_removal();
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:110
    public void create_objectives() => Dm.combine(ref objectives, nation.objectives);
    // tg: code/modules/antagonists/separatist/separatist.dm:113
    public void remove_objectives() => Dm.remove(ref objectives, nation.objectives);

    // tg: code/modules/antagonists/separatist/separatist.dm:116
    public void setup_ui_color()
    {
        var hsl = rgb2num(Dm.str(nation.department.ui_color), COLORSPACE_HSL);
        hsl[3] = 25;
        ui_color = rgb(Dm.num(hsl[1]), Dm.num(hsl[2]), Dm.num(hsl[3]), space: COLORSPACE_HSL);
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:121
    public override async DmTask create_team(datum_team team = null)
    {
        if (team is datum_team_nation new_team)
            nation = new_team;
    }

    // tg: code/modules/antagonists/separatist/separatist.dm:126
    public override object get_team() => nation;

    // tg: code/modules/antagonists/separatist/separatist.dm:129
    public override async DmTask<object> ui_static_data(mob user = null) =>
        Dm.list(Dm.kv("objectives", get_objectives()), Dm.kv("nation", nation.name), Dm.kv("nationColor", ui_color));
}
