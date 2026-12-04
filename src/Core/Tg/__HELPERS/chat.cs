// Translated from tgstation (snapshot 1d99bd7f): code/__HELPERS/chat.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the EXAMINE_HINT macro (M7 slice 1: a power machine's examine; rules 11.1 and 11.4, a global #define of a file outside
// __DEFINES; gaps H1 moved the earlier packages' private copies to it), and send_to_observers with relay_to_list_and_observers (the
// blob B3: the blob telepathy). The TGS chat procs (:1-82) are not declared.

public static partial class GlobalProcs
{
    // tg: code/__HELPERS/chat.dm:83  #define EXAMINE_HINT(text) ("<b>" + text + "</b>")
    public static string EXAMINE_HINT(object text) => (string)Dm.add(Dm.add("<b>", text), "</b>");

    /// Sends a message to all dead and observing players, if a source is provided a follow link will be attached.
    // tg: code/__HELPERS/chat.dm:85
    public static void send_to_observers(object message = null, object source = null, object message_type = null)
    {
        DmList all_observers = Dm.add(GLOB.dead_player_list, GLOB.current_observers_list) as DmList;
        foreach (mob observer in Dm.each_cast<mob>(all_observers))
        {
            if (source == null)
            {
                to_chat(observer, Dm.text("[]", message), type: message_type);
                continue;
            }
            string link = FOLLOW_LINK(observer, source);
            to_chat(observer, Dm.text("[] []", link, message), type: message_type);
        }
    }

    /// Sends a message to everyone within the list, as well as all observers.
    // tg: code/__HELPERS/chat.dm:95
    public static void relay_to_list_and_observers(object message = null, DmList mob_list = null, object source = null, object message_type = null)
    {
        foreach (mob creature in Dm.each_cast<mob>(mob_list))
        {
            to_chat(
                creature,
                message,
                type: message_type,
                avoid_highlighting: Dm.num(creature == source));
        }
        send_to_observers(message, source);
    }
}
