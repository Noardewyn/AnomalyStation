// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/kill_achievement.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var block is generated.

/// Element that grants an achievement to all mobs who killed the owner when it dies
// tg: code/datums/elements/kill_achievement.dm:2
public partial class datum_element_kill_achievement : datum_element
{
    // tg: code/datums/elements/kill_achievement.dm:19
    [DmParams("target", "achievement_types", "crusher_achievement_type", "kill_memory_type", "achievement_range", "crusher_kill_threshold", "tally_string")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        DmList achievement_types = Dm.arg(__extra, 0) as DmList;
        object crusher_achievement_type = Dm.arg(__extra, 1);
        object kill_memory_type = Dm.arg(__extra, 2);
        float? achievement_range = Dm.arg<float?>(__extra, 3);
        float? crusher_kill_threshold = Dm.arg<float?>(__extra, 4);
        string tally_string = Dm.arg(__extra, 5) as string;
        achievement_range ??= 7;
        crusher_kill_threshold ??= 0.6f;
        tally_string ??= "megafauna_kills";
        object dot = await base.Attach(target, Dm.forward(__extra, achievement_types, crusher_achievement_type, kill_memory_type, achievement_range, crusher_kill_threshold, tally_string));
        if (!isliving(target) || !Dm.truthy(length(achievement_types)))
            return ELEMENT_INCOMPATIBLE;
        this.achievement_types = achievement_types;
        this.crusher_achievement_type = crusher_achievement_type as System.Type;
        this.kill_memory_type = kill_memory_type;
        this.achievement_range = Dm.num(achievement_range);
        this.crusher_kill_threshold = crusher_kill_threshold;
        this.tally_string = tally_string;
        RegisterSignal(target, COMSIG_LIVING_DEATH, nameof(on_death));
        return dot;
    }

    // tg: code/datums/elements/kill_achievement.dm:31
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        UnregisterSignal(source, COMSIG_LIVING_DEATH);
        return dot;
    }

    // tg: code/datums/elements/kill_achievement.dm:35
    [SignalHandler]
    public virtual void on_death(mob_living source = null, object gibbed = null)
    {
        if (Dm.truthy(Dm.bitand(source.flags_1, ADMIN_SPAWNED_1)) || !Dm.truthy(SSachievements?.achievements_enabled))
            return;

        // Check whether we killed the megafauna with primarily crusher damage or not
        var crusher_dmg = source.has_status_effect(typeof(datum_status_effect_crusher_damage)) as datum_status_effect_crusher_damage;
        bool crusher_kill = crusher_kill_threshold != null && crusher_dmg != null && crusher_dmg.total_damage >= floor(Dm.num(source.maxHealth) * 0.6f);
        turf our_loc = get_turf(source);
        if (our_loc == null)
            return;

        DmList by_z = datum_controller_subsystem_mobs.clients_by_zlevel;
        if (by_z != null && our_loc.z >= 1 && our_loc.z <= by_z.len)
        {
            foreach (mob_living player in Dm.each<mob_living>(by_z[(int)our_loc.z] as DmList))
            {
                turf player_turf = get_turf(player);
                if (IS_UNCONSCIOUS_OR_CRIT(player) || Dm.num(get_dist(player_turf, source)) > achievement_range)
                    continue;

                foreach (object achievement_type in Dm.each(achievement_types))
                    player.client?.give_award(achievement_type, player);

                if (Dm.truthy(kill_memory_type))
                    player.add_mob_memory(kill_memory_type, Dm.named("antagonist", source));

                if (crusher_kill && crusher_achievement_type != null && player.get_active_held_item() is obj_item_kinetic_crusher)
                    player.client?.give_award(crusher_achievement_type, player);
            }
        }

        SSblackbox?.record_feedback("tally", Dm.text("[][]", tally_string, crusher_kill ? "_crusher" : ""), 1, Dm.text("[]", Dm.initial(source, (mob_living m) => m.name)));
    }
}
