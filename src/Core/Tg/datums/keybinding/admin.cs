// Translated from tgstation (snapshot 1d99bd7f): code/datums/keybinding/admin.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var blocks are generated (types-converter.md 3.2).

// tg: code/datums/keybinding/admin.dm:5
public partial class datum_keybinding_admin : datum_keybinding
{
    // tg: code/datums/keybinding/admin.dm:5
    public override object can_use(client user = null)
    {
        return Dm.truthy(user.holder) ? TRUE : FALSE;
    }
}

// tg: code/datums/keybinding/admin.dm:22
public partial class datum_keybinding_admin_admin_ghost : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:22
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_admin_ghost));
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:36
public partial class datum_keybinding_admin_jump_to_ghost : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:36
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_jump_to_ghost));
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:50
public partial class datum_keybinding_admin_player_panel_new : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:50
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await user.holder.player_panel_new();
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:64
public partial class datum_keybinding_admin_toggle_buildmode_self : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:64
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_build_mode_self));
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:78
public partial class datum_keybinding_admin_stealthmode : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:78
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_stealth));
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:92
public partial class datum_keybinding_admin_invisimin : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:92
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_invisimin));
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:106
public partial class datum_keybinding_admin_deadsay : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:106
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await user.get_dead_say();
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:120
public partial class datum_keybinding_admin_deadmin : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:120
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_deadmin));
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:134
public partial class datum_keybinding_admin_readmin : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:134
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        user.readmin();
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:148
public partial class datum_keybinding_admin_view_tags : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:148
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_display_tags));
        return TRUE;
    }
}

// tg: code/datums/keybinding/admin.dm:162
public partial class datum_keybinding_admin_admin_verb_panel : datum_keybinding_admin
{
    // tg: code/datums/keybinding/admin.dm:162
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_admin_verb_panel));
        return TRUE;
    }
}
