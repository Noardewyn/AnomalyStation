using System.IO;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>The picture formats the guidebook takes from the wiki.</summary>
public enum WikiPictureKind { Png, Jpeg, Gif, Webp }

/// <summary>A downloaded picture as the guidebook keeps it: the encoded file, its extension (".png" or ".webp") and its size.</summary>
public sealed record WikiPicture(byte[] Bytes, string Extension, int Width, int Height);

/// <summary>
/// Downloaded pictures are untrusted (docs/ai/specs/guidebook.md, "Downloading"): <see cref="Sniff"/> reads a file's format and size from
/// its header, so a picture that claims to be huge is refused before anything decodes it, and <see cref="GifFirstFrame"/> decodes a GIF's
/// first frame (Godot reads no GIF), every read bounds-checked. Engine-free; the client decodes the other formats with Godot's Image.
/// </summary>
public static class WikiPictures
{
    /// <summary>The largest side a downloaded picture may have (the wiki's thumbnails are at most 1,024).</summary>
    public const int MaxSide = 4096;

    /// <summary>The format and size the file's header names; null when it is none of the formats or names a size of 0 or over <see cref="MaxSide"/>.</summary>
    public static (WikiPictureKind Kind, int Width, int Height)? Sniff(byte[] b)
    {
        (WikiPictureKind, int, int)? found = null;
        try
        {
            if (b.Length >= 24 && b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G' && b[12] == 'I' && b[13] == 'H' && b[14] == 'D' && b[15] == 'R')
                found = (WikiPictureKind.Png, Be32(b, 16), Be32(b, 20));
            else if (b.Length >= 10 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8')
                found = (WikiPictureKind.Gif, b[6] | (b[7] << 8), b[8] | (b[9] << 8));
            else if (b.Length >= 30 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P')
                found = WebpSize(b);
            else if (b.Length >= 4 && b[0] == 0xFF && b[1] == 0xD8)
                found = JpegSize(b);
        }
        catch (IndexOutOfRangeException)
        {
            return null; // a header cut short
        }
        if (found is not (var kind, int w, int h) || w <= 0 || h <= 0 || w > MaxSide || h > MaxSide)
            return null;
        return (kind, w, h);
    }

    private static int Be32(byte[] b, int at) => (int)Math.Min(int.MaxValue, ((uint)b[at] << 24) | ((uint)b[at + 1] << 16) | ((uint)b[at + 2] << 8) | b[at + 3]);

    // RIFF....WEBP, then a VP8 (lossy), VP8L (lossless) or VP8X (extended) chunk with the picture's size
    private static (WikiPictureKind, int, int)? WebpSize(byte[] b) => (char)b[12] == 'V' && (char)b[13] == 'P' && (char)b[14] == '8' ? (char)b[15] switch
    {
        ' ' => (WikiPictureKind.Webp, (b[26] | (b[27] << 8)) & 0x3FFF, (b[28] | (b[29] << 8)) & 0x3FFF),
        'L' => (WikiPictureKind.Webp, 1 + (b[21] | ((b[22] & 0x3F) << 8)), 1 + ((b[22] >> 6) | (b[23] << 2) | ((b[24] & 0x0F) << 10))),
        'X' => (WikiPictureKind.Webp, 1 + (b[24] | (b[25] << 8) | (b[26] << 16)), 1 + (b[27] | (b[28] << 8) | (b[29] << 16))),
        _ => null,
    } : null;

    // the first start-of-frame segment's size (SOF0 to SOF15 but DHT, JPG and DAC); none before the scan: not a picture
    private static (WikiPictureKind, int, int)? JpegSize(byte[] b)
    {
        int p = 2;
        while (p + 9 < b.Length)
        {
            if (b[p] != 0xFF)
                return null;
            byte marker = b[p + 1];
            if (marker == 0xFF) { p++; continue; } // fill byte
            if (marker is 0xD8 or 0x01 or (>= 0xD0 and <= 0xD7)) { p += 2; continue; } // markers with no length
            if (marker == 0xDA)
                return null;
            int length = (b[p + 2] << 8) | b[p + 3];
            if (length < 2)
                return null;
            if (marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC))
                return (WikiPictureKind.Jpeg, (b[p + 7] << 8) | b[p + 8], (b[p + 5] << 8) | b[p + 6]);
            p += 2 + length;
        }
        return null;
    }

    /// <summary>
    /// A GIF's first frame on its logical screen as RGBA (transparent where the frame does not reach or its transparent colour is), as a viewer
    /// shows it before the animation runs. Throws <see cref="InvalidDataException"/> on a malformed file or one over <see cref="MaxSide"/>.
    /// </summary>
    public static (int Width, int Height, byte[] Rgba) GifFirstFrame(byte[] b)
    {
        try
        {
            return DecodeFirstFrame(b);
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException)
        {
            throw new InvalidDataException("the GIF is cut short");
        }
    }

    private static (int, int, byte[]) DecodeFirstFrame(byte[] b)
    {
        if (b.Length < 13 || b[0] != 'G' || b[1] != 'I' || b[2] != 'F')
            throw new InvalidDataException("not a GIF");
        int width = b[6] | (b[7] << 8), height = b[8] | (b[9] << 8);
        int packed = b[10];
        int p = 13;
        byte[] global = null;
        if ((packed & 0x80) != 0)
            global = Table(b, ref p, 1 << ((packed & 7) + 1));
        int transparent = -1;
        while (true)
        {
            byte block = b[p++];
            if (block == 0x21) // an extension: only the graphic control's transparent colour is used
            {
                byte label = b[p++];
                if (label == 0xF9 && b[p] >= 4)
                    transparent = (b[p + 1] & 1) != 0 ? b[p + 4] : -1;
                SkipBlocks(b, ref p);
                continue;
            }
            if (block != 0x2C)
                throw new InvalidDataException(block == 0x3B ? "the GIF has no frame" : "unknown block 0x" + block.ToString("x2"));
            int left = b[p] | (b[p + 1] << 8), top = b[p + 2] | (b[p + 3] << 8);
            int w = b[p + 4] | (b[p + 5] << 8), h = b[p + 6] | (b[p + 7] << 8);
            int local = b[p + 8];
            p += 9;
            if (width == 0 || height == 0)
                (width, height) = (left + w, top + h);
            if (width <= 0 || height <= 0 || width > MaxSide || height > MaxSide || w > MaxSide || h > MaxSide)
                throw new InvalidDataException($"a GIF of {width}x{height}");
            byte[] table = (local & 0x80) != 0 ? Table(b, ref p, 1 << ((local & 7) + 1)) : global
                ?? throw new InvalidDataException("the GIF has no colour table");
            int minCode = b[p++];
            if (minCode is < 2 or > 8)
                throw new InvalidDataException("bad LZW code size " + minCode);
            var data = new MemoryStream();
            for (int n = b[p++]; n > 0; n = b[p++])
            {
                data.Write(b, p, Math.Min(n, b.Length - p));
                p += n;
            }
            byte[] indices = Lzw(data.ToArray(), minCode, w * h);
            var rgba = new byte[width * height * 4];
            bool interlaced = (local & 0x40) != 0;
            for (int row = 0; row < h; row++)
            {
                int y = top + (interlaced ? InterlacedRow(row, h) : row);
                if (y >= height)
                    continue;
                for (int x = 0; x < w; x++)
                {
                    int px = left + x, index = indices[row * w + x];
                    if (px >= width || index == transparent || index * 3 + 2 >= table.Length)
                        continue;
                    int o = (y * width + px) * 4;
                    (rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]) = (table[index * 3], table[index * 3 + 1], table[index * 3 + 2], 255);
                }
            }
            return (width, height, rgba);
        }
    }

    private static byte[] Table(byte[] b, ref int p, int colours)
    {
        var table = new byte[colours * 3];
        Array.Copy(b, p, table, 0, table.Length); // throws on a file cut short
        p += table.Length;
        return table;
    }

    private static void SkipBlocks(byte[] b, ref int p)
    {
        for (int n = b[p++]; n > 0; n = b[p++])
            p += n;
    }

    // the decoded row's place in an interlaced frame: every 8th from 0, every 8th from 4, every 4th from 2, every 2nd from 1
    private static int InterlacedRow(int row, int h)
    {
        foreach ((int start, int step) in new[] { (0, 8), (4, 8), (2, 4), (1, 2) })
        {
            int count = Math.Max(0, (h - start + step - 1) / step);
            if (row < count)
                return start + row * step;
            row -= count;
        }
        return h; // not reached for row < h
    }

    // GIF's variable-length LZW: exactly `count` colour indices (missing ones stay 0)
    private static byte[] Lzw(byte[] data, int minCode, int count)
    {
        var output = new byte[count];
        int clear = 1 << minCode, end = clear + 1;
        var prefix = new short[4096];
        var suffix = new byte[4096];
        var stack = new byte[4097];
        for (int i = 0; i < clear; i++)
            suffix[i] = (byte)i;
        int size = minCode + 1, next = clear + 2, old = -1, at = 0, bits = 0, acc = 0, pos = 0;
        byte first = 0;
        while (at < count)
        {
            while (bits < size)
            {
                if (pos >= data.Length)
                    return output; // the data ends early: the rest stays the first colour, as viewers draw it
                acc |= data[pos++] << bits;
                bits += 8;
            }
            int code = acc & ((1 << size) - 1);
            acc >>= size;
            bits -= size;
            if (code == clear)
            {
                (size, next, old) = (minCode + 1, clear + 2, -1);
                continue;
            }
            if (code == end)
                break;
            if (old < 0)
            {
                if (code >= clear)
                    throw new InvalidDataException("bad LZW code");
                output[at++] = suffix[code];
                (old, first) = (code, (byte)code);
                continue;
            }
            int sp = 0, c = code;
            if (code >= next)
            {
                if (code > next)
                    throw new InvalidDataException("bad LZW code");
                stack[sp++] = first;
                c = old;
            }
            while (c >= clear)
            {
                if (sp >= 4096)
                    throw new InvalidDataException("bad LZW chain");
                stack[sp++] = suffix[c];
                c = prefix[c];
            }
            first = suffix[c];
            stack[sp++] = first;
            while (sp > 0 && at < count)
                output[at++] = stack[--sp];
            if (next < 4096)
            {
                prefix[next] = (short)old;
                suffix[next] = first;
                next++;
                if (next == 1 << size && size < 12)
                    size++;
            }
            old = code;
        }
        return output;
    }
}
