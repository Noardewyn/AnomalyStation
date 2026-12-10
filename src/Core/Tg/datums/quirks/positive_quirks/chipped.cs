// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/chipped.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/chipped.dm:1
public partial class datum_quirk_chipped : datum_quirk
{
    // tg keeps the chosen chip's typepath in installed_chip until add_unique makes the chip; the port's installed_chip holds
    // the chip itself, so the path waits here
    private Type installed_chip_path;

    // tg: code/datums/quirks/positive_quirks/chipped.dm:21
    public override async DmTask<object> add_to_holder(mob_living new_holder = null, float? quirk_transfer = null, client client_source = null, float? unique = null, float? announce = null)
    {
        object chip_pref = client_source?.prefs?.read_preference(typeof(datum_preference_choiced_chipped));
        if (chip_pref == null)
            return await base.add_to_holder(new_holder, quirk_transfer, client_source, unique, announce);
        installed_chip_path = (GLOB.quirk_chipped_choice[chip_pref] is var chosen && Dm.truthy(chosen) ? chosen : GLOB.quirk_chipped_choice[pick(GLOB.quirk_chipped_choice)]) as Type;
        gain_text = span_notice(I18n.T("The [] in your head buzzes with knowledge.", Dm.initial(installed_chip_path, (obj_item_skillchip p) => p.name)));
        lose_text = span_notice(I18n.T("You stop feeling the chip inside your head."));
        return await base.add_to_holder(new_holder, quirk_transfer, client_source, unique, announce);
    }

    // tg: code/datums/quirks/positive_quirks/chipped.dm:31
    public override async DmTask add_unique(client client_source = null)
    {
        if (!iscarbon(quirk_holder))
            return;
        // without a client's preference tg makes a chip of a null path here and runtimes; the port gives no chip
        if (installed_chip_path == null)
            return;
        var quirk_holder_carbon = (mob_living_carbon)quirk_holder;
        installed_chip = Dm.@new(installed_chip_path) as obj_item_skillchip;
        await quirk_holder_carbon.implant_skillchip(installed_chip, force: TRUE);
        await installed_chip.try_activate_skillchip(silent: FALSE, force: TRUE);
    }

    // tg: code/datums/quirks/positive_quirks/chipped.dm:40
    public override async DmTask remove(params object[] __extra)
    {
        QDEL_NULL(ref installed_chip);
        await base.remove(__extra);
    }
}
