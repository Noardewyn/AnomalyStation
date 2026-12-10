// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_booze.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/**
 * Wand which makes you drunk, self-explanatory
 * As it applies a copious amount of alcohol it's actually surprisingly deadly, but not very fast at being deadly
 */
// tg: code/modules/projectiles/guns/magic/wands/wand_booze.dm:6
public partial class obj_item_gun_magic_wand_booze : obj_item_gun_magic_wand
{
    // tg's override never calls the base: the wand's own message replaces the zap's.
    // tg: code/modules/projectiles/guns/magic/wands/wand_booze.dm:17
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        playsound(user, fire_sound, 50, TRUE);
        if (!Dm.truthy(suicide))
        {
            user.log_message(Dm.text("zapped []self with a <b>[]</b>", user.p_them(), this), LOG_ATTACK);
            user.visible_message(span_notice(I18n.T("[] puts the [] up to [] mouth and starts chugging!", user, this, user.p_their())));
        }
        var splash = Dm.@new<obj_projectile_magic_booze>(user.drop_location());
        splash.firer = user;
        await user.projectile_hit(splash, BODY_ZONE_HEAD);
        qdel(splash);
        charges--;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_booze.dm:28
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        user.visible_message(span_suicide(I18n.T("[] pours a constant stream of booze into [] mouth, [] about to pop!", user, user.p_their(), user.p_theyre())));
        if (!Dm.truthy(await do_after(user, 3 * SECONDS, target: this)))
            return SHAME;
        await user.Stun(5 * SECONDS, ignore_canstun: TRUE);
        user.inflate_gib(DROP_ALL_REMAINS, gib_time: 2.5f * SECONDS);
        _addtimer(Dm.@new<datum_callback>(this, nameof(flood_beer), get_turf(user)), 2.5f * SECONDS, TIMER_DELETE_ME, file: "code/modules/projectiles/guns/magic/wands/wand_booze.dm", line: 35);
        return MANUAL_SUICIDE;
    }

    /// Creates a beer blast when someone bursts themselves
    // tg: code/modules/projectiles/guns/magic/wands/wand_booze.dm:39
    public virtual async DmTask flood_beer(turf flood_point = null)
    {
        if (flood_point == null)
            return;
        var beer = Dm.@new<datum_reagents>(100);
        await beer.add_reagent(typeof(datum_reagent_consumable_ethanol_beer), 100);
        beer.my_atom = flood_point;
        await beer.create_foam(typeof(datum_effect_system_fluid_spread_foam), 100);
    }
}

// tg: code/modules/projectiles/guns/magic/wands/wand_booze.dm:50
public partial class obj_projectile_magic_booze : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_booze.dm:54
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        create_reagents(max_vol: 10);
        Waiting.NoSleep(((datum_reagents)reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing), 10));
        return dot;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_booze.dm:59
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var dot = await base.on_hit(target, blocked, pierce_hit);
        await ((datum_reagents)reagents).trans_to(target, 10, methods: INGEST);
        return dot;
    }
}
