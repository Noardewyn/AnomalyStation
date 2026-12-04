// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapping/space_management/space_transition.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the space levels' linkages (a random maze of crosslinked levels, or a grid) and the transition turfs at
// each level's edge that carry whatever crosses them to the neighbouring level.

// tg: code/modules/mapping/space_management/space_transition.dm:1
public partial class datum_space_level : datum
{
    // tg: code/modules/mapping/space_management/space_transition.dm:1
    public virtual void set_linkage(object new_linkage = null)
    {
        linkage = (string)new_linkage;
        if (linkage == SELFLOOPING)
        {
            neigbours = Dm.list(TEXT_NORTH, TEXT_SOUTH, TEXT_EAST, TEXT_WEST);
            foreach (object A in Dm.each(neigbours))
                neigbours[A] = this;
        }
    }

    // tg: code/modules/mapping/space_management/space_transition.dm:8
    public virtual void set_neigbours(DmList L = null)
    {
        foreach (datum_space_transition_point P in Dm.each<datum_space_transition_point>(L))
        {
            if (Dm.eq(P.x, xi))
            {
                if (Dm.eq(P.y, Dm.num(yi) + 1))
                {
                    neigbours[TEXT_NORTH] = P.spl;
                    P.spl.neigbours[TEXT_SOUTH] = this;
                }
                else if (Dm.eq(P.y, Dm.num(yi) - 1))
                {
                    neigbours[TEXT_SOUTH] = P.spl;
                    P.spl.neigbours[TEXT_NORTH] = this;
                }
            }
            else if (Dm.eq(P.y, yi))
            {
                if (Dm.eq(P.x, Dm.num(xi) + 1))
                {
                    neigbours[TEXT_EAST] = P.spl;
                    P.spl.neigbours[TEXT_WEST] = this;
                }
                else if (Dm.eq(P.x, Dm.num(xi) - 1))
                {
                    neigbours[TEXT_WEST] = P.spl;
                    P.spl.neigbours[TEXT_EAST] = this;
                }
            }
        }
    }
}

// this is explicitly utilitarian datum type made specially for the space map generation and are absolutely unusable for anything else
// tg: code/modules/mapping/space_management/space_transition.dm:26
public partial class datum_space_transition_point : datum
{
    // CHORDS_TO_1D (:25), expanded as a helper
    internal static float CHORDS_TO_1D(float x, float y, float grid_diameter) => x + (y - 1) * grid_diameter;

    // tg: code/modules/mapping/space_management/space_transition.dm:32
    [DmParams("nx", "ny", "grid")]
    public override DmTask New(params object[] __extra)
    {
        object nx = Dm.arg(__extra, 0);
        object ny = Dm.arg(__extra, 1);
        var grid = Dm.arg(__extra, 2) as DmList;
        if (grid == null)
        {
            qdel(this);
            return DmTask.CompletedTask;
        }
        float grid_diameter = Dm.num(sqrt(length(grid)));
        if (Dm.num(nx) > grid_diameter || Dm.num(ny) > grid_diameter)
        {
            stack_trace(Dm.text("Attempted to set a position outside the size of []", grid_diameter), "code/modules/mapping/space_management/space_transition.dm", 38);
            qdel(this);
            return DmTask.CompletedTask;
        }
        x = nx;
        y = ny;
        float position = CHORDS_TO_1D(Dm.num(x), Dm.num(y), grid_diameter);
        if (Dm.truthy(grid[position]))
            return DmTask.CompletedTask;
        grid[position] = this;
        return DmTask.CompletedTask;
    }

    // tg: code/modules/mapping/space_management/space_transition.dm:48
    public virtual void set_neigbours(DmList grid = null, float size = 0)
    {
        neigbours.Cut();

        float px = Dm.num(x), py = Dm.num(y);
        if (px + 1 <= size)
            Dm.combine(neigbours, grid[CHORDS_TO_1D(px + 1, py, size)]);
        if (px - 1 >= 1)
            Dm.combine(neigbours, grid[CHORDS_TO_1D(px - 1, py, size)]);
        if (py + 1 <= size)
            Dm.combine(neigbours, grid[CHORDS_TO_1D(px, py + 1, size)]);
        if (py - 1 >= 1)
            Dm.combine(neigbours, grid[CHORDS_TO_1D(px, py - 1, size)]);
    }
}

// tg: code/modules/mapping/space_management/space_transition.dm:60
public partial class datum_controller_subsystem_mapping : datum_controller_subsystem
{
    //listamania
    // tg: code/modules/mapping/space_management/space_transition.dm:60
    public virtual async DmTask setup_map_transitions()
    {
        DmList transition_levels = Dm.list();
        DmList cached_z_list = z_list;
        string linkage = null;
        foreach (datum_space_level level in Dm.each<datum_space_level>(cached_z_list))
        {
            if (level.linkage != CROSSLINKED && level.linkage != GRIDLINKED)
                continue;

            transition_levels.Add(level);

            if (linkage != null && level.linkage != linkage)
            {
                // Either you be gridlinked or crosslinked, both is uhhh... a headache
                stack_trace("Mixed linkages detected in z-level neighbour transitions!", "code/modules/mapping/space_management/space_transition.dm", 72);
                continue;
            }
            linkage = level.linkage;
        }

        if (linkage == CROSSLINKED)
            await set_cross_linkages(transition_levels);
        else if (linkage == GRIDLINKED)
            set_grid_linkages(transition_levels);

        // Now that we've handed out neighbors, we're gonna handle an edge case
        // Need to check if all our levels have neighbors in all directions
        // If they don't, we'll make them wrap all the way around to the other side of the grid
        foreach (object direction in Dm.each(GLOB.cardinals))
        {
            string dir = Dm.text("[]", direction);
            string inverse = Dm.text("[]", REVERSE_DIR(Dm.num(direction)));
            foreach (datum_space_level level in Dm.each<datum_space_level>(transition_levels))
            {
                // If we have something in this dir that isn't just us, continue on
                if (Dm.truthy(level.neigbours[dir]) && level.neigbours[dir] != level)
                    continue;
                datum_space_level head = level;
                while (Dm.truthy(head.neigbours[inverse]) && head.neigbours[inverse] != head)
                    head = (datum_space_level)head.neigbours[inverse];

                // Alllright we've landed on someone who we can wrap around onto safely, let's make that connection yeah?
                head.neigbours[inverse] = level;
                level.neigbours[dir] = head;
            }
        }

        //Lists below are pre-calculated values arranged in the list in such a way to be easily accessable in the loop by the counter
        //Its either this or madness with lotsa math
        float inner_max_x = Dm.world.maxx - TRANSITIONEDGE;
        float inner_max_y = Dm.world.maxy - TRANSITIONEDGE;
        DmList x_pos_beginning = Dm.list(1, 1, inner_max_x, 1);  //x values of the lowest-leftest turfs of the respective 4 blocks on each side of zlevel
        DmList y_pos_beginning = Dm.list(inner_max_y, 1, 1 + TRANSITIONEDGE, 1 + TRANSITIONEDGE);  //y values respectively
        DmList x_pos_ending = Dm.list(Dm.world.maxx, Dm.world.maxx, Dm.world.maxx, 1 + TRANSITIONEDGE); //x values of the highest-rightest turfs of the respective 4 blocks on each side of zlevel
        DmList y_pos_ending = Dm.list(Dm.world.maxy, 1 + TRANSITIONEDGE, inner_max_y, inner_max_y); //y values respectively
        DmList x_pos_transition = Dm.list(1, 1, TRANSITIONEDGE + 2, inner_max_x - 1); //values of x for the transition from respective blocks on the side of zlevel, 1 is being translated into turfs respective x value later in the code
        DmList y_pos_transition = Dm.list(TRANSITIONEDGE + 2, inner_max_y - 1, 1, 1); //values of y for the transition from respective blocks on the side of zlevel, 1 is being translated into turfs respective y value later in the code

        // DEVIATION(DV999): tg caches the mirage border's range here and adds the mirage_border element (a holder whose
        // vis_contents are the neighbour's strip of turfs) to every open turf on a level's inner edge. The 3D client draws
        // only the viewer's level stack and no world vis_contents, so the holders are not made.

        foreach (datum_space_level level in Dm.each<datum_space_level>(cached_z_list))
        {
            if (!Dm.truthy(level.neigbours.len))
                continue;
            float zlevelnumber = level.z_value;
            for (int side = 1; side <= 4; side++)
            {
                DmList turfblock = block(
                    Dm.num(x_pos_beginning[side]), Dm.num(y_pos_beginning[side]), zlevelnumber,
                    Dm.num(x_pos_ending[side]), Dm.num(y_pos_ending[side]), zlevelnumber
                );
                float dirside = Dm.num(Dm.pow(2, side - 1));
                object x_target = Dm.eq(x_pos_transition[side], 1) ? 0 : x_pos_transition[side];
                object y_target = Dm.eq(y_pos_transition[side], 1) ? 0 : y_pos_transition[side];
                var neighbor = (datum_space_level)level.neigbours[Dm.text("[]", dirside)];
                float zdestination = neighbor.z_value;

                foreach (turf_open S in Dm.each<turf_open>(turfblock))
                {
                    S.destination_x = Dm.truthy(x_target) ? x_target : S.x;
                    S.destination_y = Dm.truthy(y_target) ? y_target : S.y;
                    S.destination_z = zdestination;
                }
            }
        }
    }

    /// Construct linkages randomly to get maze-like space transitions
    /// We do this by constructing a very large grid, and placing the levels randomly inside, and then filling out the empty spaces
    // tg: code/modules/mapping/space_management/space_transition.dm:151
    public virtual async DmTask set_cross_linkages(DmList transition_levels = null)
    {
        float grid_diameter = (length(transition_levels) * 2) + 1;
        DmList grid = Dm.list_n(grid_diameter * grid_diameter);

        datum_space_transition_point point = null;
        for (float x = 1; x <= grid_diameter; x++)
        {
            for (float y = 1; y <= grid_diameter; y++)
            {
                point = Dm.@new<datum_space_transition_point>(x, y, grid);
                grid[datum_space_transition_point.CHORDS_TO_1D(x, y, grid_diameter)] = point;
            }
        }
        foreach (datum_space_transition_point each_point in Dm.each<datum_space_transition_point>(grid))
            each_point.set_neigbours(grid, grid_diameter);

        float center = Dm.round(grid_diameter / 2);
        if (Dm.truthy(transition_levels.len))
            point = (datum_space_transition_point)grid[datum_space_transition_point.CHORDS_TO_1D(center, center, grid_diameter)];
        grid.Cut();

        DmList transition_pick = transition_levels.Copy();
        DmList possible_points = Dm.list();
        DmList used_points = Dm.list();

        while (Dm.truthy(transition_pick.len))
        {
            var level = (datum_space_level)pick_n_take(transition_pick);
            level.xi = point.x;
            level.yi = point.y;
            point.spl = level;
            Dm.combine(possible_points, point.neigbours);
            Dm.combine(used_points, point);
            possible_points.Remove(used_points);
            level.set_neigbours(used_points);
            point = (datum_space_transition_point)pick(possible_points);
            // CHECK_TICK (__DEFINES/_tick.dm:21), awaited in a suspending proc
            if (TICK_CHECK())
                await stoplag();
        }
    }

    /// Connect the z-levels in a non-randomized grid
    // tg: code/modules/mapping/space_management/space_transition.dm:185
    public virtual void set_grid_linkages(DmList transition_levels = null)
    {
        float grid_diameter = Dm.num(ceil(sqrt(length(transition_levels))));
        DmList grid = Dm.list_n(grid_diameter * grid_diameter);

        // Construct an imaginary grid with the right neighbours etc for our grid
        datum_space_transition_point point;
        for (float x = 1; x <= grid_diameter; x++)
        {
            for (float y = 1; y <= grid_diameter; y++)
            {
                point = Dm.@new<datum_space_transition_point>(x, y, grid);
                grid[datum_space_transition_point.CHORDS_TO_1D(x, y, grid_diameter)] = point;
            }
        }

        // Translate the grid we made to the z-levels
        DmList used_points = Dm.list();
        for (float i = 1, i__end = transition_levels.len; i <= i__end; i++)
        {
            var level = (datum_space_level)transition_levels[i];
            point = (datum_space_transition_point)grid[i];
            level.xi = point.x;
            level.yi = point.y;
            point.spl = level;
            used_points.Add(point); //this used_points list is kinda lame, you can remove it if you can find out what the slice function in byond is
            level.set_neigbours(used_points);
        }
    }
}
