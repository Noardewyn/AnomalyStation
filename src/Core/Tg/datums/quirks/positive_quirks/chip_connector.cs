// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/chip_connector.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/chip_connector.dm:1
public partial class datum_quirk_chip_connector : datum_quirk
{
    // tg: code/datums/quirks/positive_quirks/chip_connector.dm:12
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        // /datum/quirk/chipped::mail_goodies: the port's initial() does not read a list var, so the chipped quirk's three chips
        // are listed here as tg declares them
        mail_goodies = (DmList)Dm.add(assoc_to_keys(GLOB.quirk_chipped_choice), Dm.list(
            typeof(obj_item_skillchip_matrix_taunt),
            typeof(obj_item_skillchip_big_pointer),
            typeof(obj_item_skillchip_acrobatics)));
    }

    // tg: code/datums/quirks/positive_quirks/chip_connector.dm:16
    public override async DmTask add_unique(client client_source = null)
    {
        await base.add_unique(client_source);
        var carbon_holder = quirk_holder as mob_living_carbon;
        if (!iscarbon(quirk_holder))
            return;
        connector = Dm.@new<obj_item_organ_cyberimp_brain_connector>();
        await connector.Insert(carbon_holder, special: TRUE);
    }

    // tg: code/datums/quirks/positive_quirks/chip_connector.dm:24
    public override DmTask post_add()
    {
        to_chat(quirk_holder, span_bolddanger(desc)); // efficiency is clever laziness
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/positive_quirks/chip_connector.dm:27
    public override DmTask remove(params object[] __extra)
    {
        qdel(connector);
        return DmTask.CompletedTask;
    }
}
