// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wand.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wand.dm:2
public partial class obj_item_gun_magic_wand : obj_item_gun_magic
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:18
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        if (!Dm.truthy(variable_charges) || prob(25))
            return base.Initialize(mapload, __extra);
        max_charges = MathF.Ceiling(max_charges / (prob(33) ? 3 : 2));
        return base.Initialize(mapload, __extra);
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:28
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        var result = await base.examine(user, __extra);
        Dm.append(ref result, Dm.eq(charges, 1) ? I18n.T("Has one charge remaining.") : I18n.T("Has [] charges remaining.", charges));
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:32
    public override DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("[][]", base_icon_state, Dm.truthy(charges) ? null : "-drained");
        return base.update_icon_state(__extra);
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:36
    public override DmTask<object> attack__proc(mob_living target_mob = null, mob_living user = null, DmList modifiers = null,
        object attack_modifiers = null, params object[] __extra) =>
        target_mob == user ? DmTask<object>.FromResult(null) : base.attack__proc(target_mob, user, modifiers, attack_modifiers, __extra);

    // tg: code/modules/projectiles/guns/magic/wand.dm:41
    public override async DmTask<object> try_fire_gun(atom target = null, mob_living user = null, object @params = null)
    {
        if (!Dm.truthy(charges))
        {
            await shoot_with_empty_chamber(user);
            return FALSE;
        }

        object result;
        if (target == user)
        {
            if (Dm.truthy(no_den_usage) && get_area(user) is area_centcom_wizard_station)
            {
                to_chat(user, span_warning(I18n.T("You know better than to violate the security of The Den, best wait until you leave to use [].", this)));
                return FALSE;
            }
            await zap_self(user);
            result = TRUE;
        }
        else
            result = await base.try_fire_gun(target, user, @params);
        if (Dm.truthy(result))
            update_appearance();
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:60
    public virtual async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        user.visible_message(span_danger(I18n.T("[] zaps []self with [].", user, user.p_them(), this)));
        playsound(user, fire_sound, 50, TRUE);
        user.log_message(Dm.text("zapped []self with a <b>[]</b>", user.p_them(), this), LOG_ATTACK);
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:65
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await zap_self(user, suicide: TRUE);
        return FIRELOSS;
    }
}
