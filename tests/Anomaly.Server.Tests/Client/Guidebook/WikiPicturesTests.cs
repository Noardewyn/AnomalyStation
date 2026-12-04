using System.IO;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// Downloaded pictures are untrusted (docs/ai/specs/guidebook.md, "Downloading"): <see cref="WikiPictures.Sniff"/> names a file's format and size
/// from its header and refuses one that claims to be huge, before anything decodes it; <see cref="WikiPictures.GifFirstFrame"/> takes a GIF's
/// first frame (Godot reads no GIF) and fails only with <see cref="InvalidDataException"/> on any malformed file.
/// </summary>
public class WikiPicturesTests
{
    private static byte[] Jpeg(int width, int height) => new byte[]
    {
        0xFF, 0xD8, 0xFF, 0xE0, 0, 16, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 0, 0, 1, 0, 1, 0, 0, // APP0
        0xFF, 0xC0, 0, 17, 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 3, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1, // SOF0
        0xFF, 0xD9,
    };

    private static byte[] WebpLossless(int width, int height)
    {
        var b = new byte[30];
        "RIFF"u8.CopyTo(b);
        "WEBPVP8L"u8.CopyTo(b.AsSpan(8));
        b[20] = 0x2F;
        int w = width - 1, h = height - 1;
        b[21] = (byte)w;
        b[22] = (byte)(((w >> 8) & 0x3F) | ((h & 0x3) << 6));
        b[23] = (byte)(h >> 2);
        b[24] = (byte)((h >> 10) & 0x0F);
        return b;
    }

    [Fact]
    public void The_four_formats_are_named_with_their_sizes()
    {
        Assert.Equal((WikiPictureKind.Png, 32, 16), WikiPictures.Sniff(WikiFixture.Png(32, 16)));
        Assert.Equal((WikiPictureKind.Gif, 3, 1), WikiPictures.Sniff(WikiFixture.TwoFrameGif()));
        Assert.Equal((WikiPictureKind.Jpeg, 640, 480), WikiPictures.Sniff(Jpeg(640, 480)));
        Assert.Equal((WikiPictureKind.Webp, 1000, 300), WikiPictures.Sniff(WebpLossless(1000, 300)));
    }

    [Fact]
    public void Anything_else_and_pictures_claiming_a_huge_size_are_refused()
    {
        Assert.Null(WikiPictures.Sniff("<html>404</html>"u8.ToArray()));
        Assert.Null(WikiPictures.Sniff(Array.Empty<byte>()));
        Assert.Null(WikiPictures.Sniff(WikiFixture.Png(32, 16)[..20])); // cut inside its header
        Assert.Null(WikiPictures.Sniff(Jpeg(65535, 65535)));
        Assert.Null(WikiPictures.Sniff(WikiFixture.Png(WikiPictures.MaxSide + 1, 1)));
        Assert.Null(WikiPictures.Sniff(WebpLossless(16384, 2)));
        byte[] png = WikiFixture.Png(4, 4);
        (png[16], png[17], png[18], png[19]) = (0x7F, 0xFF, 0xFF, 0xFF); // a width of 2^31 - 1
        Assert.Null(WikiPictures.Sniff(png));
        byte[] gif = WikiFixture.TwoFrameGif();
        (gif[6], gif[7]) = (0, 0); // a zero width
        Assert.Null(WikiPictures.Sniff(gif));
        Assert.NotNull(WikiPictures.Sniff(WikiFixture.Png(WikiPictures.MaxSide, 1)));
    }

    [Fact]
    public void A_gifs_first_frame_is_taken_with_its_transparency()
    {
        (int w, int h, byte[] rgba) = WikiPictures.GifFirstFrame(WikiFixture.TwoFrameGif());
        Assert.Equal((3, 1), (w, h));
        // first frame: red, green, transparent (index 3); the second frame (all blue) is not taken
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 0, 0 }, rgba);
    }

    [Fact]
    public void A_gif_whose_codes_grow_the_table_decodes_as_its_pixels()
    {
        // 4x2 of the pattern 0 1 0 1 / 0 1 0 1 with 2-bit colour codes and no clear codes between them: the table grows and the code width rises
        // to 4 bits, the standard LZW path (KwKwK included: a code that is the next one to be made)
        int[] pixels = { 0, 1, 0, 1, 0, 1, 0, 1 };
        byte[] gif = Gif(4, 2, Encode(pixels, 2));
        (int w, int h, byte[] rgba) = WikiPictures.GifFirstFrame(gif);
        Assert.Equal((4, 2), (w, h));
        Assert.Equal(pixels.Select(p => p == 0 ? (byte)255 : (byte)0), Enumerable.Range(0, 8).Select(i => rgba[i * 4])); // red, black
    }

    [Fact]
    public void Malformed_gifs_fail_only_as_invalid_data()
    {
        byte[] good = WikiFixture.TwoFrameGif();
        Assert.Throws<InvalidDataException>(() => WikiPictures.GifFirstFrame(good[..20]));
        Assert.Throws<InvalidDataException>(() => WikiPictures.GifFirstFrame("GIF89a"u8.ToArray()));
        byte[] huge = (byte[])good.Clone();
        (huge[6], huge[7]) = (0xFF, 0xFF);
        Assert.Throws<InvalidDataException>(() => WikiPictures.GifFirstFrame(huge));
        // random damage anywhere: a frame or InvalidDataException, nothing else (no crash, no other exception)
        var random = new Random(7);
        for (int round = 0; round < 3000; round++)
        {
            byte[] damaged = (byte[])good.Clone();
            for (int k = random.Next(1, 4); k > 0; k--)
                damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
            try
            {
                (int w, int h, byte[] rgba) = WikiPictures.GifFirstFrame(damaged);
                Assert.Equal(w * h * 4, rgba.Length);
                Assert.True(w <= WikiPictures.MaxSide && h <= WikiPictures.MaxSide);
            }
            catch (InvalidDataException)
            {
            }
        }
    }

    // GIF LZW codes for the pixels (no clear codes after the first): the encoder's own table growth, so the decoder must follow it
    private static (int MinCode, byte[] Data) Encode(int[] pixels, int minCode)
    {
        int clear = 1 << minCode, size = minCode + 1, next = clear + 2;
        var table = new Dictionary<string, int>();
        for (int i = 0; i < clear; i++) table[i.ToString()] = i;
        var codes = new List<(int Code, int Size)> { (clear, size) };
        string w = pixels[0].ToString();
        foreach (int p in pixels.Skip(1))
        {
            string wk = w + "," + p;
            if (table.ContainsKey(wk)) { w = wk; continue; }
            codes.Add((table[w], size));
            table[wk] = next++;
            if (next > 1 << size && size < 12) size++;
            w = p.ToString();
        }
        codes.Add((table[w], size));
        codes.Add((clear + 1, size));
        var data = new List<byte>();
        int acc = 0, bits = 0;
        foreach ((int c, int s) in codes)
        {
            acc |= c << bits;
            bits += s;
            while (bits >= 8) { data.Add((byte)acc); acc >>= 8; bits -= 8; }
        }
        if (bits > 0) data.Add((byte)acc);
        return (minCode, data.ToArray());
    }

    private static byte[] Gif(int width, int height, (int MinCode, byte[] Data) lzw)
    {
        var b = new List<byte>();
        b.AddRange("GIF89a"u8.ToArray());
        b.AddRange(new byte[] { (byte)width, 0, (byte)height, 0, 0x81, 0, 0 });
        b.AddRange(new byte[] { 255, 0, 0, 0, 0, 0, 0, 0, 255, 0, 0, 0 }); // red, black, blue, black
        b.AddRange(new byte[] { 0x2C, 0, 0, 0, 0, (byte)width, 0, (byte)height, 0, 0 });
        b.Add((byte)lzw.MinCode);
        b.Add((byte)lzw.Data.Length);
        b.AddRange(lzw.Data);
        b.Add(0);
        b.Add(0x3B);
        return b.ToArray();
    }
}
