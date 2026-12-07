// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/wizard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/wizard.dm:265
public partial class datum_antagonist_wizard_apprentice : datum_antagonist_wizard
{
    public override async DmTask greet()
    {
        to_chat(owner, I18n.T("<B>You are []'s apprentice! You are bound by magic contract to follow [] orders and help [] in accomplishing [] goals.",
            master.current.real_name, master.p_their(), master.p_them(), master.p_their()));
        await owner.announce_objectives();
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:282
    public override async DmTask equip_wizard()
    {
        await base.equip_wizard();
        if (owner.current is not mob_living_carbon_human apprentice)
            return;
        Type[] spells;
        switch (school)
        {
            case APPRENTICE_DESTRUCTION:
                spells = new[] { typeof(datum_action_cooldown_spell_aoe_magic_missile), typeof(datum_action_cooldown_spell_pointed_projectile_fireball) };
                to_chat(owner, span_bold(I18n.T("Your service has not gone unrewarded, however. Studying under [], you have learned powerful, destructive spells. You are able to cast magic missile and fireball.", master.current.real_name)));
                break;
            case APPRENTICE_BLUESPACE:
                spells = new[] { typeof(datum_action_cooldown_spell_teleport_area_teleport_wizard), typeof(datum_action_cooldown_spell_jaunt_ethereal_jaunt) };
                to_chat(owner, span_bold(I18n.T("Your service has not gone unrewarded, however. Studying under [], you have learned reality-bending mobility spells. You are able to cast teleport and ethereal jaunt.", master.current.real_name)));
                break;
            case APPRENTICE_HEALING:
                spells = new[] { typeof(datum_action_cooldown_spell_charge), typeof(datum_action_cooldown_spell_forcewall) };
                to_chat(owner, span_bold(I18n.T("Your service has not gone unrewarded, however. Studying under [], you have learned life-saving survival spells. You are able to cast charge and forcewall, and have a staff of healing.", master.current.real_name)));
                break;
            case APPRENTICE_ROBELESS:
                spells = new[] { typeof(datum_action_cooldown_spell_aoe_knock), typeof(datum_action_cooldown_spell_pointed_mind_transfer) };
                to_chat(owner, span_bold(I18n.T("Your service has not gone unrewarded, however. Studying under [], you have learned stealthy, robeless spells. You are able to cast knock and mindswap.", master.current.real_name)));
                break;
            default:
                return;
        }
        foreach (var type in spells)
            await ((datum_action_cooldown_spell)Dm.@new(type, owner)).Grant(apprentice);
        if (Dm.eq(school, APPRENTICE_HEALING))
            await apprentice.put_in_hands(Dm.@new<obj_item_gun_magic_staff_healing>(apprentice));
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:337
    public override DmTask create_objectives()
    {
        var protect = Dm.@new<datum_objective_protect>();
        protect.owner = owner;
        protect.target = master;
        protect.explanation_text = I18n.T("Protect [], the wizard.", master.current.real_name);
        objectives.Add(protect);
        return DmTask.CompletedTask;
    }
}
