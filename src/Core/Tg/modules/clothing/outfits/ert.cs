// Translated from tgstation (snapshot 1d99bd7f): code/modules/clothing/outfits/ert.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the CentCom, response team, intern, deathsquad and militia outfits. The var blocks are generated; the MOD suit
// types at the file's end (emergency_medical) were live before.

// tg: code/modules/clothing/outfits/ert.dm:1
public partial class datum_outfit_centcom : datum_outfit
{
    // tg: code/modules/clothing/outfits/ert.dm:4
    public override async DmTask post_equip(mob_living_carbon_human centcom_member = null, float? visuals_only = null)
    {
        if (Dm.truthy(visuals_only))
            return;
        var mindshield = Dm.@new<obj_item_implant_mindshield>(centcom_member); //hmm lets have centcom officials become revs
        await mindshield.implant(centcom_member, null, silent: TRUE);
    }
}

// tg: code/modules/clothing/outfits/ert.dm:11
public partial class datum_outfit_centcom_ert : datum_outfit_centcom
{
    // tg: code/modules/clothing/outfits/ert.dm:20
    public override async DmTask post_equip(mob_living_carbon_human H = null, float? visuals_only = null)
    {
        if (Dm.truthy(visuals_only))
            return;

        var R = H.ears as obj_item_radio_headset;
        R.set_frequency(FREQ_CENTCOM);
        R.freqlock = RADIO_FREQENCY_LOCKED;
        if (additional_radio != null)
        {
            R.keyslot2 = Dm.@new(additional_radio);
            R.recalculateChannels();
        }

        var W = H.wear_id as obj_item_card_id;
        if (W != null)
        {
            W.registered_name = H.real_name;
            W.update_label();
            await W.update_icon();
        }
        await base.post_equip(H, visuals_only);
    }
}

// tg: code/modules/clothing/outfits/ert.dm:155
public partial class datum_outfit_centcom_centcom_official : datum_outfit_centcom
{
    // tg: code/modules/clothing/outfits/ert.dm:174
    public override async DmTask post_equip(mob_living_carbon_human H = null, float? visuals_only = null)
    {
        if (Dm.truthy(visuals_only))
            return;

        var pda = H.r_store as obj_item_modular_computer_pda_crew_heads;
        pda.imprint_id(H.real_name, "CentCom Official");

        var W = H.wear_id as obj_item_card_id;
        W.registered_name = H.real_name;
        W.update_label();
        await W.update_icon();
        await base.post_equip(H, visuals_only);
    }
}

// tg: code/modules/clothing/outfits/ert.dm:271
public partial class datum_outfit_centcom_ert_clown : datum_outfit_centcom_ert
{
    // tg: code/modules/clothing/outfits/ert.dm:289
    public override async DmTask post_equip(mob_living_carbon_human H = null, float? visuals_only = null)
    {
        await base.post_equip(H, visuals_only);
        if (Dm.truthy(visuals_only))
            return;
        ADD_TRAIT(H.mind, TRAIT_NAIVE, INNATE_TRAIT);
        await H.dna.add_mutation(typeof(datum_mutation_clumsy), MUTATION_SOURCE_CLOWN_CLUMSINESS);
    }
}

// tg: code/modules/clothing/outfits/ert.dm:297
public partial class datum_outfit_centcom_centcom_intern : datum_outfit_centcom
{
    // tg: code/modules/clothing/outfits/ert.dm:313
    public override async DmTask post_equip(mob_living_carbon_human H = null, float? visuals_only = null)
    {
        if (Dm.truthy(visuals_only))
            return;

        var W = H.wear_id as obj_item_card_id;
        W.registered_name = H.real_name;
        W.update_label();
        await W.update_icon();
        await base.post_equip(H, visuals_only);
    }
}

// tg: code/modules/clothing/outfits/ert.dm:431
public partial class datum_outfit_centcom_death_commando : datum_outfit_centcom
{
    // tg: code/modules/clothing/outfits/ert.dm:458
    public override async DmTask post_equip(mob_living_carbon_human squaddie = null, float? visuals_only = null)
    {
        var visor = Dm.@new<obj_item_organ_eyes_robotic_tacvisor_deathsquad>();
        await visor.Insert(squaddie, movement_flags: DELETE_IF_REPLACED);

        if (Dm.truthy(visuals_only))
            return;

        var radio = squaddie.ears as obj_item_radio;
        radio.set_frequency(FREQ_CENTCOM);
        radio.freqlock = RADIO_FREQENCY_LOCKED;
        var id = squaddie.wear_id as obj_item_card_id;
        id.registered_name = squaddie.real_name;
        id.update_label();
        await id.update_icon();
        await base.post_equip(squaddie, visuals_only);
    }
}

// tg: code/modules/clothing/outfits/ert.dm:475
public partial class datum_outfit_centcom_death_commando_officer : datum_outfit_centcom_death_commando
{
    // tg: code/modules/clothing/outfits/ert.dm:480
    public override async DmTask post_equip(mob_living_carbon_human squaddie = null, float? visuals_only = null)
    {
        await base.post_equip(squaddie, visuals_only);
        var mod = squaddie.back as obj_item_mod_control;
        if (!istype(mod, typeof(obj_item_mod_control)))
            return;
        var helmet = mod.get_part_from_slot(ITEM_SLOT_HEAD) as obj_item_clothing;
        var beret = Dm.@new<obj_item_clothing_head_helmet_space_beret>(helmet);
        var component = helmet.GetComponent(typeof(datum_component_hat_stabilizer)) as datum_component_hat_stabilizer;
        await component.attach_hat(beret);
        await squaddie.update_clothing(helmet.slot_flags);
    }
}
