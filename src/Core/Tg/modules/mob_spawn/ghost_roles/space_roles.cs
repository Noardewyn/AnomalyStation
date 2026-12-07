// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob_spawn/ghost_roles/space_roles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Partial: the old station's cryogenic pods (the ancient crew: their wake-up call to the ghosts and the used pod they leave
// behind), their outfits (data) and the asteroid comms agent, who is a hostile syndicate trooper most of the time. Left out:
// the battlecruiser spawner's allow_spawn and special (the battlecruiser is not ported). The var blocks are generated.

//Ancient cryogenic sleepers. Players become NT crewmen from a hundred year old space station, now on the verge of collapse.
// tg: code/modules/mob_spawn/ghost_roles/space_roles.dm:2
public partial class obj_effect_mob_spawn_ghost_role_human_oldstation : obj_effect_mob_spawn_ghost_role_human
{
    // tg: code/modules/mob_spawn/ghost_roles/space_roles.dm:19
    [DmParams("mob_possessor", "newname", "apply_prefs")]
    public override object create(mob mob_possessor = null, object newname = null, object apply_prefs = null)
    {
        object dot = base.create(mob_possessor, newname, apply_prefs);
        if (!Dm.truthy(dot))
            return dot;
        notify_ghosts(
            I18n.T("Someone just woke up on Charlie Station! Why not join them and help out?"),
            source: dot as atom, //the spawned mob
            header: "Join in, help out!",
            click_interact: TRUE,
            notify_flags: NOTIFY_CATEGORY_NOFLASH);
        return dot;
    }

    // tg: code/modules/mob_spawn/ghost_roles/space_roles.dm:31
    public override object Destroy(float? force = null)
    {
        Dm.@new<obj_structure_showcase_machinery_oldpod_used>(drop_location());
        return base.Destroy(force);
    }
}

///asteroid comms agent

// tg: code/modules/mob_spawn/ghost_roles/space_roles.dm:87
public partial class obj_effect_mob_spawn_ghost_role_human_lavaland_syndicate_comms_space : obj_effect_mob_spawn_ghost_role_human_lavaland_syndicate_comms
{
    // tg: code/modules/mob_spawn/ghost_roles/space_roles.dm:91
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (prob(85)) //only has a 15% chance of existing, otherwise it'll just be a NPC syndie.
        {
            Dm.@new<mob_living_basic_trooper_syndicate_ranged>(get_turf(this));
            return INITIALIZE_HINT_QDEL;
        }
        return dot;
    }
}
