using System.Globalization;
using System.Linq;
using System.Text.Json;
using Anomaly.Core.DmShim;

namespace Anomaly.Client.Shared.Play;

/// <summary>
/// DV687 (protocol version 99): a BYOND particle set as the server sends it with an appearance (docs/ai/specs/protocol.md section 95),
/// and what the client's emitter makes of it. BYOND's particle vars are in pixels and ticks; a tick is read as tg's decisecond
/// (tg writes its lifespans in SECONDS), a pixel as a tg pixel of a 2 m tile. Protocol version 102 (section 105): a var may be a
/// generator, from which each particle draws its own value (<see cref="Spawn"/>), and the drift is drawn every tick
/// (<see cref="Drift"/>). Each particle picks its icon state from the weighted list. Engine-free, so its sums are tested without Godot.
/// </summary>
public sealed class ParticleSet
{
    /// <summary>The seconds of a BYOND particle tick (tg's decisecond).</summary>
    public const double TickSeconds = 0.1;

    /// <summary>One tg pixel in metres (a 2 m tile of 32 pixels).</summary>
    public const double PixelMetres = 2.0 / 32.0;

    /// <summary>The most particles one emitter keeps alive (BYOND's <c>count</c> is capped to it).</summary>
    public const int MaxAmount = 200;

    public string Icon { get; private init; }

    /// <summary>The heaviest icon state (the one a particle picks most often).</summary>
    public string State { get; private init; }

    /// <summary>The icon states with their weights, in the server's order.</summary>
    public IReadOnlyList<(string State, double Weight)> States { get; private init; } = Array.Empty<(string, double)>();

    public uint Rgba { get; private init; } = 0xFFFFFFFF;
    public double Count { get; private init; } = 100;
    public double Spawning { get; private init; } = 1;
    public double Lifespan { get; private init; } = 10;
    public double Fade { get; private init; }
    public double FadeIn { get; private init; }
    public double Friction { get; private init; }
    public double Rotation { get; private init; }
    public double Spin { get; private init; }
    public (double X, double Y, double Z) Position { get; private init; }
    public (double X, double Y, double Z) Velocity { get; private init; }
    public (double X, double Y, double Z) Gravity { get; private init; }
    public (double X, double Y, double Z) DriftConstant { get; private init; }
    public (double X, double Y) Scale { get; private init; } = (1, 1);

    /// <summary>BYOND's <c>bound1</c> and <c>bound2</c>: the box (pixels from the atom) past which a particle dies; BYOND's default is +-1000.</summary>
    public (double X, double Y, double Z) Bound1 { get; private init; } = (-1000, -1000, -1000);
    public (double X, double Y, double Z) Bound2 { get; private init; } = (1000, 1000, 1000);
    public (double X, double Y) Grow { get; private init; }

    /// <summary>BYOND's <c>width</c> and <c>height</c>: the particles' image, pixels around the atom's centre (100 by default); nothing past it is drawn.</summary>
    public double Width { get; private init; } = 100;
    public double Height { get; private init; } = 100;

    /// <summary>The vars the server sent as generators (version 102), by their BYOND names.</summary>
    public IReadOnlyDictionary<string, GeneratorSpec> Generators { get; private init; } = new Dictionary<string, GeneratorSpec>();

    /// <summary>Parses the server's JSON; null when it is not a particle set.</summary>
    public static ParticleSet Parse(string json)
    {
        if (string.IsNullOrEmpty(json))
            return null;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;
            var generators = new Dictionary<string, GeneratorSpec>(StringComparer.Ordinal);
            foreach (JsonProperty property in root.EnumerateObject())
                if (ReadGenerator(property.Value) is GeneratorSpec spec)
                    generators[property.Name] = spec;
            (double sx, double sy, _) = Vector(root, "scale", (1, 1, 1));
            (double gx, double gy, _) = Vector(root, "grow", (0, 0, 0));
            List<(string, double)> states = ReadStates(root);
            return new ParticleSet
            {
                Icon = root.TryGetProperty("icon", out JsonElement icon) && icon.ValueKind == JsonValueKind.String ? icon.GetString() : null,
                States = states,
                State = Heaviest(states),
                Rgba = root.TryGetProperty("color", out JsonElement color) && color.ValueKind == JsonValueKind.String ? ParseColor(color.GetString()) : 0xFFFFFFFF,
                Count = Number(root, "count", 100),
                Spawning = Number(root, "spawning", 1),
                Lifespan = Number(root, "lifespan", 10),
                Fade = Number(root, "fade", 0),
                FadeIn = Number(root, "fadein", 0),
                Friction = Math.Clamp(Number(root, "friction", 0), 0, 1),
                Rotation = Number(root, "rotation", 0),
                Spin = Number(root, "spin", 0),
                Position = Vector(root, "position", (0, 0, 0)),
                Velocity = Vector(root, "velocity", (0, 0, 0)),
                Gravity = Vector(root, "gravity", (0, 0, 0)),
                DriftConstant = Vector(root, "drift", (0, 0, 0)),
                Bound1 = Bound(root, "bound1", -1000),
                Bound2 = Bound(root, "bound2", 1000),
                Scale = (sx, sy),
                Grow = (gx, gy),
                Width = Number(root, "width", 100),
                Height = Number(root, "height", 100),
                Generators = generators,
            };
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>A particle's life in seconds (a generated lifespan: its largest).</summary>
    public double LifetimeSeconds => Math.Max(TickSeconds, MaxLifespan * TickSeconds);

    /// <summary>The longest life a particle of the set may have, in ticks.</summary>
    public double MaxLifespan => Generators.TryGetValue("lifespan", out GeneratorSpec g) ? Math.Max(Axis(g.A), Axis(g.B)) : Lifespan;

    /// <summary>The particles alive at once: BYOND's spawn rate over a life, at most <c>count</c> and <see cref="MaxAmount"/>, at least 1.</summary>
    public int Amount => (int)Math.Clamp(Math.Ceiling(Math.Max(0, Spawning) * Math.Max(1, MaxLifespan)), 1, Math.Min(Math.Max(1, Count), MaxAmount));

    /// <summary>False when the set spawns nothing (BYOND's <c>spawning</c> 0: a weather at rest).</summary>
    public bool Emits => Spawning > 0 && (Lifespan > 0 || Generators.ContainsKey("lifespan"));

    /// <summary>The starting velocity in metres a second (BYOND x right, y up, z towards the viewer), when it is no generator.</summary>
    public (double X, double Y, double Z) VelocityMetres => Scaled(Velocity, PixelMetres / TickSeconds);

    /// <summary>A particle's starting scale (the mean of BYOND's x and y), when it is no generator.</summary>
    public double StartScale => Math.Max(0.01, (Scale.X + Scale.Y) / 2);

    /// <summary>The alpha a particle has at <paramref name="life"/> (0 to 1 of its life): faded in over fadein, out over fade, times the colour's.</summary>
    public double AlphaAt(double life) => AlphaAt(life, Lifespan, Fade, FadeIn, (Rgba & 0xFF) / 255.0);

    /// <summary>The alpha at <paramref name="life"/> of a particle with these spawn values.</summary>
    public static double AlphaAt(double life, double lifespan, double fade, double fadeIn, double alpha)
    {
        double ticks = Math.Clamp(life, 0, 1) * lifespan;
        if (fadeIn > 0 && ticks < fadeIn)
            alpha *= ticks / fadeIn;
        if (fade > 0 && ticks > lifespan - fade)
            alpha *= Math.Max(0, (lifespan - ticks) / fade);
        return alpha;
    }

    /// <summary>
    /// The values a new particle takes (BYOND's vars that apply when a particle spawns), each drawn from its generator when it is one:
    /// position and velocity in pixels and pixels a tick, scale and grow, rotation and spin in degrees, lifespan, fade and fadein in
    /// ticks, the friction, the colour and the icon state's index in <see cref="States"/>.
    /// </summary>
    public ParticleSeed Spawn(Func<double> next)
    {
        var seed = new ParticleSeed
        {
            Position = VectorOf("position", Position, next),
            Velocity = VectorOf("velocity", Velocity, next),
            Lifespan = Math.Max(0, NumberOf("lifespan", Lifespan, next)),
            Fade = Math.Max(0, NumberOf("fade", Fade, next)),
            FadeIn = Math.Max(0, NumberOf("fadein", FadeIn, next)),
            Rotation = NumberOf("rotation", Rotation, next),
            Spin = NumberOf("spin", Spin, next),
            Friction = Math.Clamp(NumberOf("friction", Friction, next), 0, 1),
            Rgba = Rgba,
            StateIndex = PickState(next),
        };
        (double sx, double sy, _) = VectorOf("scale", (Scale.X, Scale.Y, 1), next);
        (double gx, double gy, _) = VectorOf("grow", (Grow.X, Grow.Y, 0), next);
        seed.Scale = (sx, sy);
        seed.Grow = (gx, gy);
        if (Generators.TryGetValue("color", out GeneratorSpec colors) && colors.Type == "color")
            seed.Rgba = ParseColor(colors.NextColor(next));
        return seed;
    }

    /// <summary>BYOND's drift for one tick (pixels a tick squared): a generator drawn anew every tick, or the constant.</summary>
    public (double X, double Y, double Z) Drift(Func<double> next) => VectorOf("drift", DriftConstant, next);

    /// <summary>True when the drift changes from tick to tick (it is a generator).</summary>
    public bool DriftVaries => Generators.ContainsKey("drift");

    private (double, double, double) VectorOf(string name, (double, double, double) constant, Func<double> next)
        => Generators.TryGetValue(name, out GeneratorSpec g) && g.Type != "color" ? g.NextVector(next) : constant;

    private double NumberOf(string name, double constant, Func<double> next)
        => Generators.TryGetValue(name, out GeneratorSpec g) && g.Type != "color" ? g.NextNumber(next) : constant;

    private int PickState(Func<double> next)
    {
        if (States.Count <= 1)
            return 0;
        double total = 0;
        foreach ((_, double w) in States)
            total += Math.Max(0, w);
        if (total <= 0)
            return 0;
        double roll = next() * total;
        for (int i = 0; i < States.Count; i++)
        {
            roll -= Math.Max(0, States[i].Weight);
            if (roll < 0)
                return i;
        }
        return States.Count - 1;
    }

    private static double Axis(double[] v) => v.Length > 0 ? v[0] : 0;

    private static (double, double, double) Scaled((double X, double Y, double Z) v, double by) => (v.X * by, v.Y * by, v.Z * by);

    private static List<(string, double)> ReadStates(JsonElement root)
    {
        var states = new List<(string, double)>();
        if (!root.TryGetProperty("states", out JsonElement element) || element.ValueKind != JsonValueKind.Object)
            return states;
        foreach (JsonProperty state in element.EnumerateObject())
            states.Add((state.Name, state.Value.ValueKind == JsonValueKind.Number ? state.Value.GetDouble() : 1));
        return states;
    }

    private static string Heaviest(List<(string State, double Weight)> states)
    {
        string best = null;
        double weight = double.NegativeInfinity;
        foreach ((string state, double w) in states)
        {
            if (w > weight)
            {
                weight = w;
                best = state;
            }
        }
        return best ?? string.Empty;
    }

    // Version 102: {"gen": type, "a": extreme, "b": extreme, "rand": distribution}
    private static GeneratorSpec ReadGenerator(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("gen", out JsonElement gen) || gen.ValueKind != JsonValueKind.String)
            return null;
        string type = gen.GetString();
        if (!GeneratorSpec.Types.Contains(type))
            return null;
        GeneratorDistribution distribution = value.TryGetProperty("rand", out JsonElement rand) && rand.ValueKind == JsonValueKind.Number
            ? GeneratorSpec.DistributionOf(rand.GetDouble()) : GeneratorDistribution.Uniform;
        if (type == "color")
        {
            string a = value.TryGetProperty("a", out JsonElement ca) && ca.ValueKind == JsonValueKind.String ? ca.GetString() : null;
            string b = value.TryGetProperty("b", out JsonElement cb) && cb.ValueKind == JsonValueKind.String ? cb.GetString() : null;
            return new GeneratorSpec(type, null, null, distribution, a, b);
        }
        return new GeneratorSpec(type, Extreme(value, "a"), Extreme(value, "b"), distribution);
    }

    private static double[] Extreme(JsonElement value, string name)
    {
        if (!value.TryGetProperty(name, out JsonElement e))
            return new[] { 0.0 };
        if (e.ValueKind == JsonValueKind.Number)
            return new[] { Finite(e.GetDouble()) };
        if (e.ValueKind != JsonValueKind.Array)
            return new[] { 0.0 };
        var axes = new List<double>(3);
        foreach (JsonElement axis in e.EnumerateArray())
        {
            if (axes.Count >= 3)
                break;
            axes.Add(axis.ValueKind == JsonValueKind.Number ? Finite(axis.GetDouble()) : 0);
        }
        return axes.Count > 0 ? axes.ToArray() : new[] { 0.0 };
    }

    private static double Finite(double d) => double.IsFinite(d) ? d : 0;

    private static double Number(JsonElement root, string name, double fallback)
        => root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && double.IsFinite(value.GetDouble()) ? value.GetDouble() : fallback;

    // A vector var: a list of up to three numbers (missing axes 0), or one number for all of its axes; a generator gives the fallback.
    private static (double, double, double) Vector(JsonElement root, string name, (double, double, double) fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
            return fallback;
        if (value.ValueKind == JsonValueKind.Number)
        {
            double n = value.GetDouble();
            return (n, n, n);
        }
        if (value.ValueKind != JsonValueKind.Array)
            return fallback;
        double[] axes = new double[3];
        int i = 0;
        foreach (JsonElement axis in value.EnumerateArray())
        {
            if (i >= 3)
                break;
            axes[i++] = axis.ValueKind == JsonValueKind.Number ? axis.GetDouble() : 0;
        }
        return (axes[0], axes[1], axes[2]);
    }

    // A bound: the axes it gives, BYOND's default for the ones it does not
    private static (double, double, double) Bound(JsonElement root, string name, double fill)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
            return (fill, fill, fill);
        if (value.ValueKind == JsonValueKind.Number)
            return (value.GetDouble(), value.GetDouble(), value.GetDouble());
        if (value.ValueKind != JsonValueKind.Array)
            return (fill, fill, fill);
        double[] axes = { fill, fill, fill };
        int i = 0;
        foreach (JsonElement axis in value.EnumerateArray())
        {
            if (i >= 3)
                break;
            axes[i++] = axis.ValueKind == JsonValueKind.Number ? axis.GetDouble() : fill;
        }
        return (axes[0], axes[1], axes[2]);
    }

    /// <summary>BYOND's <c>#rrggbb</c> or <c>#rrggbbaa</c> as <c>0xRRGGBBAA</c>; white for anything else.</summary>
    public static uint ParseColor(string text)
    {
        if (string.IsNullOrEmpty(text) || text[0] != '#')
            return 0xFFFFFFFF;
        string hex = text.Substring(1);
        if (hex.Length == 6)
            hex += "ff";
        return hex.Length == 8 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgba) ? rgba : 0xFFFFFFFF;
    }
}

/// <summary>The values one particle took when it spawned (<see cref="ParticleSet.Spawn"/>), in BYOND's pixels, ticks and degrees.</summary>
public struct ParticleSeed
{
    public (double X, double Y, double Z) Position;
    public (double X, double Y, double Z) Velocity;
    public (double X, double Y) Scale;
    public (double X, double Y) Grow;
    public double Rotation;
    public double Spin;
    public double Lifespan;
    public double Fade;
    public double FadeIn;
    public double Friction;
    public uint Rgba;
    public int StateIndex;
}

/// <summary>
/// The particles of one emitter, moved as BYOND moves them (BYOND ref "Particle effects"): <c>spawning</c> new ones a tick while fewer
/// than <c>count</c> live; each tick a particle's velocity gains the gravity and the drift, sheds its friction's share and moves it; its
/// scale grows by its grow and its rotation turns by its spin; it dies at the end of its lifespan. The ticks are run as a continuous
/// time, so a frame moves them by its share of a tick. Positions are in metres in the world (x east, y up, z the BYOND z), so particles
/// already spawned stay where they are when the emitter moves. Engine-free (the emitter draws <see cref="Particles"/>).
/// </summary>
public sealed class ParticleSim
{
    /// <summary>One live particle.</summary>
    public struct Particle
    {
        public double X, Y, Z;          // metres
        public double OriginX, OriginY, OriginZ; // where its emitter stood when it spawned (metres): the bounds are from there
        public double Vx, Vy, Vz;       // pixels a tick
        public double ScaleX, ScaleY;
        public double GrowX, GrowY;
        public double Rotation, Spin;   // degrees, degrees a tick
        public double Age, Lifespan, Fade, FadeIn, Friction; // ticks
        public uint Rgba;
        public int StateIndex;
    }

    private readonly ParticleSet _set;
    private readonly Random _random;
    private readonly Func<double> _next;
    private readonly List<Particle> _alive = new();
    private double _carry = 1; // the first particle comes at once

    public ParticleSim(ParticleSet set, int seed)
    {
        _set = set ?? throw new ArgumentNullException(nameof(set));
        _random = new Random(seed);
        _next = _random.NextDouble;
        Cap = Math.Min(Math.Max(1, (int)Math.Ceiling(set.Count)), ParticleSet.MaxAmount);
    }

    public ParticleSet Set => _set;

    /// <summary>The most particles alive at once (BYOND's <c>count</c>, at most <see cref="ParticleSet.MaxAmount"/>).</summary>
    public int Cap { get; }

    /// <summary>False once the set is gone: no new particles, the live ones end their lives.</summary>
    public bool Emitting { get; set; } = true;

    public IReadOnlyList<Particle> Particles => _alive;

    /// <summary>True while it emits or has particles alive.</summary>
    public bool Busy => Emitting && _set.Emits || _alive.Count > 0;

    /// <summary>Runs <paramref name="seconds"/> of BYOND ticks; new particles spawn at <paramref name="origin"/> (metres) plus their position.</summary>
    public void Step(double seconds, (double X, double Y, double Z) origin)
    {
        if (!(seconds > 0))
            return;
        double ticks = Math.Min(seconds / ParticleSet.TickSeconds, 5);
        const double m = ParticleSet.PixelMetres;
        (double gx, double gy, double gz) = _set.Gravity;
        for (int i = _alive.Count - 1; i >= 0; i--)
        {
            Particle p = _alive[i];
            p.Age += ticks;
            if (p.Age >= p.Lifespan)
            {
                _alive.RemoveAt(i);
                continue;
            }
            (double dx, double dy, double dz) = _set.Drift(_next);
            // BYOND: the friction sheds its share of the velocity, the drift's acceleration included, each tick
            double keep = Math.Pow(1 - p.Friction, ticks);
            p.Vx = (p.Vx + (gx + dx) * ticks) * keep;
            p.Vy = (p.Vy + (gy + dy) * ticks) * keep;
            p.Vz = (p.Vz + (gz + dz) * ticks) * keep;
            p.X += p.Vx * ticks * m;
            p.Y += p.Vy * ticks * m;
            p.Z += p.Vz * ticks * m;
            p.ScaleX += p.GrowX * ticks;
            p.ScaleY += p.GrowY * ticks;
            p.Rotation += p.Spin * ticks;
            if (!InBounds(p))
            {
                _alive.RemoveAt(i);
                continue;
            }
            _alive[i] = p;
        }
        if (!Emitting || !_set.Emits)
            return;
        _carry = Math.Min(_carry + _set.Spawning * ticks, Math.Max(1, _set.Spawning * 5));
        while (_carry >= 1 && _alive.Count < Cap)
        {
            _carry -= 1;
            ParticleSeed seed = _set.Spawn(_next);
            if (seed.Lifespan <= 0)
                continue;
            _alive.Add(new Particle
            {
                OriginX = origin.X,
                OriginY = origin.Y,
                OriginZ = origin.Z,
                X = origin.X + seed.Position.X * m,
                Y = origin.Y + seed.Position.Y * m,
                Z = origin.Z + seed.Position.Z * m,
                Vx = seed.Velocity.X,
                Vy = seed.Velocity.Y,
                Vz = seed.Velocity.Z,
                ScaleX = seed.Scale.X,
                ScaleY = seed.Scale.Y,
                GrowX = seed.Grow.X,
                GrowY = seed.Grow.Y,
                Rotation = seed.Rotation,
                Spin = seed.Spin,
                Lifespan = seed.Lifespan,
                Fade = seed.Fade,
                FadeIn = seed.FadeIn,
                Friction = seed.Friction,
                Rgba = seed.Rgba,
                StateIndex = seed.StateIndex,
            });
        }
        if (_alive.Count >= Cap)
            _carry = Math.Min(_carry, 1);
    }

    // BYOND: a particle past bound1 or bound2 (pixels from its atom) ends, and one out of the width x height image around the atom is not drawn.
    // shortcut: one out of the image ends too, so it no longer counts toward count and cannot drift back in; keep it hidden instead if a set needs that.
    private bool InBounds(in Particle p)
    {
        const double m = ParticleSet.PixelMetres;
        double x = (p.X - p.OriginX) / m, y = (p.Y - p.OriginY) / m, z = (p.Z - p.OriginZ) / m;
        if (Math.Abs(x) > _set.Width / 2 || Math.Abs(y) > _set.Height / 2)
            return false;
        (double lx, double ly, double lz) = _set.Bound1;
        (double hx, double hy, double hz) = _set.Bound2;
        return x >= Math.Min(lx, hx) && x <= Math.Max(lx, hx) && y >= Math.Min(ly, hy) && y <= Math.Max(ly, hy) && z >= Math.Min(lz, hz) && z <= Math.Max(lz, hz);
    }

    /// <summary>The alpha of <paramref name="p"/> now (its fade in and out, times its colour's).</summary>
    public static double AlphaOf(in Particle p)
        => ParticleSet.AlphaAt(p.Lifespan > 0 ? p.Age / p.Lifespan : 1, p.Lifespan, p.Fade, p.FadeIn, (p.Rgba & 0xFF) / 255.0);
}
