// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/retcon.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/admin/smites/retcon.dm:1
public partial class datum_smite_retcon : datum_smite
{
    // tg: code/modules/admin/smites/retcon.dm:8
    public override async DmTask<object> configure(client user = null)
    {
        timer = await tgui_input_number(user, "How long should it take before the target disappears, in seconds?", "Retcon", 5);

        if (timer == null)
            return FALSE;

        fade_out_timer = Dm.num(timer) * 3 * 0.2f;
        return null;
    }

    // tg: code/modules/admin/smites/retcon.dm:16
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        target.fade_into_nothing(Dm.num(timer) * SECONDS, Dm.num(fade_out_timer) * SECONDS);
        if (ishuman(target))
        {
            delete_record(target);
            delete_bank_account(target);
            reopen_job_slot(target);
        }
    }

    // tg: code/modules/admin/smites/retcon.dm:24
    public virtual void delete_record(mob_living target = null)
    {
        string name = Dm.str(target.real_name);
        GLOB.manifest.remove(name);
    }

    // tg: code/modules/admin/smites/retcon.dm:28
    public virtual void delete_bank_account(mob_living target = null)
    {
        string name = Dm.str(target.real_name);
        object account_list = assoc_to_values(SSeconomy.bank_accounts_by_id);
        foreach (datum_bank_account account in Dm.each<datum_bank_account>(account_list))
        {
            if (Dm.eq(account.account_holder, name))
            {
                qdel(account);
                return;
            }
        }
    }

    // tg: code/modules/admin/smites/retcon.dm:36
    public virtual void reopen_job_slot(mob_living target = null)
    {
        datum_job target_job = target.mind?.assigned_role as datum_job;
        if (target_job != null)
            target_job.total_positions += 1;
    }
}
