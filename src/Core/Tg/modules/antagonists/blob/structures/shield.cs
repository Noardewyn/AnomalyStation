// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/structures/shield.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the strong blob and the reflective blob. A strong blob blocks air and heat at full health; a hit that leaves it at
// half or more lets them through, and below half it blocks them again (tg's take_damage, shield.dm:43). The var blocks are
// generated (D111).

// tg: code/modules/antagonists/blob/structures/shield.dm:1
public partial class obj_structure_blob_shield : obj_structure_blob
{
    // tg: code/modules/antagonists/blob/structures/shield.dm:20
    [DmParams("mapload", "owner_overmind")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object owner_overmind = Dm.arg(__extra, 0);
        Waiting.NoSleep(AddElement(typeof(datum_element_blocks_explosives)));
        return base.Initialize(mapload, Dm.forward(__extra, owner_overmind));
    }

    // tg: code/modules/antagonists/blob/structures/shield.dm:24
    public override object scannerreport()
    {
        if (Dm.truthy(atmosblock))
            return I18n.T("Will prevent the spread of atmospheric changes.");
        return I18n.T("N/A");
    }

    // tg: code/modules/antagonists/blob/structures/shield.dm:32
    public override object update_name(float? updates = null)
    {
        object dot = base.update_name(updates);
        name = I18n.T("[][]", (Dm.num(atom_integrity) < (max_integrity * 0.5f)) ? I18n.T("weakened ") : null, Dm.initial(this, (obj_structure_blob_shield p) => p.name));
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/shield.dm:36
    public override object update_desc(float? updates = null)
    {
        object dot = base.update_desc(updates);
        desc = (Dm.num(atom_integrity) < (max_integrity * 0.5f)) ? I18n.T("[]", damaged_desc) : Dm.initial(this, (obj_structure_blob_shield p) => p.desc);
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/shield.dm:40
    [DmParams("damage_amount", "damage_type", "damage_flag", "sound_effect", "attack_dir")]
    public override async DmTask<object> take_damage(object damage_amount = null, string damage_type = null, object damage_flag = null, float? sound_effect = null, object attack_dir = null, float? armour_penetration = null)
    {
        object dot = await base.take_damage(damage_amount, damage_type, damage_flag, sound_effect, attack_dir, armour_penetration);
        if (Dm.truthy(dot) && Dm.num(atom_integrity) > 0)
        {
            atmosblock = Dm.num(Dm.num(atom_integrity) < (max_integrity * 0.5f));
            air_update_turf(TRUE, atmosblock);
        }
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/shield.dm:46
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("[][]", Dm.initial(this, (obj_structure_blob_shield p) => p.icon_state), (Dm.num(atom_integrity) < (max_integrity * 0.5f)) ? "_damaged" : null);
        return await base.update_icon_state(__extra);
    }
}
