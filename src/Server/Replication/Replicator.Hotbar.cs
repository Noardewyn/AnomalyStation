using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Replication;

// Version 100 also (protocol.md section 99): the Hotbar message, read after the tick and sent when it changes and in a join. The belt hotbar it was made
// for is retired (ui-overhaul.md section 10: the bottom slots' keys are tg's clicks on the slots), and the message stays on the wire for the names of the
// items in the own human's hands, which the hint strip leads with: its ten cells are always empty, no belt and no refusal.

public sealed partial class Replicator
{
    private sealed partial class SessionState
    {
        private HotbarMessage _hotbarSent;

        /// <summary>The Hotbar message of the last <see cref="Update"/>, or null when nothing changed.</summary>
        public HotbarMessage PendingHotbar { get; set; }

        private void UpdateHotbar(client player, bool full)
        {
            HotbarMessage now = player?.mob is mob_living_carbon_human human && human.gc_destroyed == null
                ? new HotbarMessage { Bar = true, LeftHand = HandName(human, 1), RightHand = HandName(human, 2) }
                : HotbarMessage.None;
            if (!full && now.Equals(_hotbarSent))
                return;
            _hotbarSent = now;
            PendingHotbar = now;
        }

        // The name of the item in a hand (tg's held index: 1 left, 2 right), without tg's proper and improper markers; null for an empty hand.
        private static string HandName(mob_living_carbon_human human, int index)
        {
            if (human.get_item_for_held_index(index) is not obj_item item)
                return null;
            string name = Dm.jointext(Dm.list(item), ""); // the item's name as plain text (DmList.Join), no article and no markers
            return string.IsNullOrEmpty(name) ? null : ServerHost.Truncate(name, Limits.MaxHotbarNameBytes);
        }
    }

    /// <inheritdoc/>
    public HotbarMessage TakeHotbar(int session)
    {
        if (!_sessions.TryGetValue(session, out SessionState state) || state.PendingHotbar == null)
            return null;
        HotbarMessage taken = state.PendingHotbar;
        state.PendingHotbar = null;
        return taken;
    }
}
