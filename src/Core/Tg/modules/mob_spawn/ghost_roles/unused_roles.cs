// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob_spawn/ghost_roles/unused_roles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only the forgotten Cybersun ship's crew and captain (the ruin's): their codespeak and job policy, their outfit's syndicate faction and the empty sleeper the
// captain leaves behind. The other roles of the file are unused by the maps and stay inert. The var blocks are generated.

//Forgotten syndicate ship

// tg: code/modules/mob_spawn/ghost_roles/unused_roles.dm:270
public partial class obj_effect_mob_spawn_ghost_role_human_syndicatespace : obj_effect_mob_spawn_ghost_role_human
{
    // tg: code/modules/mob_spawn/ghost_roles/unused_roles.dm:282
    [DmParams("new_spawn", "mob_possessor", "apply_prefs")]
    public override void special(mob_living spawned_mob = null, mob mob_possessor = null, object apply_prefs = null)
    {
        base.special(spawned_mob, mob_possessor, apply_prefs);
        spawned_mob.grant_language(typeof(datum_language_codespeak), source: LANGUAGE_MIND);
        var spawn_job = SSjob.get_job_type(spawner_job_path) as datum_job;
        object policy = get_policy(spawn_job.policy_index);
        if (Dm.truthy(policy))
            to_chat(spawned_mob, span_bold(Dm.text("[]", policy)));
    }
}

// tg: code/modules/mob_spawn/ghost_roles/unused_roles.dm:291
public partial class obj_effect_mob_spawn_ghost_role_human_syndicatespace_captain : obj_effect_mob_spawn_ghost_role_human_syndicatespace
{
    // tg: code/modules/mob_spawn/ghost_roles/unused_roles.dm:300
    public override object Destroy(float? force = null)
    {
        Dm.@new<obj_structure_fluff_empty_sleeper_syndicate_captain>(get_turf(this));
        return base.Destroy(force);
    }
}

// tg: code/modules/mob_spawn/ghost_roles/unused_roles.dm:310
public partial class datum_outfit_syndicatespace : datum_outfit
{
    // tg: code/modules/mob_spawn/ghost_roles/unused_roles.dm:322
    [DmParams("syndie_scum", "visuals_only")]
    public override async DmTask post_equip(mob_living_carbon_human H = null, float? visuals_only = null)
    {
        await DmTask.CompletedTask;
        H.add_faction(ROLE_SYNDICATE);
    }
}
