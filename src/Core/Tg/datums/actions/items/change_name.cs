// Translated from tgstation (snapshot 1d99bd7f): code/datums/actions/items/change_name.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the button that renames its owner (the horrific necktie's spirits). The var block is generated (D111).

// tg: code/datums/actions/items/change_name.dm:1
public partial class datum_action_innate_change_name : datum_action_innate
{
    // tg: code/datums/actions/items/change_name.dm:5
    public override async DmTask<object> Activate()
    {
        object new_name = reject_bad_name(await tgui_input_text(usr, I18n.T("Enter a new name."), I18n.T("Renaming"), Dm.initial(owner, nameof(atom.name))), allow_numbers: TRUE, max_length: MAX_NAME_LEN, cap_after_symbols: FALSE);
        if (!Dm.truthy(new_name))
            return FALSE;

        await (owner as mob).fully_replace_character_name(owner.name, new_name);
        return TRUE;
    }
}
