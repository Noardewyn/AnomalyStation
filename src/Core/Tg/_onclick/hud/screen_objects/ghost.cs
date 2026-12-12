// Translated from tgstation (snapshot 1d99bd7f): code/_onclick/hud/screen_objects/ghost.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The ghost button's hover flick, the Re-enter Corpse, Orbit and Teleport buttons and the scanner and HUD toggle
// boxes are here; the spawners, DNR, settings and minigames buttons sit with their windows (datums/spawners_menu.cs,
// mob/dead/observer/ghost_menu.cs, datums/minigames_menu.cs).

// tg: code/_onclick/hud/screen_objects/ghost.dm:1
[DmPath("/atom/movable/screen/ghost")]
public partial class atom_movable_screen_ghost : atom_movable_screen
{
    // tg: code/_onclick/hud/screen_objects/ghost.dm:5
    public override async DmTask MouseEntered(object location = null, object control = null, object @params = null)
    {
        await base.MouseEntered(location, control, @params);
        flick(Dm.add(icon_state, "_anim"), this);
    }
}

// tg: code/_onclick/hud/screen_objects/ghost.dm:19
[DmPath("/atom/movable/screen/ghost/orbit")]
public partial class atom_movable_screen_ghost_orbit : atom_movable_screen_ghost
{
    // tg: code/_onclick/hud/screen_objects/ghost.dm:24
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        await GLOB.orbit_menu.show(usr);
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/ghost.dm:26
[DmPath("/atom/movable/screen/ghost/reenter_corpse")]
public partial class atom_movable_screen_ghost_reenter_corpse : atom_movable_screen_ghost
{
    // tg: code/_onclick/hud/screen_objects/ghost.dm:31
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        mob_dead_observer G = usr as mob_dead_observer;
        G.reenter_corpse();
        await DmTask.CompletedTask;
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/ghost.dm:45
[DmPath("/atom/movable/screen/ghost/teleport")]
public partial class atom_movable_screen_ghost_teleport : atom_movable_screen_ghost
{
    // tg: code/_onclick/hud/screen_objects/ghost.dm:50
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        mob_dead_observer G = usr as mob_dead_observer;
        G.dead_tele();
        await DmTask.CompletedTask;
        return null;
    }
}

// tg: code/_onclick/hud/screen_objects/ghost.dm:74
// The ghost HUD's small toggle boxes (the scanners, ghost vision, the data HUDs, the t-ray view and the darkness level): the box
// is "smallbox", "smallbox_active" while its flag is on, with the toggle's own picture as an overlay. The subtypes only set vars.
public partial class atom_movable_screen_ghost_hudbox : atom_movable_screen_ghost
{
    // tg: code/_onclick/hud/screen_objects/ghost.dm:82
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        Dm.combine(ref dot, hud_icon_state);
        return dot;
    }

    // tg: code/_onclick/hud/screen_objects/ghost.dm:86
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        object dot = await base.update_icon_state(__extra);
        mob_dead_observer observer = hud?.mymob as mob_dead_observer;
        if (!istype(observer, typeof(mob_dead_observer)))
            return dot;

        icon_state = Dm.text("smallbox[]", Dm.truthy(is_active(observer)) ? "_active" : "");
        return dot;
    }

    // tg: code/_onclick/hud/screen_objects/ghost.dm:94
    public virtual object is_active(mob_dead_observer observer = null) => Dm.bitand(observer.ghost_hud_flags, relevant_flag);

    // tg: code/_onclick/hud/screen_objects/ghost.dm:97
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        mob_dead_observer observer = usr as mob_dead_observer;
        switch (Dm.num(relevant_flag))
        {
            case GHOST_DARKNESS_LEVEL:
                observer.toggle_darkness();
                break;
            case GHOST_TRAY:
                observer.tray_view();
                break;
            default:
                observer.toggle_ghost_hud_flag(relevant_flag);
                break;
        }

        update_appearance(UPDATE_ICON);
        await DmTask.CompletedTask;
        return null;
    }
}
