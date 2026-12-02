// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/generic_behaviors/keep_playing_instrument.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Checks that a song instrument's song is still properly configured and playing.
/// Returns SUCCEEDED while the song is playing correctly, FAILED when it needs setup or restart.
// tg: code/datums/ai/generic_behaviors/keep_playing_instrument.dm:3
public partial class datum_bt_node_ai_behavior_keep_playing_instrument : datum_bt_node_ai_behavior
{
    // tg: code/datums/ai/generic_behaviors/keep_playing_instrument.dm:8
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        obj_item_instrument song_player = controller.blackboard[song_instrument_key] as obj_item_instrument;
        if (QDELETED(song_player))
        {
            controller.clear_blackboard_key(song_instrument_key);
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        }
        DmList parsed_song_lines = splittext(controller.blackboard[BB_SONG_LINES], "\n");
        popleft(parsed_song_lines); // remove BPM as it is parsed out
        if (!Dm.truthy(compare_list(song_player.song.lines, parsed_song_lines)) || !Dm.truthy(song_player.song.repeat))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        if (!Dm.truthy(song_player.song.playing))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_SUCCEEDED;
    }
}
