// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/storage/boxes/_boxes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// M4a P3: the box base (Initialize, the suicide act, the illustration overlay, folding by attack_self).

// tg: code/game/objects/items/storage/boxes/_boxes.dm:2
public partial class obj_item_storage_box : obj_item_storage
{
    // tg: code/game/objects/items/storage/boxes/_boxes.dm:20
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = null;
        dot = base.Initialize(mapload, __extra);
        if (foldable_result == typeof(obj_item_stack_sheet_cardboard))
            Waiting.NoSleep(set_custom_materials(Dm.list(Dm.kv(typeof(datum_material_cardboard), SHEET_MATERIAL_AMOUNT))));
        update_appearance();
        return dot;
    }

    // tg: code/game/objects/items/storage/boxes/_boxes.dm:26
    public override async DmTask<object> suicide_act(mob_living user = null)
    {
        obj_item_bodypart_head myhead = user.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart_head;
        if (Dm.truthy(myhead))
        {
            user.visible_message(span_suicide(I18n.T("[] puts [] head into \\the [] and begins closing it! It looks like [] trying to commit suicide!", user, user.p_their(), this, user.p_theyre())));
            if (Dm.truthy(await myhead.dismember()))
                await myhead.forceMove(this); //force your enemies to kill themselves with your head collection box!
            playsound(user, "desecration-01.ogg", 50, TRUE, -1);
            return BRUTELOSS;
        }
        user.visible_message(span_suicide(I18n.T("[] is beating []self with \\the []! It looks like [] trying to commit suicide!", user, user.p_them(), this, user.p_theyre())));
        return BRUTELOSS;
    }

    // tg: code/game/objects/items/storage/boxes/_boxes.dm:37
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = null;
        dot = await base.update_overlays(__extra);
        if (Dm.truthy(illustration))
            Dm.append(ref dot, illustration);
        return dot;
    }

    // tg: code/game/objects/items/storage/boxes/_boxes.dm:42
    [DmParams("user")]
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        await base.attack_self(user, modifiers, __extra);

        if (!Dm.truthy(foldable_result) || Dm.truthy(Dm.bitand(flags_1, HOLOGRAM_1)))
            return null;
        if (contents.len > 0)
        {
            balloon_alert(user, I18n.T("items inside!"));
            return null;
        }
        if (!ispath(foldable_result))
            return null;

        obj_item result = await Dm.new_async(foldable_result, user.drop_location()) as obj_item;
        balloon_alert(user, I18n.T("folded"));
        qdel(this);
        await user.put_in_hands(result);
        return null;
    }
}
