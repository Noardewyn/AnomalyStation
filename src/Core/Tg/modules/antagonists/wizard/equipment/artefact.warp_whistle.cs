// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/artefact.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/artefact.dm:320
public partial class obj_item_warp_whistle : obj_item
{
    public override DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        if (whistler != null)
        {
            to_chat(user, span_warning(I18n.T("[] is on cooldown.", this)));
            return DmTask<object>.FromResult(null);
        }
        whistler = user as mob_living;
        var tile = locate(user.x + Dm.num(pick(-7, 7)), user.y, user.z);
        playsound(get_turf(user), Dm.resource("sound/effects/magic/warpwhistle.ogg"), 200, TRUE);
        Dm.@new<obj_effect_temp_visual_teleporting_tornado>(tile, this);
        return DmTask<object>.FromResult(null);
    }
}

// tg: code/modules/antagonists/wizard/equipment/artefact.dm:341
public partial class obj_effect_temp_visual_teleporting_tornado : obj_effect_temp_visual
{
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        whistle = Dm.arg(__extra, 0) as obj_item_warp_whistle;
        if (whistle == null)
        {
            qdel(this);
            return result;
        }
        RegisterSignal(this, COMSIG_MOVABLE_CROSS_OVER, nameof(check_teleport));
        GLOB.move_manager.move_towards(this, get_turf(whistle.whistler));
        return result;
    }

    [SignalHandler]
    public virtual void check_teleport(datum source, atom_movable crossed)
    {
        if (crossed != whistle.whistler || crossed is not mob_living living || Dm.@in(crossed, pickedup_mobs))
            return;
        pickedup_mobs.Add(crossed);
        Waiting.NoSleep(buckle_mob(living, TRUE, FALSE));
        ADD_TRAIT(living, TRAIT_INCAPACITATED, WARPWHISTLE_TRAIT);
        Dm.animate(this, Dm.named("alpha", 20), Dm.named("pixel_y", 400), Dm.named("time", 30));
        Dm.animate(crossed, Dm.named("pixel_y", 400), Dm.named("time", 30));
        _addtimer(Dm.@new<datum_callback>(this, nameof(send_away)), 20);
    }

    public virtual async DmTask send_away()
    {
        var destination = get_safe_random_station_turf_equal_weight();
        foreach (var passenger in Dm.each<mob>(pickedup_mobs))
        {
            await do_teleport(passenger, destination, channel: TELEPORT_CHANNEL_MAGIC);
            Dm.animate(passenger, Dm.named("pixel_y", null), Dm.named("time", 10));
            passenger.log_message(Dm.text("warped with [].", whistle), LOG_ATTACK, color: "red");
            REMOVE_TRAIT(passenger, TRAIT_INCAPACITATED, WARPWHISTLE_TRAIT);
        }
    }

    public override object Destroy(float? force = null)
    {
        if (whistle != null)
        {
            whistle.whistler = null;
            whistle = null;
        }
        return base.Destroy(force);
    }
}
