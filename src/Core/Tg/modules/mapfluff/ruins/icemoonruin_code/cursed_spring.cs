// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/icemoonruin_code/cursed_spring.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the ice moon's cursed hot spring, which turns a player's mob into a random animal or person once per mind
// and puts him on a safe turf. The var block is generated.

/**
 * Turns whoever enters into a mob or random person
 *
 * If mob is chosen, turns the person into a random animal type
 * If appearance is chosen, turns the person into a random human with a random species
 * This changes name, and changes their DNA as well
 * Random species is same as wizard swap event so people don't get killed ex: plasmamen
 * Once the spring is used, it cannot be used by the same mind ever again
 * After usage, teleports the user back to a random safe turf (so mobs are not killed by ice moon atmosphere)
 *
 */
// tg: code/modules/mapfluff/ruins/icemoonruin_code/cursed_spring.dm:13
public partial class turf_open_water_hot_spring_cursed : turf_open_water_hot_spring
{
    // tg: code/modules/mapfluff/ruins/icemoonruin_code/cursed_spring.dm:19
    [SignalHandler]
    public override void dip_in(atom_movable movable = null, params object[] __extra)
    {
        if (!isliving(movable))
        {
            base.dip_in(movable, __extra);
            return;
        }
        mob_living living = (mob_living)movable;
        if (living.client == null || Dm.truthy(living.incorporeal_move) || living.mind == null)
        {
            base.dip_in(movable, __extra);
            return;
        }
        if (HAS_MIND_TRAIT(living, TRAIT_HOT_SPRING_CURSED)) // no double dipping
        {
            base.dip_in(movable, __extra);
            return;
        }

        ADD_TRAIT(living.mind, TRAIT_HOT_SPRING_CURSED, TRAIT_GENERIC);
        mob_living transformed_mob = Waiting.NoSleep(living.wabbajack(pick(Dm.list(WABBAJACK_HUMAN, WABBAJACK_ANIMAL)), change_flags: RACE_SWAP)) as mob_living;
        if (transformed_mob == null)
        {
            // Wabbajack failed, maybe the mob had godmode or something.
            if (!QDELETED(living))
                to_chat(living, span_notice(I18n.T("The water seems to have no effect on you.")));
            // because it failed, let's allow them to try again in a lil' bit
            _addtimer(TRAIT_CALLBACK_REMOVE(living.mind, TRAIT_HOT_SPRING_CURSED, TRAIT_GENERIC), 10 * SECONDS, file: "code/modules/mapfluff/ruins/icemoonruin_code/cursed_spring.dm", line: 35);
            base.dip_in(movable, __extra);
            return;
        }

        turf return_turf = find_safe_turf(extended_safety_checks: TRUE, dense_atoms: FALSE) as turf;
        Waiting.NoSleep(transformed_mob.forceMove(return_turf));
        to_chat(transformed_mob, span_notice(I18n.T("You blink and find yourself in [].", get_area_name(return_turf))));
    }
}
