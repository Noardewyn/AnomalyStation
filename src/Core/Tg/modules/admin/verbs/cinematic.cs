// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/cinematic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

// tg: code/modules/admin/verbs/cinematic.dm:1  ADMIN_VERB(cinematic, R_FUN, "Cinematic", ...)
public partial class datum_admin_verb_cinematic : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // sort_list(subtypesof(/datum/cinematic), cmp_typepaths_asc): by the path's text
        DmList choices = Dm.list();
        var types = new List<Type>();
        // a cinematic whose play_cinematic is not translated would blank every screen and play nothing: it is not offered
        foreach (Type cinematic_type in Dm.each_cast<Type>(subtypesof(typeof(datum_cinematic))))
            if (!Attribute.IsDefined(cinematic_type, typeof(DmGeneratedOnlyAttribute), inherit: false))
                types.Add(cinematic_type);
        types.Sort((a, b) => string.CompareOrdinal(Dm.text("[]", a), Dm.text("[]", b)));
        foreach (Type cinematic_type in types)
            Dm.append(choices, cinematic_type);
        var choice = await tgui_input_list(user, "Chose a cinematic to play to everyone in the server.", "Choose Cinematic", choices) as Type;
        if (choice == null || !ispath(choice, typeof(datum_cinematic)))
            return;
        await play_cinematic(choice, world);
    }
}
