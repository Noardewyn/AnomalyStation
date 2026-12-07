// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/right_and_wrong.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/right_and_wrong.dm:257
public static partial class GlobalProcs
{
    // tg: code/modules/spells/spell_types/right_and_wrong.dm:257
    public static void summon_events(object user = null)
    {
        if (Dm.truthy(SSevents.wizardmode))
        {
            SSevents.frequency_upper -= MINUTES;
            if (SSevents.frequency_upper < SSevents.frequency_lower)
                SSevents.frequency_upper = SSevents.frequency_lower;
            SSevents.reschedule();
            if (Dm.truthy(user))
            {
                message_admins(Dm.text("[] []intensified summon events!", ADMIN_LOOKUPFLW(user), user is mob ? "" : "admin triggered "));
                if (user is mob caster)
                {
                    to_chat(caster, span_warning(I18n.T("You have intensified summon events, causing them to occur more often!")));
                    caster.log_message("intensified events!", LOG_GAME);
                }
                else
                    log_admin(Dm.text("[] intensified summon events.", key_name(user)));
            }
            else
                log_game("Summon Events was intensified!");
            message_admins(Dm.text("Summon Events intensifies, events will now occur every [] to [] minutes.", SSevents.frequency_lower / 600, SSevents.frequency_upper / 600));
        }
        else
        {
            SSevents.frequency_lower = MINUTES;
            SSevents.frequency_upper = 5 * MINUTES;
            SSevents.toggleWizardmode();
            SSevents.reschedule();
            if (Dm.truthy(user))
            {
                message_admins(Dm.text("[] [] events!", ADMIN_LOOKUPFLW(user), user is mob ? "summoned" : "admin triggered summon"));
                if (user is mob caster)
                {
                    to_chat(caster, span_warning(I18n.T("You have cast summon events!")));
                    caster.log_message("summoned events!", LOG_GAME);
                }
                else
                    log_admin(Dm.text("[] summoned events.", key_name(user)));
            }
            else
            {
                message_admins("Summon Events was triggered!");
                log_game("Summon Events was triggered!");
            }
        }
    }
}
