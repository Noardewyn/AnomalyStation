using System.Buffers.Binary;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// A file that passes the server's Ogg Vorbis check (a first page with Vorbis's identification header, a last page with the length) without being audio:
/// the tests never decode a sound, only move one.
/// </summary>
internal static class OggFixture
{
    public const int SampleRate = 44100;

    /// <summary>An Ogg Vorbis file of <paramref name="seconds"/> by its last page, padded to at least <paramref name="bytes"/>.</summary>
    public static byte[] Make(double seconds = 2, int bytes = 0)
    {
        var file = new List<byte>();
        var id = new byte[30];
        id[0] = 1;
        "vorbis"u8.CopyTo(id.AsSpan(1));
        id[11] = 2; // channels
        BinaryPrimitives.WriteUInt32LittleEndian(id.AsSpan(12), SampleRate);
        id[28] = 0xB8; // the block sizes
        id[29] = 1; // the framing bit
        Page(file, 2, 0, 0, id);
        int sequence = 1;
        int padding = Math.Max(0, bytes - file.Count - 27 - 1 - 255);
        while (padding > 0)
        {
            int take = Math.Min(padding, 255 * 255 - 1);
            Page(file, 0, -1, sequence++, new byte[take]);
            padding -= take;
        }

        Page(file, 4, (long)(seconds * SampleRate), sequence, new byte[16]);
        return file.ToArray();
    }

    // one page of one packet: the segments of 255 and the last that is shorter
    private static void Page(List<byte> file, byte flags, long granule, int sequence, byte[] packet)
    {
        int segments = packet.Length / 255 + 1;
        var header = new byte[27 + segments];
        "OggS"u8.CopyTo(header);
        header[5] = flags;
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(6), granule);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(14), 1); // the stream
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(18), (uint)sequence);
        header[26] = (byte)segments;
        for (int i = 0; i < segments - 1; i++)
            header[27 + i] = 255;
        header[27 + segments - 1] = (byte)(packet.Length % 255);
        file.AddRange(header);
        file.AddRange(packet);
    }
}
