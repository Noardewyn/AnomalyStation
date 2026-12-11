using System.IO;
using System.Linq;
using Godot;
using ImGuiNET;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.World;
using Anomaly.Core.Tg;
using NVector2 = System.Numerics.Vector2;
using NVector4 = System.Numerics.Vector4;

namespace Anomaly.Client;

// Package 6b (docs/ai/specs/ui-overhaul.md section 21): the zone painter, dev menu › Tools › Zone maps. It paints the body zones of the xenomorph
// frames (AuthoredZoneMaps) over the frame's own picture. The working map is the client's live map: every change is at once what a mob drawn
// in the world uses (the revision makes its caches again), and Save writes the file the server embeds at its next build.
public partial class GameScene
{
    /// <summary>The authored zone maps (res://, read at start, written by the painter's Save).</summary>
    public const string ZoneMapsPath = "res://assets/zone_maps.json";

    // The parse error of the file at start, null when it loaded (or is absent): while it is set, Save is refused (ZoneFileGuard)
    private static string _zoneLoadError;

    // The xenomorph sheets the painter lists, and the castes they group into (the state names' prefixes; a caste takes its states in every sheet)
    private static readonly string[] ZoneSheets = { "icons/mob/nonhuman-player/alien.dmi", "icons/mob/nonhuman-player/alienqueen.dmi", "icons/mob/nonhuman-player/alienleap.dmi" };

    private static readonly (string Caste, Func<string, bool> Takes)[] ZoneCastes =
    {
        ("Hunter (alienh)", name => name.StartsWith("alienh", StringComparison.Ordinal)),
        ("Drone (aliend), sentinel (aliens)", name => name.StartsWith("aliend", StringComparison.Ordinal) || name.StartsWith("aliens", StringComparison.Ordinal)),
        ("Praetorian (alienp), queen (alienq): 64 px", name => name.StartsWith("alienp", StringComparison.Ordinal) || name.StartsWith("alienq", StringComparison.Ordinal)),
        ("Larva 0-2", name => name.StartsWith("larva", StringComparison.Ordinal)),
    };

    // The brushes: zone, label, number key and the overlay's colour (the left limbs a darker shade; tg's right arm is the mob's own)
    private static readonly (byte Zone, string Label, ImGuiKey Key, uint Rgb)[] ZoneBrushes =
    {
        (1, "Head", ImGuiKey._1, 0xFFE156),
        (2, "Chest", ImGuiKey._2, 0x38D9F5),
        (4, "Right arm (mob's own)", ImGuiKey._3, 0xFFA62B),
        (3, "Left arm", ImGuiKey._4, 0xB86A00),
        (6, "Right leg (mob's own)", ImGuiKey._5, 0x7AA2FF),
        (5, "Left leg", ImGuiKey._6, 0x3E5FC4),
        (7, "Eyes (optional)", ImGuiKey._7, 0xC77DFF),
        (8, "Mouth (optional)", ImGuiKey._8, 0xFF8FAB),
        (9, "Groin (optional)", ImGuiKey._9, 0x8FD694),
        (0, "Erase (not a hit area)", ImGuiKey._0, 0x55555F),
    };

    private IconLibrary _zoneIcons;
    private readonly List<ZoneRow> _zoneRows = new();
    private bool _zoneRowsBuilt;
    private bool _zonePainterOpen;
    private (string Icon, string State, byte Dir)? _zoneSelected;
    private AuthoredZoneMap _zoneWorking; // the selected frame's map: the authored one, or a new one not yet in the set
    private Raster _zoneRaster; // the selected frame's picture (the sprite under the zones)
    private bool[] _zoneOpaque; // its opaque pixels (ZonePainting.OpaqueOf)
    private byte _zoneBrush = 1;
    private bool _zoneFill;
    private bool _zoneOnlyUnchecked = true;
    private bool _zoneStroking;
    private byte[] _zoneStrokeBefore;
    private readonly Dictionary<(string Icon, string State, byte Dir), ZoneHistory> _zoneHistory = new();
    private string _zoneStatus;
    private bool _zoneDirty; // edits since the file was last read or saved: reopening the painter keeps them

    private sealed class ZoneRow
    {
        public string Caste, Icon, State;
        public byte Dir;
        public int Index; // the caste's order

        public (string Icon, string State, byte Dir) Key => (Icon, State, Dir);

        public string Label => State + "   " + DirName(Dir);
    }

    private enum ZoneMark
    {
        Empty,
        Painted,
        Checked,
    }

    // Loads the authored zone maps the client reads (godot/assets/zone_maps.json; none when the file is absent). A malformed file is reported
    // and the client runs without authored maps; the painter then refuses to save over it (ZoneFileGuard).
    private static void LoadZoneMaps()
    {
        string text = Godot.FileAccess.FileExists(ZoneMapsPath) ? Godot.FileAccess.GetFileAsString(ZoneMapsPath) : null;
        try
        {
            Anomaly.Core.Tg.AuthoredZoneMaps.Current = Anomaly.Core.Tg.AuthoredZoneMaps.Parse(text);
            _zoneLoadError = null;
        }
        catch (FormatException error)
        {
            GD.PushError(error.Message);
            Anomaly.Core.Tg.AuthoredZoneMaps.Current = new Anomaly.Core.Tg.AuthoredZoneMaps();
            _zoneLoadError = error.Message;
        }
    }

    // Opening the painter reads zone_maps.json again, so a file fixed by hand since the last open is picked up and a load error is shown as it is now.
    // Unsaved edits are kept instead, unless the file did not load (ZoneFileGuard.ReloadOnOpen).
    private void SetZonePainterOpen(bool open)
    {
        if (open && !_zonePainterOpen && ZoneFileGuard.ReloadOnOpen(_zoneDirty, _zoneLoadError != null))
            ReopenZoneFile();
        _zonePainterOpen = open;
    }

    // The file read again: the working copy and its undo history are dropped (they were the old set's), and the frame picked is picked again from the new set.
    private void ReopenZoneFile()
    {
        ZoneRow picked = _zoneSelected is { } key ? _zoneRows.FirstOrDefault(r => r.Key == key) : null;
        LoadZoneMaps();
        _zoneDirty = false;
        _zoneStroking = false;
        _zoneStrokeBefore = null;
        _zoneHistory.Clear();
        _zoneSelected = null;
        _zoneWorking = null;
        _zoneStatus = null;
        if (picked != null)
            SelectZoneRow(picked);
    }

    // The dev menu's Tools tab: the button that opens the painter window.
    private void DrawZoneMaps()
    {
        ImGui.SeparatorText("Zone maps (xenomorph pictures)");
        ImGui.TextDisabled("Hand-painted body zones of the xenomorph frames: aiming by look, the anatomical focus and the shots read them.");
        if (ImGui.Button("Zone maps"))
            SetZonePainterOpen(!_zonePainterOpen);
        ImGui.SameLine();
        ImGui.TextDisabled(_zonePainterOpen ? "the zone painter is open" : "saved in zone_maps.json");
    }

    // Drawn each frame while open, beside the dev menu (not inside it, so holding V with it open still shows the map on the mob).
    private void DrawZonePainter()
    {
        if (!_zoneRowsBuilt)
            BuildZoneRows();
        ImGui.SetNextWindowPos(new NVector2(60, 60), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(new NVector2(1180, 720), ImGuiCond.FirstUseEver);
        bool open = true;
        if (ImGui.Begin("Zone painter###zonepainter", ref open))
            DrawZonePainterBody();
        ImGui.End();
        if (!open)
            _zonePainterOpen = false;
    }

    private void DrawZonePainterBody()
    {
        var authored = Anomaly.Core.Tg.AuthoredZoneMaps.Current;
        int checkedFrames = _zoneRows.Count(r => MarkOf(r) == ZoneMark.Checked);
        ImGui.Text($"{checkedFrames} of {_zoneRows.Count} frames checked so far");
        ImGui.SameLine();
        ImGui.TextDisabled("Zone painter (dev menu, Tools)");
        if (ZoneFileGuard.SaveRefusal(_zoneLoadError) is string refusal)
            ImGui.TextWrapped(refusal);
        if (_zoneRows.Count == 0)
        {
            ImGui.TextDisabled("Loading the xenomorph sheets (or the sheets are missing from this build).");
            return;
        }
        ZoneKeys();
        ImGui.BeginChild("##zonelist", new NVector2(250, 0));
        DrawZoneList();
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginChild("##zonecanvas", new NVector2(600, 0));
        DrawZoneCanvas();
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginChild("##zoneside", new NVector2(0, 0));
        DrawZoneSide(authored);
        ImGui.EndChild();
    }

    // The keys while the window has focus: the brushes by number, F for fill, Ctrl+Z for undo.
    private void ZoneKeys()
    {
        if (!ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows))
            return;
        foreach (var brush in ZoneBrushes)
            if (ImGui.IsKeyPressed(brush.Key, false))
                _zoneBrush = brush.Zone;
        if (ImGui.IsKeyPressed(ImGuiKey.F, false))
            _zoneFill = true;
        if (ImGui.GetIO().KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.Z, false))
            ZoneUndo();
    }

    private void DrawZoneList()
    {
        ImGui.Checkbox("Only frames not checked", ref _zoneOnlyUnchecked);
        DrawZoneLegend(); // at the top: the list is longer than the window, and its end is out of view
        ImGui.Separator();
        string caste = null;
        foreach (ZoneRow row in _zoneRows)
        {
            ZoneMark mark = MarkOf(row);
            if (_zoneOnlyUnchecked && mark == ZoneMark.Checked)
                continue;
            if (row.Caste != caste)
            {
                ImGui.SeparatorText(row.Caste);
                caste = row.Caste;
            }
            bool selected = _zoneSelected == row.Key;
            if (ImGui.Selectable(row.Label + "##" + row.Icon + row.State + row.Dir, selected))
                SelectZoneRow(row);
            NVector2 min = ImGui.GetItemRectMin(), max = ImGui.GetItemRectMax();
            DrawZoneMark(ImGui.GetWindowDrawList(), new NVector2(max.X - 12, (min.Y + max.Y) / 2), mark, 5f);
        }
    }

    private void DrawZoneCanvas()
    {
        if (_zoneSelected is not (string icon, string state, byte dir) || _zoneWorking == null)
        {
            ImGui.TextDisabled("Pick a frame on the left.");
            return;
        }
        ImGui.Text($"{state}  ({Path.GetFileName(icon)})");
        ImGui.SameLine();
        foreach (byte d in new byte[] { 2, 1, 4, 8 })
        {
            ZoneRow sibling = _zoneRows.FirstOrDefault(r => r.Icon == icon && r.State == state && r.Dir == d);
            if (sibling == null)
                continue;
            ImGui.PushStyleColor(ImGuiCol.Button, d == dir ? new NVector4(0.17f, 0.23f, 0.33f, 1f) : new NVector4(0.16f, 0.16f, 0.2f, 1f));
            if (ImGui.Button(DirLetter(d) + "##dir" + d))
                SelectZoneRow(sibling);
            ImGui.PopStyleColor();
            ImGui.SameLine();
        }
        ImGui.NewLine();

        int width = _zoneWorking.Width, height = _zoneWorking.Height;
        float cell = width >= 64 ? 6f : 12f; // a queen's frame at 6 pixels a cell, the rest at 12
        ImGui.InvisibleButton("##zonepixels", new NVector2(width * cell, height * cell));
        NVector2 origin = ImGui.GetItemRectMin();
        bool hovered = ImGui.IsItemHovered();
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        for (int row = 0; row < height; row++)
            for (int col = 0; col < width; col++)
                DrawZoneCell(draw, origin, cell, col, row);

        // painting: a press starts a stroke (one undo step); a drag paints the cells it crosses; Fill floods on the press
        (int col, int row)? at = null;
        NVector2 mouse = ImGui.GetMousePos();
        int c = (int)Math.Floor((mouse.X - origin.X) / cell), r = (int)Math.Floor((mouse.Y - origin.Y) / cell);
        if (c >= 0 && c < width && r >= 0 && r < height)
            at = (c, r);
        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left) && at is (int ac, int ar))
        {
            BeginZoneStroke();
            if (_zoneFill)
            {
                if (ZonePainting.Fill(_zoneWorking, _zoneOpaque, ac, ar, _zoneBrush) > 0)
                    CommitZone(icon, state, dir);
                EndZoneStroke(icon, state, dir);
            }
            else if (ZonePainting.Paint(_zoneWorking, _zoneOpaque, ac, ar, _zoneBrush))
                CommitZone(icon, state, dir);
        }
        else if (_zoneStroking && !_zoneFill && at is (int dc, int dr) && ImGui.IsMouseDown(ImGuiMouseButton.Left) && ZonePainting.Paint(_zoneWorking, _zoneOpaque, dc, dr, _zoneBrush))
            CommitZone(icon, state, dir);
        if (_zoneStroking && ImGui.IsMouseReleased(ImGuiMouseButton.Left))
            EndZoneStroke(icon, state, dir);

        var (painted, opaque) = ZonePainting.Counts(_zoneWorking, _zoneOpaque);
        ImGui.TextDisabled($"{painted} of {opaque} picture pixels painted · {opaque - painted} not a hit area");
        ImGui.TextWrapped("Hatched pixels are part of the picture but not a hit area (a tail, a spike): a look or a shot through them goes on to what is behind. Clear pixels cannot be painted.");
    }

    // One cell: a clear pixel is the dark checker; an opaque one the picture's colour, blended with its zone's at 62 %, or hatched when no zone is painted.
    private void DrawZoneCell(ImDrawListPtr draw, NVector2 origin, float cell, int col, int row)
    {
        NVector2 p0 = origin + new NVector2(col * cell, row * cell), p1 = p0 + new NVector2(cell, cell);
        int i = row * _zoneWorking.Width + col;
        if (!_zoneOpaque[i])
        {
            draw.AddRectFilled(p0, p1, ((col + row) % 2 == 0) ? 0xFF2C2C33 : 0xFF26262C);
            return;
        }
        int pixel = i * 4;
        float pr = _zoneRaster.Pixels[pixel] / 255f, pg = _zoneRaster.Pixels[pixel + 1] / 255f, pb = _zoneRaster.Pixels[pixel + 2] / 255f;
        byte zone = _zoneWorking.TopDown(col, row);
        if (zone != 0)
        {
            uint rgb = ZoneBrushes.First(b => b.Zone == zone).Rgb;
            const float share = 0.62f;
            var blended = new NVector4(
                pr + ((rgb >> 16 & 0xFF) / 255f - pr) * share,
                pg + ((rgb >> 8 & 0xFF) / 255f - pg) * share,
                pb + ((rgb & 0xFF) / 255f - pb) * share, 1f);
            draw.AddRectFilled(p0, p1, ImGui.GetColorU32(blended));
            return;
        }
        draw.AddRectFilled(p0, p1, ImGui.GetColorU32(new NVector4(pr, pg, pb, 1f)));
        draw.PushClipRect(p0, p1, true);
        uint hatch = 0xFF6A6A76;
        for (float k = -cell; k <= cell; k += cell / 2f)
            draw.AddLine(new NVector2(p0.X + k, p1.Y), new NVector2(p0.X + k + cell, p0.Y), hatch, 1.5f);
        draw.PopClipRect();
    }

    private void DrawZoneSide(Anomaly.Core.Tg.AuthoredZoneMaps authored)
    {
        ImGui.SeparatorText("Brush (keys 1-9, 0 erase)");
        foreach (var brush in ZoneBrushes)
        {
            uint rgb = brush.Rgb;
            ImGui.ColorButton("##zoneswatch" + brush.Zone, new NVector4((rgb >> 16 & 0xFF) / 255f, (rgb >> 8 & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f),
                ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoPicker | ImGuiColorEditFlags.NoDragDrop, new NVector2(14, 14));
            ImGui.SameLine();
            if (ImGui.Selectable(brush.Label + "   " + (brush.Zone == 0 ? "0" : brush.Key.ToString().TrimStart((char)95)), _zoneBrush == brush.Zone))
                _zoneBrush = brush.Zone;
        }
        ImGui.SeparatorText("Tool");
        if (ImGui.RadioButton("Paint (drag)", !_zoneFill))
            _zoneFill = false;
        if (ImGui.RadioButton("Fill (F): the connected pixels of the same zone", _zoneFill))
            _zoneFill = true;
        ImGui.Separator();
        if (_zoneWorking == null || _zoneSelected == null)
        {
            ImGui.TextDisabled("Pick a frame on the left: its tools appear once one is picked.");
            if (_zoneStatus != null) // why the frame picked cannot be painted (a refusal) is said here too
                ImGui.TextWrapped(_zoneStatus);
            return;
        }

        bool west = _zoneSelected is { Dir: 8 };
        if (west)
        {
            if (ImGui.Button("Copy from east, mirrored (west only)"))
                ZoneMirror(authored);
            ImGui.TextDisabled("Left and right swap: the west view is the east view seen from the other side.");
        }
        if (ImGui.Button("Clear this frame"))
            ZoneClear();
        ImGui.SameLine();
        if (ImGui.Button("Undo (Ctrl+Z)"))
            ZoneUndo();

        ImGui.Separator();
        bool checkedFrame = _zoneWorking.Checked;
        if (ImGui.Checkbox("I checked this frame", ref checkedFrame))
        {
            _zoneWorking.Checked = checkedFrame;
            CommitZone(_zoneSelected.Value.Icon, _zoneSelected.Value.State, _zoneSelected.Value.Dir);
        }
        if (ZoneFileGuard.SaveRefusal(_zoneLoadError) == null && ImGui.Button("Save (godot/assets/zone_maps.json)"))
            ZoneSave(authored);
        if (_zoneStatus != null)
            ImGui.TextWrapped(_zoneStatus);
    }

    private void ZoneSave(Anomaly.Core.Tg.AuthoredZoneMaps authored)
    {
        // the file as it is now: one that exists but cannot be opened is refused (not taken as empty); one broken by hand since it was read becomes
        // the load error, so Save stays off and nothing is written
        bool exists = Godot.FileAccess.FileExists(ZoneMapsPath);
        string onDisk = null, readError = null;
        if (exists)
        {
            using Godot.FileAccess file = Godot.FileAccess.Open(ZoneMapsPath, Godot.FileAccess.ModeFlags.Read);
            if (file == null)
                readError = Godot.FileAccess.GetOpenError().ToString();
            else
                onDisk = file.GetAsText();
        }
        if (ZoneFileGuard.UnreadableRefusal(exists, readError) is string unreadable)
        {
            _zoneStatus = unreadable;
            return;
        }
        _zoneLoadError ??= ZoneFileGuard.DiskRefusal(onDisk);
        if (ZoneFileGuard.SaveRefusal(_zoneLoadError) is string refusal)
        {
            _zoneStatus = refusal;
            return;
        }
        try
        {
            File.WriteAllText(ProjectSettings.GlobalizePath(ZoneMapsPath), authored.ToJson());
            _zoneDirty = false;
            _zoneStatus = $"Saved {authored.Maps.Count} frame(s) to {ZoneMapsPath}. The server reads it at its next build.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) // a read-only file: the window must not unwind mid-frame
        {
            _zoneStatus = "Not saved: " + error.Message;
        }
    }

    private void ZoneMirror(Anomaly.Core.Tg.AuthoredZoneMaps authored)
    {
        var (icon, state, _) = _zoneSelected.Value;
        Anomaly.Core.Tg.AuthoredZoneMap east = authored.Find(icon, state, 4);
        if (east == null || !east.IsPainted)
        {
            _zoneStatus = "Paint the east frame first: the west view is copied from it.";
            return;
        }
        if (east.Width != _zoneWorking.Width || east.Height != _zoneWorking.Height)
        {
            _zoneStatus = "The east frame is another size.";
            return;
        }
        byte[] before = _zoneWorking.TopDownCells();
        ZonePainting.MirrorFromEast(_zoneWorking, _zoneOpaque, east);
        RecordZone(before, icon, state, _zoneSelected.Value.Dir);
        CommitZone(icon, state, _zoneSelected.Value.Dir);
    }

    private void ZoneClear()
    {
        var (icon, state, dir) = _zoneSelected.Value;
        byte[] before = _zoneWorking.TopDownCells();
        ZonePainting.Clear(_zoneWorking);
        RecordZone(before, icon, state, dir);
        CommitZone(icon, state, dir);
    }

    private void ZoneUndo()
    {
        if (_zoneSelected is not (string icon, string state, byte dir) || _zoneWorking == null || !_zoneHistory.TryGetValue((icon, state, dir), out ZoneHistory history))
            return;
        byte[] before = history.Undo();
        if (before == null)
            return;
        for (int row = 0; row < _zoneWorking.Height; row++)
            for (int col = 0; col < _zoneWorking.Width; col++)
                _zoneWorking.SetTopDown(col, row, before[row * _zoneWorking.Width + col]);
        CommitZone(icon, state, dir);
    }

    private void BeginZoneStroke()
    {
        _zoneStroking = true;
        _zoneStrokeBefore = _zoneWorking.TopDownCells();
    }

    private void EndZoneStroke(string icon, string state, byte dir)
    {
        _zoneStroking = false;
        if (_zoneStrokeBefore == null)
            return;
        RecordZone(_zoneStrokeBefore, icon, state, dir);
        _zoneStrokeBefore = null;
    }

    // An undo step of the frame when its zones changed from before.
    private void RecordZone(byte[] before, string icon, string state, byte dir)
    {
        if (before.SequenceEqual(_zoneWorking.TopDownCells()))
            return;
        if (!_zoneHistory.TryGetValue((icon, state, dir), out ZoneHistory history))
            _zoneHistory[(icon, state, dir)] = history = new ZoneHistory();
        history.Record(before);
    }

    // Makes the working map the set's (live: the revision changes, every mob's zone caches are made again). A frame with nothing painted and not
    // checked is taken out of the set again, so the file lists only what is painted or checked.
    private void CommitZone(string icon, string state, byte dir)
    {
        var authored = Anomaly.Core.Tg.AuthoredZoneMaps.Current;
        try
        {
            if (_zoneWorking.IsPainted || _zoneWorking.Checked)
                authored.Set(_zoneWorking);
            else
                authored.Remove(icon, state, dir);
            _zoneDirty = true;
        }
        catch (ArgumentException error) // a map the set refuses (its state's count differs): shown, never thrown out of the frame
        {
            _zoneStatus = error.Message;
        }
    }

    private void SelectZoneRow(ZoneRow row)
    {
        _zoneSelected = row.Key;
        _zoneStatus = null;
        _zoneRaster = ZoneRasterOf(row);
        if (_zoneRaster == null)
        {
            _zoneSelected = null;
            _zoneWorking = null;
            _zoneStatus = "This frame is not in the sheet.";
            return;
        }
        _zoneOpaque = ZonePainting.OpaqueOf(_zoneRaster);
        int dirs = ZoneDirsOf(row);
        Anomaly.Core.Tg.AuthoredZoneMap stored = Anomaly.Core.Tg.AuthoredZoneMaps.Current.Find(row.Icon, row.State, row.Dir);
        if (ZoneFileGuard.SelectRefusal(Anomaly.Core.Tg.AuthoredZoneMaps.Current, row.Icon, row.State, dirs) is string refusal)
        {
            // a frame the sheet and the file disagree on is not edited here: the file is fixed by hand
            _zoneSelected = null;
            _zoneWorking = null;
            _zoneStatus = refusal;
            return;
        }
        if (stored != null && (stored.Width != _zoneRaster.Width || stored.Height != _zoneRaster.Height))
            stored = null; // another size than the sheet's: the first edit replaces it
        _zoneWorking = stored ?? new Anomaly.Core.Tg.AuthoredZoneMap(row.Icon, row.State, row.Dir, _zoneRaster.Width, _zoneRaster.Height, BottomTrim(_zoneRaster), false, new byte[_zoneRaster.Width * _zoneRaster.Height], dirs);
    }

    private ZoneMark MarkOf(ZoneRow row)
    {
        Anomaly.Core.Tg.AuthoredZoneMap map = Anomaly.Core.Tg.AuthoredZoneMaps.Current.Find(row.Icon, row.State, row.Dir);
        if (map == null)
            return ZoneMark.Empty;
        if (map.Checked)
            return ZoneMark.Checked;
        return map.IsPainted ? ZoneMark.Painted : ZoneMark.Empty;
    }

    // The list's legend: each mark drawn by DrawZoneMark (the UI font has none of those glyphs), then its meaning.
    private static void DrawZoneLegend()
    {
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        float line = ImGui.GetTextLineHeight(), radius = 5f;
        (ZoneMark Mark, string Meaning)[] legend = { (ZoneMark.Empty, "empty"), (ZoneMark.Painted, "painted, not checked"), (ZoneMark.Checked, "checked") };
        for (int i = 0; i < legend.Length; i++)
        {
            NVector2 start = ImGui.GetCursorScreenPos();
            DrawZoneMark(draw, new NVector2(start.X + radius, start.Y + line / 2), legend[i].Mark, radius);
            ImGui.Dummy(new NVector2(2 * radius + 4, line));
            ImGui.SameLine(0, 0);
            ImGui.TextDisabled(legend[i].Meaning); // one entry a line: the list is 250 px wide
        }
    }

    // The direction count of a row's state in the sheet (1 or 4; 0 when the sheet lacks the state): the count the client's zone map reads for it.
    private int ZoneDirsOf(ZoneRow row)
        => _zoneIcons != null && _zoneIcons.TryGetIconNow(row.Icon, out IIcon icon, out _) && icon.TryGetShown(row.State, out IIconState state)
            ? state.Dirs
            : 0;

    // ○ empty, ◐ painted and not checked, ● checked: drawn, the UI font has none of those glyphs.
    private static void DrawZoneMark(ImDrawListPtr draw, NVector2 centre, ZoneMark mark, float radius)
    {
        uint ring = 0xFF8A8A96, painted = 0xFFFFE156, done = 0xFF8FD694;
        switch (mark)
        {
            case ZoneMark.Empty:
                draw.AddCircle(centre, radius, ring, 12, 1.5f);
                break;
            case ZoneMark.Painted:
                draw.AddCircle(centre, radius, painted, 12, 1.5f);
                draw.PathClear();
                draw.PathLineTo(centre);
                draw.PathArcTo(centre, radius, MathF.PI / 2, MathF.PI * 1.5f, 12);
                draw.PathFillConvex(painted);
                break;
            default:
                draw.AddCircleFilled(centre, radius, done, 12);
                break;
        }
    }

    // The sheet's picture of a row's frame (its first frame, the direction's side), null when the sheet lacks the state.
    private Raster ZoneRasterOf(ZoneRow row)
    {
        if (_zoneIcons == null || !_zoneIcons.TryGetIconNow(row.Icon, out IIcon icon, out _) || !icon.TryGetShown(row.State, out IIconState state))
            return null;
        return state.Get(ByondDir.Index(row.Dir, state.Dirs), 0);
    }

    // The painter's rows: every xenomorph state of the sheets, each of its four directions (a one-direction state is south only), grouped by caste.
    private void BuildZoneRows()
    {
        if (_zoneIcons == null)
            return;
        _zoneRows.Clear(); // a sheet still loading is listed on a later frame
        var seen = new HashSet<(string, string)>();
        bool pending = false;
        foreach (string file in ZoneSheets)
        {
            if (!_zoneIcons.TryGetIconNow(file, out IIcon icon, out bool loading))
            {
                pending |= loading;
                continue;
            }
            if (icon is not IconSheet sheet)
                continue;
            foreach (IconState state in sheet.States)
            {
                int caste = Array.FindIndex(ZoneCastes, c => c.Takes(state.Name));
                if (caste < 0 || !seen.Add((file, state.Name)))
                    continue;
                foreach (byte dir in state.Dirs >= 4 ? new byte[] { 2, 1, 4, 8 } : new byte[] { 2 })
                    _zoneRows.Add(new ZoneRow { Caste = ZoneCastes[caste].Caste, Icon = file, State = state.Name, Dir = dir, Index = caste });
            }
        }
        _zoneRowsBuilt = !pending;
        _zoneRows.Sort((a, b) => a.Index.CompareTo(b.Index)); // stable: the sheets' order within a caste
    }

    // The bottom clear rows of a picture (the client's billboard stands its lowest opaque row on the floor; AuthoredZoneMap.Trim).
    private static int BottomTrim(Raster image)
    {
        AtlasBuilder.TrimBounds(image, out _, out int y, out _, out int height);
        return height == 0 ? 0 : image.Height - (y + height);
    }

    private static string DirName(byte dir) => dir switch
    {
        2 => "S (facing you)",
        1 => "N (back)",
        4 => "E",
        8 => "W",
        _ => "?",
    };

    private static string DirLetter(byte dir) => dir switch
    {
        2 => "S",
        1 => "N",
        4 => "E",
        8 => "W",
        _ => "?",
    };
}
