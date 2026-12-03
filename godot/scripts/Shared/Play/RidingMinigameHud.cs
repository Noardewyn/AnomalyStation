using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>How one of the riding minigame's arrows is drawn on the HUD now (<see cref="RidingMinigameHud.TurnOf"/>).</summary>
/// <param name="IsArrow">False for every other screen entry (nothing changes).</param>
/// <param name="WorldDir">The world direction the arrow stands for (tg's NORTH, SOUTH, EAST or WEST), which it is composed in.</param>
/// <param name="ShiftPixels">tg pixels to move it right (negative: left), from its own column to the column of its turned direction.</param>
/// <param name="Rotation">Radians to turn its picture about its own centre, clockwise on the screen.</param>
/// <param name="CentreX">Where its picture's centre is from the icon square's lower left corner, in tg pixels (its own pixel offsets
/// plus 16), the point it turns about.</param>
/// <param name="CentreY">As <paramref name="CentreX"/>, up.</param>
public readonly record struct RidingArrowTurn(bool IsArrow, byte WorldDir, int ShiftPixels, float Rotation, int CentreX, int CentreY)
{
    public static readonly RidingArrowTurn None = default;
}

/// <summary>
/// DEVIATION(DV899): the riding minigame's arrows (riding_minigame.dm:67-125) turned with the view. tg shows a strip of four columns, the
/// arrows for north, west, south and east (16 pixels apart, <c>possible_arrows</c>), on a screen whose up is always north, so an arrow
/// names the arrow key that wins. In first person the movement keys go the way the view faces (the forward key goes north only when facing
/// north), so each arrow is drawn in the column and pointing the way of the key that moves the mount its way: the world direction turned
/// back by the view's nearest quarter turn. The four blank arrows then always read up, left, down, right, and a rising arrow points at
/// the key to press. The hearts (effects.dmi) are not arrows and stay as tg draws them.
/// </summary>
public static class RidingMinigameHud
{
    /// <summary>tg's icon file of the arrows (riding_minigame.dm:73, :118).</summary>
    public const string ArrowIcon = "icons/effects/riding_minigame.dmi";

    private const int Column = 16; // tg's possible_arrows: north 0, west 16, south 32, east 48

    /// <summary>The turn of the screen entry drawn from <paramref name="appearance"/> when the view faces <paramref name="bearing"/> (radians clockwise from north).</summary>
    public static RidingArrowTurn TurnOf(ReplicaWorld replica, TableRef appearance, double bearing)
    {
        if (!replica.TryGetAppearance(appearance, out AppearanceEntry entry))
            return RidingArrowTurn.None;
        string icon = replica.ResolveResource(entry.Icon) ?? replica.ResolveString(entry.Icon);
        if (icon != ArrowIcon)
            return RidingArrowTurn.None;
        return TurnOf(replica.ResolveString(entry.IconState), entry.Dir, bearing, entry.PixelX + entry.PixelW, entry.PixelY + entry.PixelZ);
    }

    /// <summary>
    /// The turn of an arrow of icon state <paramref name="state"/> and dir <paramref name="dir"/> (a blank arrow's: its column), at
    /// <paramref name="pixelX"/>, <paramref name="pixelY"/>; <see cref="RidingArrowTurn.None"/> for a state that is no arrow.
    /// </summary>
    public static RidingArrowTurn TurnOf(string state, byte dir, double bearing, int pixelX, int pixelY)
    {
        byte world = WorldDirOf(state, dir);
        if (world == 0)
            return RidingArrowTurn.None;
        int quarters = QuartersOf(bearing);
        byte screen = Turned(world, quarters);
        return new RidingArrowTurn(true, world, (ColumnOf(screen) - ColumnOf(world)) * Column, (float)(-quarters * Math.PI / 2), pixelX + 16, pixelY + 16);
    }

    /// <summary>The view's nearest quarter turn clockwise from north, 0 to 3 (facing east is 1).</summary>
    public static int QuartersOf(double bearing)
    {
        double quarters = Math.Round(bearing / (Math.PI / 2));
        return (int)(((long)quarters % 4 + 4) % 4);
    }

    /// <summary>
    /// The direction on the screen that <paramref name="world"/> is when the view faces <paramref name="quarters"/> quarter turns clockwise
    /// from north: turned back as many quarters (facing east, north is to the left).
    /// </summary>
    public static byte Turned(byte world, int quarters)
    {
        byte dir = world;
        for (int i = 0; i < ((quarters % 4) + 4) % 4; i++)
            dir = dir switch
            {
                ByondDir.North => ByondDir.West,
                ByondDir.West => ByondDir.South,
                ByondDir.South => ByondDir.East,
                _ => ByondDir.North,
            };
        return dir;
    }

    // The arrow's world direction: a rising arrow's by its state ("north_arrow"), a blank arrow's (its flicks too) by its dir; 0 for none.
    private static byte WorldDirOf(string state, byte dir)
    {
        if (state == null)
            return 0;
        if (state.StartsWith("blank_arrow", StringComparison.Ordinal))
            return dir is ByondDir.North or ByondDir.South or ByondDir.East or ByondDir.West ? dir : ByondDir.South;
        return state switch
        {
            "north_arrow" => ByondDir.North,
            "south_arrow" => ByondDir.South,
            "east_arrow" => ByondDir.East,
            "west_arrow" => ByondDir.West,
            _ => 0,
        };
    }

    private static int ColumnOf(byte dir) => dir switch
    {
        ByondDir.North => 0,
        ByondDir.West => 1,
        ByondDir.South => 2,
        _ => 3,
    };
}
