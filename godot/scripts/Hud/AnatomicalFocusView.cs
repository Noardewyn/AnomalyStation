using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Hud.Maptext;
using Anomaly.Protocol;

namespace Anomaly.Client.Hud;

/// <summary>
/// ui-overhaul.md section 20 (package 6a): the anatomical focus's words over the view. The banner at the top centre while the key is held; beside the
/// aimed mob's picture one tag per body zone, joined to the zone's centre by a line ending in a dot (the side and the spacing are
/// <see cref="AnatomicalFocus.SideOf"/> and <see cref="AnatomicalFocus.Stack"/>); the zone under the crosshair has a cyan tag. A whole-body target
/// (a basic mob, a silicon) gets a dashed outline round its picture and one tag. The paint of the zones is on the picture itself
/// (<see cref="Billboard.ShowZones"/>); this draws only the words and the outline.
/// </summary>
public sealed partial class AnatomicalFocusView : Control
{
    private const float TagHeight = 22f, TagLineHeight = 34f, TagPad = 8f, FontSize = 12f, SubFontSize = 11f, Gap = 24f, DotRadius = 3f;
    private const float BannerTop = 52f, BannerLine = 16f, DashLength = 6f, DashGap = 4f; // below the build title line at the top of the screen

    // The tags' titles and the banner's title: 12 px semibold (section 20), the maptext sans's family list at weight 600.
    private static readonly Font Semibold = new SystemFont { FontNames = MaptextFonts.SansNames, FontWeight = 600, Antialiasing = TextServer.FontAntialiasing.Gray };

    // rgba(14,18,22,0.85) pill, a 1 px rim, the words in near white (section 20)
    private static readonly Color Pill = new(14f / 255f, 18f / 255f, 22f / 255f, 0.85f);
    private static readonly Color Rim = new(1f, 1f, 1f, 0.35f);
    private static readonly Color Words = new(0.95f, 0.97f, 1f);
    private static readonly Color Cyan = new(0x38 / 255f, 0xD9 / 255f, 0xF5 / 255f);
    private static readonly Color Dashed = new(1f, 1f, 1f, 0.8f);

    // One tag: its box, the dot on the zone's centre, the line's end on the box (Edge) and the colour of the line and dot.
    private sealed record TagBox(string Text, string Sub, Rect2 Box, Vector2 Dot, Vector2 Edge, Color Line, bool Hovered);

    private readonly List<TagBox> _tags = new();
    private readonly List<Vector2> _outline = new(); // the picture's corners, lower left first; empty when there is no whole-body outline
    private bool _banner;
    private string _key = "";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The banner for this frame: shown while the key is held, naming the bound key.</summary>
    public void SetBanner(bool shown, string key)
    {
        if (shown == _banner && key == _key)
            return;
        _banner = shown;
        _key = key ?? "";
        QueueRedraw();
    }

    /// <summary>
    /// Lays out the focus on the picture of <paramref name="board"/> for this frame. <paramref name="zones"/> is each zone's centre in the picture's
    /// pixels (<see cref="AnatomicalFocus.Anchors"/>), <paramref name="width"/> and <paramref name="height"/> the picture's size in pixels,
    /// <paramref name="hovered"/> the zone under the crosshair (None for none), <paramref name="missing"/> the zones whose area is lost (their tags read
    /// "MISSING"). Nothing is laid out while the picture is partly behind the eye.
    /// </summary>
    public void ShowZones(Camera3D camera, Billboard board, IReadOnlyDictionary<AimZone, (double X, double Y)> zones, int width, int height, AimZone hovered, IReadOnlySet<AimZone> missing = null)
    {
        _tags.Clear();
        _outline.Clear();
        if (!Picture(camera, board, out Vector3 right, out Vector2[] corners))
        {
            QueueRedraw();
            return;
        }
        float minX = corners.Min(p => p.X), maxX = corners.Max(p => p.X);
        var placed = new List<(AimZone Zone, Vector2 Dot, TagSide Side, double Height)>();
        foreach ((AimZone zone, (double X, double Y) at) in zones)
        {
            if (!ScreenOf(camera, board, right, PictureMetres(board.Rect, at.X, at.Y), out Vector2 dot))
                continue;
            placed.Add((zone, dot, AnatomicalFocus.SideOf(zone, at.X, width / 2.0), height - at.Y));
        }
        foreach (TagSide side in new[] { TagSide.Left, TagSide.Right })
        {
            var column = placed.Where(p => p.Side == side).ToList();
            var wanted = column.Select(p => (Height: p.Height, Wanted: (double)(p.Dot.Y - TagHeight / 2f))).ToList();
            double[] tops = AnatomicalFocus.Stack(wanted);
            for (int i = 0; i < column.Count; i++)
            {
                (AimZone zone, Vector2 dot, _, _) = column[i];
                float centreY = (float)tops[i] + TagHeight / 2f;
                _tags.Add(TagAt(AnatomicalFocus.TagOf(zone, missing != null && missing.Contains(zone)), null, dot, LineColour(zone), zone == hovered, side, minX, maxX, centreY, TagHeight));
            }
        }
        QueueRedraw();
    }

    /// <summary>
    /// The whole-body target (section 20): a dashed outline round the picture of <paramref name="board"/> and one tag, "WHOLE BODY" with
    /// "no aimed parts", on its right at the picture's middle, its line to the middle.
    /// </summary>
    public void ShowWholeBody(Camera3D camera, Billboard board)
    {
        _tags.Clear();
        _outline.Clear();
        if (!Picture(camera, board, out Vector3 right, out Vector2[] corners))
        {
            QueueRedraw();
            return;
        }
        _outline.AddRange(corners);
        var middle = new Vector2((corners.Min(p => p.X) + corners.Max(p => p.X)) / 2f, (corners.Min(p => p.Y) + corners.Max(p => p.Y)) / 2f);
        _tags.Add(TagAt("WHOLE BODY", "no aimed parts", middle, Words, false, TagSide.Right, corners.Min(p => p.X), corners.Max(p => p.X), middle.Y, TagLineHeight));
        QueueRedraw();
    }

    /// <summary>Forgets the focus (the key let go, or no mob aimed); the banner is kept as set.</summary>
    public void ClearFocus()
    {
        if (_tags.Count == 0 && _outline.Count == 0)
            return;
        _tags.Clear();
        _outline.Clear();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_banner)
            DrawBanner();
        if (_outline.Count == 4)
            for (int i = 0; i < 4; i++)
                DrawDashed(_outline[i], _outline[(i + 1) % 4]);
        foreach (TagBox tag in _tags)
            DrawTag(tag);
    }

    private void DrawBanner()
    {
        Font font = ThemeDB.FallbackFont;
        string first = "ANATOMICAL FOCUS", second = "hold " + _key;
        float width = Math.Max(Semibold.GetStringSize(first, HorizontalAlignment.Left, -1, (int)FontSize).X, font.GetStringSize(second, HorizontalAlignment.Left, -1, (int)SubFontSize).X) + 2 * TagPad;
        var box = new Rect2(GetViewportRect().Size.X / 2f - width / 2f, BannerTop, width, 2 * BannerLine + 6f);
        DrawRect(box, Pill);
        DrawRect(box, Rim, false, 1f);
        DrawString(Semibold, new Vector2(box.Position.X + TagPad, box.Position.Y + BannerLine), first, HorizontalAlignment.Left, -1, (int)FontSize, Words);
        DrawString(font, new Vector2(box.Position.X + TagPad, box.Position.Y + 2 * BannerLine), second, HorizontalAlignment.Left, -1, (int)SubFontSize, Words);
    }

    private void DrawTag(TagBox tag)
    {
        Font font = ThemeDB.FallbackFont;
        DrawLine(tag.Edge, tag.Dot, tag.Line, 1f, true);
        DrawCircle(tag.Dot, DotRadius, tag.Line);
        Color edge = tag.Hovered ? Cyan : Rim, words = tag.Hovered ? Cyan : Words;
        DrawRect(tag.Box, Pill);
        DrawRect(tag.Box, edge, false, 1f);
        if (tag.Sub == null)
            DrawString(Semibold, new Vector2(tag.Box.Position.X + TagPad, tag.Box.Position.Y + tag.Box.Size.Y / 2f + FontSize * 0.35f), tag.Text, HorizontalAlignment.Left, -1, (int)FontSize, words);
        else
        {
            DrawString(Semibold, new Vector2(tag.Box.Position.X + TagPad, tag.Box.Position.Y + BannerLine), tag.Text, HorizontalAlignment.Left, -1, (int)FontSize, words);
            DrawString(font, new Vector2(tag.Box.Position.X + TagPad, tag.Box.Position.Y + BannerLine + 14f), tag.Sub, HorizontalAlignment.Left, -1, (int)SubFontSize, Words);
        }
    }

    private void DrawDashed(Vector2 from, Vector2 to)
    {
        Vector2 span = to - from;
        float length = span.Length();
        if (length <= 0)
            return;
        Vector2 unit = span / length;
        for (float at = 0; at < length; at += DashLength + DashGap)
            DrawLine(from + unit * at, from + unit * Math.Min(at + DashLength, length), Dashed, 1f, true);
    }

    // A tag on the left of the picture ends Gap short of its left edge, on the right starts Gap past its right edge; centred on centreY.
    private static TagBox TagAt(string text, string sub, Vector2 dot, Color line, bool hovered, TagSide side, float minX, float maxX, float centreY, float height)
    {
        Font font = ThemeDB.FallbackFont;
        float width = Semibold.GetStringSize(text, HorizontalAlignment.Left, -1, (int)FontSize).X + 2 * TagPad;
        if (sub != null)
            width = Math.Max(width, font.GetStringSize(sub, HorizontalAlignment.Left, -1, (int)SubFontSize).X + 2 * TagPad);
        bool left = side == TagSide.Left;
        var box = new Rect2(left ? minX - Gap - width : maxX + Gap, centreY - height / 2f, width, height);
        Vector2 edge = new(left ? box.End.X : box.Position.X, centreY);
        return new TagBox(text, sub, box, dot, edge, line, hovered);
    }

    private static Color LineColour(AimZone zone)
    {
        if (!AnatomicalFocus.TryColourOf(zone, out FocusColour c))
            return Words;
        return new Color(c.R / 255f, c.G / 255f, c.B / 255f);
    }

    // The picture's ground right on the screen, as the billboard's shader draws it: turned about the vertical axis to the camera (face_back flips it).
    // The four corners of the picture's rectangle on the screen, lower left first; false when any is behind the eye.
    private static bool Picture(Camera3D camera, Billboard board, out Vector3 right, out Vector2[] corners)
    {
        right = Vector3.Right;
        corners = Array.Empty<Vector2>();
        if (camera == null || board == null || board.Rect.PixelSize <= 0)
            return false;
        Vector3 x = camera.GlobalTransform.Basis.X;
        right = new Vector3(x.X, 0, x.Z);
        right = right.Length() < 1e-6f ? Vector3.Right : right.Normalized();
        if (board.FacesBack)
            right = -right;
        SpriteRect r = board.Rect;
        var result = new Vector2[4];
        (double U, double V)[] metres = { (r.Left, r.Bottom), (r.Right, r.Bottom), (r.Right, r.Top), (r.Left, r.Top) };
        for (int i = 0; i < 4; i++)
            if (!ScreenOf(camera, board, right, metres[i], out result[i]))
                return false;
        corners = result;
        return true;
    }

    // The point at picture pixel (col, row) of the rectangle, in metres around the feet: u along the picture's right, v up.
    private static (double U, double V) PictureMetres(SpriteRect rect, double col, double row) => (rect.Left + col * rect.PixelSize, rect.Top - row * rect.PixelSize);

    private static bool ScreenOf(Camera3D camera, Billboard board, Vector3 right, (double U, double V) at, out Vector2 screen)
    {
        Vector3 world = board.GlobalPosition + right * (float)at.U + Vector3.Up * (float)at.V;
        screen = default;
        if (camera.IsPositionBehind(world))
            return false;
        screen = camera.UnprojectPosition(world);
        return true;
    }
}
