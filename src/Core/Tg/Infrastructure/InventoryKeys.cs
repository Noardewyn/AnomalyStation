using Anomaly.Core.Kernel;

namespace Anomaly.Core.Tg;

/// <summary>How the number keys reach a human's inventory (ui-overhaul.md section 10): the server's setting, one for every player.</summary>
public enum InventoryKeyMode : byte
{
    /// <summary>DEVIATION(DV693): the belt hotbar, ten cells for the worn belt's seven items, the pockets and the ID slot (<see cref="BeltHotbar"/>).</summary>
    BeltHotbar = 0,

    /// <summary>DEVIATION(DV693): tg's six bottom-bar slots on the keys, each press tg's click on its slot; the client's scroll strip draws from a storage.</summary>
    SlotKeys = 1,
}

/// <summary>
/// The world's inventory key mode (<c>ServerConfig.InventoryKeys</c>, the belt hotbar by default and with no setting, as in the core's tests): which
/// of the two the server runs and tells its clients (protocol.md section 110).
/// </summary>
public sealed class InventoryKeys
{
    public InventoryKeyMode Mode { get; set; } = InventoryKeyMode.BeltHotbar;

    public static InventoryKeys Of(World world) => world.GetExtension(static _ => new InventoryKeys());

    /// <summary>Whether <paramref name="world"/> runs the belt hotbar (true with no world).</summary>
    public static bool BeltHotbarIn(World world) => world == null || Of(world).Mode == InventoryKeyMode.BeltHotbar;
}
