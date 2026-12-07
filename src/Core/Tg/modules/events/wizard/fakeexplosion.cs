// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/fakeexplosion.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/fakeexplosion.dm:9
public partial class datum_round_event_wizard_fake_explosion : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/fakeexplosion.dm:9
    public override async DmTask<object> start()
    {
        sound_to_playing_players("sound/announcer/alarm/nuke_alarm.ogg", 70);
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, nameof(play_cinematic), typeof(datum_cinematic_nuke_fake), World.Current),
            10 * SECONDS, file: "code/modules/events/wizard/fakeexplosion.dm", line: 11);
        return null;
    }
}
