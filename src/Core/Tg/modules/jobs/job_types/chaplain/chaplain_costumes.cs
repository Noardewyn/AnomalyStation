// Translated from tgstation (snapshot 1d99bd7f): code/modules/jobs/job_types/chaplain/chaplain_costumes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the chaplain's robes and hoodies take the chaplain's suit storage list, and the holy armours rustle as their
// wearer moves and texture the wearer's limbs. The var blocks are generated.

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:3
public partial class obj_item_clothing_suit_chaplainsuit : obj_item_clothing_suit
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:9
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        allowed = GLOB.chaplain_suit_allowed;
        return dot;
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:30
public partial class obj_item_clothing_suit_hooded_chaplainsuit : obj_item_clothing_suit_hooded
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:33
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        allowed = GLOB.chaplain_suit_allowed;
        return dot;
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:142
public partial class obj_item_clothing_suit_chaplainsuit_armor_clock : obj_item_clothing_suit_chaplainsuit_armor
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:149
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_item_equipped_movement_rustle), SFX_PLATE_ARMOR_RUSTLE, 8));
        Waiting.NoSleep(AddElement(typeof(datum_element_equipment_bodypart_texture), BODY_ZONE_CHEST, typeof(datum_bodypart_texture_mesh_drake)));
        return dot;
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:167
public partial class obj_item_clothing_suit_chaplainsuit_armor_templar : obj_item_clothing_suit_chaplainsuit_armor
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:174
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_item_equipped_movement_rustle), SFX_PLATE_ARMOR_RUSTLE, 8));
        Waiting.NoSleep(AddElement(typeof(datum_element_equipment_bodypart_texture), BODY_ZONE_CHEST, typeof(datum_bodypart_texture_mesh_biosuit_dark)));
        return dot;
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:187
public partial class obj_item_clothing_head_helmet_chaplain_ancient : obj_item_clothing_head_helmet_chaplain
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:193
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_equipment_bodypart_texture), BODY_ZONE_HEAD, typeof(datum_bodypart_texture_mesh_biosuit_dark)));
        return dot;
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:197
public partial class obj_item_clothing_suit_chaplainsuit_armor_ancient : obj_item_clothing_suit_chaplainsuit_armor
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:204
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_item_equipped_movement_rustle), SFX_PLATE_ARMOR_RUSTLE, 8));
        Waiting.NoSleep(AddElement(typeof(datum_element_equipment_bodypart_texture), BODY_ZONE_CHEST, typeof(datum_bodypart_texture_mesh_biosuit_dark)));
        return dot;
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:232
public partial class obj_item_clothing_suit_chaplainsuit_armor_crusader : obj_item_clothing_suit_chaplainsuit_armor
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:241
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_item_equipped_movement_rustle), SFX_PLATE_ARMOR_RUSTLE, 8));
        return dot;
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:261
public partial class obj_item_clothing_head_helmet_chaplain_heretic : obj_item_clothing_head_helmet_chaplain
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:269
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_equipment_bodypart_texture), BODY_ZONE_HEAD, typeof(datum_bodypart_texture_mesh_heretic)));
        return dot;
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:273
public partial class obj_item_clothing_suit_chaplainsuit_armor_heretic : obj_item_clothing_suit_chaplainsuit_armor
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:280
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_equipment_bodypart_texture), BODY_ZONE_CHEST, typeof(datum_bodypart_texture_mesh_heretic)));
        return dot;
    }
}

// tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:284
public partial class obj_item_clothing_suit_hooded_chaplain_hoodie : obj_item_clothing_suit_hooded
{
    // tg: code/modules/jobs/job_types/chaplain/chaplain_costumes.dm:296
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        allowed = GLOB.chaplain_suit_allowed;
        return dot;
    }
}
