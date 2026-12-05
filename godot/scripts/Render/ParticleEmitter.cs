using System.Linq;
using Godot;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.Play;

namespace Anomaly.Client.Render;

// DV687 (protocol versions 99 and 102): an atom's BYOND particles (tg's particle holders: a cigarette's smoke, a coffee maker's steam, the
// acid's bubbles) drawn at the atom from the set the server sends (ParticleSet): BYOND's particles moved by ParticleSim, each with the
// values it drew from the set's generators and the icon state it picked, drawn as camera-facing quads of one MultiMesh.

/// <summary>The pictures of a particle set's icon states side by side in one texture (a cell each, as wide and high as the largest).</summary>
public sealed class ParticleAtlas
{
    private static readonly Dictionary<string, ParticleAtlas> Cache = new();

    public Texture2D Texture { get; private init; }
    public int Cells { get; private init; } = 1;
    public int CellWidth { get; private init; } = 8;
    public int CellHeight { get; private init; } = 8;

    /// <summary>The atlas of <paramref name="set"/>'s states (a soft white square when it has no icon), made once per icon and states.</summary>
    public static ParticleAtlas Of(ParticleSet set, AppearanceTextures textures)
    {
        string key = (set.Icon ?? "") + "|" + string.Join(",", set.States.Select(s => s.State));
        if (Cache.TryGetValue(key, out ParticleAtlas known))
            return known;
        var images = new List<Image>();
        if (textures != null && !string.IsNullOrEmpty(set.Icon) && textures.Library.TryGetIcon(set.Icon, out IIcon icon))
        {
            foreach ((string state, _) in set.States)
                images.Add(icon.TryGetState(state, out IIconState found) ? AppearanceTextures.ToImage(found.Get(0, 0)) : null);
        }
        ParticleAtlas made;
        if (images.Count == 0 || images.All(i => i == null))
        {
            Image dot = Image.CreateEmpty(8, 8, false, Image.Format.Rgba8);
            dot.Fill(Colors.White);
            made = new ParticleAtlas { Texture = ImageTexture.CreateFromImage(dot) };
            if (!string.IsNullOrEmpty(set.Icon))
                return made; // the icon is not loaded yet: not kept, so the next emitter of the set asks again
        }
        else
        {
            int w = images.Where(i => i != null).Max(i => i.GetWidth());
            int h = images.Where(i => i != null).Max(i => i.GetHeight());
            Image atlas = Image.CreateEmpty(w * images.Count, h, false, Image.Format.Rgba8);
            for (int c = 0; c < images.Count; c++)
            {
                Image picture = images[c] ?? images.First(i => i != null);
                if (picture.GetFormat() != Image.Format.Rgba8)
                    picture.Convert(Image.Format.Rgba8);
                // centred in its cell, as BYOND centres a particle's icon
                atlas.BlitRect(picture, new Rect2I(0, 0, picture.GetWidth(), picture.GetHeight()),
                    new Vector2I(c * w + (w - picture.GetWidth()) / 2, (h - picture.GetHeight()) / 2));
            }
            made = new ParticleAtlas { Texture = ImageTexture.CreateFromImage(atlas), Cells = images.Count, CellWidth = w, CellHeight = h };
        }
        if (Cache.Count > 256)
            Cache.Clear();
        return Cache[key] = made;
    }
}

/// <summary>A particle set's emitter, a child of the node of the thing that carries it, drawn in world space.</summary>
public partial class ParticleEmitter : MultiMeshInstance3D
{
    private const int FloatsPerInstance = 12 + 4 + 4; // a 3D transform, a colour, the custom data

    private static Shader _shader;
    private ParticleSim _sim;
    private float[] _buffer;
    private float _cellMetresX, _cellMetresY;
    private Color _tint;

    /// <summary>The set's JSON this emitter was made from (a changed one makes a new emitter).</summary>
    public string Source { get; private set; }

    /// <summary>Where new particles spawn from, in the parent's space: the thing's middle (BYOND centres a particle set on its atom).</summary>
    public Vector3 LocalAnchor { get; set; }

    /// <summary>The ceiling over a world point (infinity where open): particles pool under it rather than rise through the roof.</summary>
    public Func<Vector3, float> CeilingOver { get; set; }

    /// <summary>True once it was told its set is gone: it spawns no more and frees itself when its last particle dies.</summary>
    public bool Retired => !_sim.Emitting;

    /// <summary>Makes the emitter of <paramref name="set"/> under <paramref name="parent"/>, tinted by its holder's colour.</summary>
    public static ParticleEmitter Create(Node3D parent, string source, ParticleSet set, ParticleAtlas atlas, uint tint, int seed)
    {
        var sim = new ParticleSim(set, seed);
        var material = new ShaderMaterial { Shader = _shader ??= new Shader { Code = ShaderCode } };
        material.SetShaderParameter("atlas", atlas.Texture);
        material.SetShaderParameter("cells", (float)atlas.Cells);
        var emitter = new ParticleEmitter
        {
            Source = source,
            _sim = sim,
            _buffer = new float[sim.Cap * FloatsPerInstance],
            _cellMetresX = (float)(atlas.CellWidth * ParticleSet.PixelMetres),
            _cellMetresY = (float)(atlas.CellHeight * ParticleSet.PixelMetres),
            _tint = new Color((tint >> 24 & 0xFF) / 255f, (tint >> 16 & 0xFF) / 255f, (tint >> 8 & 0xFF) / 255f, (tint & 0xFF) / 255f),
            TopLevel = true,
            CastShadow = ShadowCastingSetting.Off,
            MaterialOverride = material,
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                UseCustomData = true,
                Mesh = new QuadMesh { Size = Vector2.One },
                InstanceCount = sim.Cap,
                VisibleInstanceCount = 0,
            },
        };
        parent.AddChild(emitter);
        emitter.GlobalTransform = Transform3D.Identity;
        return emitter;
    }

    /// <summary>The set is gone: no new particles; the emitter frees itself when the live ones have ended.</summary>
    public void Retire() => _sim.Emitting = false;

    public override void _Process(double delta)
    {
        Vector3 origin = GetParent() is Node3D parent ? parent.GlobalTransform * LocalAnchor : LocalAnchor;
        _sim.Step(delta, (origin.X, origin.Y, origin.Z));
        if (!_sim.Busy)
        {
            QueueFree();
            return;
        }
        IReadOnlyList<ParticleSim.Particle> particles = _sim.Particles;
        int n = Math.Min(particles.Count, _sim.Cap);
        // DEVIATION(DV913): tg's particles are flat on a top-down map; here a rising one stays under the ceiling over its emitter (MapRenderer.CeilingOver)
        float ceiling = CeilingOver?.Invoke(origin) ?? float.PositiveInfinity;
        float floor = Mathf.Floor(origin.Y / TileSpace.LevelHeight) * TileSpace.LevelHeight;
        Vector3 low = origin, high = origin;
        float reach = 0f;
        for (int i = 0; i < n; i++)
        {
            ParticleSim.Particle p = particles[i];
            float sx = (float)Math.Max(0, p.ScaleX) * _cellMetresX, sy = (float)Math.Max(0, p.ScaleY) * _cellMetresY;
            if (sy > ceiling - floor)
            {
                sx *= (ceiling - floor) / sy; // a puff taller than the room shrinks to it, keeping its shape
                sy = ceiling - floor;
            }
            var at = new Vector3((float)p.X, Math.Min((float)p.Y, ceiling - sy / 2f), (float)p.Z);
            low = new Vector3(Math.Min(low.X, at.X), Math.Min(low.Y, at.Y), Math.Min(low.Z, at.Z));
            high = new Vector3(Math.Max(high.X, at.X), Math.Max(high.Y, at.Y), Math.Max(high.Z, at.Z));
            reach = Math.Max(reach, Math.Max(sx, sy));
            int o = i * FloatsPerInstance;
            // the transform's rows (basis then origin): the quad's size, its place
            _buffer[o + 0] = sx; _buffer[o + 1] = 0; _buffer[o + 2] = 0; _buffer[o + 3] = at.X;
            _buffer[o + 4] = 0; _buffer[o + 5] = sy; _buffer[o + 6] = 0; _buffer[o + 7] = at.Y;
            _buffer[o + 8] = 0; _buffer[o + 9] = 0; _buffer[o + 10] = 1; _buffer[o + 11] = at.Z;
            uint rgba = p.Rgba;
            _buffer[o + 12] = (rgba >> 24 & 0xFF) / 255f * _tint.R;
            _buffer[o + 13] = (rgba >> 16 & 0xFF) / 255f * _tint.G;
            _buffer[o + 14] = (rgba >> 8 & 0xFF) / 255f * _tint.B;
            _buffer[o + 15] = (float)ParticleSim.AlphaOf(p) * _tint.A;
            // BYOND's rotation is clockwise in degrees; the shader turns counter-clockwise in radians
            _buffer[o + 16] = (float)(-p.Rotation * Math.PI / 180.0);
            _buffer[o + 17] = p.StateIndex;
            _buffer[o + 18] = 0;
            _buffer[o + 19] = 0;
        }
        Multimesh.Buffer = _buffer;
        Multimesh.VisibleInstanceCount = n;
        Vector3 margin = Vector3.One * (reach + 0.1f);
        CustomAabb = new Aabb(low - margin, high - low + margin * 2);
    }

    // Camera-facing quads: each instance's place and size from its transform, its turn from custom.x, its icon state's cell from custom.y.
    private const string ShaderCode = """
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, skip_vertex_transform;

uniform sampler2D atlas : source_color, filter_nearest;
uniform float cells = 1.0;

varying vec4 tint;

void vertex() {
    float sx = length(MODEL_MATRIX[0].xyz);
    float sy = length(MODEL_MATRIX[1].xyz);
    float c = cos(INSTANCE_CUSTOM.x);
    float s = sin(INSTANCE_CUSTOM.x);
    vec2 v = vec2(VERTEX.x * sx, VERTEX.y * sy);
    vec2 r = vec2(v.x * c - v.y * s, v.x * s + v.y * c);
    vec3 world = MODEL_MATRIX[3].xyz + INV_VIEW_MATRIX[0].xyz * r.x + INV_VIEW_MATRIX[1].xyz * r.y;
    VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
    NORMAL = vec3(0.0, 0.0, 1.0);
    UV = vec2((UV.x + INSTANCE_CUSTOM.y) / cells, UV.y);
    tint = COLOR;
}

void fragment() {
    vec4 t = texture(atlas, UV);
    ALBEDO = t.rgb * tint.rgb;
    ALPHA = t.a * tint.a;
}
""";
}

/// <summary>
/// The emitters of one thing's particle sets: one per set it carries now, made when a set appears and retired (its particles end their
/// lives) when it goes, so a short holder (a breath's fog, a missile's impact) leaves its particles to finish.
/// </summary>
public sealed class ParticleGroup
{
    private readonly List<ParticleEmitter> _emitters = new();
    private IReadOnlyList<ParticleSource> _seen = Array.Empty<ParticleSource>();

    /// <summary>Brings the emitters under <paramref name="parent"/> to <paramref name="sources"/>, spawning at <paramref name="anchor"/> (the parent's space).</summary>
    public void Sync(Node3D parent, IReadOnlyList<ParticleSource> sources, Vector3 anchor, AppearanceTextures textures, long id, Func<Vector3, float> ceilingOver = null)
    {
        _emitters.RemoveAll(e => !GodotObject.IsInstanceValid(e) || e.IsQueuedForDeletion());
        if (!ReferenceEquals(sources, _seen))
        {
            _seen = sources;
            foreach (ParticleEmitter e in _emitters)
                if (!e.Retired && !sources.Any(s => Key(s) == e.Source))
                    e.Retire();
            foreach (ParticleSource source in sources)
            {
                if (_emitters.Any(e => !e.Retired && e.Source == Key(source)))
                    continue;
                ParticleSet set = ParticleSet.Parse(source.Json);
                if (set == null)
                    continue;
                ParticleEmitter made = ParticleEmitter.Create(parent, Key(source), set, ParticleAtlas.Of(set, textures), source.Tint,
                    unchecked((int)id * 31 + _emitters.Count));
                _emitters.Add(made);
            }
        }
        foreach (ParticleEmitter e in _emitters)
        {
            e.LocalAnchor = anchor;
            e.CeilingOver = ceilingOver;
        }
    }

    /// <summary>Every set is gone (the thing left the view): the emitters retire.</summary>
    public void RetireAll()
    {
        _seen = Array.Empty<ParticleSource>();
        foreach (ParticleEmitter e in _emitters)
            if (GodotObject.IsInstanceValid(e) && !e.Retired)
                e.Retire();
    }

    /// <summary>True while an emitter of it lives.</summary>
    public bool Live => _emitters.Any(e => GodotObject.IsInstanceValid(e) && !e.IsQueuedForDeletion());

    private static string Key(ParticleSource source) => source.Tint.ToString("x8") + source.Json;
}
