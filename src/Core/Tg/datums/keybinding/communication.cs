// Translated from tgstation (snapshot 1d99bd7f): code/datums/keybinding/communication.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var blocks are generated (types-converter.md 3.2). DEVIATION(DV1320): each channel's key opens BYOND's say
// box or tg's say modal in the skin (winset); the port's client opens its own chat input on its key, so on the server the press is
// the signal alone.

// tg: code/datums/keybinding/communication.dm:10
public partial class datum_keybinding_client_communication_say : datum_keybinding_client_communication
{
    // tg: code/datums/keybinding/communication.dm:10
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        // tg: :13-17  if(!user.prefs.read_preference(/datum/preference/toggle/tgui_input)) { winset(user, null, "command=[VERB_SAY]"); return TRUE }
        // winset(user, null, "command=[user.tgui_say_create_open_command(SAY_CHANNEL)];"); winset(user, SKIN_TGUISAY_BROWSER, "focus=true")
        return TRUE;
    }
}

// tg: code/datums/keybinding/communication.dm:27
public partial class datum_keybinding_client_communication_radio : datum_keybinding_client_communication
{
    // tg: code/datums/keybinding/communication.dm:27
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        // tg: :30-34  if(!user.prefs.read_preference(/datum/preference/toggle/tgui_input)) { winset(user, null, "command=[VERB_SAY]"); return TRUE }
        // winset(user, null, "command=[user.tgui_say_create_open_command(RADIO_CHANNEL)]"); winset(user, SKIN_TGUISAY_BROWSER, "focus=true")
        return TRUE;
    }
}

// tg: code/datums/keybinding/communication.dm:44
public partial class datum_keybinding_client_communication_ooc : datum_keybinding_client_communication
{
    // tg: code/datums/keybinding/communication.dm:44
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        // tg: :47-51  if(!user.prefs.read_preference(/datum/preference/toggle/tgui_input)) { winset(user, null, "command=[VERB_OOC]"); return TRUE }
        // winset(user, null, "command=[user.tgui_say_create_open_command(OOC_CHANNEL)]"); winset(user, SKIN_TGUISAY_BROWSER, "focus=true")
        return TRUE;
    }
}

// tg: code/datums/keybinding/communication.dm:61
public partial class datum_keybinding_client_communication_me : datum_keybinding_client_communication
{
    // tg: code/datums/keybinding/communication.dm:61
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        // tg: :64-68  if(!user.prefs.read_preference(/datum/preference/toggle/tgui_input)) { winset(user, null, "command=[VERB_ME]"); return TRUE }
        // winset(user, null, "command=[user.tgui_say_create_open_command(ME_CHANNEL)]"); winset(user, SKIN_TGUISAY_BROWSER, "focus=true")
        return TRUE;
    }
}

// tg: code/datums/keybinding/communication.dm:79
public partial class datum_keybinding_client_communication_pray : datum_keybinding_client_communication
{
    // tg: code/datums/keybinding/communication.dm:79
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        // tg: :82-86  if(!user.prefs.read_preference(/datum/preference/toggle/tgui_input)) { winset(user, null, "command=[VERB_PRAY]"); return TRUE }
        // winset(user, null, "command=[user.tgui_say_create_open_command(PRAY_CHANNEL)];"); winset(user, SKIN_TGUISAY_BROWSER, "focus=true")
        return TRUE;
    }
}
