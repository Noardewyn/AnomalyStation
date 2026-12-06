// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/bonus_damage.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the viper spider's element). The var block is generated.

/// Attached to a mob that will then deal bonus damage to a victim with low, or potentially in the future, high health.
// tg: code/datums/elements/bonus_damage.dm:6
public partial class datum_element_bonus_damage : datum_element
{
    // tg: code/datums/elements/bonus_damage.dm:12
    [DmParams("target", "damage_percentage", "brute_damage_amount")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object damage_percentage = Dm.arg(__extra, 0) ?? 20f;
        object brute_damage_amount = Dm.arg(__extra, 1) ?? 15f;
        object dot = await base.Attach(target, __extra);
        if (!isliving(target))
            return ELEMENT_INCOMPATIBLE;

        this.damage_percentage = damage_percentage;
        this.brute_damage_amount = brute_damage_amount;
        RegisterSignal(target, COMSIG_HOSTILE_POST_ATTACKINGTARGET, nameof(attack_target));
        return dot;
    }

    // tg: code/datums/elements/bonus_damage.dm:21
    public override object Detach(datum source = null, params object[] __extra)
    {
        UnregisterSignal(source, COMSIG_HOSTILE_POST_ATTACKINGTARGET);
        return base.Detach(source, __extra);
    }

    /// Add potential bonus damage to the person we attacked
    // tg: code/datums/elements/bonus_damage.dm:26
    [SignalHandler]
    public virtual void attack_target(mob_living attacker = null, atom target = null, object success = null)
    {
        if (!Dm.truthy(success))
            return;
        if (!isliving(target))
            return;
        mob_living living_target = (mob_living)target;
        float health_percentage = (Dm.num(living_target.health) / Dm.num(living_target.maxHealth)) * 100;
        if (living_target.stat == DEAD || health_percentage > Dm.num(damage_percentage))
            return;
        Waiting.NoSleep(living_target.adjust_brute_loss(brute_damage_amount));
    }
}
