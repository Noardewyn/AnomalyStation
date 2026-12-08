// Translated from tgstation (snapshot 1d99bd7f): code/modules/procedural_mapping/mapGenerator.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The generator base the areas' cave generators build on (D304); since gaps S4d (D327) the generator modules too (the mass delete
// that clears the Mafia map), and the Test Nature Map Generator verb (:139).

// tg: code/modules/procedural_mapping/mapGenerator.dm:3
[DmPath("/datum/map_generator")]
public partial class datum_map_generator : datum
{
    // tg: code/modules/procedural_mapping/mapGenerator.dm:13
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (buildmode_name == "Undocumented")
            buildmode_name = copytext_char(Dm.text("[]", type), 20); // / d a t u m / m a p g e n e r a t o r / = 20 characters.
        initialiseModules();
    }

    // tg: code/modules/procedural_mapping/mapGenerator.dm:19
    public override object Destroy(float? force = null)
    {
        object dot = base.Destroy(force);
        QDEL_LIST(modules);
        return dot;
    }

    ///This proc will be ran by areas on Initialize, and provides the areas turfs as argument to allow for generation.
    // tg: code/modules/procedural_mapping/mapGenerator.dm:24
    public virtual async DmTask generate_terrain(DmList turfs = null, area generate_in = null)
    {
        await DmTask.CompletedTask;
    }

    /// Populate terrain with flora, fauna, features and basically everything that isn't a turf.
    // tg: code/modules/procedural_mapping/mapGenerator.dm:28
    public virtual async DmTask populate_terrain(DmList turfs = null, area generate_in = null)
    {
        await DmTask.CompletedTask;
    }

    //Defines the region the map represents, sets map
    //Returns the map
    // tg: code/modules/procedural_mapping/mapGenerator.dm:33
    public virtual object defineRegion(turf Start = null, turf End = null, object replace = null)
    {
        replace ??= 0;
        if (!Dm.truthy(checkRegion(Start, End)))
            return 0;

        if (Dm.truthy(replace))
            undefineRegion();
        Dm.combine(ref map, block(Start, End));
        return map;
    }

    //Defines the region the map represents, as a CIRCLE!, sets map
    //Returns the map
    // tg: code/modules/procedural_mapping/mapGenerator.dm:45
    public virtual object defineCircularRegion(turf Start = null, turf End = null, object replace = null)
    {
        replace ??= 0;
        if (!Dm.truthy(checkRegion(Start, End)))
            return 0;

        float centerX = Dm.max(Math.Abs((End.x + Start.x) / 2f), 1);
        float centerY = Dm.max(Math.Abs((End.y + Start.y) / 2f), 1);

        float lilZ = Dm.min(Start.z, End.z);
        float bigZ = Dm.max(Start.z, End.z);

        float sphereMagic = Dm.max(Math.Abs(bigZ - (lilZ / 2f)), 1); //Spherical maps! woo!

        float radius = Math.Abs(Dm.max(centerX, centerY)); //take the biggest displacement as the radius

        if (Dm.truthy(replace))
            undefineRegion();

        //Even sphere correction engage
        float offByOneOffset = 1;
        if (bigZ % 2 == 0)
            offByOneOffset = 0;

        for (float i = lilZ; i <= bigZ + offByOneOffset; i++)
        {
            float theRadius = radius;
            if (i != sphereMagic)
                theRadius = Dm.max(radius / Dm.max(2 * Math.Abs(sphereMagic - i), 1), 1);

            Dm.combine(ref map, circle_range(locate(centerX, centerY, i), theRadius));
        }

        return map;
    }

    //Empties the map list, he's dead jim.
    // tg: code/modules/procedural_mapping/mapGenerator.dm:80
    public virtual void undefineRegion()
    {
        map = Dm.list(); //bai bai
    }

    //Checks for and Rejects bad region coordinates
    //Returns 1/0
    // tg: code/modules/procedural_mapping/mapGenerator.dm:86
    public virtual object checkRegion(turf Start = null, turf End = null)
    {
        if (Start == null || End == null)
            return FALSE; //Just bail

        if (Start.x > Dm.world.maxx || End.x > Dm.world.maxx)
            return FALSE;
        if (Start.y > Dm.world.maxy || End.y > Dm.world.maxy)
            return FALSE;
        if (Start.z > Dm.world.maxz || End.z > Dm.world.maxz)
            return FALSE;
        return TRUE;
    }

    //Requests the mapGeneratorModule(s) to (re)generate
    // tg: code/modules/procedural_mapping/mapGenerator.dm:100
    public virtual void generate()
    {
        syncModules();
        if (modules == null || !Dm.truthy(length(modules)))
            return;
        foreach (datum_map_generator_module mod in Dm.each_cast<datum_map_generator_module>(modules))
            Waiting.Detach(mod.generate()); // INVOKE_ASYNC
    }

    //Requests the mapGeneratorModule(s) to (re)generate this one turf
    // tg: code/modules/procedural_mapping/mapGenerator.dm:109
    public virtual void generateOneTurf(turf T = null)
    {
        if (T == null)
            return;
        syncModules();
        if (modules == null || !Dm.truthy(length(modules)))
            return;
        foreach (datum_map_generator_module mod in Dm.each_cast<datum_map_generator_module>(modules))
            Waiting.Detach(mod.place(T)); // INVOKE_ASYNC
    }

    //Replaces all paths in the module list with actual module datums
    // tg: code/modules/procedural_mapping/mapGenerator.dm:120
    public virtual void initialiseModules()
    {
        foreach (object path in Dm.each(modules))
        {
            if (ispath(path))
            {
                modules.Remove(path);
                Dm.combine(ref modules, Dm.@new(path as Type));
            }
        }
        syncModules();
    }

    //Sync mapGeneratorModule(s) to mapGenerator
    // tg: code/modules/procedural_mapping/mapGenerator.dm:129
    public virtual void syncModules()
    {
        foreach (datum_map_generator_module mod in Dm.each_cast<datum_map_generator_module>(modules))
            mod.sync(this);
    }
}

// tg: code/modules/procedural_mapping/mapGenerator.dm:139  ADMIN_VERB(debug_nature_map_generator, R_DEBUG, "Test Nature Map Generator", ...)
public partial class datum_admin_verb_debug_nature_map_generator : datum_admin_verb
{
    /// The most tiles the test generates over: tg warns that a mistake costs a whole level and takes a region as wide as the level.
    public const int NATURE_REGION_MAX = datum_buildmode_mode.BUILDMODE_REGION_MAX;

    // the corner of a region typed as "X;Y;Z" (null when it is no three numbers or no turf)
    private static turf corner_of(DmList coords)
    {
        if (coords == null || coords.len != 3)
            return null;
        float? x = Dm.text2num(coords[1]);
        float? y = Dm.text2num(coords[2]);
        float? z = Dm.text2num(coords[3]);
        if (x == null || y == null || z == null)
            return null;
        return locate(x.Value, y.Value, z.Value);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var N = Dm.@new<datum_map_generator_nature>();
        // DEVIATION(DV217): input(...) as text|null is tgui's text prompt
        object startInput = await tgui_input_text(user, "Start turf of Map, (X;Y;Z)", "Map Gen Settings", "1;1;1");
        if (startInput == null)
            return;

        object endInput = await tgui_input_text(user, "End turf of Map (X;Y;Z)", "Map Gen Settings", Dm.text("[];[];[]", Dm.world.maxx, Dm.world.maxy, user.mob.z));
        if (endInput == null)
            return;

        //maxx maxy and current z so that if you fuck up, you only fuck up one entire z level instead of the entire universe
        if (!Dm.truthy(startInput) || !Dm.truthy(endInput))
        {
            to_chat(user, "Missing Input");
            return;
        }

        DmList startCoords = splittext(Dm.str(startInput), ";");
        DmList endCoords = splittext(Dm.str(endInput), ";");
        if (startCoords.len != 3 || endCoords.len != 3)
        {
            to_chat(user, "Invalid Coords");
            to_chat(user, Dm.text("Start Input: []", startInput));
            to_chat(user, Dm.text("End Input: []", endInput));
            return;
        }

        turf Start = corner_of(startCoords);
        turf End = corner_of(endCoords);
        if (Start == null || End == null)
        {
            to_chat(user, "Invalid Turfs");
            to_chat(user, Dm.text("Start Coords: [] - [] - []", startCoords[1], startCoords[2], startCoords[3]));
            to_chat(user, Dm.text("End Coords: [] - [] - []", endCoords[1], endCoords[2], endCoords[3]));
            return;
        }
        float tiles = (MathF.Abs(Start.x - End.x) + 1) * (MathF.Abs(Start.y - End.y) + 1) * (MathF.Abs(Start.z - End.z) + 1);
        if (tiles > NATURE_REGION_MAX)
        {
            to_chat(user, span_warning(Dm.text("That region is [] tiles, more than the generator is tried on at once ([]).", tiles, NATURE_REGION_MAX)));
            return;
        }

        DmList clusters = Dm.list(
            Dm.kv("None", CLUSTER_CHECK_NONE),
            Dm.kv("All", CLUSTER_CHECK_ALL),
            Dm.kv("Sames", CLUSTER_CHECK_SAMES),
            Dm.kv("Differents", CLUSTER_CHECK_DIFFERENTS),
            Dm.kv("Same turfs", CLUSTER_CHECK_SAME_TURFS),
            Dm.kv("Same atoms", CLUSTER_CHECK_SAME_ATOMS),
            Dm.kv("Different turfs", CLUSTER_CHECK_DIFFERENT_TURFS),
            Dm.kv("Different atoms", CLUSTER_CHECK_DIFFERENT_ATOMS),
            Dm.kv("All turfs", CLUSTER_CHECK_ALL_TURFS),
            Dm.kv("All atoms", CLUSTER_CHECK_ALL_ATOMS));

        object moduleClusters = await tgui_input_list(user, "Cluster Flags (Cancel to leave unchanged from defaults)", "Map Gen Settings", clusters);
        //null for default
        if (!AdminVerbGuard.still_allowed(user, R_DEBUG))
            return;

        object theCluster = 0;
        if (!Dm.eq(moduleClusters, "None"))
        {
            if (!Dm.truthy(clusters[moduleClusters]))
            {
                to_chat(user, "Invalid Cluster Flags");
                return;
            }
            theCluster = clusters[moduleClusters];
        }
        else
            theCluster = CLUSTER_CHECK_NONE;

        if (Dm.truthy(theCluster))
        {
            foreach (datum_map_generator_module M in Dm.each_cast<datum_map_generator_module>(N.modules))
                M.clusterCheckFlags = Dm.num(theCluster);
        }

        to_chat(user, "Defining Region");
        N.defineRegion(Start, End);
        to_chat(user, "Region Defined");
        to_chat(user, "Generating Region");
        N.generate();
        to_chat(user, "Generated Region");
    }
}
