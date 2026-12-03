using System.Linq;
using Anomaly.Core.Kernel;

namespace Anomaly.Core.DmShim;

/// <summary>
/// BYOND's <c>generator()</c> distributions (BYOND ref <c>/proc/generator</c>): how a value between a generator's two extremes is chosen.
/// </summary>
public enum GeneratorDistribution
{
    /// <summary><c>UNIFORM_RAND</c> (0, the default): every value is equally likely.</summary>
    Uniform = 0,

    /// <summary><c>NORMAL_RAND</c> (1): a normal distribution on the interval, the extremes much less likely than the middle.</summary>
    Normal = 1,

    /// <summary><c>LINEAR_RAND</c> (2): the likelihood of a value is proportional to its absolute value.</summary>
    Linear = 2,

    /// <summary><c>SQUARE_RAND</c> (3): the likelihood of a value is proportional to its square.</summary>
    Square = 3,
}

/// <summary>
/// The shape of a BYOND generator: its type (<c>num</c>, <c>vector</c>, <c>box</c>, <c>color</c>, <c>circle</c>, <c>sphere</c>,
/// <c>square</c>, <c>cube</c>), its two extremes as up to three numbers each (a number is one axis; a <c>color</c> generator's
/// extremes are its two colours, kept as text), and its distribution. Engine-free and holding no random source: the server's
/// <see cref="generator"/> draws from the world RNG with it, and the client draws each particle's values with it from the
/// particle set it is sent (protocol version 102).
/// </summary>
public sealed class GeneratorSpec
{
    /// <summary>The generator types BYOND knows.</summary>
    public static readonly System.Collections.Immutable.ImmutableArray<string> Types = System.Collections.Immutable.ImmutableArray.Create("num", "vector", "box", "color", "circle", "sphere", "square", "cube");

    public GeneratorSpec(string type, double[] a, double[] b, GeneratorDistribution distribution, string colorA = null, string colorB = null)
    {
        Type = type;
        A = a ?? Array.Empty<double>();
        B = b ?? Array.Empty<double>();
        Distribution = distribution;
        ColorA = colorA;
        ColorB = colorB;
    }

    public string Type { get; }

    /// <summary>The first extreme: a number (one entry) or a vector (two or three).</summary>
    public double[] A { get; }

    /// <summary>The second extreme.</summary>
    public double[] B { get; }

    public GeneratorDistribution Distribution { get; }

    /// <summary>A <c>color</c> generator's extremes.</summary>
    public string ColorA { get; }

    public string ColorB { get; }

    /// <summary>True when the generator gives a number (<c>num</c>) rather than a vector or a colour.</summary>
    public bool IsNumber => Type == "num";

    /// <summary>True when its vectors have a z (a 3D extreme, or a sphere or cube).</summary>
    public bool Is3D => Type is "sphere" or "cube" || A.Length > 2 || B.Length > 2;

    /// <summary>BYOND's distribution number (0 to 3; anything else is uniform, as OpenDream reads it).</summary>
    public static GeneratorDistribution DistributionOf(double rand) => rand switch
    {
        1 => GeneratorDistribution.Normal,
        2 => GeneratorDistribution.Linear,
        3 => GeneratorDistribution.Square,
        _ => GeneratorDistribution.Uniform,
    };

    /// <summary>A number between <paramref name="low"/> and <paramref name="high"/> by <paramref name="distribution"/>, from a source of uniform numbers in [0, 1).</summary>
    public static double Number(Func<double> next, double low, double high, GeneratorDistribution distribution)
    {
        if (low > high)
            (low, high) = (high, low);
        if (low == high)
            return low;
        switch (distribution)
        {
            case GeneratorDistribution.Normal:
            {
                // OpenDream's finite normal (OpenDreamShared/Dream/Generator.cs): mean the middle, deviation a sixth of the width, clamped
                double u1 = 1.0 - next(), u2 = next();
                double gaussian = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
                return Math.Clamp((low + high) / 2.0 + gaussian * (high - low) / 6.0, low, high);
            }
            case GeneratorDistribution.Linear:
            {
                // density |x|: the inverse of the signed square's cumulative sum, x * |x| between its values at the ends
                double gl = low * Math.Abs(low), gh = high * Math.Abs(high);
                double g = gl + next() * (gh - gl);
                return Math.Clamp(Math.Sign(g) * Math.Sqrt(Math.Abs(g)), low, high);
            }
            case GeneratorDistribution.Square:
            {
                // density x^2: the inverse of the cube, between its values at the ends
                double cl = low * low * low, ch = high * high * high;
                return Math.Clamp(Math.Cbrt(cl + next() * (ch - cl)), low, high);
            }
            default:
                return low + next() * (high - low);
        }
    }

    /// <summary>A number from a <c>num</c> generator (a vector generator gives its first axis).</summary>
    public double NextNumber(Func<double> next)
    {
        if (IsNumber)
            return Number(next, Axis(A, 0), Axis(B, 0), Distribution);
        return NextVector(next).X;
    }

    /// <summary>
    /// A vector from the generator, in BYOND's x, y, z (a 2D generator's z is 0): <c>vector</c> on the line between the extremes; <c>box</c>
    /// within the box whose corners they are; <c>circle</c> in the XY ring between the radii A and B; <c>sphere</c> in the shell between
    /// them; <c>square</c> and <c>cube</c> between the squares (cubes) of half sizes A and B. A <c>num</c> generator gives its number on
    /// every axis, as BYOND reads a number for a vector var.
    /// </summary>
    public (double X, double Y, double Z) NextVector(Func<double> next)
    {
        switch (Type)
        {
            case "num":
            {
                double n = Number(next, Axis(A, 0), Axis(B, 0), Distribution);
                return (n, n, n);
            }
            case "vector":
            {
                double t = Number(next, 0, 1, Distribution);
                return (Lerp(Axis(A, 0), Axis(B, 0), t), Lerp(Axis(A, 1), Axis(B, 1), t), Lerp(Axis(A, 2), Axis(B, 2), t));
            }
            case "box":
            {
                double x = Number(next, Axis(A, 0), Axis(B, 0), Distribution);
                double y = Number(next, Axis(A, 1), Axis(B, 1), Distribution);
                double z = Is3D ? Number(next, Axis(A, 2), Axis(B, 2), Distribution) : 0;
                return (x, y, z);
            }
            case "circle":
            {
                double theta = next() * 2.0 * Math.PI;
                double r = Number(next, Axis(A, 0), Axis(B, 0), Distribution);
                return (Math.Cos(theta) * r, Math.Sin(theta) * r, 0);
            }
            case "sphere":
            {
                // a direction uniform on the sphere, the radius by the distribution
                double z = 2.0 * next() - 1.0;
                double theta = next() * 2.0 * Math.PI;
                double ring = Math.Sqrt(Math.Max(0, 1 - z * z));
                double r = Number(next, Axis(A, 0), Axis(B, 0), Distribution);
                return (ring * Math.Cos(theta) * r, ring * Math.Sin(theta) * r, z * r);
            }
            case "square":
            case "cube":
            {
                // OpenDream's square and cube: each axis within the outer half size, pushed out of the inner one on the next axis
                bool cube = Type == "cube";
                double hx = Math.Abs(Axis(B, 0)), hy = Math.Abs(Axis(B, 1, Axis(B, 0))), hz = cube ? Math.Abs(Axis(B, 2, Axis(B, 0))) : 0;
                double lx = Math.Abs(Axis(A, 0)), ly = Math.Abs(Axis(A, 1, Axis(A, 0))), lz = cube ? Math.Abs(Axis(A, 2, Axis(A, 0))) : 0;
                double x = Number(next, -hx, hx, Distribution);
                double y = Number(next, -hy, hy, Distribution);
                double z = cube ? Number(next, -hz, hz, Distribution) : 0;
                if (Math.Abs(x) < lx)
                    y = next() < 0.5 ? Number(next, -hy, -ly, Distribution) : Number(next, ly, hy, Distribution);
                if (cube && Math.Abs(y) < ly)
                    z = next() < 0.5 ? Number(next, -hz, -lz, Distribution) : Number(next, lz, hz, Distribution);
                return (x, y, z);
            }
            default:
                return (0, 0, 0);
        }
    }

    /// <summary>A colour from a <c>color</c> generator: the two colours mixed by one number (BYOND mixes the components together).</summary>
    public string NextColor(Func<double> next)
    {
        double t = Number(next, 0, 1, Distribution);
        if (!TryRgba(ColorA, out uint a) || !TryRgba(ColorB, out uint b))
            return ColorA ?? ColorB ?? "#ffffff";
        uint mixed = 0;
        for (int shift = 24; shift >= 0; shift -= 8)
        {
            double ca = (a >> shift) & 0xFF, cb = (b >> shift) & 0xFF;
            mixed |= (uint)Math.Clamp((int)Math.Round(Lerp(ca, cb, t)), 0, 255) << shift;
        }
        return "#" + (mixed >> 8).ToString("x6") + ((mixed & 0xFF) == 0xFF ? "" : (mixed & 0xFF).ToString("x2"));
    }

    private static bool TryRgba(string text, out uint rgba)
    {
        rgba = 0;
        if (string.IsNullOrEmpty(text) || text[0] != '#')
            return false;
        string hex = text.Substring(1);
        if (hex.Length == 3)
            hex = string.Concat(hex[0], hex[0], hex[1], hex[1], hex[2], hex[2]);
        if (hex.Length == 6)
            hex += "ff";
        return hex.Length == 8 && uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out rgba);
    }

    private static double Axis(double[] v, int i, double fallback = 0) => i < v.Length ? v[i] : fallback;

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
}

/// <summary>
/// The BYOND <c>/generator</c> (BYOND ref <c>/proc/generator</c>): a random value maker, made by <c>generator(type, A, B, rand)</c>.
/// tg sets its particle sets' vars to generators (<c>position = generator(GEN_CIRCLE, 0, 16, NORMAL_RAND)</c>); the server sends a set's
/// generators with it and the client draws each particle's value from them (protocol version 102). <see cref="Rand"/> draws one value
/// from the world RNG, for proc code (<c>can_shatter.dm</c>). A builtin value type: no world id, never registered.
/// </summary>
[DmPath("/generator")]
public sealed class generator
{
    public generator(GeneratorSpec spec) => Spec = spec;

    public GeneratorSpec Spec { get; }

    /// <summary>DM <c>G.Rand()</c>: one value, a number for <c>num</c>, a colour text for <c>color</c>, else a vector (a list of two or three numbers).</summary>
    public object Rand()
    {
        Rng rng = World.Current.Rng;
        Func<double> next = () => rng.NextFloat();
        if (Spec.IsNumber)
            return (float)Spec.NextNumber(next);
        if (Spec.Type == "color")
            return Spec.NextColor(next);
        (double x, double y, double z) = Spec.NextVector(next);
        return Spec.Is3D ? Dm.list((float)x, (float)y, (float)z) : Dm.list((float)x, (float)y);
    }

    public override string ToString() => "/generator";
}

public static partial class Dm
{
    /// <summary>
    /// DM <c>generator(type, A, B, rand)</c> (BYOND ref <c>/proc/generator</c>): a generator of <paramref name="type"/> between the
    /// extremes A and B (numbers, vectors as lists, or colours for <c>color</c>), drawn by the distribution <paramref name="rand"/>
    /// (<c>UNIFORM_RAND</c> by default). An unknown type is a runtime error, as in BYOND.
    /// </summary>
    public static generator generator(object type, object A = null, object B = null, object rand = null)
    {
        if (type is not string kind || !GeneratorSpec.Types.Contains(kind))
            throw new DmRuntimeException("generator(): bad generator type " + KindOf(type));
        GeneratorDistribution distribution = GeneratorSpec.DistributionOf(rand is null ? 0 : num(rand));
        if (kind == "color")
            return new generator(new GeneratorSpec(kind, null, null, distribution, A as string, B as string));
        double[] a = Extreme(A), b = Extreme(B);
        // OpenDream reads a missing second extreme of a number generator as 1
        if (kind is "num" or "circle" or "sphere" && B is null)
            b = new[] { 1.0 };
        return new generator(new GeneratorSpec(kind, a, b, distribution));
    }

    private static double[] Extreme(object value)
    {
        if (value is DmList list)
        {
            var axes = new double[Math.Min(3, list.Count)];
            for (int i = 0; i < axes.Length; i++)
                axes[i] = list[(float)(i + 1)] is object axis && (axis is float or int or double) ? Convert.ToDouble(axis) : 0;
            return axes;
        }
        return value is float or int or double ? new[] { Convert.ToDouble(value) } : new[] { 0.0 };
    }
}
