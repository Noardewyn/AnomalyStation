// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/playsound.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (D358, the admin tools campaign): Stop All Playing Sounds. The sound verbs (Play Global, Local, Direct, Internet Sound)
// come in the campaign's slices.

// tg: code/modules/admin/verbs/playsound.dm:219  ADMIN_VERB(stop_sounds, R_NONE, "Stop All Playing Sounds", "Stops all playing sounds for EVERYONE.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_stop_sounds : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        log_admin(Dm.text("[] stopped all currently playing sounds.", key_name(user)));
        message_admins(Dm.text("[] stopped all currently playing sounds.", key_name_admin(user)));
        foreach (object item in Dm.each(GLOB.player_list))
        {
            var player = (mob)item;
            Dm.output_to(player, sound(null)); // SEND_SOUND(player, sound(null)) (DIRECT_OUTPUT, rules 12)
            // player_client?.tgui_panel?.stop_music(): the chat panel's web music player, which comes with Play Internet Sound (AD13)
        }

        // CLIENT_COOLDOWN_RESET(GLOB, web_sound_cooldown): the internet sound's cooldown, with Play Internet Sound (AD13)
        // BLACKBOX_LOG_ADMIN_VERB("Stop All Playing Sounds"): the blackbox (not translated)
        await DmTask.CompletedTask;
    }
}
