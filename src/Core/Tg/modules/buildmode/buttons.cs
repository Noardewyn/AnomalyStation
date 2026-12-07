// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/buttons.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The buttons are screen objects of the admin's client; a click on one reaches its Click (the client sends the screen object's
// id with the mouse button), and each one first asks the build mode whether its client may still build (DEVIATION(DV1013)).

// tg: code/modules/buildmode/buttons.dm:1
public partial class atom_movable_screen_buildmode : atom_movable_screen
{
    // tg: code/modules/buildmode/buttons.dm:8
    [DmParams("bld")]
    public override DmTask New(params object[] __extra)
    {
        bd = Dm.arg<datum_buildmode>(__extra, 0);
        return base.New();
    }

    // tg: code/modules/buildmode/buttons.dm:12
    public override object Destroy(float? force = null)
    {
        bd = null;
        return base.Destroy(force);
    }

    /// <summary>Whether this button's build mode is there and its client may still build.</summary>
    protected bool allowed() => bd != null && !QDELETED(bd) && bd.still_allowed();
}

// tg: code/modules/buildmode/buttons.dm:17
public partial class atom_movable_screen_buildmode_mode : atom_movable_screen_buildmode
{
    // tg: code/modules/buildmode/buttons.dm:22
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (!allowed())
            return TRUE;
        DmList modifiers = params2list(@params);
        if (Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK)))
            bd.toggle_modeswitch();
        else if (Dm.truthy(LAZYACCESS(modifiers, RIGHT_CLICK)))
            await bd.mode.change_settings(usr.client);

        if (!QDELETED(this))
            update_appearance();
        return 1;
    }

    // tg: code/modules/buildmode/buttons.dm:31
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.str(bd.mode.get_button_iconstate());
        return await base.update_icon_state(__extra);
    }
}

// tg: code/modules/buildmode/buttons.dm:36
public partial class atom_movable_screen_buildmode_help : atom_movable_screen_buildmode
{
    // tg: code/modules/buildmode/buttons.dm:41
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (allowed())
            bd.mode.show_help(usr.client);
        await DmTask.CompletedTask;
        return 1;
    }
}

// tg: code/modules/buildmode/buttons.dm:45
public partial class atom_movable_screen_buildmode_bdir : atom_movable_screen_buildmode
{
    // tg: code/modules/buildmode/buttons.dm:50
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        dir = bd.build_dir;
        return await base.update_icon_state(__extra);
    }

    // tg: code/modules/buildmode/buttons.dm:54
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (allowed())
        {
            bd.toggle_dirswitch();
            update_appearance();
        }
        await DmTask.CompletedTask;
        return 1;
    }
}

// used to switch between modes
// tg: code/modules/buildmode/buttons.dm:59
public partial class atom_movable_screen_buildmode_modeswitch : atom_movable_screen_buildmode
{
    /// <summary>The typepath of the mode this button switches to (tg declares it as a mode instance, and holds a path).</summary>
    public Type modetype;

    // tg: code/modules/buildmode/buttons.dm:63
    [DmParams("bld", "mt")]
    public override DmTask New(params object[] __extra)
    {
        modetype = Dm.arg<Type>(__extra, 1);
        icon_state = Dm.text("buildmode_[]", Dm.initial(modetype, (datum_buildmode_mode p) => p.key));
        name = Dm.str(Dm.initial(modetype, (datum_buildmode_mode p) => p.key));
        return base.New(Dm.arg(__extra, 0));
    }

    // tg: code/modules/buildmode/buttons.dm:69
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (allowed())
            bd.change_mode(modetype);
        await DmTask.CompletedTask;
        return 1;
    }
}

// used to switch between dirs
// tg: code/modules/buildmode/buttons.dm:73
public partial class atom_movable_screen_buildmode_dirswitch : atom_movable_screen_buildmode
{
    // tg: code/modules/buildmode/buttons.dm:77
    [DmParams("bld", "dir")]
    public override DmTask New(params object[] __extra)
    {
        dir = Dm.num(Dm.arg(__extra, 1));
        name = Dm.str(dir2text(dir));
        return base.New(Dm.arg(__extra, 0));
    }

    // tg: code/modules/buildmode/buttons.dm:81
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (allowed())
            bd.change_dir(dir);
        await DmTask.CompletedTask;
        return 1;
    }
}

// tg: code/modules/buildmode/buttons.dm:85
public partial class atom_movable_screen_buildmode_quit : atom_movable_screen_buildmode
{
    // tg: code/modules/buildmode/buttons.dm:90
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (allowed())
            bd.quit();
        await DmTask.CompletedTask;
        return 1;
    }
}

// tg: code/modules/buildmode/buttons.dm:94
public partial class atom_movable_screen_buildmode_preview_item : atom_movable_screen_buildmode
{
}
