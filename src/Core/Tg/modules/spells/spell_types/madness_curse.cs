// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/madness_curse.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class datum_controller_global_vars
{
    public object curse_of_madness_triggered;
}

public static partial class GlobalProcs
{
    // tg: code/modules/spells/spell_types/madness_curse.dm:3
    public static async DmTask curse_of_madness(mob user, object message)
    {
        if (user != null)
        {
            to_chat(user, span_warning(I18n.T("You sent a curse of madness with the message \"[]\"!", message)));
            message_admins(Dm.text("[] sent a curse of madness with the message \"[]\"!", key_name(user), message));
            user.log_message(Dm.text("sent a curse of madness with the message \"[]\"!", message), LOG_GAME);
        }
        GLOB.curse_of_madness_triggered = message;
        deadchat_broadcast(I18n.T("A [] has stricken the station, shattering their minds with the awful secret: \"<span class='big hypnophrase'>[]</span>\"", span_name(I18n.T("Curse of Madness")), message), message_type: DEADCHAT_ANNOUNCEMENT);
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.player_list))
        {
            if (human.stat == DEAD) continue;
            var location = get_turf(human);
            if (location != null && !Dm.truthy(is_station_level(location.z))) continue;
            if (Dm.truthy(human.can_block_magic(MAGIC_RESISTANCE | MAGIC_RESISTANCE_MIND)))
                to_chat(human, span_notice(I18n.T("You have a strange feeling for a moment, but then it passes.")));
            else
                await give_madness(human, message);
        }
    }

    // tg: code/modules/spells/spell_types/madness_curse.dm:24
    public static async DmTask give_madness(mob_living_carbon_human human, object message)
    {
        human.playsound_local(get_turf(human), Dm.resource("sound/effects/magic/curse.ogg"), 40, TRUE);
        to_chat(human, span_reallybig(span_hypnophrase(Dm.str(message))));
        to_chat(human, span_warning(I18n.T("Your mind shatters!")));
        var (group, count) = madness_trauma_roll(rand(1, 10));
        for (int i = 0; i < count; i++)
            await human.gain_trauma_type(group, TRAUMA_RESILIENCE_LOBOTOMY);
    }

    internal static (Type Group, int Count) madness_trauma_roll(float roll) => roll switch
    {
        <= 3 => (typeof(datum_brain_trauma_mild), 2),
        <= 6 => (typeof(datum_brain_trauma_severe), 1),
        <= 8 => (typeof(datum_brain_trauma_magic), 1),
        _ => (typeof(datum_brain_trauma_special), 1)
    };
}
