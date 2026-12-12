using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;

namespace Anomaly.Server;

// Version 67 (D315): the minimap of the level a session's mob stands on, after the Delta, once per level and join. A level's minimap is
// made once a round (MinimapSeam runs tg's load_z outside the step and changes nothing of the world) and kept encoded for every session;
// the map's later changes are not in it, as tg's get_minimap_for_z keeps the first picture it made of a level.

public sealed partial class ServerHost
{
    private World _minimapWorld;
    private readonly Dictionary<int, byte[]> _minimaps = new(); // null for a level with nothing tg draws, or one that failed

    private void SendMinimap(Session s) => SendMinimapOf(s, TurfOf(s.Client?.mob) is turf t ? (int)t.z : 0);

    // A level's minimap, once a join: the own mob's level, or the level tg's display shows (version 113)
    private void SendMinimapOf(Session s, int z)
    {
        if (z is < 1 or > Limits.MaxMapLevels || !s.MinimapLevels.Add(z))
            return;
        if (_minimapWorld != World)
        {
            _minimaps.Clear();
            _minimapWorld = World;
        }
        if (!_minimaps.TryGetValue(z, out byte[] bytes))
            _minimaps[z] = bytes = MakeMinimap(z);
        if (bytes != null)
            Send(s, Channel.State, bytes);
    }

    // tg's get_turf, read raw outside the world
    private static turf TurfOf(object thing)
    {
        while (thing is atom_movable movable)
            thing = movable.loc;
        return thing as turf;
    }

    // D315's dev trackers (minimapmobs on): every living mob of the session's level but its own (tg's GLOB.alive_mob_list, read raw), twice a
    // second; a mob a player has (a ckey, connected or not) apart from the rest, with its name for the hover.
    private const int MinimapMobsEveryTicks = 10;

    private void SendMinimapMobs(Session s, long tick)
    {
        if (!s.MinimapMobs || tick % MinimapMobsEveryTicks != 0)
            return;
        mob own = s.Client?.mob;
        int z = TurfOf(own) is turf t ? (int)t.z : 0;
        if (z is < 1 or > Limits.MaxMapLevels)
            return;
        var message = new MinimapMobsMessage { Z = z };
        foreach (mob_living m in Dm.each<mob_living>(TgState.Of(World).GLOB?.alive_mob_list))
        {
            if (message.Mobs.Count >= Limits.MaxMinimapMobs)
                break;
            if (ReferenceEquals(m, own) || TurfOf(m) is not turf at || (int)at.z != z)
                continue;
            string name = m.name ?? "";
            message.Mobs.Add(new MinimapMob((int)at.x, (int)at.y, !string.IsNullOrEmpty(m.ckey), name.Length > 32 ? name[..32] : name)); // 32 chars fit the name cap's bytes
        }
        Send(s, Channel.State, Codec.Encode(message));
    }

    // Version 112 (D430 question 2): tg's minimap blips (code/modules/minimap/_minimap.dm) of the tags the session's mob is shown (its
    // minimap actions' displays), on its own level, drawn on the client's minimap. Read twice a second as the trackers; sent when they changed,
    // and once empty when the mob is shown none any more.
    private const int MinimapBlipsEveryTicks = 10;

    private void SendMinimapBlips(Session s, long tick)
    {
        if (tick % MinimapBlipsEveryTicks != 0)
            return;
        mob own = s.Client?.mob;
        int z = TurfOf(own) is turf t ? (int)t.z : 0;
        List<string> tags = MinimapSeam.BlipTagsOf(World, own);
        if (z is < 1 or > Limits.MaxMapLevels)
            return;
        var message = new MinimapBlipsMessage { Z = z };
        if (tags.Count > 0)
            foreach (MinimapBlipView blip in MinimapSeam.BlipsOn(World, tags, z, Limits.MaxMinimapBlips))
                message.Blips.Add(new MinimapBlip(blip.X, blip.Y, blip.Icon, blip.State, blip.Large, blip.Name.Length > 32 ? blip.Name[..32] : blip.Name)); // 32 chars fit the name cap's bytes
        else if (s.MinimapBlipsSent == null)
            return; // never shown any: nothing to clear
        byte[] bytes = Codec.Encode(message);
        if (s.MinimapBlipsSent is byte[] previous && previous.AsSpan().SequenceEqual(bytes))
            return;
        s.MinimapBlipsSent = bytes;
        Send(s, Channel.State, bytes);
    }

    // Version 113 (D430 question 2): tg's minimap display the session's mob has open (code/modules/minimap/hud), drawn by the client as a
    // window: read every tick outside the step (MinimapSeam.Display) and sent when it changed, after the minimap of the level it shows; once
    // closed when it goes.
    private void SendMinimapDisplay(Session s)
    {
        MinimapDisplayView view = MinimapSeam.Display(World, s.Client?.mob, Limits.MaxMinimapBlips);
        if (view != null && (view.Z > Limits.MaxMapLevels || view.Width > Limits.MaxMinimapDisplaySide || view.Height > Limits.MaxMinimapDisplaySide))
            view = null; // a picture the wire cannot carry (none of tg's maps)
        var message = new MinimapDisplayMessage { Open = view != null };
        if (view == null && s.MinimapDisplaySent == null)
            return; // never shown one: nothing to close
        if (view != null)
        {
            SendMinimapOf(s, view.Z);
            (message.Z, message.Floor, message.CanDraw, message.ActiveTool) = (view.Z, Math.Clamp(view.Floor, 0, Limits.MaxMapLevels), view.CanDraw,
                Math.Clamp(view.ActiveTool, 0, Limits.MinimapDisplayTools));
            (message.Width, message.Height) = (view.Width, view.Height);
            foreach (MinimapDisplayBlipView b in view.Blips)
                message.Blips.Add(new MinimapDisplayBlip(ClampPixel(b.PixelW), ClampPixel(b.PixelZ), Math.Clamp(b.X, 0, Limits.MaxMapSize), Math.Clamp(b.Y, 0, Limits.MaxMapSize),
                    b.Icon, b.State, b.Large, b.Name.Length > 32 ? b.Name[..32] : b.Name, Math.Clamp(b.Layer, 0, Limits.MaxMinimapDisplayLayer))); // 32 chars fit the name cap's bytes
            foreach (MinimapDisplayLabelView l in view.Labels)
                message.Labels.Add(new MinimapDisplayLabel(ClampPixel(l.PixelW), ClampPixel(l.PixelZ), l.Text.Length > 64 ? l.Text[..64] : l.Text));
            message.Colours.AddRange(view.Colours);
            if (view.Colours.Count > 0)
                AddMinimapRuns(message.DrawingRuns, Array.ConvertAll(view.Drawing, pixel => (int)pixel));
        }
        byte[] bytes = Codec.Encode(message);
        if (s.MinimapDisplaySent is byte[] previous && previous.AsSpan().SequenceEqual(bytes))
            return;
        s.MinimapDisplaySent = view == null ? null : bytes;
        Send(s, Channel.State, bytes);
    }

    private static int ClampPixel(int pixel) => Math.Clamp(pixel, -Limits.MaxMinimapDisplaySide, Limits.MaxMinimapDisplaySide);

    // Version 113: the minimap window's mouse, queued for the next tick as world input (the replay log keeps it)
    private void ReceiveMinimapInput(Session s, ReadOnlySpan<byte> message)
    {
        if (s.State != SessionState.Joined) { Strike(s, "a command before Welcome"); return; }
        if (!Codec.TryDecode(message, out MinimapInputMessage input, out ProtocolError error)) { Strike(s, "a malformed MinimapInput (" + error + ")"); return; }
        if (!s.MinimapInputBucket.Take(World.Tick)) { RateLimited(s); return; }
        string text = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{(byte)input.Kind},{input.X},{input.Y},{(input.Right ? 1 : 0)}");
        _queue.Enqueue(new QueuedCommand(World.Tick + 1, s.Ordinal, QueuedCommand.LeaveSeq - 1, CommandKind.MinimapInput, text));
    }

    private void ApplyMinimapInput(Session s, in QueuedCommand command)
    {
        if (s?.Client == null || command.Text is not string text)
            return;
        string[] v = text.Split(',');
        if (v.Length != 4 || !byte.TryParse(v[0], out byte kind) || kind is < (byte)Anomaly.Protocol.MinimapInputKind.Press or > (byte)Anomaly.Protocol.MinimapInputKind.Close
            || !int.TryParse(v[1], System.Globalization.CultureInfo.InvariantCulture, out int x) || !int.TryParse(v[2], System.Globalization.CultureInfo.InvariantCulture, out int y))
            return;
        using (World.Enter())
            MinimapSeam.Input(s.Client, (Anomaly.Core.Tg.MinimapInputKind)kind, x, y, v[3] == "1");
    }

    private byte[] MakeMinimap(int z)
    {
        try
        {
            return EncodeMinimap(MinimapSeam.Build(World, z));
        }
        catch (Exception e)
        {
            _out.WriteLine($"minimap of level {z} failed: {e.Message}");
            return null;
        }
    }

    /// <summary>A level's minimap as its message (the colours indexed in a table, the cells as runs), or null for none.</summary>
    internal static byte[] EncodeMinimap(MinimapPicture picture)
    {
        if (picture == null)
            return null;
        var message = new MinimapMessage { Z = picture.Z, MinX = picture.MinX, MinY = picture.MinY, Width = picture.Width, Height = picture.Height };
        var index = new Dictionary<uint, int>();
        var pixels = new int[picture.Pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            uint colour = picture.Pixels[i];
            if (colour == 0)
                continue;
            if (!index.TryGetValue(colour, out int k))
            {
                message.Colours.Add(colour);
                index[colour] = k = message.Colours.Count;
            }
            pixels[i] = k;
        }
        AddMinimapRuns(message.PixelRuns, pixels);
        message.AreaNames.AddRange(picture.AreaNames);
        message.AreaCodes.AddRange(picture.AreaCodes);
        AddMinimapRuns(message.AreaRuns, picture.Areas);
        return Codec.Encode(message);
    }

    private static void AddMinimapRuns(List<TurfRun> runs, int[] cells)
    {
        for (int start = 0, i = 1; i <= cells.Length; i++)
        {
            if (i < cells.Length && cells[i] == cells[start])
                continue;
            runs.Add(new TurfRun(i - start, cells[start]));
            start = i;
        }
    }
}
