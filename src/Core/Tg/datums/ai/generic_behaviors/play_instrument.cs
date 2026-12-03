// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/generic_behaviors/play_instrument.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Starts playing the song loaded into a blackboard-keyed instrument.
// tg: code/datums/ai/generic_behaviors/play_instrument.dm:2
public partial class datum_bt_node_ai_behavior_play_instrument : datum_bt_node_ai_behavior
{
    // tg: code/datums/ai/generic_behaviors/play_instrument.dm:7
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        obj_item_instrument song_instrument = controller.blackboard[song_instrument_key] as obj_item_instrument;
        datum_song song = song_instrument.song;
        song.volume = volume;

        song.start_playing(controller.pawn);
        return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_SUCCEEDED;
    }
}
