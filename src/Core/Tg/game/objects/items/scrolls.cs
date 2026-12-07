// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/scrolls.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/game/objects/items/scrolls.dm:1
public partial class obj_item_teleportation_scroll : obj_item
{
    // tg: code/game/objects/items/scrolls.dm:17
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        var teleport = Dm.locate<datum_action_cooldown_spell_teleport_area_teleport_wizard_scroll>(actions);
        if (teleport == null)
            return dot;
        teleport.name = name;
        teleport.button_icon = icon;
        teleport.button_icon_state = icon_state;
        RegisterSignal(teleport, COMSIG_SPELL_AFTER_CAST, nameof(on_spell_cast));
        return dot;
    }

    // tg: code/game/objects/items/scrolls.dm:29
    [SignalHandler]
    public virtual void on_spell_cast(datum_action_cooldown_spell cast_spell = null, mob_living cast_on = null)
    {
        uses--;
        if (uses > 0)
            return;
        to_chat(cast_on, span_warning(I18n.T("[] runs out of uses and crumbles to dust!", this)));
        qdel(this);
    }

    // tg: code/game/objects/items/scrolls.dm:41
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        if (uses > 0)
            Dm.append(ref dot, I18n.T("It has [] use\\s remaining.", uses));
        return dot;
    }

    // tg: code/game/objects/items/scrolls.dm:46
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_self(user, modifiers, __extra);
        if (Dm.truthy(dot))
            return dot;
        if (!Dm.truthy(uses))
            return dot;
        if (!ishuman(user))
            return dot;

        var human_user = (mob_living_carbon_human)user;
        if (Dm.truthy(human_user.incapacitated) || !Dm.truthy(human_user.is_holding(this)))
            return dot;
        var teleport = Dm.locate<datum_action_cooldown_spell_teleport_area_teleport_wizard_scroll>(actions);
        if (teleport == null)
        {
            to_chat(user, span_warning(I18n.T("[] seems to be a faulty teleportation scroll, and has no magic associated.", this)));
            return dot;
        }
        if (!Dm.truthy(await teleport.Activate(user)))
            return dot;
        return TRUE;
    }
}
