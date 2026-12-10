// Translated from tgstation (snapshot 1d99bd7f): code/datums/keybinding/client.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var blocks are generated (types-converter.md 3.2). DEVIATION(DV1320): what tg does in BYOND's skin (the
// screenshot, the fullscreen window) the port's client does itself on its own key.

// tg: code/datums/keybinding/client.dm:13
public partial class datum_keybinding_client_admin_help : datum_keybinding_client
{
    // tg: code/datums/keybinding/client.dm:13
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        user.adminhelp();
        return TRUE;
    }
}

// tg: code/datums/keybinding/client.dm:29
public partial class datum_keybinding_client_screenshot : datum_keybinding_client
{
    // tg: code/datums/keybinding/client.dm:29
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        to_chat(user, span_notice(I18n.T("Screenshot saved in 'BYOND/screenshots' folder.")));
        //This is dealt by BYOND. Keeping this here in case that ever changes, though this command doesn't actually work when manually called.
        //winset(user, null, "command=.screenshot auto")
        return TRUE;
    }
}

// tg: code/datums/keybinding/client.dm:46
public partial class datum_keybinding_client_screenshot_loc : datum_keybinding_client
{
    // tg: code/datums/keybinding/client.dm:46
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        //This is dealt by BYOND. Keeping this here in case that ever changes.
        //winset(user, null, "command=.screenshot")
        return TRUE;
    }
}

// tg: code/datums/keybinding/client.dm:61
public partial class datum_keybinding_client_toggle_fullscreen : datum_keybinding_client
{
    // tg: code/datums/keybinding/client.dm:61
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        // user.toggle_fullscreen(): the verb (client_procs.dm:1246) only sets BYOND's skin; the port's client makes its own window
        // fullscreen on its key
        return TRUE;
    }
}

// tg: code/datums/keybinding/client.dm:75
public partial class datum_keybinding_client_minimal_hud : datum_keybinding_client
{
    // tg: code/datums/keybinding/client.dm:75
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;

        if (Dm.truthy(user.mob.hud_used))
        {
            await user.mob.hud_used.show_hud(); //Shows the next hud preset
            to_chat(user, span_info(I18n.T("Switched HUD mode. Press F12 to toggle.")));
        }
        else
            to_chat(user, span_warning(I18n.T("This mob type does not use a HUD.")));

        return TRUE;
    }
}

// tg: code/datums/keybinding/client.dm:95
public partial class datum_keybinding_client_close_every_ui : datum_keybinding_client
{
    // tg: code/datums/keybinding/client.dm:95
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        SStgui.close_user_uis(user.mob);
        return TRUE;
    }
}
