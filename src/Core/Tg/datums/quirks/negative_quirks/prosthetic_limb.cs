// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/prosthetic_limb.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/prosthetic_limb.dm:1
public partial class datum_quirk_prosthetic_limb : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/prosthetic_limb.dm:19
    public override async DmTask add_unique(client client_source = null)
    {
        object limb_type = GLOB.prosthetic_limb_choice[client_source?.prefs?.read_preference(typeof(datum_preference_choiced_prosthetic))];
        if (limb_type == null) //Client gone or they chose a random prosthetic
            limb_type = GLOB.prosthetic_limb_choice[pick(GLOB.prosthetic_limb_choice)];
        limb_zone = Dm.initial(limb_type, (obj_item_bodypart b) => b.body_zone);

        var human_holder = quirk_holder as mob_living_carbon_human;
        var surplus = Dm.@new((System.Type)limb_type) as obj_item_bodypart;
        slot_string = Dm.str(surplus.plaintext_zone);

        medical_record_text = I18n.T("Patient uses a low-budget prosthetic on the [].", slot_string);
        await human_holder.del_and_replace_bodypart(surplus, special: TRUE);
    }

    // tg: code/datums/quirks/negative_quirks/prosthetic_limb.dm:32
    public override DmTask post_add()
    {
        to_chat(quirk_holder, span_bolddanger(I18n.T("Your [] has been replaced with a surplus prosthetic. It has almost no muscle force, and makes you unhealthier by just having it. Additionally, you need to use a welding tool and cables to repair it, instead of sutures and regenerative meshes.", slot_string)));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/prosthetic_limb.dm:36
    public override async DmTask remove(params object[] __extra)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        await human_holder.reset_to_original_bodypart(limb_zone);
    }
}
