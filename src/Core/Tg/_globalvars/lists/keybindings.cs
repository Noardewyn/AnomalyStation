// Translated from tgstation (snapshot 1d99bd7f): code/_globalvars/lists/keybindings.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The keybinding datums run on the server; the client's Controls page binds the keys and names the datum
// a key presses (ClientSeam.Keybinding, ClientSeam.Emote).

public static partial class GlobalProcs
{
    /// Creates and sorts all the keybinding datums
    // tg: code/_globalvars/lists/keybindings.dm:2
    public static void init_keybindings()
    {
        foreach (Type KB in Dm.each<Type>(subtypesof(typeof(datum_keybinding))))
        {
            if (!Dm.truthy(Dm.initial(KB, (datum_keybinding p) => p.keybind_signal)) || !Dm.truthy(Dm.initial(KB, (datum_keybinding p) => p.name)))
                continue;
            add_keybinding((datum_keybinding)Dm.@new(KB));
        }
        init_emote_keybinds();
    }

    /// Adds an instanced keybinding to the global tracker
    // tg: code/_globalvars/lists/keybindings.dm:11
    public static void add_keybinding(datum_keybinding instance = null)
    {
        GLOB.keybindings_by_name[instance.name] = instance;

        // Hotkey
        if (Dm.truthy(LAZYLEN(instance.hotkey_keys)))
        {
            foreach (object bound_key in Dm.each(instance.hotkey_keys))
            {
                // LAZYADD(GLOB.default_hotkeys[instance.name], ...) (__HELPERS/_lists.dm:62), expanded inline: a list element takes no ref
                DmList keys = GLOB.default_hotkeys[instance.name] as DmList;
                if (!Dm.truthy(keys))
                    keys = Dm.list();
                if (Dm.eq(bound_key, UNBOUND_KEY))
                    Dm.append(ref keys, Dm.list());
                else
                    Dm.append(ref keys, Dm.list(bound_key));
                GLOB.default_hotkeys[instance.name] = keys;
            }
        }
    }

    // tg: code/_globalvars/lists/keybindings.dm:22
    public static void init_emote_keybinds()
    {
        foreach (Type i in Dm.each<Type>(valid_subtypesof(typeof(datum_emote))))
        {
            Type faketype = i;
            if (!Dm.truthy(Dm.initial(faketype, (datum_emote p) => p.key)))
                continue;
            datum_keybinding_emote emote_kb = Dm.@new<datum_keybinding_emote>();
            emote_kb.link_to_emote(faketype);
            add_keybinding(emote_kb);
        }
    }
}
