// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_bald.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_bald.dm:2
public partial class obj_item_gun_magic_wand_bald : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_bald.dm:12
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        if (!Dm.truthy(suicide))
            visible_message(span_notice(I18n.T("[] gives [] a quick shave.", user, user.p_themselves())));
        var bolt = Dm.@new<obj_projectile_magic_bald>(user.drop_location());
        bolt.firer = user;
        await user.projectile_hit(bolt, BODY_ZONE_HEAD);
        qdel(bolt);
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_bald.dm:33
    public override DmTask<object> process_fire(atom target = null, mob_living user = null, float? message = null,
        object @params = null, string zone_override = null, float? bonus_spread = null)
    {
        zone_override = BODY_ZONE_HEAD; // Head only
        return base.process_fire(target, user, message, @params, zone_override, bonus_spread);
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_bald.dm:21
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        var human = (mob_living_carbon_human)user;
        var dome = human.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart_head;
        if (dome == null || (Dm.truthy(Dm.bitand(dome.head_flags, HEAD_HAIR)) && !Dm.eq(human.hairstyle, "Bald")))
        {
            await base.do_suicide(user);
            visible_message(span_suicide(I18n.T("[] desperately attempts to shave [] in a cry for help.", user, user.p_themselves())));
            return SHAME;
        }

        charges--;
        await user.apply_status_effect(typeof(datum_status_effect_bald_flare));
        await dome.dismember(wounding_type: WOUND_SLASH, silent: TRUE);
        visible_message(span_suicide(I18n.T("As the light fades, it becomes clear that [] has shaved off [] entire head.", user, user.p_their())));
        return null;
    }
}
