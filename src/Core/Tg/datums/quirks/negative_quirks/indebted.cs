// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/indebted.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/indebted.dm:1
public partial class datum_quirk_indebted : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/indebted.dm:10
    public override DmTask add_unique(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        if (!Dm.truthy(human_holder.account_id))
            return DmTask.CompletedTask;
        var account = SSeconomy.bank_accounts_by_id[Dm.str(human_holder.account_id)] as datum_bank_account;
        float debt = PAYCHECK_CREW * rand(275, 325);
        account.account_debt += debt;
        RegisterSignal(account, COMSIG_BANK_ACCOUNT_DEBT_PAID, nameof(on_debt_paid));
        to_chat(client_source.mob, span_warning(I18n.T("You remember, you've a hefty, [] [] debt to pay...", debt, MONEY_NAME_SINGULAR)));
        return DmTask.CompletedTask;
    }

    ///Once the debt is extinguished, award an achievement and a pin for actually taking care of it.
    // tg: code/datums/quirks/negative_quirks/indebted.dm:21
    [SignalHandler]
    public virtual void on_debt_paid(datum_bank_account source = null)
    {
        if (source.account_debt != 0)
            return;
        UnregisterSignal(source, COMSIG_BANK_ACCOUNT_DEBT_PAID);
        ///The debt was extinguished while the quirk holder was logged out, so let's kindly award it once they come back.
        if (quirk_holder.client == null)
            RegisterSignal(quirk_holder, COMSIG_MOB_LOGIN, nameof(award_on_login));
        else
            quirk_holder.client.give_award(typeof(datum_award_achievement_misc_debt_extinguished), quirk_holder);
        Waiting.NoSleep(podspawn(Dm.list(
            Dm.kv("target", get_turf(quirk_holder)),
            Dm.kv("style", typeof(datum_pod_style_advanced)),
            Dm.kv("spawn", typeof(obj_item_clothing_accessory_debt_payer_pin)))));
    }

    // tg: code/datums/quirks/negative_quirks/indebted.dm:36
    [SignalHandler]
    public virtual void award_on_login(mob source = null)
    {
        quirk_holder.client.give_award(typeof(datum_award_achievement_misc_debt_extinguished), quirk_holder);
        UnregisterSignal(source, COMSIG_MOB_LOGIN);
    }
}
