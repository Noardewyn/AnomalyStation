// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/effects/spawners/structure.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/*
Because mapping is already tedious enough this spawner let you spawn generic
"sets" of objects rather than having to make the same object stack again and
again.
*/

// PARTIAL: the structure spawner, the window spawner, the hollow window spawners (end, middle and directional of each material,
// which pick their spawn_list by dir in their own Initialize) and the flipped table spawner translated. The var blocks are generated.

// tg: code/game/objects/effects/spawners/structure.dm:7
public partial class obj_effect_spawner_structure : obj_effect_spawner
{
    // tg: code/game/objects/effects/spawners/structure.dm:11
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = null;
        dot = base.Initialize(mapload, __extra);
        foreach (object spawn_type in Dm.each(spawn_list))
            Dm.@new((Type)spawn_type, loc);
        return dot;
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:18
public partial class obj_effect_spawner_structure_window : obj_effect_spawner_structure
{
    // tg: code/game/objects/effects/spawners/structure.dm:26
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = null;
        dot = base.Initialize(mapload, __extra);

        turf current_turf = loc as turf;
        current_turf.rcd_memory = RCD_MEMORY_WINDOWGRILLE;
        return dot;
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:37
public partial class obj_effect_spawner_structure_window_hollow_end : obj_effect_spawner_structure_window_hollow
{
    // tg: code/game/objects/effects/spawners/structure.dm:40
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_spawner_directional_north), typeof(obj_structure_window_spawner_directional_east), typeof(obj_structure_window_spawner_directional_west));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window), typeof(obj_structure_window_spawner_directional_north), typeof(obj_structure_window_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window), typeof(obj_structure_window_spawner_directional_east), typeof(obj_structure_window_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window), typeof(obj_structure_window_spawner_directional_north), typeof(obj_structure_window_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:52
public partial class obj_effect_spawner_structure_window_hollow_middle : obj_effect_spawner_structure_window_hollow
{
    // tg: code/game/objects/effects/spawners/structure.dm:55
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window), typeof(obj_structure_window_spawner_directional_north));
                break;
            case EAST:
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_spawner_directional_east), typeof(obj_structure_window_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:63
public partial class obj_effect_spawner_structure_window_hollow_directional : obj_effect_spawner_structure_window_hollow
{
    // tg: code/game/objects/effects/spawners/structure.dm:66
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_spawner_directional_north));
                break;
            case NORTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_spawner_directional_north), typeof(obj_structure_window_spawner_directional_east));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_spawner_directional_east));
                break;
            case SOUTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window), typeof(obj_structure_window_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window));
                break;
            case SOUTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window), typeof(obj_structure_window_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_spawner_directional_west));
                break;
            case NORTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_spawner_directional_north), typeof(obj_structure_window_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:98
public partial class obj_effect_spawner_structure_window_hollow_reinforced_end : obj_effect_spawner_structure_window_hollow_reinforced
{
    // tg: code/game/objects/effects/spawners/structure.dm:101
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_spawner_directional_north), typeof(obj_structure_window_reinforced_spawner_directional_east), typeof(obj_structure_window_reinforced_spawner_directional_west));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced), typeof(obj_structure_window_reinforced_spawner_directional_north), typeof(obj_structure_window_reinforced_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced), typeof(obj_structure_window_reinforced_spawner_directional_east), typeof(obj_structure_window_reinforced_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced), typeof(obj_structure_window_reinforced_spawner_directional_north), typeof(obj_structure_window_reinforced_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:113
public partial class obj_effect_spawner_structure_window_hollow_reinforced_middle : obj_effect_spawner_structure_window_hollow_reinforced
{
    // tg: code/game/objects/effects/spawners/structure.dm:116
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced), typeof(obj_structure_window_reinforced_spawner_directional_north));
                break;
            case EAST:
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_spawner_directional_east), typeof(obj_structure_window_reinforced_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:124
public partial class obj_effect_spawner_structure_window_hollow_reinforced_directional : obj_effect_spawner_structure_window_hollow_reinforced
{
    // tg: code/game/objects/effects/spawners/structure.dm:127
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_spawner_directional_north));
                break;
            case NORTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_spawner_directional_north), typeof(obj_structure_window_reinforced_spawner_directional_east));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_spawner_directional_east));
                break;
            case SOUTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced), typeof(obj_structure_window_reinforced_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced));
                break;
            case SOUTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced), typeof(obj_structure_window_reinforced_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_spawner_directional_west));
                break;
            case NORTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_spawner_directional_north), typeof(obj_structure_window_reinforced_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:185
public partial class obj_effect_spawner_structure_window_hollow_titanium_end : obj_effect_spawner_structure_window_hollow_titanium
{
    // tg: code/game/objects/effects/spawners/structure.dm:188
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium_spawner_directional_north), typeof(obj_structure_window_reinforced_titanium_spawner_directional_east), typeof(obj_structure_window_reinforced_titanium_spawner_directional_west));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium), typeof(obj_structure_window_reinforced_titanium_spawner_directional_north), typeof(obj_structure_window_reinforced_titanium_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium), typeof(obj_structure_window_reinforced_titanium_spawner_directional_east), typeof(obj_structure_window_reinforced_titanium_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium), typeof(obj_structure_window_reinforced_titanium_spawner_directional_north), typeof(obj_structure_window_reinforced_titanium_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:200
public partial class obj_effect_spawner_structure_window_hollow_titanium_middle : obj_effect_spawner_structure_window_hollow_titanium
{
    // tg: code/game/objects/effects/spawners/structure.dm:203
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium), typeof(obj_structure_window_reinforced_titanium_spawner_directional_north));
                break;
            case EAST:
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium_spawner_directional_east), typeof(obj_structure_window_reinforced_titanium_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:211
public partial class obj_effect_spawner_structure_window_hollow_titanium_directional : obj_effect_spawner_structure_window_hollow_titanium
{
    // tg: code/game/objects/effects/spawners/structure.dm:214
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium_spawner_directional_north));
                break;
            case NORTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium_spawner_directional_north), typeof(obj_structure_window_reinforced_titanium_spawner_directional_east));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium_spawner_directional_east));
                break;
            case SOUTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium), typeof(obj_structure_window_reinforced_titanium_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium));
                break;
            case SOUTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium), typeof(obj_structure_window_reinforced_titanium_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium_spawner_directional_west));
                break;
            case NORTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_titanium_spawner_directional_north), typeof(obj_structure_window_reinforced_titanium_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:262
public partial class obj_effect_spawner_structure_window_hollow_survival_pod_end : obj_effect_spawner_structure_window_hollow_survival_pod
{
    // tg: code/game/objects/effects/spawners/structure.dm:265
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_north), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_east), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_west));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_north), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_east), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_north), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:277
public partial class obj_effect_spawner_structure_window_hollow_survival_pod_middle : obj_effect_spawner_structure_window_hollow_survival_pod
{
    // tg: code/game/objects/effects/spawners/structure.dm:280
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_north));
                break;
            case EAST:
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_east), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:288
public partial class obj_effect_spawner_structure_window_hollow_survival_pod_directional : obj_effect_spawner_structure_window_hollow_survival_pod
{
    // tg: code/game/objects/effects/spawners/structure.dm:291
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_north));
                break;
            case NORTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_north), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_east));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_east));
                break;
            case SOUTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod));
                break;
            case SOUTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_west));
                break;
            case NORTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_north), typeof(obj_structure_window_reinforced_survival_pod_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:324
public partial class obj_effect_spawner_structure_window_hollow_plasma_end : obj_effect_spawner_structure_window_hollow_plasma
{
    // tg: code/game/objects/effects/spawners/structure.dm:327
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma_spawner_directional_north), typeof(obj_structure_window_plasma_spawner_directional_east), typeof(obj_structure_window_plasma_spawner_directional_west));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma), typeof(obj_structure_window_plasma_spawner_directional_north), typeof(obj_structure_window_plasma_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma), typeof(obj_structure_window_plasma_spawner_directional_east), typeof(obj_structure_window_plasma_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma), typeof(obj_structure_window_plasma_spawner_directional_north), typeof(obj_structure_window_plasma_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:339
public partial class obj_effect_spawner_structure_window_hollow_plasma_middle : obj_effect_spawner_structure_window_hollow_plasma
{
    // tg: code/game/objects/effects/spawners/structure.dm:342
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma), typeof(obj_structure_window_plasma_spawner_directional_north));
                break;
            case EAST:
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma_spawner_directional_east), typeof(obj_structure_window_plasma_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:350
public partial class obj_effect_spawner_structure_window_hollow_plasma_directional : obj_effect_spawner_structure_window_hollow_plasma
{
    // tg: code/game/objects/effects/spawners/structure.dm:353
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma_spawner_directional_north));
                break;
            case NORTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma_spawner_directional_north), typeof(obj_structure_window_plasma_spawner_directional_east));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma_spawner_directional_east));
                break;
            case SOUTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma), typeof(obj_structure_window_plasma_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma));
                break;
            case SOUTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma), typeof(obj_structure_window_plasma_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma_spawner_directional_west));
                break;
            case NORTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_plasma_spawner_directional_north), typeof(obj_structure_window_plasma_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:385
public partial class obj_effect_spawner_structure_window_hollow_reinforced_plasma_end : obj_effect_spawner_structure_window_hollow_reinforced_plasma
{
    // tg: code/game/objects/effects/spawners/structure.dm:388
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma_spawner_directional_north), typeof(obj_structure_window_reinforced_plasma_spawner_directional_east), typeof(obj_structure_window_reinforced_plasma_spawner_directional_west));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma), typeof(obj_structure_window_reinforced_plasma_spawner_directional_north), typeof(obj_structure_window_reinforced_plasma_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma), typeof(obj_structure_window_reinforced_plasma_spawner_directional_east), typeof(obj_structure_window_reinforced_plasma_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma), typeof(obj_structure_window_reinforced_plasma_spawner_directional_north), typeof(obj_structure_window_reinforced_plasma_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:400
public partial class obj_effect_spawner_structure_window_hollow_reinforced_plasma_middle : obj_effect_spawner_structure_window_hollow_reinforced_plasma
{
    // tg: code/game/objects/effects/spawners/structure.dm:403
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma), typeof(obj_structure_window_reinforced_plasma_spawner_directional_north));
                break;
            case EAST:
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma_spawner_directional_east), typeof(obj_structure_window_reinforced_plasma_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:411
public partial class obj_effect_spawner_structure_window_hollow_reinforced_plasma_directional : obj_effect_spawner_structure_window_hollow_reinforced_plasma
{
    // tg: code/game/objects/effects/spawners/structure.dm:414
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        switch (dir)
        {
            case NORTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma_spawner_directional_north));
                break;
            case NORTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma_spawner_directional_north), typeof(obj_structure_window_reinforced_plasma_spawner_directional_east));
                break;
            case EAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma_spawner_directional_east));
                break;
            case SOUTHEAST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma), typeof(obj_structure_window_reinforced_plasma_spawner_directional_east));
                break;
            case SOUTH:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma));
                break;
            case SOUTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma), typeof(obj_structure_window_reinforced_plasma_spawner_directional_west));
                break;
            case WEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma_spawner_directional_west));
                break;
            case NORTHWEST:
                spawn_list = Dm.list(typeof(obj_structure_grille), typeof(obj_structure_window_reinforced_plasma_spawner_directional_north), typeof(obj_structure_window_reinforced_plasma_spawner_directional_west));
                break;
        }
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/effects/spawners/structure.dm:446
public partial class obj_effect_spawner_structure_flipped_table : obj_effect_spawner_structure
{
    // tg: code/game/objects/effects/spawners/structure.dm:453
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = null;
        dot = base.Initialize(mapload, __extra);
        obj_structure_table table_to_flip = Dm.@new(table_to_spawn, loc) as obj_structure_table;
        table_to_flip.dir = dir;
        RegisterSignal(table_to_flip, COMSIG_ATOM_SMOOTHED_ICON, nameof(on_icon_smoothed));
        return dot;
    }

    /// The flip_table() proc HAS to be run after smooth_icon() is completed or else we will get runtimes.
    // tg: code/game/objects/effects/spawners/structure.dm:460
    [SignalHandler]
    public virtual void on_icon_smoothed(obj_structure_table table_to_flip = null)
    {
        Waiting.NoSleep(table_to_flip.flip_table(table_to_flip.dir));
        UnregisterSignal(table_to_flip, COMSIG_ATOM_SMOOTHED_ICON);
    }
}
