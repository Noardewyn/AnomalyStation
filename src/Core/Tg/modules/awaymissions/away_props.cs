// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/away_props.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the mappers' invisible props of the away missions and ruins (the one-way field, the wind, the path blocker, the
// player-only barrier and the invisible wall) and the pit grate a button opens. The var blocks are generated.

// tg: code/modules/awaymissions/away_props.dm:1
public partial class obj_effect_oneway : obj_effect
{
    // tg: code/modules/awaymissions/away_props.dm:9
    public override async DmTask<object> CanAllowThrough(atom_movable mover = null, object border_dir = null)
    {
        object dot = await base.CanAllowThrough(mover, border_dir);
        return Dm.truthy(dot) && (Dm.eq(REVERSE_DIR(Dm.num(border_dir)), dir) || get_turf(mover) == get_turf(this)) ? TRUE : FALSE;
    }
}

// tg: code/modules/awaymissions/away_props.dm:14
public partial class obj_effect_wind : obj_effect
{
    // tg: code/modules/awaymissions/away_props.dm:22
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        START_PROCESSING(SSobj, this);
        return dot;
    }

    // tg: code/modules/awaymissions/away_props.dm:26
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (get_turf(this) is turf_open T)
            T.consider_pressure_difference(get_step(T, dir) as turf, strength);
        return null;
    }
}

//Keep these rare due to cost of doing these checks
// tg: code/modules/awaymissions/away_props.dm:32
public partial class obj_effect_path_blocker : obj_effect
{
    // tg: code/modules/awaymissions/away_props.dm:41
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (Dm.truthy(blocked_types.len))
            blocked_types = typecacheof(blocked_types) as DmList;
        return dot;
    }

    // tg: code/modules/awaymissions/away_props.dm:46
    public override async DmTask<object> CanAllowThrough(atom_movable mover = null, object border_dir = null)
    {
        await base.CanAllowThrough(mover, border_dir);
        if (Dm.truthy(blocked_types.len))
        {
            DmList mover_contents = mover.get_all_contents() as DmList;
            foreach (atom_movable thing in Dm.each<atom_movable>(mover_contents))
            {
                if (Dm.truthy(blocked_types[thing.type]))
                    return reverse;
            }
        }
        return Dm.truthy(reverse) ? FALSE : TRUE;
    }
}

// tg: code/modules/awaymissions/away_props.dm:56
public partial class obj_structure_pitgrate : obj_structure
{
    // tg: code/modules/awaymissions/away_props.dm:67
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        RegisterSignal(SSdcs, COMSIG_GLOB_BUTTON_PRESSED, nameof(OnButtonPressed));
        if (Dm.truthy(hidden))
            update_openspace();
        return dot;
    }

    // tg: code/modules/awaymissions/away_props.dm:73
    [SignalHandler]
    public virtual void OnButtonPressed(datum source = null, obj_machinery_button button = null)
    {
        if (Dm.eq(button.id, id)) //No range checks because this is admin abuse mostly.
            toggle();
    }

    // tg: code/modules/awaymissions/away_props.dm:79
    public virtual void update_openspace()
    {
        if (get_turf(this) is not turf_open_openspace T)
            return;
        //Simple way to keep plane conflicts away, could probably be upgraded to something less nuclear with 513
        if (!Dm.truthy(open))
            T.SetInvisibility(INVISIBILITY_MAXIMUM, id: type);
        else
            T.RemoveInvisibility(type);
    }

    // tg: code/modules/awaymissions/away_props.dm:88
    public virtual void toggle()
    {
        open = Dm.truthy(open) ? FALSE : TRUE;
        float talpha;
        if (Dm.truthy(open))
        {
            talpha = 0;
            Dm.mask(ref obj_flags, Dm.bitnot(Dm.bitor(BLOCK_Z_OUT_DOWN, BLOCK_Z_IN_UP)));
        }
        else
        {
            talpha = 255;
            Dm.combine(ref obj_flags, Dm.bitor(BLOCK_Z_OUT_DOWN, BLOCK_Z_IN_UP));
        }
        SET_PLANE_IMPLICIT(this, ABOVE_LIGHTING_PLANE); //What matters it's one above openspace, so our animation is not dependant on what's there. Up to revision with 513
        layer = ABOVE_NORMAL_TURF_LAYER;
        animate(this, Dm.named("alpha", talpha), Dm.named("time", 10));
        _addtimer(Dm.@new<datum_callback>(this, nameof(reset_plane)), 1 * SECONDS, file: "code/modules/awaymissions/away_props.dm", line: 101);
        if (Dm.truthy(hidden))
            update_openspace();
        turf T = get_turf(this) as turf;
        foreach (atom_movable AM in Dm.each<atom_movable>(T))
        {
            if (!Dm.truthy(AM.currently_z_moving))
                Waiting.Detach(T.zFall(AM));
        }
    }

    // tg: code/modules/awaymissions/away_props.dm:109
    public virtual void reset_plane()
    {
        SET_PLANE_IMPLICIT(this, FLOOR_PLANE);
        layer = BELOW_CATWALK_LAYER;
    }

    // tg: code/modules/awaymissions/away_props.dm:113
    public override object Destroy(float? force = null)
    {
        if (Dm.truthy(hidden))
        {
            open = TRUE;
            update_openspace();
        }
        return base.Destroy(force);
    }
}

/// only player mobs (has ckey) may pass, reverse for the opposite
// tg: code/modules/awaymissions/away_props.dm:126
public partial class obj_effect_playeronly_barrier : obj_effect
{
    // tg: code/modules/awaymissions/away_props.dm:136
    public override async DmTask<object> CanAllowThrough(atom_movable mover = null, object border_dir = null)
    {
        await base.CanAllowThrough(mover, border_dir);
        if (mover is not mob_living living_mover)
            return null;
        return (living_mover.ckey == null) == Dm.truthy(reverse) ? TRUE : FALSE;
    }
}

// tg: code/modules/awaymissions/away_props.dm:142
public partial class obj_effect_invisible_wall : obj_effect
{
    // tg: code/modules/awaymissions/away_props.dm:151
    public override async DmTask<object> CanAllowThrough(atom_movable mover = null, object border_dir = null)
    {
        await base.CanAllowThrough(mover, border_dir);
        return FALSE; // NO
    }
}
