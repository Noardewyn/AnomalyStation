using Godot;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.Play;
using Anomaly.Protocol;

namespace Anomaly.Client.Render;

/// <summary>
/// DV900: the psyker's echolocation in first person (echolocation.gdshader, <see cref="EchoView"/>): a quad under the camera that its
/// shader stretches over the whole view, drawn after everything else in the world, black but for the echo fullscreen's picture and
/// particles and the pale outlines of the surfaces the echo reaches; hidden while the echo fullscreen is not on the own screen.
/// </summary>
public partial class EcholocationPass : MeshInstance3D
{
    private static Shader _shader;
    private ShaderMaterial _material;
    private Image _echoImage;
    private ImageTexture _echoTexture;
    private readonly byte[] _echoBytes = new byte[EchoView.Window * EchoView.Window * 4];
    private readonly Vector4[] _particles = new Vector4[EchoView.MaxParticles];
    private readonly Vector4[] _looks = new Vector4[EchoView.MaxParticles];
    private readonly Dictionary<string, Texture2D> _icons = new();
    private TableRef _backdrop;
    private bool _hasBackdrop;

    public override void _Ready()
    {
        _material = new ShaderMaterial { Shader = _shader ??= GD.Load<Shader>("res://shaders/echolocation.gdshader"), RenderPriority = (int)Material.RenderPriorityMax };
        _material.SetShaderParameter("tile_size", TileSpace.TileSize);
        _material.SetShaderParameter("level_height", TileSpace.LevelHeight);
        _material.SetShaderParameter("echo_window", (float)EchoView.Window);
        _echoImage = Image.CreateEmpty(EchoView.Window, EchoView.Window, false, Image.Format.Rgba8);
        _echoTexture = ImageTexture.CreateFromImage(_echoImage);
        _material.SetShaderParameter("echoes", _echoTexture);
        Mesh = new QuadMesh { Size = new Vector2(2f, 2f) };
        MaterialOverride = _material;
        ExtraCullMargin = 16384f; // the shader places it, not its transform
        Layers = Light.LightLayer.MainViewLayer; // not in a mirror's view
        CastShadow = ShadowCastingSetting.Off;
        GIMode = GIModeEnum.Disabled;
        Visible = false;
    }

    /// <summary>Draws <paramref name="view"/> as it is at <paramref name="now"/> (hidden while it is off).</summary>
    public void Update(EchoView view, ReplicaWorld replica, AppearanceTextures textures, double now)
    {
        if (_material == null)
            return;
        Visible = view.Active;
        if (!view.Active)
        {
            _backdrop = default;
            _hasBackdrop = false;
            return;
        }
        view.Fill(_echoBytes, now);
        _echoImage.SetData(EchoView.Window, EchoView.Window, false, Image.Format.Rgba8, _echoBytes);
        _echoTexture.Update(_echoImage);
        _material.SetShaderParameter("echo_origin", new Vector2(view.Origin.X, view.Origin.Y));
        _material.SetShaderParameter("floor_y", TileSpace.WorldY(view.Level));
        if (textures != null)
        {
            Backdrop(view, replica, textures, now);
            Marks(textures);
        }
        Particles(view, textures);
    }

    // the echo fullscreen's own picture, composed as the HUD composes it (a sheet still loading: black until it is there)
    private void Backdrop(EchoView view, ReplicaWorld replica, AppearanceTextures textures, double now)
    {
        if (_hasBackdrop && view.Backdrop == _backdrop)
            return;
        if (!textures.TryCompose(replica, view.Backdrop, ByondDir.South, now, out ComposedAppearance composed) || composed.Texture == null)
        {
            _material.SetShaderParameter("has_backdrop", false);
            return;
        }
        _backdrop = view.Backdrop;
        _hasBackdrop = true;
        _material.SetShaderParameter("backdrop", composed.Texture);
        _material.SetShaderParameter("has_backdrop", true);
    }

    private void Marks(AppearanceTextures textures)
    {
        if (Icon(textures, EchoView.MarkIcon, "danger") is Texture2D danger)
            _material.SetShaderParameter("danger_mark", danger);
        if (Icon(textures, EchoView.MarkIcon, "door") is Texture2D door)
            _material.SetShaderParameter("door_mark", door);
    }

    private void Particles(EchoView view, AppearanceTextures textures)
    {
        IReadOnlyList<ParticleSim.Particle> live = view.Particles;
        int count = 0;
        ParticleSet set = live.Count > 0 ? view.ParticleSet : null;
        for (int i = 0; i < live.Count && count < EchoView.MaxParticles; i++)
        {
            ParticleSim.Particle p = live[i];
            double alpha = ParticleSim.AlphaOf(p);
            if (alpha <= 0)
                continue;
            (double u, double v) = EchoView.ScreenPlace(p);
            _particles[count] = new Vector4((float)u, (float)v, (float)alpha, Mathf.DegToRad((float)p.Rotation));
            float size = (float)(32.0 / EchoView.ScreenPixels * Math.Max(0.01, (p.ScaleX + p.ScaleY) / 2));
            _looks[count] = new Vector4(Math.Clamp(p.StateIndex, 0, 2), size, 0f, 0f);
            count++;
        }
        if (set != null && textures != null)
            for (int s = 0; s < Math.Min(3, set.States.Count); s++)
                if (Icon(textures, set.Icon, set.States[s].State) is Texture2D sprite)
                    _material.SetShaderParameter("particle_" + s, sprite);
        _material.SetShaderParameter("particle_count", count);
        _material.SetShaderParameter("particles", _particles);
        _material.SetShaderParameter("particle_looks", _looks);
    }

    // one icon state's first frame (south) as a texture, kept once made
    private Texture2D Icon(AppearanceTextures textures, string icon, string state)
    {
        string key = icon + ":" + state;
        if (_icons.TryGetValue(key, out Texture2D known))
            return known;
        if (!textures.Library.TryGetIconNow(icon, out IIcon sheet, out bool pending))
        {
            if (!pending)
                _icons[key] = null;
            return null;
        }
        Texture2D made = sheet.TryGetShown(state, out IIconState found) ? ImageTexture.CreateFromImage(AppearanceTextures.ToImage(found.Get(0, 0))) : null;
        _icons[key] = made;
        return made;
    }
}
