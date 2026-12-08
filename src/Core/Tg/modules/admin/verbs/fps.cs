// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/fps.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file, as a verb that says what it cannot do: the world's tick rate is a constant of the simulation (World.Fps, DV6; tg's
// change_fps throws), because every duration of the game is counted in ticks.

// tg: code/modules/admin/verbs/fps.dm:2  ADMIN_VERB(set_server_fps, R_DEBUG, "Set Server FPS", "Sets game speed in frames-per-second. Can potentially break the game", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_set_server_fps : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        Dm.Deferred("code/modules/admin/verbs/fps.dm:2", "Set Server FPS: world.fps is a constant of the simulation (DV6)");
        to_chat(user, span_danger(Dm.text("Error: set_server_fps(): the server runs at a fixed [] frames-per-second. No changes made.", world.fps)), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}
