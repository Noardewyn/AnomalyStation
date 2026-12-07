// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/dock_pay.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Docks the target's pay
// tg: code/modules/admin/smites/dock_pay.dm:2
// DEVIATION(DV217): input() becomes the tgui number prompt.
public partial class datum_smite_dock_pay : datum_smite
{
    // tg: code/modules/admin/smites/dock_pay.dm:6
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        if (!iscarbon(target))
        {
            to_chat(user, span_warning("This must be used on a carbon mob."), confidential: TRUE);
            return;
        }
        mob_living_carbon dude = target as mob_living_carbon;
        obj_item_card_id card = dude.get_idcard(TRUE) as obj_item_card_id;
        if (card == null)
        {
            to_chat(user, span_warning(Dm.text("[] does not have an ID card on!", dude)), confidential: TRUE);
            return;
        }
        if (card.registered_account == null)
        {
            to_chat(user, span_warning(Dm.text("[] does not have an ID card with an account!", dude)), confidential: TRUE);
            return;
        }
        if (card.registered_account.account_balance == 0)
        {
            to_chat(user, span_warning("ID Card lacks any funds. No pay to dock."));
            return;
        }
        object new_cost = await admin_input_number(user, Dm.text("How much pay are we docking? Negative = giving money. Current balance: [] [].", card.registered_account.account_balance, MONEY_NAME), "BUDGET CUTS");
        if (!Dm.truthy(new_cost))
            return;
        if (Dm.num(new_cost) < 0)
        {
            card.registered_account.adjust_money(new_cost, "Central Command: Pay Bonus");
            await card.registered_account.bank_card_talk(Dm.text("[] [] added to your account based on performance review by Central Command.", new_cost, MONEY_NAME), force: TRUE);
        }
        else
        {
            SSeconomy.add_audit_entry(card.registered_account, new_cost, "Central Command");
            card.registered_account.adjust_money(-Dm.num(new_cost), "Central Command: Pay Cut");
            await card.registered_account.bank_card_talk(Dm.text("[] [] deducted from your account based on performance review by Central Command.", new_cost, MONEY_NAME), force: TRUE);
        }
        Dm.output_to(target, Dm.resource("sound/machines/buzz/buzz-sigh.ogg")); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
    }
}
