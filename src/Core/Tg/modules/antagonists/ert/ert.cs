// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/ert/ert.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the response team's antagonist datums (their var blocks and the subtypes' var overrides are generated).

//Both ERT and DS are handled by the same datums since they mostly differ in equipment in objective.
// tg: code/modules/antagonists/ert/ert.dm:2
public partial class datum_team_ert : datum_team
{
}

// tg: code/modules/antagonists/ert/ert.dm:7
public partial class datum_antagonist_ert : datum_antagonist
{
    // tg: code/modules/antagonists/ert/ert.dm:31
    public override async DmTask on_gain()
    {
        if (Dm.truthy(random_names))
            update_name();
        if (Dm.truthy(forge_objectives_for_ert))
            await forge_objectives();
        if (Dm.truthy(equip_ert))
            await equipERT();
        await base.on_gain();
    }

    // tg: code/modules/antagonists/ert/ert.dm:39
    public override object get_team()
    {
        return ert_team;
    }

    // tg: code/modules/antagonists/ert/ert.dm:42
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        name_source = GLOB.last_names;
    }

    // tg: code/modules/antagonists/ert/ert.dm:46
    public virtual void update_name()
    {
        Waiting.NoSleep(owner.current.fully_replace_character_name(owner.current.real_name, Dm.text("[] []", role, pick(name_source))));
    }

    // tg: code/modules/antagonists/ert/ert.dm:269
    public override async DmTask create_team(datum_team new_team = null)
    {
        await DmTask.CompletedTask;
        if (istype(new_team, typeof(datum_team_ert)))
            ert_team = (datum_team_ert)new_team;
    }

    // tg: code/modules/antagonists/ert/ert.dm:278
    public override async DmTask forge_objectives(params object[] __extra)
    {
        await DmTask.CompletedTask;
        if (ert_team != null)
            Dm.combine(ref objectives, ert_team.objectives);
    }

    // tg: code/modules/antagonists/ert/ert.dm:283
    public virtual async DmTask equipERT()
    {
        var H = owner.current as mob_living_carbon_human;
        if (H == null)
            return;

        if (isplasmaman(H))
            ((datum_species)H.dna.species).outfit_important_for_life = plasmaman_outfit;

        await ((datum_species)H.dna.species).give_important_for_life(H);
        await H.equipOutfit(outfit);

        if (isplasmaman(H))
        {
            var our_modsuit = Dm.each<obj_item_mod_control>(H.get_equipped_items()).FirstOrDefault();
            if (our_modsuit != null)
                await our_modsuit.install(await Dm.new_async(typeof(obj_item_mod_module_plasma_stabilizer)) as obj_item_mod_module);
        }
    }

    // tg: code/modules/antagonists/ert/ert.dm:299
    public override async DmTask greet()
    {
        await DmTask.CompletedTask;
        if (ert_team == null)
            return;

        to_chat(owner, Dm.text("<span class='warningplain'><B><font size=3 color=red>You are the [].</font></B></span>", name));

        string missiondesc = Dm.text("Your squad is being sent on a mission to [] by Nanotrasen's Security Division.", station_name());
        if (Dm.truthy(leader)) //If Squad Leader
            missiondesc += " Lead your squad to ensure the completion of the mission. Board the shuttle when your team is ready.";
        else
            missiondesc += " Follow orders given to you by your squad leader.";
        if (!Dm.truthy(rip_and_tear))
            missiondesc += " Avoid civilian casualties when possible.";

        missiondesc += Dm.text("<span class='warningplain'><BR><B>Your Mission</B> : []</span>", ert_team.mission.explanation_text);
        to_chat(owner, missiondesc);
    }
}

// tg: code/modules/antagonists/ert/ert.dm:51
public partial class datum_antagonist_ert_official : datum_antagonist_ert
{
    // tg: code/modules/antagonists/ert/ert.dm:59
    public override async DmTask greet()
    {
        await base.greet();
        if (ert_team != null)
            to_chat(owner, Dm.text("<span class='warningplain'>Central Command is sending you to [] with the task: []</span>", station_name(), ert_team.mission.explanation_text));
        else
            to_chat(owner, Dm.text("<span class='warningplain'>Central Command is sending you to [] with the task: []</span>", station_name(), mission.explanation_text));
    }

    // tg: code/modules/antagonists/ert/ert.dm:66
    public override async DmTask forge_objectives(params object[] __extra)
    {
        if (ert_team != null)
        {
            await base.forge_objectives(__extra);
            return;
        }
        if (mission != null)
            return;
        var missionobj = await Dm.new_async(typeof(datum_objective)) as datum_objective;
        missionobj.owner = owner;
        missionobj.explanation_text = Dm.text("Conduct a routine performance review of [] and its Captain.", station_name());
        missionobj.completed = TRUE;
        mission = missionobj;
        Dm.combine(ref objectives, mission);
    }
}

// tg: code/modules/antagonists/ert/ert.dm:150
public partial class datum_antagonist_ert_deathsquad : datum_antagonist_ert
{
    // tg: code/modules/antagonists/ert/ert.dm:150
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        name_source = GLOB.commando_names;
    }
}

// tg: code/modules/antagonists/ert/ert.dm:171
public partial class datum_antagonist_ert_medic_inquisitor : datum_antagonist_ert_medic
{
    // tg: code/modules/antagonists/ert/ert.dm:171
    public override async DmTask on_gain()
    {
        await base.on_gain();
        owner.set_holy_role(HOLY_ROLE_PRIEST);
    }
}

// tg: code/modules/antagonists/ert/ert.dm:177
public partial class datum_antagonist_ert_security_inquisitor : datum_antagonist_ert_security
{
    // tg: code/modules/antagonists/ert/ert.dm:177
    public override async DmTask on_gain()
    {
        await base.on_gain();
        owner.set_holy_role(HOLY_ROLE_PRIEST);
    }
}

// tg: code/modules/antagonists/ert/ert.dm:187
public partial class datum_antagonist_ert_chaplain : datum_antagonist_ert
{
    // tg: code/modules/antagonists/ert/ert.dm:187
    public override async DmTask on_gain()
    {
        await base.on_gain();
        owner.set_holy_role(HOLY_ROLE_PRIEST);
    }
}

// tg: code/modules/antagonists/ert/ert.dm:196
public partial class datum_antagonist_ert_commander_inquisitor : datum_antagonist_ert_commander
{
    // tg: code/modules/antagonists/ert/ert.dm:196
    public override async DmTask on_gain()
    {
        await base.on_gain();
        owner.set_holy_role(HOLY_ROLE_PRIEST);
    }
}

// tg: code/modules/antagonists/ert/ert.dm:232
public partial class datum_antagonist_ert_clown : datum_antagonist_ert
{
    // tg: code/modules/antagonists/ert/ert.dm:232
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        name_source = GLOB.clown_names;
    }
}
