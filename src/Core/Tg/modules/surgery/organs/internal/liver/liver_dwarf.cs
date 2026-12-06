// The port's own code (DV931; docs/ai/specs/dwarf.md): the dwarven liver, the dwarf's mutantliver. Not a translation; it stands on tg's
// liver (code/modules/surgery/organs/internal/liver/_liver.dm).
using Anomaly.Core.DmShim;
using static Anomaly.Core.Tg.Defines;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.obj_item_organ_liver_dwarf))]

namespace Anomaly.Core.Tg;

/// <summary>DEVIATION(DV931): the dwarven liver, tg's liver with twice its health (200, as tg's cybernetic livers raise theirs).</summary>
[DmPath("/obj/item/organ/liver/dwarf")]
public partial class obj_item_organ_liver_dwarf : obj_item_organ_liver
{
    public obj_item_organ_liver_dwarf()
    {
        name = "dwarven liver";
        desc = "A heavy, dark liver, tough as old leather. It has seen a great deal of ale.";
        maxHealth = 2 * STANDARD_ORGAN_THRESHOLD;
    }
}
