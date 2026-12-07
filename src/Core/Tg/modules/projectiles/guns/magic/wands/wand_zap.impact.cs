// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_zap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_zap.dm:35
public partial class obj_projectile_magic_zap : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_zap.dm:48
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is not mob_living victim || blocked >= 100)
        {
            do_sparks(1, TRUE, this);
            return result;
        }
        await victim.add_mood_event("tased", typeof(datum_mood_event_tased));
        victim.SEND_SIGNAL(COMSIG_LIVING_MINOR_SHOCK, Dm.list(victim));
        if (!Dm.truthy(victim.check_stun_immunity(CANKNOCKDOWN)))
            _addtimer(Dm.@new<datum_callback>(victim, nameof(victim.do_jitter_animation), 20), 5);
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_zap.dm:59
    public override async DmTask on_range()
    {
        do_sparks(1, TRUE, this);
        await base.on_range();
    }
}
