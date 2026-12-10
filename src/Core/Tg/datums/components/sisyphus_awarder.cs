// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/sisyphus_awarder.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/**
 * This component awards the sisyphus achievement if you cart a boulder from lavaland to centcom
 * It's not really reusable but its a component just to encapsulate and destroy the behaviour neatly
 */
// tg: code/datums/components/sisyphus_awarder.dm:5
public partial class datum_component_sisyphus_awarder : datum_component
{
    // tg: code/datums/components/sisyphus_awarder.dm:11
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        if (!istype(parent, typeof(obj_item_boulder)))
            return COMPONENT_INCOMPATIBLE;
        return null;
    }

    // tg: code/datums/components/sisyphus_awarder.dm:15
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_ITEM_POST_EQUIPPED, nameof(on_picked_up));
    }

    // tg: code/datums/components/sisyphus_awarder.dm:18
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_ITEM_POST_EQUIPPED, COMSIG_MOVABLE_MOVED));
        if (sisyphus != null)
            UnregisterSignal(sisyphus, Dm.list(COMSIG_ENTER_AREA, COMSIG_QDELETING));
        sisyphus = null;
    }

    /// Called when we're picked up, check if we're in the right place to start our epic journey
    // tg: code/datums/components/sisyphus_awarder.dm:25
    public virtual void on_picked_up(atom source = null, mob_living the_taker = null)
    {
        if (!istype(get_area(the_taker), typeof(area_lavaland)))
        {
            qdel(this);
            return;
        }
        UnregisterSignal(parent, COMSIG_ITEM_POST_EQUIPPED);
        RegisterSignal(parent, COMSIG_MOVABLE_MOVED, nameof(on_dropped));
        RegisterSignal(the_taker, COMSIG_ENTER_AREA, nameof(on_bearer_changed_area));
        RegisterSignal(the_taker, COMSIG_QDELETING, nameof(on_dropped));
        sisyphus = the_taker;
        bottom_of_the_hill = get_turf(the_taker);
    }

    /// If you ever drop this shit you fail the challenge
    // tg: code/datums/components/sisyphus_awarder.dm:38
    public virtual void on_dropped()
    {
        qdel(this); // Your quest ends here
    }

    /// If we changed area see if we arrived
    // tg: code/datums/components/sisyphus_awarder.dm:43
    public virtual async DmTask on_bearer_changed_area(mob_living chosen_one = null, area entered_area = null)
    {
        atom atom_parent = (atom)parent;
        if (atom_parent.loc != chosen_one)
        {
            qdel(this); // Hey! How did you do that?
            return;
        }
        if (entered_area.type != typeof(area_centcom_central_command_areas_evacuation))
            return; // Don't istype because taking pods doesn't count

        chosen_one.client?.give_award(typeof(datum_award_achievement_misc_sisyphus), chosen_one);
        await play_reward_scene();

        qdel(this);
    }

    /// Sends the player back to the Lavaland and plays a funny sound
    // tg: code/datums/components/sisyphus_awarder.dm:58
    public virtual async DmTask play_reward_scene()
    {
        if (bottom_of_the_hill == null)
            return; // This probably shouldn't happen, but...

        await podspawn(Dm.list(
            Dm.kv("path", typeof(obj_structure_closet_supplypod_centcompod_sisyphus)),
            Dm.kv("target", get_turf(sisyphus)),
            Dm.kv("reverse_dropoff_coords", Dm.list(bottom_of_the_hill.x, bottom_of_the_hill.y, bottom_of_the_hill.z))));

        Dm.output_to(sisyphus, sound(Dm.resource("sound/music/sisyphus/sisyphus.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
    }
}
