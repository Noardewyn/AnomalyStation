using System.Linq;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// DEVIATION(DV1434): tg's plumbing connection stubs (_plumbing.dm create_overlays: one connects.dmi overlay per side, "<side>-<layer>",
// red for an input, blue for an output, the reaction chamber's catalyst inputs yellow and lime) are not drawn on the machines. The 3D
// client reads them here: a side something is connected to gets half a duct under the machine, and a free side an arrow while the
// player holds a plumbing tool. The server still sends the overlays; MapRenderer's stripper leaves them out of the things' pictures.

/// <summary>
/// One connection side of a plumbing machine: where its marker lies and what it shows. <paramref name="DuctRgba"/> is the colour of the duct
/// that meets a joined side (tg's omni grey when another machine meets it directly), 0 for a free side.
/// </summary>
public readonly record struct PlumbingMark(int X, int Y, int Z, byte Side, int Layer, bool Input, uint Rgba, uint DuctRgba)
{
    public bool Joined => DuctRgba != 0;
}

/// <summary>tg's plumbing input and output sides, read from the machines' connection overlays.</summary>
public static class PlumbingMarks
{
    public const string ConnectsIcon = "icons/obj/pipes_n_cables/hydrochem/connects.dmi";
    private const string DuctIcon = "icons/obj/pipes_n_cables/hydrochem/fluid_ducts.dmi";

    /// <summary>tg's supply_color, COLOR_BLUE: every other colour is a demand side.</summary>
    private const uint SupplyRgba = 0x0000FFFF;

    /// <summary>tg's ATMOS_COLOR_OMNI (COLOR_VERY_LIGHT_GRAY), a new duct's colour: the half duct between two machines joined without one.</summary>
    public const uint OmniRgba = 0xEEEEEEFF;

    private const byte North = 1, South = 2, East = 4, West = 8;

    /// <summary>
    /// Whether a held item, by its picture, is a tool that builds or changes plumbing: the plumbing constructor (tools.dmi "plumberer2",
    /// "plumberer_service"), the duct stack (fluid_ducts.dmi "ducts") and the plunger, whose layer mode changes a machine's duct layer
    /// (watercloset.dmi "plunger", "plunger_layer", the reinforced one's). The hand's slot carries the picture, not the item's type.
    /// </summary>
    public static bool IsTool(string icon, string state)
    {
        if (icon == null || state == null)
            return false;
        return icon == "icons/obj/tools.dmi" && state.StartsWith("plumberer", StringComparison.Ordinal)
            || icon == DuctIcon && state == "ducts"
            || icon == "icons/obj/watercloset.dmi" && state.Contains("plunger", StringComparison.Ordinal);
    }

    /// <summary>tg's connection stub state "<c>north-4</c>": the side as drawn for a machine facing south, and the duct layer bit.</summary>
    public static bool TryParse(string state, out byte side, out int layer)
    {
        side = 0;
        layer = 0;
        int dash = state?.IndexOf('-') ?? -1;
        if (dash < 0 || !int.TryParse(state.AsSpan(dash + 1), out layer))
            return false;
        side = state[..dash] switch { "north" => North, "south" => South, "east" => East, "west" => West, _ => (byte)0 };
        return side != 0;
    }

    /// <summary>tg's on_parent_dir_change: the side turned by 180 - dir2angle(facing) degrees (a machine facing south keeps its sides).</summary>
    public static byte Turned(byte side, byte facing)
    {
        int quarter = facing switch { North => 2, East => 1, West => 3, _ => 0 }; // BYOND turn() is counter-clockwise for a positive angle
        for (int i = 0; i < quarter; i++)
            side = side switch { North => West, West => South, South => East, _ => North };
        return side;
    }

    public static byte Reverse(byte side) => side switch { North => South, South => North, East => West, _ => East };

    public static (int Dx, int Dy) Step(byte side) => side switch { North => (0, 1), South => (0, -1), East => (1, 0), _ => (-1, 0) };

    /// <summary>The duct layer's shift in tg pixels (ducts.dm Initialize, _plumbing.dm create_overlays): first -10 to fifth +10, along both axes.</summary>
    public static int OffsetPixels(int layer) => layer switch { 1 => -10, 2 => -5, 8 => 5, 16 => 10, _ => 0 };

    /// <summary>Whether a duct's icon state ("nduct_n_e", ducts.dm update_icon_state) draws its connection toward <paramref name="side"/>.</summary>
    public static bool DuctReaches(string ductState, byte side)
    {
        string letter = side switch { North => "n", South => "s", East => "e", _ => "w" };
        if (ductState == null)
            return false;
        foreach (string part in ductState.Split('_').Skip(1))
            if (part == letter)
                return true;
        return false;
    }

    /// <summary>A thing on the map: its tile, its facing and its look.</summary>
    public readonly record struct Thing(int X, int Y, int Z, byte Dir, TableRef Appearance);

    /// <summary>
    /// The marks of the plumbing machines among <paramref name="things"/>. A side is joined when a duct on the next tile, on its layer, draws
    /// its connection back toward the machine, or when the next tile's machine has the opposite kind of side facing it on the same layer
    /// (tg connects two such machines without a duct).
    /// </summary>
    public static List<PlumbingMark> Of(IAppearanceSource source, IReadOnlyList<Thing> things)
    {
        var marks = new List<PlumbingMark>();
        var ducts = new Dictionary<(int X, int Y, int Z, int Offset, byte Toward), uint>();
        foreach (Thing t in things)
        {
            if (!source.TryGetAppearance(t.Appearance, out AppearanceEntry look))
                continue;
            if (source.ResolveResource(look.Icon) == DuctIcon)
            {
                string state = source.ResolveString(look.IconState);
                foreach (byte side in new[] { North, South, East, West })
                    if (DuctReaches(state, side))
                        ducts[(t.X, t.Y, t.Z, look.PixelX, side)] = look.Rgba;
                continue;
            }
            if (look.OverlayCount == 0)
                continue;
            foreach (TableRef reference in look.Overlays)
            {
                if (!source.TryGetAppearance(reference, out AppearanceEntry overlay) || source.ResolveResource(overlay.Icon) != ConnectsIcon
                    || !TryParse(source.ResolveString(overlay.IconState), out byte drawn, out int layer))
                    continue;
                bool input = (overlay.Rgba | 0xFFu) != (SupplyRgba | 0xFFu);
                marks.Add(new PlumbingMark(t.X, t.Y, t.Z, Turned(drawn, t.Dir), layer, input, overlay.Rgba, 0));
            }
        }
        var sides = marks.Select(m => (m.X, m.Y, m.Z, m.Side, m.Layer, m.Input)).ToHashSet();
        for (int i = 0; i < marks.Count; i++)
        {
            PlumbingMark m = marks[i];
            (int dx, int dy) = Step(m.Side);
            byte back = Reverse(m.Side);
            if (ducts.TryGetValue((m.X + dx, m.Y + dy, m.Z, OffsetPixels(m.Layer), back), out uint duct))
                marks[i] = m with { DuctRgba = duct | 0xFF }; // a duct is never see-through: a zero alpha must not read as free
            else if (sides.Contains((m.X + dx, m.Y + dy, m.Z, back, m.Layer, !m.Input)))
                marks[i] = m with { DuctRgba = OmniRgba };
        }
        return marks;
    }
}
