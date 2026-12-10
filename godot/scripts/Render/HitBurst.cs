using Godot;
using Anomaly.Client.Shared.Play;

namespace Anomaly.Client.Render;

// The owner's play test (2026-10-09): the hit effect. Where tg shows its attack visual on the attacked atom (EntityFlags.Hit for
// one tick, HitEffectSeam on the server), the client throws a short burst of tg-pixel-sized cubes from the picture,
// coloured and thrown by what the thing is made of (HitMaterials, the owner 2026-10-29).

/// <summary>A one-shot burst of pixel particles that frees itself when it is done.</summary>
public partial class HitBurst : CpuParticles3D
{
    /// <summary>One tg pixel at 2 m tiles (2 / 32 m).</summary>
    public const float PixelMetres = 2f / 32f;

    // shared by every burst (D176: a burst of every impact)
    private static BoxMesh _mesh;
    private static StandardMaterial3D _material;
    private static Curve _shrink;

    /// <summary>Starts a material's burst (HitMaterials.Look) at <paramref name="at"/> (world space) under <paramref name="parent"/>, with its sparks.</summary>
    public static void Spawn(Node parent, Vector3 at, HitDebris look)
    {
        Spawn(parent, at, new Color(look.R, look.G, look.B), look.Amount, look.SpeedMin, look.SpeedMax, look.Spread, look.Lifetime, look.Gravity, 1f);
        if (look.Sparks > 0)
            Sparks(parent, at, new Color(HitMaterials.Spark.R, HitMaterials.Spark.G, HitMaterials.Spark.B), look.Sparks);
    }

    /// <summary>Bright sparks: fast, small and short-lived.</summary>
    public static void Sparks(Node parent, Vector3 at, Color color, int amount)
        => Spawn(parent, at, color, amount, 2.6f, 4.2f, 80f, 0.22f, 6f, 0.5f);

    /// <summary>
    /// DV1437: a stream of the same pixel cubes poured for most of a second from <paramref name="at"/> along <paramref name="direction"/>,
    /// falling to the floor (a mob throwing up).
    /// </summary>
    public static void Stream(Node parent, Vector3 at, Vector3 direction, Color color)
        => Spawn(parent, at, color, 110, 1.5f, 2.5f, 11f, 0.75f, 9.8f, 0.55f, direction, 0.15f, sizeSpread: 0.65f, hueSpread: 0.07f, tumble: true);

    private static void Spawn(Node parent, Vector3 at, Color color, int amount, float speedMin, float speedMax, float spread, float lifetime, float gravity, float scale,
        Vector3? direction = null, float explosiveness = 1f, float sizeSpread = 0.3f, float hueSpread = 0.02f, bool tumble = false)
    {
        var burst = new HitBurst
        {
            Amount = amount,
            Lifetime = lifetime,
            OneShot = true,
            Explosiveness = explosiveness,
            Emitting = false,
            Mesh = _mesh ??= new BoxMesh { Size = new Vector3(PixelMetres, PixelMetres, PixelMetres) },
            MaterialOverride = _material ??= new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                AlbedoColor = Colors.White,
            },
            EmissionShape = EmissionShapeEnum.Sphere,
            EmissionSphereRadius = direction.HasValue ? 0.04f : 0.12f,
            Direction = direction ?? Vector3.Up,
            Spread = spread,
            InitialVelocityMin = speedMin,
            InitialVelocityMax = speedMax,
            Gravity = new Vector3(0, -gravity, 0),
            ScaleAmountMin = (1f - sizeSpread) * scale,
            ScaleAmountMax = (1f + sizeSpread) * scale,
            ScaleAmountCurve = _shrink ??= Shrink(),
            Color = color,
            HueVariationMin = -hueSpread,
            HueVariationMax = hueSpread,
        };
        if (tumble)
        {
            // each cube starts at its own angle and spins as it flies; darker and lighter ones among them
            burst.SetParticleFlag(ParticleFlags.RotateY, true);
            burst.AngleMin = 0f;
            burst.AngleMax = 360f;
            burst.AngularVelocityMin = -720f;
            burst.AngularVelocityMax = 720f;
            // the puddle's own mix: each cube takes one of five colours, brown lumps among the liquid's lighter and darker shades
            var brown = new Color(0.36f, 0.21f, 0.09f);
            var shades = new Gradient
            {
                InterpolationMode = Gradient.InterpolationModeEnum.Constant,
                Offsets = new[] { 0f, 0.2f, 0.4f, 0.65f, 0.85f },
                Colors = new[] { color.Lerp(brown, 0.85f), color.Darkened(0.35f), color, color.Lightened(0.35f), color.Lerp(brown, 0.5f) },
            };
            burst.Color = Colors.White; // the ramp carries the colours
            burst.ColorInitialRamp = shades;
        }
        parent.AddChild(burst);
        burst.GlobalPosition = at;
        burst.Emitting = true;
        burst.Finished += burst.QueueFree;
    }

    // Full size for the first half of a particle's life, then down to nothing.
    private static Curve Shrink()
    {
        var curve = new Curve();
        curve.AddPoint(new Vector2(0f, 1f));
        curve.AddPoint(new Vector2(0.5f, 1f));
        curve.AddPoint(new Vector2(1f, 0f));
        return curve;
    }
}
