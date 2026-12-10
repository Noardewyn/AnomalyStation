// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/prosthetic_organ.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/prosthetic_organ.dm:1
public partial class datum_quirk_prosthetic_organ : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/prosthetic_organ.dm:20  var/static/list/organ_slots
    private static readonly DmList organ_slots = Dm.list(
        ORGAN_SLOT_HEART,
        ORGAN_SLOT_LUNGS,
        ORGAN_SLOT_LIVER,
        ORGAN_SLOT_STOMACH);

    // tg: code/datums/quirks/negative_quirks/prosthetic_organ.dm:19
    public override async DmTask add_unique(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        object preferred_organ = GLOB.organ_choice[client_source?.prefs?.read_preference(typeof(datum_preference_choiced_prosthetic_organ))];
        if (preferred_organ == null) //Client is gone or they chose a random prosthetic
            preferred_organ = GLOB.organ_choice[pick(GLOB.organ_choice)];

        DmList possible_organ_slots = organ_slots.Copy();
        if (!Dm.truthy(CAN_HAVE_BLOOD(human_holder)))
            Dm.remove(ref possible_organ_slots, ORGAN_SLOT_HEART);
        if (HAS_TRAIT(human_holder, TRAIT_NOBREATH))
            Dm.remove(ref possible_organ_slots, ORGAN_SLOT_LUNGS);
        if (HAS_TRAIT(human_holder, TRAIT_LIVERLESS_METABOLISM))
            Dm.remove(ref possible_organ_slots, ORGAN_SLOT_LIVER);
        if (HAS_TRAIT(human_holder, TRAIT_NOHUNGER))
            Dm.remove(ref possible_organ_slots, ORGAN_SLOT_STOMACH);
        if (!Dm.truthy(Dm.length(organ_slots))) //what the hell
            return;

        object organ_slot = pick(possible_organ_slots);
        if (Dm.@in(preferred_organ, possible_organ_slots))
            organ_slot = preferred_organ;
        obj_item_organ prosthetic = null;
        switch (organ_slot)
        {
            case ORGAN_SLOT_HEART:
                prosthetic = Dm.@new<obj_item_organ_heart_cybernetic_surplus>();
                slot_string = "heart";
                break;
            case ORGAN_SLOT_LUNGS:
                prosthetic = Dm.@new<obj_item_organ_lungs_cybernetic_surplus>();
                slot_string = "lungs";
                break;
            case ORGAN_SLOT_LIVER:
                prosthetic = Dm.@new<obj_item_organ_liver_cybernetic_surplus>();
                slot_string = "liver";
                break;
            case ORGAN_SLOT_STOMACH:
                prosthetic = Dm.@new<obj_item_organ_stomach_cybernetic_surplus>();
                slot_string = "stomach";
                break;
        }
        medical_record_text = I18n.T("During physical examination, patient was found to have a low-budget prosthetic []. Removal of these organs is known to be dangerous to the patient as well as the practitioner.", slot_string);
        old_organ = human_holder.get_organ_slot(organ_slot) as obj_item_organ;
        await prosthetic.Insert(human_holder, special: TRUE);
        await old_organ.moveToNullspace();
        STOP_PROCESSING(SSobj, old_organ);
    }

    // tg: code/datums/quirks/negative_quirks/prosthetic_organ.dm:65
    public override DmTask post_add()
    {
        to_chat(quirk_holder, span_bolddanger(I18n.T("Your [] has been replaced with a surplus organ. It is weak and highly unstable. Additionally, any EMP will make it stop working entirely.", slot_string)));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/prosthetic_organ.dm:69
    public override async DmTask remove(params object[] __extra)
    {
        if (old_organ != null)
            await old_organ.Insert(quirk_holder as mob_living_carbon, special: TRUE);
        old_organ = null;
    }
}
