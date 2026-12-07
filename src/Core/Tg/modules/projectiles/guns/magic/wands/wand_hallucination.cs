// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_hallucination.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_hallucination.dm:27
public partial class obj_item_gun_magic_wand_hallucination : obj_item_gun_magic_wand
{
    internal static Type pick_hallucination() => (Type)pick(
        typeof(datum_hallucination_death), typeof(datum_hallucination_death_dust),
        typeof(datum_hallucination_delusion_preset_carp), typeof(datum_hallucination_delusion_preset_corgi),
        typeof(datum_hallucination_delusion_preset_cyborg), typeof(datum_hallucination_delusion_preset_ghost),
        typeof(datum_hallucination_delusion_preset_monkey), typeof(datum_hallucination_delusion_preset_skeleton),
        typeof(datum_hallucination_delusion_preset_syndies), typeof(datum_hallucination_delusion_preset_zombie),
        typeof(datum_hallucination_fire), typeof(datum_hallucination_hazard_lava), typeof(datum_hallucination_hazard_chasm),
        typeof(datum_hallucination_hazard_anomaly), typeof(datum_hallucination_ice), typeof(datum_hallucination_oh_yeah),
        typeof(datum_hallucination_shock), typeof(datum_hallucination_xeno_attack));

    // tg: code/modules/projectiles/guns/magic/wands/wand_hallucination.dm:37
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        await user.cause_hallucination(pick_hallucination(), "wand");
        charges--;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_hallucination.dm:43
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        charges--;
        playsound(user, fire_sound, 50, TRUE);
        var mirage = Dm.@new<mob_living_basic_illusion_mirage>(get_turf(this));
        await mirage.mock_as(user, 15 * SECONDS);
        await mirage.AddElement(typeof(datum_element_content_barfer));

        qdel(mirage.ai_controller);
        mirage.ai_controller = Dm.@new<datum_ai_controller_basic_controller_simple_simple_hostile_obstacles>(mirage);

        var our_stuff = await user.unequip_everything() as DmList;
        foreach (atom_movable thing in Dm.each<atom_movable>(our_stuff))
            await thing.forceMove(mirage);
        user.ghostize();
        qdel(user);
        return MANUAL_SUICIDE;
    }
}

// tg: code/modules/projectiles/guns/magic/wands/wand_hallucination.dm:64
public partial class obj_projectile_magic_hallucination : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_hallucination.dm:69
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is mob_living_carbon victim)
            await victim.cause_hallucination(obj_item_gun_magic_wand_hallucination.pick_hallucination(), "wand");
        return result;
    }
}
