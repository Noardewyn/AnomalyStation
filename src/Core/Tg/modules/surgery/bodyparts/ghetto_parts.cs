// Translated from tgstation (snapshot 1d99bd7f): code/modules/surgery/bodyparts/ghetto_parts.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
// The wooden peg limbs (the wood stack's recipes): their vars are the generated blocks; each one attaches without surgery.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/surgery/bodyparts/ghetto_parts.dm:1
public partial class obj_item_bodypart_arm_left_ghetto : obj_item_bodypart_arm_left
{
    // tg: code/modules/surgery/bodyparts/ghetto_parts.dm:23
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_EASY_ATTACH, INNATE_TRAIT);
        return dot;
    }
}

// tg: code/modules/surgery/bodyparts/ghetto_parts.dm:27
public partial class obj_item_bodypart_arm_right_ghetto : obj_item_bodypart_arm_right
{
    // tg: code/modules/surgery/bodyparts/ghetto_parts.dm:49
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_EASY_ATTACH, INNATE_TRAIT);
        return dot;
    }
}

// tg: code/modules/surgery/bodyparts/ghetto_parts.dm:53
public partial class obj_item_bodypart_leg_left_ghetto : obj_item_bodypart_leg_left
{
    // tg: code/modules/surgery/bodyparts/ghetto_parts.dm:73
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_EASY_ATTACH, INNATE_TRAIT);
        return dot;
    }
}

// tg: code/modules/surgery/bodyparts/ghetto_parts.dm:77
public partial class obj_item_bodypart_leg_right_ghetto : obj_item_bodypart_leg_right
{
    // tg: code/modules/surgery/bodyparts/ghetto_parts.dm:97
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_EASY_ATTACH, INNATE_TRAIT);
        return dot;
    }
}
