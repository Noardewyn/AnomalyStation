// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/pointed/swap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/pointed/swap.dm:1
public partial class datum_action_cooldown_spell_pointed_swap : datum_action_cooldown_spell_pointed
{
    // tg: code/modules/spells/spell_types/pointed/swap.dm:25
    public override object Destroy(float? force = null)
    {
        second_target = null;
        return base.Destroy(force);
    }

    // tg: code/modules/spells/spell_types/pointed/swap.dm:29
    public override async DmTask<object> is_valid_target(atom cast_on = null)
    {
        if (!Dm.truthy(await base.is_valid_target(cast_on)))
            return FALSE;
        if (!isliving(cast_on))
        {
            to_chat(owner, span_warning(I18n.T("You can only swap locations with living beings!")));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/spells/spell_types/pointed/swap.dm:40
    public override async DmTask<object> InterceptClickOn(mob_living clicker = null, object @params = null, atom target = null)
    {
        if (!Dm.truthy(LAZYACCESS(params2list(@params), RIGHT_CLICK)))
            return await base.InterceptClickOn(clicker, @params, target);
        if (!Dm.truthy(await IsAvailable(feedback: TRUE)) || target == null)
            return FALSE;

        var living_target = target as mob_living ?? Dm.locate<mob_living>(target);
        if (living_target == null)
        {
            to_chat(owner, span_warning(I18n.T("You can only select living beings as secondary target!")));
            return FALSE;
        }
        if (living_target == owner)
        {
            if (second_target != null)
            {
                to_chat(owner, span_notice(I18n.T("You cancel your secondary swap target!")));
                second_target = null;
            }
            else
                to_chat(owner, span_warning(I18n.T("You have no secondary swap target!")));
            return FALSE;
        }
        second_target = living_target;
        to_chat(owner, span_notice(I18n.T("You select [] as a secondary swap target!", living_target.name)));
        return FALSE;
    }

    // tg: code/modules/spells/spell_types/pointed/swap.dm:64
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var result = await base.cast(cast_on);
        var primary = (mob_living)cast_on;
        if (Dm.truthy(primary.can_block_magic(antimagic_flags)))
        {
            to_chat(owner, span_warning(I18n.T("The spell had no effect!")));
            to_chat(primary, span_warning(I18n.T("You feel space bending, but it rapidly dissipates.")));
            return FALSE;
        }

        to_chat(primary, span_userdanger(I18n.T("You feel space bending.")));
        if (ispath(smoke_type, typeof(datum_effect_system_fluid_spread_smoke)))
            await do_smoke(smoke_amt, owner, get_turf(owner), smoke_type: smoke_type);

        var target_location = get_turf(primary);
        var swap_sound = Dm.resource("sound/effects/magic/swap.ogg");
        if (!QDELETED(second_target) && get_dist(owner, second_target) <= cast_range && primary != second_target)
        {
            var secondary = second_target;
            to_chat(secondary, span_userdanger(I18n.T("You feel space bending.")));
            if (ispath(smoke_type, typeof(datum_effect_system_fluid_spread_smoke)))
                await do_smoke(smoke_amt, owner, get_turf(secondary));
            var second_location = get_turf(secondary);
            await do_teleport(secondary, owner.loc, no_effects: TRUE, channel: TELEPORT_CHANNEL_MAGIC);
            await do_teleport(primary, second_location, no_effects: TRUE, channel: TELEPORT_CHANNEL_MAGIC);
            await do_teleport(owner, target_location, no_effects: TRUE, channel: TELEPORT_CHANNEL_MAGIC);
            secondary.playsound_local(get_turf(secondary), swap_sound, 50, TRUE);
        }
        else
        {
            await do_teleport(primary, owner.loc, no_effects: TRUE, channel: TELEPORT_CHANNEL_MAGIC);
            await do_teleport(owner, target_location, no_effects: TRUE, channel: TELEPORT_CHANNEL_MAGIC);
        }
        primary.playsound_local(get_turf(primary), swap_sound, 50, TRUE);
        owner.playsound_local(get_turf(owner), swap_sound, 50, TRUE);
        second_target = null;
        return result;
    }
}
