// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/cult/constructs/juggernaut.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/mob/living/basic/cult/constructs/juggernaut.dm:2
public partial class mob_living_basic_construct_juggernaut : mob_living_basic_construct
{
    // tg: code/modules/mob/living/basic/cult/constructs/juggernaut.dm:29
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_damage_threshold), 10));
        return dot;
    }

    // tg: code/modules/mob/living/basic/cult/constructs/juggernaut.dm:39
    public override async DmTask<object> projectile_hit(obj_projectile hitting_projectile = null, object def_zone = null, float? piercing_hit = null, object blocked = null)
    {
        if (hitting_projectile is not obj_projectile_energy && hitting_projectile is not obj_projectile_beam ||
            !Dm.truthy(prob(40 - Dm.num(round(Dm.num(hitting_projectile.damage) / 3)))))
            return await base.projectile_hit(hitting_projectile, def_zone, piercing_hit, blocked);

        await apply_damage(Dm.num(hitting_projectile.damage) * 0.5f, hitting_projectile.damage_type);
        visible_message(span_danger(I18n.T("\\The [] is reflected by []'s armored shell!", hitting_projectile, this)),
            span_userdanger(I18n.T("\\The [] is reflected by your armored shell!", hitting_projectile)));
        hitting_projectile.reflect(this);
        return BULLET_ACT_FORCE_PIERCE;
    }
}
