// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the beady eyes that grow out of a meateor's floor (the meta central domain's), lit and blinking. The var block is
// generated.

public partial class datum_controller_global_vars
{
    /// List of all the meteor eyeballs so we can gib them upon meteor death
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm:5  GLOBAL_LIST_EMPTY(meteor_eyeballs)
    public DmList meteor_eyeballs;

    public virtual void InitGlobalmeteor_eyeballs()
    {
        meteor_eyeballs = Dm.list();
        Dm.append(ref gvars_datum_init_order, "meteor_eyeballs");
    }
}

/// Basically just an organic floor light
// tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm:8
public partial class obj_structure_meateor_fluff_eyeball : obj_structure_meateor_fluff
{
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm:1
    public const float EYEBALL_BLINK_INTERVAL_MIN = 10 * SECONDS;
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm:2
    public const float EYEBALL_BLINK_INTERVAL_MAX = 30 * SECONDS;

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm:16
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Dm.append(GLOB.meteor_eyeballs, this);
        Waiting.NoSleep(set_light(l_range: 4, l_color: COLOR_VERY_SOFT_YELLOW));
        blink();
        return dot;
    }

    /// Play a blinking animation and queue it again
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm:23
    public virtual void blink()
    {
        flick("eyeball_blink", this);
        _addtimer(Dm.@new<datum_callback>(this, nameof(blink)), rand(EYEBALL_BLINK_INTERVAL_MIN, EYEBALL_BLINK_INTERVAL_MAX), TIMER_DELETE_ME, file: "code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm", line: 25);
    }

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm:27
    public override async DmTask atom_destruction(object damage_flag = null)
    {
        Dm.@new<obj_effect_gibspawner_generic>(loc);
        await base.atom_destruction(damage_flag);
    }

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_eyeball.dm:31
    public override object Destroy(float? force = null)
    {
        Dm.remove(GLOB.meteor_eyeballs, this);
        return base.Destroy(force);
    }
}
