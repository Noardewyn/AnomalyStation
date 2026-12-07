// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_repulse.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_repulse.dm:6
public partial class obj_item_gun_magic_wand_repulse : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_repulse.dm:16
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        user.visible_message(span_warning(I18n.T("[] blasts [] into the ground!", user, user.p_themselves())));
        await user.adjust_brute_loss(30);
        await user.Paralyze(100);
    }

    // #define REPULSE_RANGE 5 (code/modules/projectiles/guns/magic/wands/wand_repulse.dm:1)
    private const int REPULSE_RANGE = 5;

    // tg: code/modules/projectiles/guns/magic/wands/wand_repulse.dm:22
    public override async DmTask<object> suicide_act(mob_living user = null)
    {
        if (!iscarbon(user))
        {
            await base.suicide_act(user);
            return BRUTELOSS;
        }

        playsound(user, fire_sound, 50, TRUE);
        var suicider = (mob_living_carbon)user;

        var throw_dir = Dm.num(pick(GLOB.alldirs));
        var start_location = user.drop_location() as atom;
        var target_turf = get_edge_target_turf(start_location, throw_dir) as atom;

        await user.Stun(2 * SECONDS, ignore_canstun: TRUE);
        foreach (obj_item_organ water_balloon in Dm.each<obj_item_organ>(suicider.organs))
        {
            if (QDELETED(user))
                break; // They might get dusted when one of these is pulled out or something
            var throw_at = get_ranged_target_turf_direct(start_location, target_turf, REPULSE_RANGE, rand(-20, 20)) as atom;
            await water_balloon.Remove(suicider);
            await water_balloon.forceMove(start_location);
            await water_balloon.safe_throw_at(throw_at, REPULSE_RANGE, 3, force: MOVE_FORCE_STRONG);
            await sleep(0.1f * SECONDS);
        }
        return BRUTELOSS;
    }
}
