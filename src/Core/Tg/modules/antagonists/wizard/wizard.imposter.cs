// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/wizard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class datum_antagonist_wizard
{
    // tg: code/modules/antagonists/wizard/wizard.dm:103
    public override async DmTask create_team(datum_team team = null)
    {
        if (team == null)
            return;
        if (team is not datum_team_wizard)
            stack_trace(Dm.text("Wrong team type passed to [] initialization.", type), "code/modules/antagonists/wizard/wizard.dm", 109);
        wiz_team = team as datum_team_wizard;
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:110
    public override object get_team() => wiz_team;

}

// tg: code/modules/antagonists/wizard/wizard.dm:351
public partial class datum_antagonist_wizard_apprentice_imposter : datum_antagonist_wizard_apprentice
{
    // tg: code/modules/antagonists/wizard/wizard.dm:351
    public override async DmTask greet()
    {
        to_chat(owner, I18n.T("<B>You are []'s apprentice! You are bound by magic contract to follow [] orders and help [] in accomplishing [] goals.",
            master.current.real_name, master.p_their(), master.p_them(), master.p_their()));
        await owner.announce_objectives();
        to_chat(owner, I18n.T("<B>Trick and confuse the crew to misdirect malice from your handsome original!</B>"));
        await owner.announce_objectives();
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:356
    public override async DmTask equip_wizard()
    {
        if (master.current is not mob_living_carbon_human master_mob || owner.current is not mob_living_carbon_human copy)
            return;
        if (master_mob.ears is obj_item ears_item)
            await copy.equip_to_slot_or_del((obj_item)Dm.@new(ears_item.type), ITEM_SLOT_EARS);
        if (master_mob.w_uniform is obj_item w_uniform_item)
            await copy.equip_to_slot_or_del((obj_item)Dm.@new(w_uniform_item.type), ITEM_SLOT_ICLOTHING);
        if (master_mob.shoes is obj_item shoes_item)
            await copy.equip_to_slot_or_del((obj_item)Dm.@new(shoes_item.type), ITEM_SLOT_FEET);
        if (master_mob.wear_suit is obj_item wear_suit_item)
            await copy.equip_to_slot_or_del((obj_item)Dm.@new(wear_suit_item.type), ITEM_SLOT_OCLOTHING);
        if (master_mob.head is obj_item head_item)
            await copy.equip_to_slot_or_del((obj_item)Dm.@new(head_item.type), ITEM_SLOT_HEAD);
        if (master_mob.back is obj_item back_item)
            await copy.equip_to_slot_or_del((obj_item)Dm.@new(back_item.type), ITEM_SLOT_BACK);
        foreach (Type spell in new[] { typeof(datum_action_cooldown_spell_jaunt_ethereal_jaunt),
            typeof(datum_action_cooldown_spell_teleport_area_teleport_wizard), typeof(datum_action_cooldown_spell_teleport_radius_turf_blink) })
            await ((datum_action_cooldown_spell)Dm.@new(spell, owner)).Grant(copy);
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:337 (apprentice parent)
    public override async DmTask create_objectives()
    {
        var objective = Dm.@new<datum_objective_protect>();
        objective.owner = owner;
        objective.target = master;
        objective.explanation_text = I18n.T("Protect [], the wizard.", master.current.real_name);
        objectives.Add(objective);
    }
}
