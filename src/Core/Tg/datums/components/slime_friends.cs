// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/slime_friends.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/components/slime_friends.dm:1
public partial class datum_component_slime_friends : datum_component
{
    // tg: code/datums/components/slime_friends.dm:30
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        var result = await base.Initialize(__extra);
        if (parent is not mob_living friend)
            return COMPONENT_INCOMPATIBLE;
        friend.add_faction(FACTION_SLIME);
        RegisterSignal(friend, COMSIG_ENTER_AREA, nameof(start_slime_prodaction));
        return result;
    }

    // tg: code/datums/components/slime_friends.dm:38
    public override object Destroy(float? force = null)
    {
        (parent as mob_living)?.remove_faction(FACTION_SLIME);
        deltimer(timer);
        timer = null;
        return base.Destroy(force);
    }

    // tg: code/datums/components/slime_friends.dm:45
    [SignalHandler]
    public void start_slime_prodaction(mob_living friend, area new_area)
    {
        if (new_area == GLOB.areas_by_type[typeof(area_centcom_wizard_station)])
            return;
        timer = _addtimer(Dm.@new<datum_callback>(this, nameof(make_slime_friend), friend), 20 * SECONDS, TIMER_STOPPABLE);
        UnregisterSignal(friend, COMSIG_ENTER_AREA);
    }

    // tg: code/datums/components/slime_friends.dm:52
    public void make_slime_friend(mob_living friend)
    {
        timer = _addtimer(Dm.@new<datum_callback>(this, nameof(make_slime_friend), friend), 20 * SECONDS, TIMER_STOPPABLE);
        if (get_area(friend) == GLOB.areas_by_type[typeof(area_centcom_wizard_station)])
            return;
        var colour = pick(
            typeof(datum_slime_type_adamantine), typeof(datum_slime_type_black), typeof(datum_slime_type_blue),
            typeof(datum_slime_type_bluespace), typeof(datum_slime_type_cerulean), typeof(datum_slime_type_darkblue),
            typeof(datum_slime_type_darkpurple), typeof(datum_slime_type_gold), typeof(datum_slime_type_green),
            typeof(datum_slime_type_grey), typeof(datum_slime_type_lightpink), typeof(datum_slime_type_metal),
            typeof(datum_slime_type_oil), typeof(datum_slime_type_orange), typeof(datum_slime_type_pink),
            typeof(datum_slime_type_purple), typeof(datum_slime_type_pyrite), typeof(datum_slime_type_rainbow),
            typeof(datum_slime_type_red), typeof(datum_slime_type_sepia), typeof(datum_slime_type_silver),
            typeof(datum_slime_type_yellow));
        var slime = Dm.@new<mob_living_basic_slime>(get_turf(friend), colour, SLIME_LIFE_STAGE_ADULT);
        slime.set_faction(friend.get_faction());
        slime.set_allies(LAZYLISTDUPLICATE(friend.allies));
        slime.set_enraged_behaviour();
        friend.nutrition -= 50;
    }
}
