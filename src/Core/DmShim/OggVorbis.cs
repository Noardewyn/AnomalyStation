using System.Buffers.Binary;

namespace Anomaly.Core.DmShim;

/// <summary>What <see cref="OggVorbis.TryRead"/> learns of an Ogg Vorbis file.</summary>
/// <param name="Channels">The audio channels (1 or more).</param>
/// <param name="SampleRate">The samples per second.</param>
/// <param name="Seconds">The length in seconds, from the last page's granule position (0 when the file has none).</param>
public readonly record struct OggVorbisInfo(int Channels, int SampleRate, double Seconds);

/// <summary>
/// A check that bytes are an Ogg Vorbis file: the file starts with an Ogg page that opens a stream whose first packet is Vorbis's identification
/// header. The decoder is the real check of the audio; this keeps what is not an Ogg Vorbis file (a renamed program, an Opus or an image) out of
/// the places that store or send one, and reads the length for the tracks' timing.
/// </summary>
public static class OggVorbis
{
    private const int PageHeaderBytes = 27;
    private const int MaxPageBytes = PageHeaderBytes + 255 + 255 * 255;
    private const int IdentificationHeaderBytes = 30;

    /// <summary>Whether <paramref name="data"/> is an Ogg Vorbis file; <paramref name="info"/> is set when it is, <paramref name="error"/> says why not.</summary>
    public static bool TryRead(ReadOnlySpan<byte> data, out OggVorbisInfo info, out string error)
    {
        info = default;
        if (data.Length < PageHeaderBytes + 1 + IdentificationHeaderBytes)
            return Fail("the file is too short to be an Ogg Vorbis file", out error);
        if (!data[..4].SequenceEqual("OggS"u8))
            return Fail("the file does not start with an Ogg page", out error);
        if (data[4] != 0)
            return Fail("the Ogg stream's version is not 0", out error);
        if ((data[5] & 0x02) == 0)
            return Fail("the first Ogg page does not begin a stream", out error);

        int segments = data[26];
        int headerEnd = PageHeaderBytes + segments;
        if (segments == 0 || data.Length < headerEnd)
            return Fail("the first Ogg page has no packet", out error);
        int firstPacket = 0;
        bool complete = false;
        for (int i = 0; i < segments; i++)
        {
            firstPacket += data[PageHeaderBytes + i];
            if (data[PageHeaderBytes + i] < 255)
            {
                complete = true;
                break;
            }
        }

        if (!complete || firstPacket != IdentificationHeaderBytes || data.Length < headerEnd + firstPacket)
            return Fail("the first packet is not Vorbis's identification header", out error);
        ReadOnlySpan<byte> id = data.Slice(headerEnd, firstPacket);
        if (id[0] != 1 || !id.Slice(1, 6).SequenceEqual("vorbis"u8) || BinaryPrimitives.ReadUInt32LittleEndian(id.Slice(7, 4)) != 0 || (id[29] & 1) == 0)
            return Fail("the first packet is not Vorbis's identification header", out error);
        int channels = id[11];
        uint rate = BinaryPrimitives.ReadUInt32LittleEndian(id.Slice(12, 4));
        if (channels == 0 || rate == 0 || rate > 384000)
            return Fail("the Vorbis header has no channels or no sample rate", out error);

        info = new OggVorbisInfo(channels, (int)rate, LastGranule(data) / (double)rate);
        error = null;
        return true;
    }

    /// <summary>Whether <paramref name="data"/> is an Ogg Vorbis file.</summary>
    public static bool IsOggVorbis(ReadOnlySpan<byte> data) => TryRead(data, out _, out _);

    // The granule position (the sample count) of the last page that has one, found from the end.
    private static long LastGranule(ReadOnlySpan<byte> data)
    {
        int from = Math.Max(0, data.Length - MaxPageBytes - PageHeaderBytes);
        for (int at = data.Length - PageHeaderBytes; at >= from; at--)
        {
            if (data[at] != (byte)'O' || !data.Slice(at, 4).SequenceEqual("OggS"u8) || data[at + 4] != 0)
                continue;
            long granule = BinaryPrimitives.ReadInt64LittleEndian(data.Slice(at + 6, 8));
            if (granule > 0)
                return granule;
        }

        return 0;
    }

    private static bool Fail(string why, out string error)
    {
        error = why;
        return false;
    }
}
