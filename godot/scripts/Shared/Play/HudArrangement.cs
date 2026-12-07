using System.Globalization;
using System.Linq;
using System.Text;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>DEVIATION(DV787): a part of the docked HUD that is docked in the bar or floats (<see cref="HudArrangement"/>).</summary>
public enum HudModule : byte
{
    Info,
    Status,
    Chat,
    Map,
    Actions,
    Container,

    /// <summary>DV790: the pane holding the map (while <see cref="Map"/> is listed; its header is the strip of the Settings, lock and Commands buttons).</summary>
    Pane,
}

/// <summary>
/// DEVIATION(DV787): one centring mode's arrangement of the docked HUD's modules: the docked ones top to bottom (<see cref="Docked"/>: Chat last)
/// and where the player put each floating one (<see cref="Floating"/>: its top left in pixels of the 1920 x 1080 reference screen for the bar on the
/// right, so it keeps its share of the screen at another size and is mirrored with the bar on the left; a module with none stands at its default
/// place). DV790: the map's pane (<see cref="HudModule.Pane"/>) stands where it is listed and holds the map while <see cref="HudModule.Map"/> is
/// listed (the map's own place in the list means nothing; unlisted, it floats). Info is never a module: its lines are a band of the Status pane
/// (<see cref="HudModule.Info"/> stays so that an old saved list still reads; it is dropped on load). Saved as <c>hud.dock.MODE=status,pane,map,chat</c>
/// and <c>hud.float.MODE.MODULE=x,y</c>.
/// </summary>
public sealed class HudArrangement
{
    /// <summary>The reference screen floating places are saved on.</summary>
    public const float ReferenceWidth = 1920f, ReferenceHeight = 1080f;

    /// <summary>The modules that may float (Info is a band of the Status pane and Chat is what the bar is for; the pane holds the map's tab).</summary>
    public static bool Floats(HudModule module) => module is not (HudModule.Info or HudModule.Chat or HudModule.Pane);

    /// <summary>DV790: the map pane, status (with Info's band in it), then chat.</summary>
    public static readonly HudModule[] DefaultDocked = { HudModule.Pane, HudModule.Map, HudModule.Status, HudModule.Chat };

    public List<HudModule> Docked { get; } = new(DefaultDocked);

    /// <summary>DV790: the pane's one tab, the map, while it is docked: empty when the map floats.</summary>
    public List<HudModule> PaneTabs => Docked.Contains(HudModule.Map) ? new List<HudModule> { HudModule.Map } : new List<HudModule>();

    public Dictionary<HudModule, (int X, int Y)> Floating { get; } = new();

    // where a module was last docked (its index), for the tab's dock button; just above Chat when it has none
    private readonly Dictionary<HudModule, int> _lastDocked = new();

    /// <summary>Whether <paramref name="module"/> is docked.</summary>
    public bool IsDocked(HudModule module) => Docked.Contains(module);

    /// <summary>Every module back to its default (<see cref="DefaultDocked"/>), the rest floating at their default places.</summary>
    public void Reset()
    {
        Docked.Clear();
        Docked.AddRange(DefaultDocked);
        Floating.Clear();
        _lastDocked.Clear();
    }

    /// <summary>Floats a docked module (not Info or Chat) at <paramref name="at"/> (reference pixels; null: its default place).</summary>
    public bool PopOut(HudModule module, (int X, int Y)? at = null)
    {
        int index = Docked.IndexOf(module);
        if (!Floats(module) || index < 0)
            return false;
        _lastDocked[module] = index;
        Docked.RemoveAt(index);
        if (at is { } place)
            Floating[module] = place;
        else
            Floating.Remove(module);
        return true;
    }

    /// <summary>Moves a floating module to <paramref name="at"/> (reference pixels).</summary>
    public void Move(HudModule module, (int X, int Y) at)
    {
        if (Floats(module) && !IsDocked(module))
            Floating[module] = at;
    }

    /// <summary>
    /// The arrangement with <paramref name="module"/> docked at <paramref name="index"/> among the docked modules (null: where it was last docked,
    /// else just above Chat), kept before Chat; a docked module is moved there (reorder). Chat never moves.
    /// </summary>
    public HudArrangement WithDocked(HudModule module, int? index = null)
    {
        HudArrangement next = Copy();
        if (module == HudModule.Chat)
            return next;
        if (module == HudModule.Map) // DV790: the map docks as the pane's tab, the pane just above Chat if it was gone
        {
            if (!next.Docked.Contains(HudModule.Pane))
                next.Docked.Insert(next.Docked.IndexOf(HudModule.Chat), HudModule.Pane);
            if (!next.Docked.Contains(HudModule.Map))
                next.Docked.Insert(next.Docked.IndexOf(HudModule.Pane) + 1, HudModule.Map);
            next.Floating.Remove(module);
            return next;
        }
        int at = index ?? (_lastDocked.TryGetValue(module, out int last) ? last : next.Docked.Count - 1);
        int was = next.Docked.IndexOf(module);
        if (was >= 0)
        {
            next.Docked.RemoveAt(was);
            if (was < at)
                at--;
        }
        next.Docked.Insert(Math.Clamp(at, 0, next.Docked.IndexOf(HudModule.Chat)), module);
        next.Floating.Remove(module);
        return next;
    }

    /// <summary>A copy (a dock is tried on one before it is kept).</summary>
    public HudArrangement Copy()
    {
        var copy = new HudArrangement();
        copy.Docked.Clear();
        copy.Docked.AddRange(Docked);
        foreach (KeyValuePair<HudModule, (int X, int Y)> f in Floating)
            copy.Floating[f.Key] = f.Value;
        foreach (KeyValuePair<HudModule, int> d in _lastDocked)
            copy._lastDocked[d.Key] = d.Value;
        return copy;
    }

    /// <summary>Takes <paramref name="other"/>'s modules and places (a dock that was allowed).</summary>
    public void Take(HudArrangement other)
    {
        Docked.Clear();
        Docked.AddRange(other.Docked);
        Floating.Clear();
        foreach (KeyValuePair<HudModule, (int X, int Y)> f in other.Floating)
            Floating[f.Key] = f.Value;
    }

    /// <summary>A screen point (<paramref name="x"/>, <paramref name="y"/>, a piece <paramref name="width"/> wide) as the saved reference place, unmirrored for a bar on the left.</summary>
    public static (int X, int Y) ToReference(float x, float y, float width, in HudMetrics metrics, DockSide side)
    {
        float right = side == DockSide.Left ? metrics.Width - x - width : x;
        return ((int)MathF.Round(right * ReferenceWidth / metrics.Width), (int)MathF.Round(y * ReferenceHeight / metrics.Height));
    }

    /// <summary>A saved reference place as the screen's top left of a piece <paramref name="width"/> wide, mirrored for a bar on the left.</summary>
    public static (float X, float Y) FromReference((int X, int Y) place, float width, in HudMetrics metrics, DockSide side)
    {
        float x = MathF.Round(place.X * metrics.Width / ReferenceWidth), y = MathF.Round(place.Y * metrics.Height / ReferenceHeight);
        return (side == DockSide.Left ? metrics.Width - x - width : x, y);
    }

    private static string Name(HudModule module) => module.ToString().ToLowerInvariant();

    public void AppendTo(StringBuilder sb, string mode)
    {
        if (!Docked.SequenceEqual(DefaultDocked))
            sb.Append("hud.dock.").Append(mode).Append('=').Append(string.Join(",", Docked.Select(Name))).Append('\n');
        foreach (KeyValuePair<HudModule, (int X, int Y)> f in Floating.OrderBy(f => f.Key))
            sb.Append("hud.float.").Append(mode).Append('.').Append(Name(f.Key)).Append('=')
                .Append(f.Value.X.ToString(CultureInfo.InvariantCulture)).Append(',').Append(f.Value.Y.ToString(CultureInfo.InvariantCulture)).Append('\n');
    }

    /// <summary>Reads <c>dock</c> (the docked list) or <c>float.MODULE</c> (a place); false with the problem when it is wrong.</summary>
    public bool TrySet(string name, string value, out string problem)
    {
        problem = null;
        if (name == "dock")
        {
            var modules = new List<HudModule>();
            foreach (string part in value.Split(','))
            {
                if (!Enum.TryParse(part, ignoreCase: true, out HudModule module) || !Enum.IsDefined(module) || modules.Contains(module))
                {
                    problem = "expected a list of status, pane, map, actions, container, chat";
                    return false;
                }
                if (module != HudModule.Info) // a list saved with Info as a pane of its own: Info is a band of Status now, the rest of the order stays
                    modules.Add(module);
            }
            // chat last; the map is held by the pane
            if (modules.Count == 0 || modules[^1] != HudModule.Chat || !modules.Contains(HudModule.Pane) && modules.Contains(HudModule.Map))
            {
                problem = "chat must be docked last, and the map needs the pane";
                return false;
            }
            Docked.Clear();
            Docked.AddRange(modules);
            return true;
        }
        string[] xy = value.Split(',');
        if (name.StartsWith("float.", StringComparison.Ordinal) && Enum.TryParse(name[6..], ignoreCase: true, out HudModule floating) && Enum.IsDefined(floating)
            && Floats(floating) && xy.Length == 2 && int.TryParse(xy[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int x)
            && int.TryParse(xy[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int y) && x is >= -10000 and <= 10000 && y is >= -10000 and <= 10000)
        {
            Floating[floating] = (x, y);
            return true;
        }
        problem = "expected float.MODULE=x,y for status, map, actions or container";
        return false;
    }
}
