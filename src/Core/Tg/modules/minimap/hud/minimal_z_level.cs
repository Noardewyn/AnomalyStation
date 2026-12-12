// Translated from tgstation (snapshot 1d99bd7f): code/modules/minimap/hud/minimal_z_level.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The minimap display's floor indicator and its up and down buttons (the client's minimap window shows them, MinimapSeam.Display).

public partial class atom_movable_screen_minimap_z_indicator : atom_movable_screen
{
    // tg: code/modules/minimap/hud/minimal_z_level.dm:6
    [DmParams("mapload", "hud_owner")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        datum_hud hud_owner = Dm.arg<datum_hud>(__extra, 0);
        object dot = base.Initialize(mapload, __extra);
        if (hud_owner.mymob != null)
        {
            RegisterSignal(hud_owner.mymob, COMSIG_MOVABLE_Z_CHANGED, nameof(on_z_level_change));
            RegisterSignal(hud_owner.mymob, COMSIG_MINIMAP_CHANGE_Z_LEVEL, nameof(on_minimap_change_request));
            turf current_turf = get_turf(hud_owner.mymob);
            on_z_level_change(null, current_turf, FALSE);
        }
        return dot;
    }

    ///sets the currently indicated relative floor
    // tg: code/modules/minimap/hud/minimal_z_level.dm:15
    [SignalHandler]
    public virtual void on_z_level_change(object old_turf = null, object new_turf = null, object same_z_layer = null)
    {
        // tg's handler takes the signal's source as old_turf and its old turf as new_turf (COMSIG_MOVABLE_Z_CHANGED sends the mover first):
        // kept, so a move between levels reads the level that was left
        object used_z = get_displayed_z_level(new_turf as turf);
        set_floor_text(used_z);
    }

    // tg: code/modules/minimap/hud/minimal_z_level.dm:20
    [SignalHandler]
    public virtual void on_minimap_change_request(mob hud_owner = null, object new_z_change = null)
    {
        atom_movable_screen_minimap_display current_display = hud?.screen_objects[HUD_TAC_MINIMAP] as atom_movable_screen_minimap_display;
        if (current_display == null)
        {
            turf current_turf = get_turf(hud_owner);
            on_z_level_change(null, current_turf, FALSE);
            return;
        }
        object current_z = current_display.get_viewed_z_level();
        if (current_z == null)
            return;
        object requested_z = current_display.get_clamped_connected_z(Dm.num(current_z) + Dm.num(new_z_change), current_z);
        set_floor_text(requested_z);
    }

    // tg: code/modules/minimap/hud/minimal_z_level.dm:33
    public virtual object get_displayed_z_level(turf current_turf = null)
    {
        atom_movable_screen_minimap_display current_display = hud?.screen_objects[HUD_TAC_MINIMAP] as atom_movable_screen_minimap_display;
        if (current_display?.fixed_z_level != null)
            return current_display.minimap?.z;
        return current_turf?.z;
    }

    // tg: code/modules/minimap/hud/minimal_z_level.dm:39
    public virtual void set_floor_text(object used_z = null)
    {
        if (used_z == null)
            return;
        float bottom_z = Dm.num(used_z);
        while (Dm.truthy((SSmapping.multiz_levels?[bottom_z] as DmList)?[Z_LEVEL_DOWN])) // just keep going down
            bottom_z--;
        string text = Dm.text("Floor<br/>[]", (Dm.num(used_z) - bottom_z) + 1);
        maptext = MAPTEXT_TINY_UNICODE(Dm.text("<div align='center' valign='middle' style='position:relative; top:0px; left:0px'>[]</div>", text));
    }
}

public partial class atom_movable_screen_minimap_z_up : atom_movable_screen
{
    // tg: code/modules/minimap/hud/minimal_z_level.dm:55
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        flick("uppressed", this);
        hud.mymob.SEND_SIGNAL(COMSIG_MINIMAP_CHANGE_Z_LEVEL, Dm.list(hud.mymob, 1)); // +1 z level
        return null;
    }
}

public partial class atom_movable_screen_minimap_z_down : atom_movable_screen
{
    // tg: code/modules/minimap/hud/minimal_z_level.dm:66
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        flick("downpressed", this);
        hud.mymob.SEND_SIGNAL(COMSIG_MINIMAP_CHANGE_Z_LEVEL, Dm.list(hud.mymob, -1)); // -1 z level
        return null;
    }
}
