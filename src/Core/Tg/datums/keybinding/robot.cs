// Translated from tgstation (snapshot 1d99bd7f): code/datums/keybinding/robot.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var blocks are generated (types-converter.md 3.2).

// tg: code/datums/keybinding/robot.dm:5
public partial class datum_keybinding_robot : datum_keybinding
{
    // tg: code/datums/keybinding/robot.dm:5
    public override object can_use(client user = null)
    {
        return Dm.num(iscyborg(user.mob));
    }
}

// tg: code/datums/keybinding/robot.dm:15
public partial class datum_keybinding_robot_moduleone : datum_keybinding_robot
{
    // tg: code/datums/keybinding/robot.dm:15
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        mob_living_silicon_robot R = user.mob as mob_living_silicon_robot;
        R.toggle_module(1);
        return TRUE;
    }
}

// tg: code/datums/keybinding/robot.dm:30
public partial class datum_keybinding_robot_moduletwo : datum_keybinding_robot
{
    // tg: code/datums/keybinding/robot.dm:30
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        mob_living_silicon_robot R = user.mob as mob_living_silicon_robot;
        R.toggle_module(2);
        return TRUE;
    }
}

// tg: code/datums/keybinding/robot.dm:45
public partial class datum_keybinding_robot_modulethree : datum_keybinding_robot
{
    // tg: code/datums/keybinding/robot.dm:45
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        mob_living_silicon_robot R = user.mob as mob_living_silicon_robot;
        R.toggle_module(3);
        return TRUE;
    }
}

// tg: code/datums/keybinding/robot.dm:60
public partial class datum_keybinding_robot_unequip_module : datum_keybinding_robot
{
    // tg: code/datums/keybinding/robot.dm:60
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        mob_living_silicon_robot R = user.mob as mob_living_silicon_robot;
        await R.uneq_active();
        return TRUE;
    }
}

// tg: code/datums/keybinding/robot.dm:76
public partial class datum_keybinding_robot_undeploy : datum_keybinding_robot
{
    // tg: code/datums/keybinding/robot.dm:76
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        // tg's var/mob/living/silicon/robot/shell is a typed reference, not a check: any robot made a shell has shell = TRUE
        mob_living_silicon_robot our_shell = user.mob as mob_living_silicon_robot;
        //We make sure our shell is actually a shell
        if (!Dm.truthy(our_shell.shell))
            return dot;
        await our_shell.undeploy();
        return TRUE;
    }
}
