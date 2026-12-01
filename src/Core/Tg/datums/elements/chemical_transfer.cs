// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/chemical_transfer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the pride-struck hammer's reagent swap. The var block and the element flags are generated.

/**
 * ## chemical transfer element!
 *
 * Bespoke element that, on a certain chance to proc, transfers all chemicals from the person attacking to the victim being attacked
 * with whatever item has this element.
 *
 * attacker_message uses %VICTIM as whomever is getting attacked.
 * victim_message uses %ATTACKER for the same.
 */
// tg: code/datums/elements/chemical_transfer.dm:14
public partial class datum_element_chemical_transfer : datum_element
{
    //the default chemical transfer messages if they aren't set
    // tg: code/datums/elements/chemical_transfer.dm:2-3 (file-local #defines)
    private static string DEFAULT_ATTACKER_MESSAGE => span_notice(I18n.T("You transfer your chemicals to %VICTIM."));
    private static string DEFAULT_VICTIM_MESSAGE => span_userdanger(I18n.T("Chemicals have been transferred into you from %ATTACKER!"));

    // tg: code/datums/elements/chemical_transfer.dm:24
    [DmParams("target", "attacker_message", "victim_message", "transfer_prob")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object attacker_message = Dm.arg(__extra, 0) ?? DEFAULT_ATTACKER_MESSAGE;
        object victim_message = Dm.arg(__extra, 1) ?? DEFAULT_VICTIM_MESSAGE;
        object transfer_prob = Dm.arg(__extra, 2) ?? 100;
        object dot = await base.Attach(target, Dm.forward(__extra, attacker_message, victim_message, transfer_prob));
        if (!isitem(target))
            return ELEMENT_INCOMPATIBLE;
        this.transfer_prob = transfer_prob;
        this.attacker_message = attacker_message;
        this.victim_message = victim_message;
        RegisterSignal(target, COMSIG_ITEM_ATTACK, nameof(on_attack));
        RegisterSignal(target, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        return dot;
    }

    // tg: code/datums/elements/chemical_transfer.dm:34
    public override object Detach(datum target = null, params object[] __extra)
    {
        object dot = base.Detach(target, __extra);
        UnregisterSignal(target, Dm.list(COMSIG_ITEM_ATTACK, COMSIG_ATOM_EXAMINE));
        return dot;
    }

    ///signal called on parent being examined
    // tg: code/datums/elements/chemical_transfer.dm:39
    [SignalHandler]
    public virtual void on_examine(datum target = null, mob user = null, DmList examine_list = null)
    {
        string probability_description = null;
        float chance = Dm.num(transfer_prob);
        if (chance >= 1 && chance <= 25)
            probability_description = "rarely";
        else if (chance >= 26 && chance <= 66)
            probability_description = "sometimes";
        else if (chance >= 67 && chance <= 99)
            probability_description = "often";
        else if (chance == 100)
            probability_description = "always";
        Dm.append(ref examine_list, span_notice(I18n.T("Attacking with [] will [] transfer reagents inside of you to your victim.", target, I18n.T(probability_description))));
    }

    ///signal called on parent being used to attack a victim
    // tg: code/datums/elements/chemical_transfer.dm:54
    [SignalHandler]
    public virtual void on_attack(datum target = null, mob_living transfer_victim = null, mob_living transfer_attacker = null, DmList modifiers = null)
    {
        if (transfer_attacker == null || !prob(Dm.num(transfer_prob)))
            return;
        string built_attacker_message = replacetext(attacker_message, "%VICTIM", transfer_victim) as string;
        // DEVIATION(DV838): the victim reads the victim's message; tg builds it from the attacker's (a typo that shows "%VICTIM")
        string built_victim_message = replacetext(victim_message, "%ATTACKER", transfer_attacker) as string;
        if (transfer_attacker.reagents is datum_reagents attacker_reagents)
            Waiting.NoSleep(attacker_reagents.trans_to(transfer_victim, attacker_reagents.total_volume, transferred_by: transfer_attacker));
        to_chat(transfer_attacker, built_attacker_message);
        to_chat(transfer_victim, built_victim_message);
    }
}
