// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/abductor/equipment/gear/abductor_items.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the alien firing pin (only a mind with the abductors' knowledge fires its gun) and the shrink ray, whose one-shot copy
// lies in the heretic away mission. The abductors' other gear waits for the abductors. The var blocks are generated.

// tg: code/modules/antagonists/abductor/equipment/gear/abductor_items.dm:236
public partial class obj_item_firing_pin_abductor : obj_item_firing_pin
{
    // tg: code/modules/antagonists/abductor/equipment/gear/abductor_items.dm:242
    public override async DmTask<object> pin_auth(mob_living user = null)
    {
        await DmTask.CompletedTask;
        return HAS_MIND_TRAIT(user, TRAIT_ABDUCTOR_KNOWLEDGE) ? TRUE : FALSE;
    }
}

// tg: code/modules/antagonists/abductor/equipment/gear/abductor_items.dm:255
public partial class obj_item_gun_energy_recharge_shrink_ray : obj_item_gun_energy_recharge
{
    // tg: code/modules/antagonists/abductor/equipment/gear/abductor_items.dm:269
    public override async DmTask<object> suicide_act(mob_living user = null)
    {
        await base.suicide_act(user);
        user.visible_message(span_suicide(I18n.T("[] points [] at [] head, it looks like [] going to commit suicide!", user, this, user.p_their(), user.p_theyre())));
        // we want an animation, so lets manually handle suicide.
        _addtimer(Dm.@new<datum_callback>(this, nameof(shrink_death), user), 0, file: "code/modules/antagonists/abductor/equipment/gear/abductor_items.dm", line: 273);
        return MANUAL_SUICIDE;
    }

    // tg: code/modules/antagonists/abductor/equipment/gear/abductor_items.dm:276
    public virtual async DmTask shrink_death(mob_living user = null)
    {
        matrix shrink = (user.transform as matrix ?? Dm.matrix()).Scale(0.1f, 0.1f);
        Dm.animate(user, 30 * SECONDS, Dm.named("transform", shrink));
        // Have to wait until the animate is done
        await Dm.sleep(30 * SECONDS);
        await user.gib(DROP_ALL_REMAINS);
    }
}
