// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/ruin_defender/living_floor.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the living floor, a flooring tile that bites whoever steps on it or next to it and can only be killed by prying it
// up with a crowbar. The var blocks and the AI controller's behaviour tree are generated.

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/ruin_defender/living_floor.dm:50  var/static/list/connections (a proc-level static, rules 10.6)
    internal DmList mob_living_basic_living_floor__Initialize__connections;
}

// tg: code/modules/mob/living/basic/ruin_defender/living_floor.dm:10
public partial class mob_living_basic_living_floor : mob_living_basic
{
    // tg: code/modules/mob/living/basic/ruin_defender/living_floor.dm:47
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        add_traits(Dm.list(TRAIT_GODMODE, TRAIT_IMMOBILIZED), INNATE_TRAIT); //nothing but crowbars may kill us
        DmList connections = TgState.Current.mob_living_basic_living_floor__Initialize__connections ??= Dm.list(
            Dm.kv(COMSIG_ATOM_ENTERED, nameof(look_aggro)),
            Dm.kv(COMSIG_ATOM_EXITED, nameof(look_deaggro)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_connect_range), this, connections, 1, Dm.named("works_in_containers", FALSE)));
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/living_floor.dm:53
    [SignalHandler]
    public virtual void look_aggro(datum source = null, mob_living victim = null)
    {
        if (!istype(victim, typeof(mob_living)) || istype(victim, typeof(mob_living_basic_living_floor)) || victim.stat == DEAD)
            return;
        if (victim.loc == loc) //guaranteed bite
        {
            datum_targeting_strategy targeting = GET_TARGETING_STRATEGY((ai_controller as datum_ai_controller).blackboard[BB_TARGETING_STRATEGY]);
            if (Dm.truthy(Waiting.NoSleep(targeting.is_valid_target(this, victim))))
                Waiting.NoSleep(melee_attack(victim));
        }
        icon_state = icon_aggro;
        desc = desc_aggro;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/living_floor.dm:64
    [SignalHandler]
    public virtual void look_deaggro(datum source = null, mob_living victim = null)
    {
        if (!istype(victim, typeof(mob_living)) && !istype(victim, typeof(mob_living_basic_living_floor)))
            return;
        icon_state = Dm.initial(this, (mob_living_basic_living_floor p) => p.icon_state);
        desc = Dm.initial(this, (mob_living_basic_living_floor p) => p.desc_aggro);
    }

    // tg: code/modules/mob/living/basic/ruin_defender/living_floor.dm:70
    public override void med_hud_set_health()
    {
        return;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/living_floor.dm:73
    public override object med_hud_set_status()
    {
        return null;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/living_floor.dm:76
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        balloon_alert(user, I18n.T("prying..."));
        playsound(this, Dm.resource("sound/items/tools/crowbar.ogg"), 45, TRUE);
        if (!Dm.truthy(await do_after(user, 5 * SECONDS, this)))
            return ITEM_INTERACT_BLOCKING;

        Dm.@new<obj_effect_gibspawner_generic>(loc);
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }
}
