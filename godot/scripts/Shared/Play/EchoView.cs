using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Play;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// DEVIATION(DV900): tg's echolocation (datums/components/echolocation.dm) turns the echolocator's game planes black with white outlines
// (hud_created's colour matrix and outline filters) over the echo fullscreen, and shows each fast-process pulse's echo images of the
// doors, dangers, tables and focused things within five tiles, fading in over 0.2 s and out 0.7 s after the last pulse that saw them.
// First person has no planes to filter: while the echo fullscreen is on the own screen, the view is black but for the surfaces within
// the echo's range, drawn as pale outlines by an edge shader over the 3D world (Render/EcholocationPass.cs; paler, the seams between
// the tiles of a floor or a wall's face, which have no edge of their own). Each tile within the
// range is echoed at every pulse and fades with tg's image times, so the outlines refresh at each pulse and linger behind as tg's
// images do; the door and danger images (tg's echolocate.dmi marks) are drawn on their tiles' surfaces, and the fullscreen's own
// picture and drifting particles are the black behind it all.

/// <summary>A mark tg's echolocation puts on a tile (<c>overlay_states</c>, echolocation.dm:50).</summary>
public enum EchoMark : byte
{
    None = 0,
    Danger = 1,
    Door = 2,
}

/// <summary>
/// The echolocation's first-person view: whether it is on (the echo fullscreen on the own screen), the echo of every tile round the
/// eye with tg's times, the door and danger marks from the echo images, and the fullscreen's particles.
/// </summary>
public sealed class EchoView
{
    /// <summary>The fullscreens' icon file, which holds tg's "echo" backdrop (and its "echo" + icon variants: "echopsyker").</summary>
    public const string BackdropIcon = "icons/hud/screen_full.dmi";

    /// <summary>tg's echo marks' icon file (<c>icons/effects/echolocate.dmi</c>: "danger" and "door").</summary>
    public const string MarkIcon = "icons/effects/echolocate.dmi";

    /// <summary>tg's <c>echo_range</c> (echolocation.dm:3), in tiles.</summary>
    public const int Range = 5;

    /// <summary>tg's <c>fade_in_time</c>, <c>image_expiry_time</c> and <c>fade_out_time</c> (echolocation.dm:5-9), and the half second
    /// fade_images waits past the fade before cleanup_images forgets an image.</summary>
    public const double FadeInSeconds = 0.2, ExpirySeconds = 0.7, FadeOutSeconds = 0.3, CleanupSeconds = 0.5;

    /// <summary>The time between two pulses: the component runs on SSfastprocess (its wait is 0.2 s).</summary>
    public const double PulseSeconds = 0.2;

    /// <summary>The side of the square of tiles round the eye whose echoes the view keeps for the shader (a tile left behind fades in it).</summary>
    public const int Window = 32;

    /// <summary>The most echo particles the view draws (tg's set keeps about ten alive: spawning 0.5 a tick for a 20-tick life).</summary>
    public const int MaxParticles = 16;

    /// <summary>The fullscreen's side in pixels (tg's 480 x 480 fullscreens; its particles spawn in a box of that side round its middle).</summary>
    public const double ScreenPixels = 480;

    private readonly Dictionary<(int X, int Y, int Z), Echo> _echoes = new();
    private readonly Dictionary<(int X, int Y, int Z), EchoMark> _marks = new();
    private readonly List<(int X, int Y, int Z)> _forgotten = new();
    private double _nextPulse = double.NegativeInfinity;
    private string _particleJson;
    private ParticleSim _particles;
    private double _particlesAt = double.NaN;

    private struct Echo
    {
        public double Created, LastSeen;
        public bool Renewed;
    }

    /// <summary>True while the echo fullscreen is on the own screen (and is not fading out).</summary>
    public bool Active { get; private set; }

    /// <summary>The echo fullscreen's appearance (none while off).</summary>
    public TableRef Backdrop { get; private set; }

    /// <summary>The level the eye is on.</summary>
    public int Level { get; private set; }

    /// <summary>The tile at the window's first texel (<see cref="Window"/> tiles each way from it).</summary>
    public (int X, int Y) Origin { get; private set; }

    /// <summary>The live echo particles (empty while off).</summary>
    public IReadOnlyList<ParticleSim.Particle> Particles => Active && _particles != null ? _particles.Particles : Array.Empty<ParticleSim.Particle>();

    /// <summary>The particle set of the echo fullscreen (tg's <c>/particles/echo</c>), null for none.</summary>
    public ParticleSet ParticleSet => Active ? _particles?.Set : null;

    /// <summary>True for tg's echo fullscreen (<c>/atom/movable/screen/fullscreen/echo</c>: "echo" and its icon variants of the fullscreens' file).</summary>
    public static bool IsBackdrop(string icon, string iconState)
        => iconState != null && iconState.StartsWith("echo", StringComparison.Ordinal) && icon != null && icon.EndsWith(BackdropIcon, StringComparison.Ordinal);

    /// <summary>The echo fullscreen on <paramref name="replica"/>'s screen, none when there is none or it is fading out (tg's clear_fullscreen).</summary>
    public static TableRef BackdropOf(ReplicaWorld replica)
    {
        if (replica == null)
            return default;
        foreach (ScreenEntry entry in replica.Screen.Values)
        {
            if (entry.Animation != null || !replica.TryGetAppearance(entry.Appearance, out AppearanceEntry look))
                continue;
            if (IsBackdrop(replica.ResolveResource(look.Icon), replica.ResolveString(look.IconState)))
                return entry.Appearance;
        }
        return default;
    }

    /// <summary>
    /// The alpha (0 to 1) of an echo made at <paramref name="created"/> and last seen by a pulse at <paramref name="lastSeen"/>, at
    /// <paramref name="now"/>: tg's image fades in over <see cref="FadeInSeconds"/> when made (a pulse that sees it again sets it whole at
    /// once: <paramref name="renewed"/>), starts fading out <see cref="ExpirySeconds"/> after the last pulse that saw it and is gone
    /// <see cref="FadeOutSeconds"/> later.
    /// </summary>
    public static double AlphaOf(double created, double lastSeen, bool renewed, double now)
    {
        double since = now - lastSeen;
        if (since >= ExpirySeconds + FadeOutSeconds)
            return 0;
        double alpha = renewed ? 1 : Math.Clamp((now - created) / FadeInSeconds, 0, 1);
        if (since > ExpirySeconds)
            alpha *= 1 - (since - ExpirySeconds) / FadeOutSeconds;
        return Math.Clamp(alpha, 0, 1);
    }

    /// <summary>
    /// One frame: follows the echo fullscreen of <paramref name="replica"/>, pulses every <see cref="PulseSeconds"/> while it is on (every
    /// tile within <see cref="Range"/> of the eye's tile on its level is echoed, as tg's <c>dview(echo_range)</c> round the eye's turf),
    /// forgets the echoes tg's cleanup would, reads the marks of the echo images and moves the fullscreen's particles.
    /// </summary>
    public void Update(ReplicaWorld replica, int eyeX, int eyeY, int eyeZ, double now)
    {
        TableRef backdrop = BackdropOf(replica);
        Follow(!backdrop.IsNone, eyeX, eyeY, eyeZ, now);
        if (!Active)
            return;
        Backdrop = backdrop;
        ReadMarks(replica);
        MoveParticles(replica, backdrop, now);
    }

    /// <summary>The echoes alone: on or off, the eye's tile, a pulse when one is due, the echoes tg's cleanup would forget.</summary>
    public void Follow(bool on, int eyeX, int eyeY, int eyeZ, double now)
    {
        if (!on)
        {
            if (Active)
                Reset();
            return;
        }
        Active = true;
        Level = eyeZ;
        Origin = (eyeX - Window / 2, eyeY - Window / 2);
        Forget(now); // tg's cleanup timers run before a pulse that comes after them
        if (now >= _nextPulse)
        {
            Pulse(eyeX, eyeY, eyeZ, now);
            // a frame late or a long frame: the next pulse is a whole wait after this one, never a burst of them
            _nextPulse = now - _nextPulse < PulseSeconds ? _nextPulse + PulseSeconds : now + PulseSeconds;
        }
    }

    /// <summary>Puts <paramref name="mark"/> on a tile (the echo images' marks are read anew every frame by <see cref="Update"/>).</summary>
    public void SetMark(int x, int y, int z, EchoMark mark) => _marks[(x, y, z)] = mark;

    /// <summary>The echo of the tile <paramref name="x"/>, <paramref name="y"/> on the eye's level at <paramref name="now"/> (0 to 1).</summary>
    public double AlphaAt(int x, int y, double now)
        => _echoes.TryGetValue((x, y, Level), out Echo echo) ? AlphaOf(echo.Created, echo.LastSeen, echo.Renewed, now) : 0;

    /// <summary>The mark of the tile <paramref name="x"/>, <paramref name="y"/> on the eye's level.</summary>
    public EchoMark MarkAt(int x, int y) => _marks.TryGetValue((x, y, Level), out EchoMark mark) ? mark : EchoMark.None;

    /// <summary>
    /// Writes the window's tiles into <paramref name="rgba"/> (<see cref="Window"/> x <see cref="Window"/> texels of four bytes, row by
    /// row from <see cref="Origin"/>, a row a tile north): red the tile's echo, green its danger mark, blue its door mark (each times the echo).
    /// </summary>
    public void Fill(byte[] rgba, double now)
    {
        Array.Clear(rgba);
        if (!Active)
            return;
        foreach (((int x, int y, int z), Echo echo) in _echoes)
        {
            int tx = x - Origin.X, ty = y - Origin.Y;
            if (z != Level || tx < 0 || ty < 0 || tx >= Window || ty >= Window)
                continue;
            double alpha = AlphaOf(echo.Created, echo.LastSeen, echo.Renewed, now);
            if (alpha <= 0)
                continue;
            int i = (ty * Window + tx) * 4;
            byte a = (byte)Math.Round(alpha * 255);
            EchoMark mark = MarkAt(x, y);
            rgba[i] = a;
            rgba[i + 1] = mark == EchoMark.Danger ? a : (byte)0;
            rgba[i + 2] = mark == EchoMark.Door ? a : (byte)0;
            rgba[i + 3] = 255;
        }
    }

    /// <summary>Where a particle is drawn: its middle as a share of the screen from the top left (the fullscreen stretched over the view).</summary>
    public static (double U, double V) ScreenPlace(in ParticleSim.Particle p)
        => (0.5 + p.X / ParticleSet.PixelMetres / ScreenPixels, 0.5 - p.Y / ParticleSet.PixelMetres / ScreenPixels);

    private void Pulse(int eyeX, int eyeY, int eyeZ, double now)
    {
        for (int y = eyeY - Range; y <= eyeY + Range; y++)
            for (int x = eyeX - Range; x <= eyeX + Range; x++)
            {
                var key = (x, y, eyeZ);
                // an echo tg still lists (not yet cleaned up) is moved to this pulse and set whole; else a new one fades in
                if (_echoes.TryGetValue(key, out Echo echo))
                    _echoes[key] = echo with { LastSeen = now, Renewed = echo.Renewed || now > echo.Created };
                else
                    _echoes[key] = new Echo { Created = now, LastSeen = now };
            }
    }

    private void Forget(double now)
    {
        _forgotten.Clear();
        foreach ((var key, Echo echo) in _echoes)
            if (now - echo.LastSeen >= ExpirySeconds + FadeOutSeconds + CleanupSeconds)
                _forgotten.Add(key);
        foreach (var key in _forgotten)
            _echoes.Remove(key);
    }

    private void ReadMarks(ReplicaWorld replica)
    {
        _marks.Clear();
        foreach (ImageEntry image in replica.Images.Values)
        {
            if (!replica.TryGetAppearance(image.Appearance, out AppearanceEntry look) || replica.ResolveResource(look.Icon) is not string icon
                || !icon.EndsWith(MarkIcon, StringComparison.Ordinal))
                continue;
            EchoMark mark = replica.ResolveString(look.IconState) switch
            {
                "danger" => EchoMark.Danger,
                "door" => EchoMark.Door,
                _ => EchoMark.None,
            };
            if (mark == EchoMark.None)
                continue;
            if (image.TurfX != 0)
                _marks[(image.TurfX, image.TurfY, image.TurfZ)] = mark;
            else if (replica.TryGet(image.AttachedTo != 0 ? image.AttachedTo : image.Holder, out ReplicaEntity holder))
                _marks[(holder.State.X, holder.State.Y, holder.State.Z)] = mark;
        }
    }

    private void MoveParticles(ReplicaWorld replica, TableRef backdrop, double now)
    {
        string json = replica.TryGetAppearance(backdrop, out AppearanceEntry look) && !look.Particles.IsNone ? replica.ResolveString(look.Particles) : null;
        if (json != _particleJson)
        {
            _particleJson = json;
            ParticleSet set = ParticleSet.Parse(json);
            _particles = set == null ? null : new ParticleSim(set, json.Length);
            _particlesAt = now;
        }
        if (_particles == null)
            return;
        _particles.Step(double.IsNaN(_particlesAt) ? 0 : now - _particlesAt, (0, 0, 0));
        _particlesAt = now;
    }

    private void Reset()
    {
        Active = false;
        Backdrop = default;
        _echoes.Clear();
        _marks.Clear();
        _nextPulse = double.NegativeInfinity;
        _particleJson = null;
        _particles = null;
        _particlesAt = double.NaN;
    }
}
