using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Anomaly.Client.Shared.Guidebook;
using Anomaly.Client.Shared.Icons;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// A made-up wiki behind <see cref="WikiClient"/>'s seam (docs/ai/specs/guidebook.md, "Proof"): the MediaWiki API's answers in the shape the
/// real wiki gives them (action=query with revisions and redirects, action=parse with text and categories, prop=imageinfo with thumbnails),
/// written here as test data with words of their own, and the pictures they name. Nothing goes to the network. Hostile pages and pictures
/// are part of it: a page over the size cap, an answer that is not JSON, a picture that is not one, links and pictures off the wiki, a file
/// name that climbs out of the folder, a redirect off the host.
/// </summary>
public sealed class WikiFixture : HttpMessageHandler
{
    public static readonly string[] Titles = { "Broken page", "Chemist", "Evil page", "Gone page", "Huge page", "MetaStation", "Space Law", "Sec" };

    /// <summary>Every request, in order, with the User-Agent it sent.</summary>
    public readonly ConcurrentQueue<(Uri Uri, string Agent, DateTime At)> Requests = new();
    public int MaxInFlight;
    private int _inFlight;
    /// <summary>How long each answer takes (to see the requests in flight together).</summary>
    public TimeSpan Delay = TimeSpan.Zero;
    /// <summary>Answers every API request with this status (429: the wiki asks to slow down).</summary>
    public HttpStatusCode? ApiStatus;
    /// <summary>Called before each answer (a test cancels the download here).</summary>
    public Action<Uri> OnRequest;
    /// <summary>The page whose parse answer sends its headers and then never its body.</summary>
    public string StallParse;

    /// <summary>A body that never comes: each read waits until it is cancelled.</summary>
    public sealed class StalledStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("read asynchronously");
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancel = default)
        {
            await Task.Delay(Timeout.Infinite, cancel);
            return 0;
        }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancel) => ReadAsync(buffer.AsMemory(offset, count), cancel).AsTask();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }



    public const string Html_SpaceLaw =
        "<div class=\"mw-content-ltr mw-parser-output\"><style>.law{color:red}</style>"
        + "<p>The rules of the station. Ask the <a href=\"/Chemist\" title=\"Chemist\">chemist</a> or read about "
        + "<a href=\"/Abductor\" title=\"Abductor\">abductors</a> and <a href=\"/Law\" class=\"mw-redirect\">the law</a>.</p>"
        + "<p><span typeof=\"mw:File\"><a href=\"/File:Gavel.png\" class=\"mw-file-description\"><img src=\"/images/9/97/Gavel.png\" width=\"32\" height=\"32\" class=\"mw-file-element\"/></a></span> "
        + "<span typeof=\"mw:File\"><a href=\"/File:Spinner.gif\"><img src=\"/images/1/11/Spinner.gif\" width=\"6\" height=\"2\"/></a></span> "
        + "<span typeof=\"mw:File\"><a href=\"/File:Broken.png\"><img src=\"/images/2/22/Broken.png\" width=\"16\" height=\"16\"/></a></span></p>"
        + "<h2><span class=\"mw-headline\" id=\"Major_Crimes\">Major Crimes</span></h2>"
        + "<table class=\"wikitable\"><tbody><tr><th>Crime</th><th>Time</th></tr><tr><td>Theft</td><td>5 minutes</td></tr></tbody></table>"
        + "<h3><span class=\"mw-headline\" id=\"Arresting_Procedure\">Arresting Procedure</span></h3><p>Cuff, then <b>read the charges</b>.</p></div>";

    public const string Html_Chemist =
        "<div class=\"mw-parser-output\"><p>Mixes medicine. Mind <a href=\"/Space_Law#Major_Crimes\">the crimes</a> "
        + "and <a href=\"/Sec\" class=\"mw-redirect\">security</a>.</p>"
        + "<p><a href=\"/File:Gavel.png\"><img src=\"/images/9/97/Gavel.png\" width=\"64\" height=\"64\"/></a></p>"
        // a reagent table as the wiki's chemistry pages write it: an ingredient's own recipe in a tooltip (shown only on hover), a list in a
        // cell, a row named by an anchor that is no section
        + "<h2><span class=\"mw-headline\" id=\"Medicines\">Medicines</span></h2>"
        + "<table class=\"wikitable\"><tbody><tr><th>Name</th><th>Formula</th><th>Description</th></tr>"
        + "<tr><th><span id=\"Bicaridine\"></span>Bicaridine</th>"
        + "<td>1 part <span class=\"tooltip\"><a href=\"#Carbon\">Carbon</a><div class=\"tooltiptext\">1 part Ash<br/>1 part Soot</div></span><br/>1 part Water</td>"
        + "<td>Heals bruises, unlike <a href=\"#Bicaridine\">Bicaridine</a>'s cousin.<ul><li>Fast at first</li><li>Slower later<ul><li>never on the dead</li></ul></li></ul></td></tr>"
        + "</tbody></table></div>";

    public const string Html_MetaStation =
        "<div class=\"mw-parser-output\"><p><a href=\"/File:Meta_Logo.png\"><img src=\"/images/thumb/3/33/Meta_Logo.png/800px-Meta_Logo.png\" width=\"800\" height=\"117\"/></a></p>"
        + "<h2><span class=\"mw-headline\" id=\"Map\">Map</span></h2>"
        + "<p><a href=\"/File:MetaStation.png\"><img src=\"/images/thumb/8/80/MetaStation.png/1024px-MetaStation.png\" width=\"1024\" height=\"958\"/></a></p></div>";

    // what a hostile page could hold: scripts, handlers, javascript: and other sites' links, pictures off the wiki and a file name that climbs
    public const string Html_Evil =
        "<div class=\"mw-parser-output\"><script>steal()</script><p onclick=\"steal()\">Click "
        + "<a href=\"javascript:steal()\">here</a>, <a href=\"https://evil.example/Space_Law\">there</a>, <a href=\"//evil.example/x\">elsewhere</a>, "
        + "<a href=\"file:///C:/Windows/win.ini\">a file</a> or <a href=\"/Space_Law\">the law</a> [url=https://evil.example]bbcode[/url].</p>"
        + "<p><a href=\"/File:..%2F..%2Fescape.png\"><img src=\"/images/e/ee/escape.png\" width=\"8\" height=\"8\"/></a>"
        + "<a href=\"/File:Offsite.png\"><img src=\"https://evil.example/Offsite.png\" width=\"8\" height=\"8\"/></a>"
        + "<a href=\"/File:Bounce.png\"><img src=\"/images/b/bb/Bounce.png\" width=\"8\" height=\"8\"/></a>"
        + "<a href=\"/File:Con.png\"><img src=\"/images/c/cc/Con.png\" width=\"99999\" height=\"99999\"/></a></p></div>";

    /// <summary>The pages the wiki has, with their categories and last edit.</summary>
    private static readonly Dictionary<string, (string Html, string[] Categories, string Edited)> Pages = new()
    {
        ["Space Law"] = (Html_SpaceLaw, new[] { "Guides" }, "2026-04-10T07:03:12Z"),
        ["Chemist"] = (Html_Chemist, new[] { "Jobs", "Chemistry" }, "2026-07-26T15:49:26Z"),
        ["MetaStation"] = (Html_MetaStation, new[] { "Maps" }, "2025-02-01T00:00:00Z"),
        ["Evil page"] = (Html_Evil, new[] { "Guides" }, "2024-01-01T00:00:00Z"),
        ["Huge page"] = ("<p>" + new string('x', WikiDownloader.MaxPageBytes) + "</p>", new[] { "Guides" }, "2024-01-01T00:00:00Z"),
        ["Broken page"] = (null, new[] { "Guides" }, "2024-01-01T00:00:00Z"), // its parse answer is not JSON
        // 2,000 rows of colspan 64 and rowspan 2,000 in about 90 KB: laid out, millions of cells (only WikiDownloaderTests asks for it)
        ["No thumb page"] = ("<p>A picture with no thumbnail: <a href=\"/File:Nothumb.png\"><img src=\"/images/n/nn/Nothumb.png\" width=\"8\" height=\"8\"/></a></p>",
            new[] { "Guides" }, "2024-01-01T00:00:00Z"),
        ["Table bomb"] = ("<p>boom</p><table>" + string.Concat(Enumerable.Repeat("<tr><td colspan=\"64\" rowspan=\"2000\">boom</td></tr>", 2000)) + "</table>",
            new[] { "Guides" }, "2024-01-01T00:00:00Z"),
    };

    /// <summary>The wiki's redirects to its pages ("Sec" is a listed title that is a redirect to Space Law).</summary>
    private static readonly Dictionary<string, (string To, string Fragment)> Redirects = new()
    {
        ["Law"] = ("Space Law", null),
        ["Major Crimes"] = ("Space Law", "Major Crimes"),
        ["Sec"] = ("Space Law", "Arresting Procedure"),
    };

    /// <summary>The files: original size, thumbnail address (path or full URL) and the thumbnail's bytes.</summary>
    private static readonly Dictionary<string, (int Width, int Height, string Thumb, Func<byte[]> Bytes)> Files = new()
    {
        ["Gavel.png"] = (32, 32, "/images/9/97/Gavel.png", () => Png(32, 32)),
        ["Spinner.gif"] = (3, 1, "/images/1/11/Spinner.gif", TwoFrameGif),
        ["Broken.png"] = (16, 16, "/images/2/22/Broken.png", () => Encoding.ASCII.GetBytes("<html>not a picture</html>")),
        ["Meta_Logo.png"] = (1640, 240, "/images/thumb/3/33/Meta_Logo.png/1024px-Meta_Logo.png", () => Png(1024, 150)),
        ["MetaStation.png"] = (6515, 6098, "/images/thumb/8/80/MetaStation.png/1024px-MetaStation.png", () => Png(1024, 958)),
        ["../../escape.png"] = (8, 8, "/images/e/ee/escape.png", () => Png(8, 8)),
        ["Offsite.png"] = (8, 8, "https://evil.example/Offsite.png", () => Png(8, 8)),
        ["Bounce.png"] = (8, 8, "/images/b/bb/Bounce.png", () => Png(8, 8)), // answers with a redirect off the wiki
        ["Con.png"] = (8, 8, "/images/c/cc/Con.png", () => Png(8, 8)),
        ["Nothumb.png"] = (8, 8, null, () => Png(8, 8)), // imageinfo names no thumbnail, only the original
    };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        int now = Interlocked.Increment(ref _inFlight);
        InterlockedMax(ref MaxInFlight, now);
        try
        {
            Requests.Enqueue((request.RequestUri, request.Headers.UserAgent.ToString(), DateTime.UtcNow));
            OnRequest?.Invoke(request.RequestUri);
            if (Delay > TimeSpan.Zero)
                await Task.Delay(Delay, cancel);
            cancel.ThrowIfCancellationRequested();
            return Answer(request.RequestUri);
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        while (value > (seen = Volatile.Read(ref target)) && Interlocked.CompareExchange(ref target, value, seen) != seen) { }
    }

    private HttpResponseMessage Answer(Uri uri)
    {
        if (uri.Host != WikiClient.Host)
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Png(8, 8)) }; // never asked for, the tests check
        if (uri.AbsolutePath == "/api.php")
        {
            if (ApiStatus is HttpStatusCode status)
                return new HttpResponseMessage(status);
            Dictionary<string, string> q = uri.Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2))
                .ToDictionary(p => Uri.UnescapeDataString(p[0]), p => p.Length > 1 ? Uri.UnescapeDataString(p[1]) : "");
            if (q["action"] == "parse" && q["page"] == StallParse)
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StalledStream()) };
            return Json(q["action"] == "parse" ? Parse(q["page"]) : q["prop"] == "imageinfo" ? ImageInfo(q["titles"].Split('|')) : Meta(q["titles"].Split('|')));
        }
        if (uri.AbsolutePath == "/images/b/bb/Bounce.png")
        {
            var bounce = new HttpResponseMessage(HttpStatusCode.Found);
            bounce.Headers.Location = new Uri("https://evil.example/bounced.png");
            return bounce;
        }
        foreach ((int _, int _, string thumb, Func<byte[]> bytes) in Files.Values)
            if (thumb == uri.AbsolutePath)
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes()) };
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static HttpResponseMessage Json(object body) =>
        body is string raw
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(raw, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    // action=query&prop=revisions|redirects&redirects=1, as the wiki answers it (a listed redirect named under "redirects", a missing page)
    private static object Meta(string[] titles)
    {
        var redirected = titles.Where(Redirects.ContainsKey).Select(t => new { from = t, to = Redirects[t].To, tofragment = Redirects[t].Fragment }).ToList();
        var pages = titles.Select(t => Redirects.TryGetValue(t, out var r) ? r.To : t).Distinct().Select(t => Pages.TryGetValue(t, out var p)
            ? (object)new
            {
                ns = 0, title = t,
                redirects = Redirects.Where(r => r.Value.To == t).Select(r => r.Value.Fragment == null ? (object)new { ns = 0, title = r.Key } : new { ns = 0, title = r.Key, fragment = r.Value.Fragment }).ToArray(),
                revisions = new[] { new { timestamp = p.Edited } },
                categories = p.Categories.Select(c => new { ns = 14, title = "Category:" + c }).ToArray(),
            }
            : new { ns = 0, title = t, missing = true }).ToList();
        return new { batchcomplete = true, query = new { redirects = redirected, pages } };
    }

    private static object Parse(string title)
    {
        if (!Pages.TryGetValue(title, out var page))
            return new { error = new { code = "missingtitle", info = "The page you specified doesn't exist." } };
        if (page.Html == null)
            return "{\"parse\": {\"title\": \"Broken page\", \"text\": "; // cut short
        return new { parse = new { title, pageid = 1, text = page.Html, categories = page.Categories.Select(c => new { sortkey = "", category = c }).ToArray() } };
    }

    private static object ImageInfo(string[] titles)
    {
        var pages = titles.Select(t => t.Substring("File:".Length)).Select(name => Files.TryGetValue(name, out var f)
            ? (object)new
            {
                ns = 6, title = "File:" + name.Replace('_', ' '), imagerepository = "local",
                imageinfo = new[]
                {
                    new
                    {
                        size = 100, width = f.Width, height = f.Height,
                        thumburl = f.Thumb == null ? null : f.Thumb.StartsWith("https:", StringComparison.Ordinal) ? f.Thumb : "https://" + WikiClient.Host + f.Thumb,
                        url = "https://" + WikiClient.Host + "/images/originals/" + name, mime = "image/png",
                    },
                },
            }
            : new { ns = 6, title = "File:" + name.Replace('_', ' '), missing = true, imagerepository = "" }).ToList();
        return new { batchcomplete = true, query = new { pages } };
    }

    // ---- the pictures

    /// <summary>What the client does with a picture, without Godot: a PNG is checked and kept, a GIF's first frame made a PNG; anything else is no picture.</summary>
    public static WikiPicture Picture(byte[] bytes)
    {
        switch (WikiPictures.Sniff(bytes))
        {
            case (WikiPictureKind.Png, int w, int h):
                Raster r = PngDecoder.Decode(bytes);
                return new WikiPicture(bytes, ".png", r.Width, r.Height);
            case (WikiPictureKind.Gif, _, _):
                (int gw, int gh, byte[] rgba) = WikiPictures.GifFirstFrame(bytes);
                return new WikiPicture(Png(gw, gh, rgba), ".png", gw, gh);
            default:
                return null;
        }
    }

    /// <summary>A PNG (RGBA, stored deflate blocks) of a grey picture, or of <paramref name="rgba"/>.</summary>
    public static byte[] Png(int width, int height, byte[] rgba = null)
    {
        rgba ??= Enumerable.Repeat((byte)128, width * height * 4).ToArray();
        var raw = new MemoryStream();
        for (int y = 0; y < height; y++)
        {
            raw.WriteByte(0);
            raw.Write(rgba, y * width * 4, width * 4);
        }
        var z = new MemoryStream();
        using (var deflate = new ZLibStream(z, CompressionLevel.Fastest, leaveOpen: true))
            raw.WriteTo(deflate);
        var png = new MemoryStream();
        png.Write(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 });
        void Chunk(string type, byte[] data)
        {
            png.Write(Be(data.Length));
            byte[] typed = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            png.Write(typed);
            png.Write(Be((int)Crc32(typed)));
        }
        Chunk("IHDR", Be(width).Concat(Be(height)).Concat(new byte[] { 8, 6, 0, 0, 0 }).ToArray());
        Chunk("IDAT", z.ToArray());
        Chunk("IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    private static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte d in data)
        {
            crc ^= d;
            for (int k = 0; k < 8; k++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }

    private static byte[] Be(int v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };

    /// <summary>
    /// A 3x1 GIF89a: palette red, green, blue, black; frame 1 is red, green, transparent; frame 2 is all blue. LZW codes of 3 bits, each pixel
    /// after a clear code so the table never grows.
    /// </summary>
    public static byte[] TwoFrameGif()
    {
        var b = new List<byte>();
        b.AddRange("GIF89a"u8.ToArray());
        b.AddRange(new byte[] { 3, 0, 1, 0, 0x81, 0, 0 }); // 3x1, global table of 4
        b.AddRange(new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0 });
        void Frame(int[] pixels, int transparent)
        {
            b.AddRange(new byte[] { 0x21, 0xF9, 4, (byte)(transparent >= 0 ? 1 : 0), 10, 0, (byte)Math.Max(0, transparent), 0 });
            b.AddRange(new byte[] { 0x2C, 0, 0, 0, 0, 3, 0, 1, 0, 0 });
            var codes = new List<int>();
            foreach (int p in pixels) { codes.Add(4); codes.Add(p); }
            codes.Add(5);
            var data = new List<byte>();
            int acc = 0, bits = 0;
            foreach (int c in codes)
            {
                acc |= c << bits;
                bits += 3;
                while (bits >= 8) { data.Add((byte)acc); acc >>= 8; bits -= 8; }
            }
            if (bits > 0) data.Add((byte)acc);
            b.Add(2); // min code size
            b.Add((byte)data.Count);
            b.AddRange(data);
            b.Add(0);
        }
        Frame(new[] { 0, 1, 3 }, 3);
        Frame(new[] { 2, 2, 2 }, -1);
        b.Add(0x3B);
        return b.ToArray();
    }

    // ---- a download of it, shared by the tests that read its result

    /// <summary>What <see cref="Download"/> did: the pages and pictures written, and the pages not written (each "Title: why").</summary>
    public sealed record Result(int Pages, int Pictures, IReadOnlyList<string> SkippedPages, int SkippedPictures);

    /// <summary>The contents and the text, then every page's pictures, as a player pressing each page's Download would; the pages that fail are named.</summary>
    public static async Task<Result> DownloadAllAsync(WikiClient client, string root, IReadOnlyList<string> titles, string today = "2026-12-04", CancellationToken cancel = default)
    {
        GuidebookIndex index = (await new WikiDownloader(client, Picture, titles).RunIndexAsync(root, today, cancel)).Index;
        var skipped = new List<string>(index.Skipped);
        int pages = 0, pictures = 0, skippedPictures = 0;
        foreach (GuidebookPageInfo page in index.Pages)
        {
            if (skipped.Any(s => s.StartsWith(page.Title + ": ", StringComparison.Ordinal)))
                continue; // its text failed: the page offers to download it whole, which fails the same way
            try
            {
                WikiPageResult r = await new WikiDownloader(client, Picture, titles).RunPageAsync(root, page.Title, cancel);
                (pages, pictures, skippedPictures) = (pages + 1, pictures + r.Pictures, skippedPictures + r.SkippedPictures);
            }
            catch (WikiStopException e)
            {
                skipped.Add(page.Title + ": " + e.Message);
            }
        }
        return new Result(pages, pictures, skipped.Order(StringComparer.Ordinal).ToList(), skippedPictures);
    }

    /// <summary>Downloads the fixture into a new folder; the result and the guidebook's cache folder.</summary>
    public static (Result Result, string Root) Download(WikiFixture wiki = null, IReadOnlyList<string> titles = null)
    {
        string root = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var client = new WikiClient(wiki ?? new WikiFixture(), TimeSpan.Zero);
        return (DownloadAllAsync(client, root, titles ?? Titles).GetAwaiter().GetResult(), root);
    }

    private static readonly Lazy<(Result Result, string Folder, GuidebookData Data)> Shared = new(() =>
    {
        (Result result, string root) = Download();
        string folder = WikiDownloader.WikiFolder(root);
        return (result, folder, GuidebookData.Load(folder));
    });

    /// <summary>The fixture downloaded once (left in the temp folder for the test run).</summary>
    public static (Result Result, string Folder, GuidebookData Data) Downloaded => Shared.Value;
}
