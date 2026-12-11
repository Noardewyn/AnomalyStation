// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/objects_and_mobs/museum.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the museum's replica spawner, its balloon nuke, its mirage turfs (the looping halls), its level traits, the
// cafeteria's toilets and the keycard hidden in one of them, and the cafeteria hotdog vendor, free and screwed shut. The exhibits,
// the papers and the corpses are data. The var blocks are generated.

// tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:162
public partial class obj_machinery_vending_hotdog_museum : obj_machinery_vending_hotdog
{
    // tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:165
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_SCREWDRIVER, TOOL_ACT_PRIMARY));
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_CROWBAR, TOOL_ACT_PRIMARY));
        return dot;
    }
}

// tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:169  #define CAFE_KEYCARD_TOILETS (local to the file, inline)

//description and name are intact, better to make a new fluff object for stuff that is not actually ingame as an object
// tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:9
public partial class obj_effect_replica_spawner : obj_effect
{
    // tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:22
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        base.Initialize(mapload, __extra);
        if (target_path == null)
            return INITIALIZE_HINT_QDEL; //no use to make a replica of null
        atom appearance_object = Dm.@new((Type)target_path) as atom;
        atom new_replica = Dm.@new(replica_path, loc) as atom;

        new_replica.icon = appearance_object.icon;
        new_replica.icon_state = appearance_object.icon_state;
        new_replica.copy_overlays(appearance_object, cut_old: TRUE);
        new_replica.density = appearance_object.density; //for like nondense showers and stuff

        new_replica.name = Dm.text("[][]", appearance_object.name, Dm.truthy(obvious_replica) ? " replica" : "");
        new_replica.desc = Dm.text("[][]", appearance_object.desc, Dm.truthy(obvious_replica) ? " ..except this one is a replica." : "");

        new_replica.pixel_y = pixel_y;
        new_replica.pixel_x = pixel_x;

        qdel(appearance_object);
        qdel(this);
        return INITIALIZE_HINT_QDEL;
    }
}

// tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:59
public partial class obj_structure_fluff_balloon_nuke : obj_structure_fluff
{
    // tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:67
    public override async DmTask atom_destruction(object damage_flag = null)
    {
        playsound(loc, Dm.resource("sound/effects/cartoon_sfx/cartoon_pop.ogg"), 75, vary: TRUE);
        await base.atom_destruction(damage_flag);
    }
}

// tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:93
public partial class turf_open_mirage : turf_open
{
    // tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:105
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (range == null)
            range = Dm.div(Dm.sub(maxviewdist(), 1), 2);
        object used_z = Dm.truthy(target_turf_z) ? target_turf_z : z; //if target z is not defined, use ours
        turf target = locate(Dm.truthy(offset) ? target_turf_x + x : target_turf_x, Dm.truthy(offset) ? target_turf_y + y : target_turf_y, Dm.num(used_z));
        Waiting.NoSleep(AddElement(typeof(datum_element_mirage_border), target, dir, range));
        return dot;
    }
}

///Do not place these beyond the cafeteria shutters, or you might lock people out of reaching it.
// tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:172
public partial class obj_structure_toilet_museum : obj_structure_toilet
{
    // tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:174
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (Dm.truthy(mapload))
            SSqueuelinks.add_to_queue(this, "museum_cafe_key_toilets");
        return dot;
    }
}

// tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:179
public partial class obj_item_keycard_cafeteria : obj_item_keycard
{
    // tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:185
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (Dm.truthy(mapload))
        {
            SSqueuelinks.add_to_queue(this, "museum_cafe_key_toilets");
            return INITIALIZE_HINT_LATELOAD;
        }
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:191
    public override void LateInitialize(params object[] __extra)
    {
        if (Dm.truthy(SSqueuelinks.queues["museum_cafe_key_toilets"]))
            SSqueuelinks.pop_link("museum_cafe_key_toilets");
    }

    // tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:195
    public override void MatchedLinks(object id = null, DmList partners = null)
    {
        if (!Dm.eq(id, "museum_cafe_key_toilets"))
        {
            base.MatchedLinks(id, partners);
            return;
        }
        obj_structure_toilet destination = pick(partners) as obj_structure_toilet;
        Waiting.NoSleep(forceMove(destination));
        destination.w_items += w_class;
        LAZYADD(ref destination.cistern_items, this);
    }
}
