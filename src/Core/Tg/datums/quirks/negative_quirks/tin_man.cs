// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/tin_man.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/tin_man.dm:1
public partial class datum_quirk_tin_man : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/tin_man.dm:10
    public override async DmTask add_unique(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        var organ_slots = TgState.Current.datum_quirk_tin_man__add_unique__organ_slots ??= Dm.list(
            Dm.kv(ORGAN_SLOT_HEART, typeof(obj_item_organ_heart_cybernetic_surplus)),
            Dm.kv(ORGAN_SLOT_LUNGS, typeof(obj_item_organ_lungs_cybernetic_surplus)),
            Dm.kv(ORGAN_SLOT_LIVER, typeof(obj_item_organ_liver_cybernetic_surplus)),
            Dm.kv(ORGAN_SLOT_STOMACH, typeof(obj_item_organ_stomach_cybernetic_surplus)));
        var possible_organ_slots = organ_slots.Copy();
        if (!Dm.truthy(CAN_HAVE_BLOOD(human_holder)))
            Dm.remove(ref possible_organ_slots, ORGAN_SLOT_HEART);
        if (HAS_TRAIT(human_holder, TRAIT_NOBREATH))
            Dm.remove(ref possible_organ_slots, ORGAN_SLOT_LUNGS);
        if (HAS_TRAIT(human_holder, TRAIT_LIVERLESS_METABOLISM))
            Dm.remove(ref possible_organ_slots, ORGAN_SLOT_LIVER);
        if (HAS_TRAIT(human_holder, TRAIT_NOHUNGER))
            Dm.remove(ref possible_organ_slots, ORGAN_SLOT_STOMACH);
        if (length(organ_slots) == 0) //what the hell
            return;
        foreach (object organ_slot in Dm.each(possible_organ_slots))
        {
            var organ_path = (Type)possible_organ_slots[organ_slot];
            var new_organ = Dm.@new(organ_path) as obj_item_organ;
            await new_organ.Insert(human_holder, special: TRUE, movement_flags: DELETE_IF_REPLACED);
        }
    }

    // tg: code/datums/quirks/negative_quirks/tin_man.dm:35
    public override DmTask post_add()
    {
        to_chat(quirk_holder, span_bolddanger(I18n.T("Most of your internal organs have been replaced with surplus prosthetics. They are fragile and will easily come apart under duress. Additionally, any EMP will make them stop working entirely.")));
        return DmTask.CompletedTask;
    }
}

public sealed partial class TgState
{
    // tg: code/datums/quirks/negative_quirks/tin_man.dm:13  /datum/quirk/tin_man/add_unique's var/static/list/organ_slots
    internal DmList datum_quirk_tin_man__add_unique__organ_slots;
}
