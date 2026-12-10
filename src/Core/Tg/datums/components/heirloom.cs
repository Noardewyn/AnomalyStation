// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/heirloom.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

/// Heirloom component. For use with the family heirloom quirk, tracks that an item is someone's family heirloom.
// tg: code/datums/components/heirloom.dm:2
public partial class datum_component_heirloom : datum_component
{
    // tg: code/datums/components/heirloom.dm:8
    [DmParams("new_owner", "new_family_name")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object new_owner = Dm.arg(__extra, 0);
        object new_family_name = Dm.arg(__extra, 1);
        if (!isitem(parent))
            return COMPONENT_INCOMPATIBLE;

        owner = new_owner as datum_mind;
        family_name = new_family_name;

        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        await DmTask.CompletedTask;
        return null;
    }

    // tg: code/datums/components/heirloom.dm:18
    public override object Destroy(float? force = null)
    {
        owner = null;
        return base.Destroy(force);
    }

    /**
     * Signal proc for [COMSIG_ATOM_EXAMINE].
     *
     * Shows who owns the heirloom on examine.
     */
    // tg: code/datums/components/heirloom.dm:27
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        datum_mind examiner_mind = user.mind;

        if (ReferenceEquals(examiner_mind, owner))
        {
            Dm.append(ref examine_list, span_notice(I18n.T("It is your precious [] family heirloom. Keep it safe!", family_name)));
            return;
        }

        var our_creeper = examiner_mind?.has_antag_datum(typeof(datum_antagonist_obsessed)) as datum_antagonist_obsessed;
        // tg bug kept: the obsession is a mob and the owner a mind, so the creeper never gets this line
        if (ReferenceEquals(our_creeper?.trauma.obsession, owner))
        {
            Dm.append(ref examine_list, span_nicegreen(I18n.T("This must be []'s family heirloom! It smells just like them...", owner)));
            return;
        }

        Dm.append(ref examine_list, span_notice(I18n.T("It is the [] family heirloom, belonging to [].", family_name, owner)));
    }
}
