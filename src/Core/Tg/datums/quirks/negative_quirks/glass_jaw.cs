// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/glass_jaw.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/glass_jaw.dm:1
public partial class datum_quirk_glass_jaw : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/glass_jaw.dm:15
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        //randomly picks between blue or red equipment for goodies
        if (prob(50))
            mail_goodies = Dm.list(
                typeof(obj_item_clothing_gloves_boxing),
                typeof(obj_item_clothing_mask_luchador_rudos));
        else
            mail_goodies = Dm.list(
                typeof(obj_item_clothing_gloves_boxing_blue),
                typeof(obj_item_clothing_mask_luchador_tecnicos));
    }

    // tg: code/datums/quirks/negative_quirks/glass_jaw.dm:29
    public override DmTask add(client client_source = null)
    {
        RegisterSignal(quirk_holder, COMSIG_MOB_APPLY_DAMAGE, nameof(punch_out));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/glass_jaw.dm:32
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, COMSIG_MOB_APPLY_DAMAGE);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/glass_jaw.dm:35
    [SignalHandler]
    public virtual void punch_out(mob_living_carbon source = null, object damage = null, object damagetype = null, object def_zone = null, object blocked = null, object wound_bonus = null, object exposed_wound_bonus = null, object sharpness = null, object attack_direction = null, object attacking_item = null)
    {
        if (def_zone is obj_item_bodypart hitting)
            def_zone = hitting.body_zone;
        if (!Equals(damagetype, BRUTE) || !Equals(def_zone, BODY_ZONE_HEAD))
            return;
        float dmg = Dm.num(damage);
        if (dmg < 5)
            return;
        //blunt items are more likely to knock out, but sharp ones are still capable of doing it
        if (prob(CEILING(dmg * (Dm.truthy(Dm.bitand(sharpness, Dm.bitor(SHARP_EDGED, SHARP_POINTY))) ? 0.65f : 1), 1)))
        {
            //don't display the message if little mac is already KO'd
            if (!IS_UNCONSCIOUS(source))
                source.visible_message(
                    span_warning(I18n.T("[] gets knocked out!", source)),
                    span_userdanger(I18n.T("You get knocked out!")),
                    vision_distance: COMBAT_MESSAGE_RANGE);
            Waiting.NoSleep(source.Unconscious(3 * SECONDS));
        }
    }
}
