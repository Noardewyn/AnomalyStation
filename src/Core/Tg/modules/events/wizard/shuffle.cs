// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/shuffle.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/shuffle.dm:14
public partial class datum_round_event_wizard_shuffleloc : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/shuffle.dm:14
    public override async DmTask<object> start()
    {
        DmList moblocs = Dm.list(), mobs = Dm.list();
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.alive_mob_list))
        {
            if (!Dm.truthy(is_station_level(human.z)))
                continue;
            moblocs.Add(human.loc);
            mobs.Add(human);
        }
        shuffle_inplace(moblocs);
        shuffle_inplace(mobs);
        foreach (var victim in Dm.each<mob_living_carbon_human>(mobs))
        {
            await do_teleport(victim, moblocs[moblocs.len] as atom, channel: TELEPORT_CHANNEL_MAGIC);
            moblocs.len--;
        }
        foreach (var victim in Dm.each<mob_living_carbon_human>(GLOB.alive_mob_list))
            await do_smoke(0, victim, victim.loc);
        return null;
    }
}

// tg: code/modules/events/wizard/shuffle.dm:49
public partial class datum_round_event_wizard_shufflenames : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/shuffle.dm:49
    public override async DmTask<object> start()
    {
        DmList mobnames = Dm.list(), mobs = Dm.list();
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.alive_mob_list))
        {
            mobnames.Add(human.real_name);
            mobs.Add(human);
        }
        shuffle_inplace(mobnames);
        shuffle_inplace(mobs);
        foreach (var victim in Dm.each<mob_living_carbon_human>(mobs))
        {
            victim.real_name = Dm.str(mobnames[mobnames.len]);
            mobnames.len--;
        }
        foreach (var victim in Dm.each<mob_living_carbon_human>(GLOB.alive_mob_list))
            await do_smoke(0, victim, victim.loc);
        return null;
    }
}

// tg: code/modules/events/wizard/shuffle.dm:81
public partial class datum_round_event_wizard_shuffleminds : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/shuffle.dm:82
    public override async DmTask<object> start()
    {
        DmList mobs_to_swap = Dm.list();
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.alive_mob_list))
        {
            if (IS_UNCONSCIOUS_OR_CRIT(human) || human.mind == null || Dm.truthy(human.mind.has_antag_datum(typeof(datum_antagonist_wizard))) || HAS_TRAIT(human, TRAIT_NO_MINDSWAP))
                continue;
            mobs_to_swap.Add(human);
        }
        if (mobs_to_swap.len == 0)
            return null;
        mobs_to_swap = (DmList)shuffle(mobs_to_swap);
        var swapper = Dm.@new<datum_action_cooldown_spell_pointed_mind_transfer>();
        while (mobs_to_swap.len > 1)
        {
            var swap_to = (mob_living)pick_n_take(mobs_to_swap);
            var swap_from = (mob_living)pick_n_take(mobs_to_swap);
            await swapper.swap_minds(swap_to, swap_from);
        }
        qdel(swapper);
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.alive_mob_list))
            await do_smoke(0, human, human.loc);
        return null;
    }
}
