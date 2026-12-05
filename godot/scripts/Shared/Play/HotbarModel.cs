using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>
/// Protocol version 100's Hotbar message as the client keeps it: the names of the items in the own hands, which the hint strip leads with. The belt
/// hotbar the message was made for is retired (ui-overhaul.md section 10: the bottom slots' keys, <see cref="SlotKeys"/>); its cells are always empty.
/// </summary>
public sealed class HotbarModel
{
    /// <summary>The own mob is a human (tg's human HUD).</summary>
    public bool Bar { get; private set; }

    /// <summary>The name of the item in the left hand, null when it is empty.</summary>
    public string LeftHand { get; private set; }

    /// <summary>The name of the item in the right hand, null when it is empty.</summary>
    public string RightHand { get; private set; }

    /// <summary>The feed's last Hotbar message (none yet: <see cref="HotbarMessage.None"/>).</summary>
    public void Apply(HotbarMessage message)
    {
        message ??= HotbarMessage.None;
        Bar = message.Bar;
        LeftHand = message.LeftHand;
        RightHand = message.RightHand;
    }
}
