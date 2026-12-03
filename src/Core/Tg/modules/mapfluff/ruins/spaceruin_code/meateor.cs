// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/meateor.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the meateor's fluff (the meta central domain's): the bloody, sloshing base, the hollowed pod and the meaty eggs. The flesh
// pod that hides an organ prize, the perforated tiger cultist and the ritual wine are not ported. The var blocks are generated.

/// Abstract holder object for shared behaviour
// tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:42
public partial class obj_structure_meateor_fluff : obj_structure
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:46
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_bloody_spreader)));
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:50
    public override object play_attack_sound(object damage_amount = null, string damage_type = null, object damage_flag = null, params object[] __extra)
    {
        switch (damage_type)
        {
            case BRUTE:
                if (Dm.truthy(damage_amount))
                    playsound(loc as atom, Dm.resource("sound/effects/blob/attackblob.ogg"), vol: 50, vary: TRUE, pressure_affected: FALSE);
                else
                    playsound(loc as atom, Dm.resource("sound/effects/meatslap.ogg"), vol: 50, vary: TRUE, pressure_affected: FALSE);
                break;
            case BURN:
                playsound(loc as atom, Dm.resource("sound/effects/wounds/sizzle1.ogg"), vol: 100, vary: TRUE, pressure_affected: FALSE);
                break;
        }
        return null;
    }
}

// tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:120
public partial class obj_structure_meateor_fluff_flesh_pod_open : obj_structure_meateor_fluff
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:126
    public override async DmTask atom_destruction(object damage_flag = null)
    {
        Dm.@new<obj_effect_gibspawner_human>(loc);
        await base.atom_destruction(damage_flag);
    }
}

/// Decorative fluff egg object
// tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:131
public partial class obj_structure_meateor_fluff_abandoned_headcrab_egg : obj_structure_meateor_fluff
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:137
    public override async DmTask atom_destruction(object damage_flag = null)
    {
        Dm.@new<obj_effect_decal_cleanable_blood_xeno>(loc);
        playsound(loc as atom, Dm.resource("sound/effects/footstep/gib_step.ogg"), vol: 50, vary: TRUE, pressure_affected: FALSE);
        await base.atom_destruction(damage_flag);
    }
}
