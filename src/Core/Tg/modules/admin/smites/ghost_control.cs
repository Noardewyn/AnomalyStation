// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/ghost_control.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/admin/smites/ghost_control.dm:1
public partial class datum_smite_ghost_control : datum_smite
{
    // tg: code/modules/admin/smites/ghost_control.dm:4
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await target.AddComponent(typeof(datum_component_deadchat_control_cardinal_movement), ANARCHY_MODE, Dm.list(
            Dm.kv("clap", Dm.@new<datum_callback>(target, nameof(mob.emote), "clap")),
            Dm.kv("cry", Dm.@new<datum_callback>(target, nameof(mob.emote), "cry")),
            Dm.kv("flip", Dm.@new<datum_callback>(target, nameof(mob.emote), "flip")),
            Dm.kv("laugh", Dm.@new<datum_callback>(target, nameof(mob.emote), "laugh")),
            Dm.kv("scream", Dm.@new<datum_callback>(target, nameof(mob.emote), "scream")),
            Dm.kv("spin", Dm.@new<datum_callback>(target, nameof(mob.emote), "spin")),
            Dm.kv("swear", Dm.@new<datum_callback>(target, nameof(mob.emote), "swear")),
            Dm.kv("drop", Dm.@new<datum_callback>(target, nameof(mob.drop_all_held_items))),
            Dm.kv("fall", Dm.@new<datum_callback>(target, nameof(mob_living.Knockdown), 1 * SECONDS)),
            Dm.kv("stand", Dm.@new<datum_callback>(target, nameof(mob_living.resist_buckle))),
            Dm.kv("throw", Dm.@new<datum_callback>(target, nameof(mob.throw_item), get_edge_target_turf(target, pick(GLOB.alldirs)))),
            Dm.kv("shove", Dm.@new<datum_callback>(this, nameof(ghost_shove), target)),
            Dm.kv("sit", Dm.@new<datum_callback>(this, nameof(ghost_sit), target)),
            Dm.kv("run", Dm.@new<datum_callback>(this, nameof(ghost_speed), target, MOVE_INTENT_RUN)),
            Dm.kv("walk", Dm.@new<datum_callback>(this, nameof(ghost_speed), target, MOVE_INTENT_WALK))),
            7 * SECONDS);

        to_chat(target, span_revenwarning("You feel a ghastly presence!!!"));
    }

    // tg: code/modules/admin/smites/ghost_control.dm:26
    public virtual async DmTask ghost_shove(mob_living_carbon target = null)
    {
        if (target == null || target.get_active_held_item() != null)
            return;
        DmList shoveables = Dm.list();
        foreach (mob_living victim in Dm.each<mob_living>(orange(1, target)))
            Dm.append(ref shoveables, victim);
        if (length(shoveables) == 0)
            return;
        mob_living shove_me = pick(shoveables) as mob_living;
        await target.UnarmedAttack(shove_me, proximity_flag: TRUE, modifiers: Dm.list(Dm.kv("right", TRUE)));
    }

    // tg: code/modules/admin/smites/ghost_control.dm:37
    public virtual async DmTask ghost_sit(mob_living target = null)
    {
        if (HAS_TRAIT(target, TRAIT_IMMOBILIZED))
            return;
        DmList chairs = Dm.list();
        foreach (obj_structure_chair possible_chair in Dm.each<obj_structure_chair>(range(1, target)))
            Dm.append(ref chairs, possible_chair);
        if (length(chairs) == 0)
            return;
        obj_structure_chair sitting_chair = pick(chairs) as obj_structure_chair;
        await sitting_chair.buckle_mob(target, check_loc: FALSE);
    }

    // tg: code/modules/admin/smites/ghost_control.dm:48
    public virtual async DmTask ghost_speed(mob_living target = null, object new_speed = null)
    {
        if (Dm.eq(target.move_intent, new_speed))
            return;
        await target.toggle_move_intent();
    }
}
