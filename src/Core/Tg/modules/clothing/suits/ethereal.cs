// Translated from tgstation (snapshot 1d99bd7f): code/modules/clothing/suits/ethereal.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the ethereal raincoat and its hood, and the trailwarden oilcoat that takes an ethereal wearer's colour. The
// glowing pattern on the emissive plane is DV12. The var blocks are generated (D111).

// tg: code/modules/clothing/suits/ethereal.dm:1
public partial class obj_item_clothing_suit_hooded_ethereal_raincoat : obj_item_clothing_suit_hooded
{
    // tg: code/modules/clothing/suits/ethereal.dm:16
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(update_icon(UPDATE_OVERLAYS));
        Waiting.NoSleep(AddElement(typeof(datum_element_adjust_fishing_difficulty), -5));
        return dot;
    }

    // tg: code/modules/clothing/suits/ethereal.dm:21
    public override object worn_overlays(mutable_appearance standing = null, float? isinhands = null, object icon_file = null, float? bodyshape = null)
    {
        bodyshape ??= NONE;
        object dot = base.worn_overlays(standing, isinhands, icon_file, bodyshape);
        // DEVIATION(DV12): if(!isinhands) . += emissive_appearance('icons/mob/clothing/suits/ethereal.dmi', "eth_raincoat_glow_worn",
        // offset_spokesman = src, alpha = src.alpha): the worn pattern's glow on the emissive plane is not created
        return dot;
    }

    // tg: code/modules/clothing/suits/ethereal.dm:26
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        // DEVIATION(DV12): . += emissive_appearance('icons/obj/clothing/suits/ethereal.dmi', "eth_raincoat_glow", offset_spokesman = src,
        // alpha = src.alpha): the pattern's glow on the emissive plane is not created
        return dot;
    }
}

// tg: code/modules/clothing/suits/ethereal.dm:30
public partial class obj_item_clothing_suit_hooded_ethereal_raincoat_trailwarden : obj_item_clothing_suit_hooded_ethereal_raincoat
{
    // tg: code/modules/clothing/suits/ethereal.dm:37
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_adjust_fishing_difficulty), -7));
        return dot;
    }

    // tg: code/modules/clothing/suits/ethereal.dm:41
    public override async DmTask equipped__proc(mob user = null, object slot = null, float? initial = null)
    {
        await base.equipped__proc(user, slot, initial);
        if (isethereal(user) && Dm.truthy(Dm.bitand(slot, ITEM_SLOT_OCLOTHING)))
        {
            mob_living_carbon_human ethereal = user as mob_living_carbon_human;
            to_chat(ethereal, span_notice(I18n.T("[] gently quivers for a moment as you put it on.", this)));
            await set_greyscale((ethereal.dna.species as datum_species).fixed_mut_color);
            await ethereal.update_worn_oversuit();
        }
    }
}

// tg: code/modules/clothing/suits/ethereal.dm:58
public partial class obj_item_clothing_head_hooded_ethereal_rainhood_trailwarden : obj_item_clothing_head_hooded_ethereal_rainhood
{
    // tg: code/modules/clothing/suits/ethereal.dm:60
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_adjust_fishing_difficulty), -6));
        return dot;
    }
}
