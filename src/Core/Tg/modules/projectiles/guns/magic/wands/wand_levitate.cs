// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_levitate.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_levitate.dm:41
public partial class obj_projectile_magic_levitate : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_levitate.dm:45
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living victim)
            await victim.apply_status_effect(typeof(datum_status_effect_levitate));
        return result;
    }
}

// tg: code/modules/projectiles/guns/magic/wands/wand_levitate.dm:52
public partial class datum_status_effect_levitate : datum_status_effect
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_levitate.dm:58
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        owner.visible_message(span_warning(I18n.T("[] floats into the air!", owner)));
        await owner.AddElement(typeof(datum_element_forced_gravity), 0);
        owner.add_filter("antigrav_glow", 2, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", "#de3aff48"), Dm.kv("size", 2)));
        return await base.on_apply(__extra);
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_levitate.dm:64
    public override async DmTask<object> on_remove()
    {
        owner.visible_message(span_notice(I18n.T("[] gently descends to the ground", owner)));
        owner.RemoveElement(typeof(datum_element_forced_gravity), 0);
        owner.remove_filter("antigrav_glow");
        return await base.on_remove();
    }
}
