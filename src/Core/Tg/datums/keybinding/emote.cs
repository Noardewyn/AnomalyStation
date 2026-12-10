// Translated from tgstation (snapshot 1d99bd7f): code/datums/keybinding/emote.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. init_emote_keybinds (_globalvars/lists/keybindings.dm:22) makes one per emote key at world start; the emote
// wheel presses the one of its key (ClientSeam.Emote).

// tg: code/datums/keybinding/emote.dm:1
public partial class datum_keybinding_emote : datum_keybinding
{
    // tg: code/datums/keybinding/emote.dm:7
    public virtual void link_to_emote(Type faketype = null) // a typepath (rules 3.4)
    {
        hotkey_keys = Dm.list(UNBOUND_KEY);
        classic_keys = Dm.list(UNBOUND_KEY);
        emote_key = Dm.initial(faketype, (datum_emote p) => p.key);
        name = Dm.initial(faketype, (datum_emote p) => p.key);
        full_name = capitalize(Dm.initial(faketype, (datum_emote p) => p.key));
    }

    // tg: code/datums/keybinding/emote.dm:14
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        return await user.mob.emote(emote_key, intentional: TRUE);
    }
}
