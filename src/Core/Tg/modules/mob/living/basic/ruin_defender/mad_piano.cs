// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/ruin_defender/mad_piano.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the mad piano, which looks like a regular piano until someone steps next to it, then wakes up for a few seconds
// and bites. The var blocks, the AI controller and its behaviour tree are generated.

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/ruin_defender/mad_piano.dm:38  var/static/list/connections (a proc-level static, rules 10.6)
    internal DmList mob_living_basic_mad_piano__Initialize__connections;
}

//the mad piano
//looks like a regular piano, then if you get close it wakes up and bites you
// tg: code/modules/mob/living/basic/ruin_defender/mad_piano.dm:5
public partial class mob_living_basic_mad_piano : mob_living_basic
{
    // tg: code/modules/mob/living/basic/ruin_defender/mad_piano.dm:38
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        DmList connections = TgState.Current.mob_living_basic_mad_piano__Initialize__connections ??= Dm.list(
            Dm.kv(COMSIG_ATOM_ENTERED, nameof(aggro_tantrum)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_connect_range), this, connections, 1, Dm.named("works_in_containers", FALSE)));
        Waiting.NoSleep(AddElementTrait(TRAIT_WADDLING, INNATE_TRAIT, typeof(datum_element_waddling)));
        Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), typeof(obj_effect_gibspawner_robot)));
        ADD_TRAIT(this, TRAIT_IMMOBILIZED, TRAIT_GENERIC);
        ADD_TRAIT(this, TRAIT_PACIFISM, TRAIT_GENERIC);
        name_calm = name;
        icon_calm = icon_state;
        desc_calm = desc;
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/mad_piano.dm:49
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (tantrum_time <= world.time) // COOLDOWN_FINISHED(src, tantrum_time)
            calm_down();
        return null;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/mad_piano.dm:54
    [SignalHandler]
    public virtual void aggro_tantrum(datum source = null, mob_living victim = null)
    {
        if (!istype(victim, typeof(mob_living_carbon)) || victim.stat == DEAD)
            return;
        tantrum_time = tantrum_time_duration;
        name = name_aggro;
        icon_state = icon_aggro;
        desc = desc_aggro;
        REMOVE_TRAIT(this, TRAIT_IMMOBILIZED, TRAIT_GENERIC);
        REMOVE_TRAIT(this, TRAIT_PACIFISM, TRAIT_GENERIC);
        tantrum_time = world.time + tantrum_time_duration; // COOLDOWN_START(src, tantrum_time, tantrum_time_duration)
        START_PROCESSING(SSprocessing, this);
    }

    // tg: code/modules/mob/living/basic/ruin_defender/mad_piano.dm:66
    public virtual void calm_down(datum source = null)
    {
        if (!(tantrum_time <= world.time)) // !COOLDOWN_FINISHED(src, tantrum_time)
            return;
        icon_state = Dm.str(icon_calm);
        desc = Dm.str(desc_calm);
        name = Dm.str(name_calm);
        ADD_TRAIT(this, TRAIT_IMMOBILIZED, TRAIT_GENERIC);
        ADD_TRAIT(this, TRAIT_PACIFISM, TRAIT_GENERIC);
        STOP_PROCESSING(SSprocessing, this);
    }

    // tg: code/modules/mob/living/basic/ruin_defender/mad_piano.dm:77
    public override void med_hud_set_health() //sneaky sneaky sneaky
    {
        return;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/mad_piano.dm:80
    public override object med_hud_set_status()
    {
        return null;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/mad_piano.dm:83
    public override object Destroy(float? force = null)
    {
        STOP_PROCESSING(SSprocessing, this);
        return base.Destroy(force);
    }
}
