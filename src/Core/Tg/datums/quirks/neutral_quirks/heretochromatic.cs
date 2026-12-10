// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/heretochromatic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/neutral_quirks/heretochromatic.dm:1
public partial class datum_quirk_heterochromatic : datum_quirk
{
    // tg: code/datums/quirks/neutral_quirks/heretochromatic.dm:10
    public override async DmTask add(client client_source = null)
    {
        object color = client_source?.prefs.read_preference(typeof(datum_preference_color_heterochromatic));
        if (!Dm.truthy(color))
            return;

        await apply_heterochromatic_eyes(color);
    }

    /// Applies the passed color to this mob's eyes
    // tg: code/datums/quirks/neutral_quirks/heretochromatic.dm:18
    public virtual async DmTask apply_heterochromatic_eyes(object color = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        bool was_not_hetero = !Dm.truthy(human_holder.eye_color_heterochromatic);
        human_holder.eye_color_heterochromatic = TRUE;
        human_holder.eye_color_right = Dm.str(color);
        human_holder.dna.update_ui_block(typeof(datum_dna_block_identity_eye_colors));

        var eyes_of_the_holder = quirk_holder.get_organ_by_type(typeof(obj_item_organ_eyes)) as obj_item_organ_eyes;
        if (eyes_of_the_holder == null)
            return;

        eyes_of_the_holder.eye_color_right = Dm.str(color);
        await eyes_of_the_holder.refresh();

        if (was_not_hetero)
            RegisterSignal(human_holder, COMSIG_CARBON_LOSE_ORGAN, nameof(check_eye_removal));
    }

    // tg: code/datums/quirks/neutral_quirks/heretochromatic.dm:35
    public override DmTask remove(params object[] __extra)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        human_holder.eye_color_heterochromatic = FALSE;
        human_holder.eye_color_right = human_holder.eye_color_left;
        UnregisterSignal(human_holder, COMSIG_CARBON_LOSE_ORGAN);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/heretochromatic.dm:41
    [SignalHandler]
    public virtual void check_eye_removal(datum source = null, obj_item_organ_eyes removed = null)
    {
        if (!istype(removed, typeof(obj_item_organ_eyes)))
            return;

        // Eyes were removed, remove heterochromia from the human holder and bid them adieu
        var human_holder = quirk_holder as mob_living_carbon_human;
        human_holder.eye_color_heterochromatic = FALSE;
        human_holder.eye_color_right = human_holder.eye_color_left;
        UnregisterSignal(human_holder, COMSIG_CARBON_LOSE_ORGAN);
    }
}
