using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Anomaly.Server.Admin;
using Anomaly.Server.Tests.Integration;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 107 (docs/ai/specs/protocol.md section 111): the InternetSound, FilePrompt and FilePart messages, the Ogg Vorbis check that
/// guards what a client sends and what yt-dlp makes, and the way the server builds yt-dlp's argument list.
/// </summary>
public class ProtocolV107Tests
{
    [Fact]
    public void AnInternetSoundRoundTripsAndOneOutOfRangeIsRefused()
    {
        byte[] ogg = OggFixture.Make();
        foreach (var message in new[]
        {
            new InternetSoundMessage(InternetSoundKind.Play, 1, 100, ogg),
            new InternetSoundMessage(InternetSoundKind.Play, uint.MaxValue, 1, ogg),
            new InternetSoundMessage(InternetSoundKind.Stop, 0, 0, null),
        })
        {
            byte[] bytes = Codec.Encode(message);
            Assert.True(Codec.TryDecode(bytes, out InternetSoundMessage decoded, out ProtocolError error), error.ToString());
            Assert.Equal(message.Kind, decoded.Kind);
            Assert.Equal(message.Id, decoded.Id);
            Assert.Equal(message.Volume, decoded.Volume);
            Assert.Equal(message.Track, decoded.Track);
            Assert.Equal(bytes, Codec.Encode(decoded));
        }

        Assert.Throws<ProtocolException>(() => Codec.Encode(new InternetSoundMessage(InternetSoundKind.Play, 0, 50, ogg)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new InternetSoundMessage(InternetSoundKind.Play, 1, 101, ogg)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new InternetSoundMessage(InternetSoundKind.Play, 1, 50, new byte[] { 1, 2, 3, 4, 5 }))); // not an Ogg file
        Assert.Throws<ProtocolException>(() => Codec.Encode(new InternetSoundMessage(InternetSoundKind.Play, 1, 50, null)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new InternetSoundMessage(InternetSoundKind.Stop, 1, 0, null)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new InternetSoundMessage(InternetSoundKind.Stop, 0, 0, ogg)));
        var huge = new byte[Limits.MaxInternetSoundBytes + 1];
        "OggS"u8.CopyTo(huge);
        Assert.Throws<ProtocolException>(() => Codec.Encode(new InternetSoundMessage(InternetSoundKind.Play, 1, 50, huge)));

        byte[] good = Codec.Encode(new InternetSoundMessage(InternetSoundKind.Play, 1, 50, ogg));
        Assert.False(Codec.TryDecode(good.AsSpan(0, good.Length - 1), out InternetSoundMessage _, out _));
        Assert.False(Codec.TryDecode(good.Concat(new byte[] { 0 }).ToArray(), out InternetSoundMessage _, out _));
        byte[] notOgg = good.ToArray();
        notOgg[^ogg.Length] = (byte)'X';
        Assert.False(Codec.TryDecode(notOgg, out InternetSoundMessage _, out _));
        byte[] stop = Codec.Encode(new InternetSoundMessage(InternetSoundKind.Stop, 0, 0, null));
        stop[2] = 1; // a stop that names a sound
        Assert.False(Codec.TryDecode(stop, out InternetSoundMessage _, out _));
    }

    [Fact]
    public void AFilePromptRoundTripsAndOneOutOfRangeIsRefused()
    {
        var prompt = new FilePromptMessage(7, "Select a .ogg file to upload to the jukebox.", ".ogg", 8 * 1024 * 1024);
        byte[] bytes = Codec.Encode(prompt);
        Assert.True(bytes.Length <= Limits.MaxFilePromptBytes);
        Assert.True(Codec.TryDecode(bytes, out FilePromptMessage decoded, out ProtocolError error), error.ToString());
        Assert.Equal(prompt, decoded);
        Assert.Equal(bytes, Codec.Encode(decoded));
        Assert.True(Codec.TryDecode(Codec.Encode(new FilePromptMessage(1, "Lua", "", 1)), out FilePromptMessage any, out _));
        Assert.Equal("", any.Filter);
        Assert.True(Codec.TryDecode(Codec.Encode(new FilePromptMessage(1, "Lua", ".lua,.txt", 1)), out FilePromptMessage _, out _));

        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePromptMessage(0, "x", ".ogg", 1)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePromptMessage(1, "", ".ogg", 1)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePromptMessage(1, "x", ".ogg", 0)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePromptMessage(1, "x", ".ogg", Limits.MaxPickedFileBytes + 1)));
        foreach (string filter in new[] { "ogg", ".", ".o gg", ".ogg,", "*.ogg", ".ogg;.txt", ".tooooooooolong" })
            Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePromptMessage(1, "x", filter, 1)));
        Assert.False(Codec.TryDecode(bytes.AsSpan(0, bytes.Length - 1), out FilePromptMessage _, out _));
        Assert.False(Codec.TryDecode(bytes.Concat(new byte[] { 0 }).ToArray(), out FilePromptMessage _, out _));
    }

    [Fact]
    public void AFilesPartsFitTheServersFragmentsAndPutBackTheWholeFile()
    {
        var file = new byte[Limits.MaxPickedFileBytes];
        new Random(7).NextBytes(file);
        List<byte[]> parts = Codec.EncodeFileParts(9, "Track+5.ogg", file);
        Assert.Equal((file.Length + Limits.MaxFilePartBytes - 1) / Limits.MaxFilePartBytes, parts.Count);
        var whole = new List<byte>();
        for (int i = 0; i < parts.Count; i++)
        {
            Assert.True(parts[i].Length <= Limits.MaxFilePartMessageBytes);
            Assert.True(Codec.TryDecode(parts[i], out FilePart part, out ProtocolError error), error.ToString());
            Assert.Equal(9u, part.Id);
            Assert.Equal(file.Length, part.Total);
            Assert.Equal(whole.Count, part.Offset);
            Assert.Equal(i == 0 ? "Track+5.ogg" : null, part.Name); // the name comes with the first part only
            Assert.Equal(parts[i], Codec.Encode(part));
            whole.AddRange(part.Bytes);
        }

        Assert.Equal(file, whole);
        Assert.Throws<ProtocolException>(() => Codec.EncodeFileParts(9, "x.ogg", new byte[Limits.MaxPickedFileBytes + 1]));

        // the refusal to pick a file: one part with a total of 0, and no name
        byte[] refusal = Assert.Single(Codec.EncodeFileParts(9, "ignored.ogg", null));
        Assert.True(Codec.TryDecode(refusal, out FilePart none, out _));
        Assert.Equal(new FilePart(9, null, 0, 0, Array.Empty<byte>()).Total, none.Total);
        Assert.Null(none.Name);
        Assert.Empty(none.Bytes);
    }

    [Fact]
    public void AFilePartThatBreaksTheRulesIsRefused()
    {
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(0, "a.ogg", 10, 0, new byte[10])));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(1, "a.ogg", 10, 0, new byte[11]))); // past the total
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(1, "a.ogg", 10, 5, new byte[6])));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(1, null, 10, 0, new byte[10]))); // the first part has the name
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(1, "", 10, 0, new byte[10])));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(1, "a.ogg", 10, 5, new byte[5]))); // a later part has none
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(1, "a.ogg", Limits.MaxPickedFileBytes + 1, 0, new byte[10])));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(1, "a.ogg", 10, 0, Array.Empty<byte>())));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(1, "a.ogg", 0, 0, Array.Empty<byte>()))); // the refusal has no name
        Assert.Throws<ProtocolException>(() => Codec.Encode(new FilePart(1, null, Limits.MaxPickedFileBytes, 0, new byte[Limits.MaxFilePartBytes + 1])));
        byte[] good = Codec.Encode(new FilePart(1, "a.ogg", 10, 0, new byte[10]));
        Assert.False(Codec.TryDecode(good.AsSpan(0, good.Length - 1), out FilePart _, out _));
        Assert.False(Codec.TryDecode(good.Concat(new byte[] { 0 }).ToArray(), out FilePart _, out _));
    }

    [Fact]
    public void OnlyAnOggVorbisFilePassesTheCheck()
    {
        byte[] ogg = OggFixture.Make(seconds: 125);
        Assert.True(OggVorbis.TryRead(ogg, out OggVorbisInfo info, out string why), why);
        Assert.Equal((2, OggFixture.SampleRate), (info.Channels, info.SampleRate));
        Assert.Equal(125, info.Seconds, 0.01);
        Assert.True(OggVorbis.TryRead(OggFixture.Make(seconds: 3, bytes: 300_000), out OggVorbisInfo big, out why), why);
        Assert.Equal(3, big.Seconds, 0.01);

        Assert.False(OggVorbis.IsOggVorbis(Array.Empty<byte>()));
        Assert.False(OggVorbis.IsOggVorbis(new byte[100]));
        Assert.False(OggVorbis.IsOggVorbis("MZ this is a program"u8.ToArray().Concat(new byte[100]).ToArray()));
        Assert.False(OggVorbis.IsOggVorbis(ogg.AsSpan(0, 40))); // cut inside the identification header
        byte[] opus = ogg.ToArray();
        "OpusHead"u8.CopyTo(opus.AsSpan(28)); // an Ogg stream of another codec
        Assert.False(OggVorbis.IsOggVorbis(opus));
        byte[] noFraming = ogg.ToArray();
        noFraming[28 + 29] = 0;
        Assert.False(OggVorbis.IsOggVorbis(noFraming));
        byte[] noRate = ogg.ToArray();
        noRate[28 + 12] = noRate[28 + 13] = noRate[28 + 14] = noRate[28 + 15] = 0;
        Assert.False(OggVorbis.IsOggVorbis(noRate));
        byte[] noStart = ogg.ToArray();
        noStart[5] = 0; // the first page does not begin a stream
        Assert.False(OggVorbis.IsOggVorbis(noStart));
    }

    [Theory]
    [InlineData("https://example.test/watch?v=abc")]
    [InlineData("http://example.test/a b")]
    [InlineData("https://example.test/$(rm -rf /)")]
    [InlineData("https://example.test/a;b&c|d`e`\"f'g")]
    [InlineData("-o /etc/passwd")]
    [InlineData("--exec calc")]
    [InlineData("https://example.test/\"; calc; \"")]
    public void YtDlpGetsTheUrlAsOneArgumentAfterTheDashesWhateverItHolds(string url)
    {
        foreach (IReadOnlyList<string> arguments in new[] { YtDlpSounds.LookupArguments(url), YtDlpSounds.DownloadArguments(url, "folder", null), YtDlpSounds.DownloadArguments(url, "folder", "ffmpeg dir; calc") })
        {
            Assert.Equal(url, arguments[^1]);
            Assert.Equal("--", arguments[^2]);
            Assert.Single(arguments, a => a == url);
            // nothing before the dashes is built from the URL
            Assert.DoesNotContain(arguments.Take(arguments.Count - 1), a => a.Contains("example.test", StringComparison.Ordinal) || a == url);
        }

        Assert.Contains("--dump-single-json", YtDlpSounds.LookupArguments(url));
        IReadOnlyList<string> download = YtDlpSounds.DownloadArguments(url, "folder", "C:/ffmpeg");
        Assert.Contains("--audio-format", download);
        Assert.Equal("vorbis", download[download.ToList().IndexOf("--audio-format") + 1]);
        Assert.Equal("C:/ffmpeg", download[download.ToList().IndexOf("--ffmpeg-location") + 1]);
        Assert.DoesNotContain("--ffmpeg-location", YtDlpSounds.DownloadArguments(url, "folder", null));
        // yt-dlp's own config files (--exec, -o, cookies) are not read, and one finished download is not an "abort" (--max-downloads ends with exit code 101)
        Assert.Contains("--ignore-config", YtDlpSounds.LookupArguments(url));
        Assert.Contains("--ignore-config", download);
        Assert.DoesNotContain("--max-downloads", download);
        // a program name or a path with spaces is one argument too: the host starts it with an argument list and no shell
        Assert.DoesNotContain(YtDlpSounds.LookupArguments(url), a => a.StartsWith("cmd", StringComparison.Ordinal) || a == "/c");
    }

    [Theory]
    [InlineData("https://example.test/a", true)]
    [InlineData("http://example.test/a", true)]
    [InlineData("HTTPS://EXAMPLE.TEST/A?x=1&y=2", true)]
    [InlineData("ftp://example.test/a", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("ytsearch:something", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("example.test/a", false)]
    [InlineData("-o x", false)]
    [InlineData("https://", false)]
    [InlineData("https://example.test/a\nb", false)]
    [InlineData("https://example.test/a\0b", false)]
    [InlineData("", false)]
    public void OnlyAnHttpAddressIsFetchable(string url, bool fetchable) => Assert.Equal(fetchable, YtDlpSounds.IsFetchable(url));

    [Theory]
    [InlineData("http://localhost/a")]
    [InlineData("http://LOCALHOST./a")]
    [InlineData("http://x.localhost/a")]
    [InlineData("http://127.0.0.1/a")]
    [InlineData("http://127.5.5.5:8080/a")]
    [InlineData("http://0.0.0.0/a")]
    [InlineData("http://10.1.2.3/a")]
    [InlineData("http://172.16.0.1/a")]
    [InlineData("http://172.31.255.255/a")]
    [InlineData("http://192.168.1.1/a")]
    [InlineData("http://169.254.169.254/latest/meta-data")]
    [InlineData("http://2130706433/a")]
    [InlineData("http://0x7f.1/a")]
    [InlineData("http://[::1]/a")]
    [InlineData("http://[::]/a")]
    [InlineData("http://[fe80::1]/a")]
    [InlineData("http://[fc00::1]/a")]
    [InlineData("http://[fd12:3456::1]/a")]
    [InlineData("http://[::ffff:127.0.0.1]/a")]
    [InlineData("http://[::ffff:10.0.0.1]/a")]
    [InlineData("http://[::ffff:169.254.169.254]/a")]
    [InlineData("http://user@127.0.0.1/a")]
    public void AnInternalHostIsNotFetchable(string url) => Assert.False(YtDlpSounds.IsFetchable(url));

    [Theory]
    [InlineData("http://172.15.0.1/a")]
    [InlineData("http://172.32.0.1/a")]
    [InlineData("http://8.8.8.8/a")]
    [InlineData("http://[2001:4860:4860::8888]/a")]
    [InlineData("https://www.youtube.com/watch?v=abc")]
    public void APublicHostIsFetchable(string url) => Assert.True(YtDlpSounds.IsFetchable(url));

    [Fact]
    public void AnAddressOverTheLimitIsNotFetchable() => Assert.False(YtDlpSounds.IsFetchable("https://example.test/" + new string('a', YtDlpSounds.MaxUrlLength)));

    [Fact]
    public void YtDlpsMetadataIsReadAsTgReadsIt()
    {
        InternetSoundResult ok = YtDlpSounds.ParseLookup("""{"title":"A Song","webpage_url":"https://example.test/w","artist":"Someone","upload_date":"20240131","album":null,"duration":125.5,"url":"https://cdn.test/a"}""");
        Assert.True(ok.Done);
        Assert.Null(ok.Error);
        Assert.Equal(new InternetSoundInfo("A Song", "https://example.test/w", "Someone", "20240131", "", 125.5), ok.Info);

        // a stream with no end is refused at the lookup, and a playlist or a page with no length has none
        Assert.NotNull(YtDlpSounds.ParseLookup("""{"title":"x","is_live":true,"duration":10}""").Error);
        Assert.Equal(0, YtDlpSounds.ParseLookup("""{"title":"x"}""").Info.Seconds);
        Assert.Equal(0, YtDlpSounds.ParseLookup("""{"title":"x","duration":"long"}""").Info.Seconds);

        foreach (string bad in new[] { "", "not json", "[1,2]", "\"text\"", "{\"title\":", new string('[', 100) + new string(']', 100) })
        {
            InternetSoundResult result = YtDlpSounds.ParseLookup(bad);
            Assert.True(result.Done);
            Assert.True(result.BadJson, bad);
            Assert.NotNull(result.Error);
        }
    }

    [Fact]
    public void AFetchedTrackIsKeptOnlyWhenItIsAnOggVorbisFileWithinTheCaps()
    {
        var sounds = new YtDlpSounds("yt-dlp");
        InternetSoundResult kept = sounds.Keep(OggFixture.Make(seconds: 120));
        Assert.Null(kept.Error);
        Assert.NotEqual(0u, kept.SoundId);
        Assert.NotNull(sounds.Track(kept.SoundId));
        Assert.Null(sounds.Track(kept.SoundId + 100));

        Assert.NotNull(sounds.Keep(Array.Empty<byte>()).Error);
        Assert.NotNull(sounds.Keep(new byte[1000]).Error); // not an Ogg file
        Assert.NotNull(sounds.Keep("MZ"u8.ToArray()).Error);
        Assert.NotNull(sounds.Keep(OggFixture.Make(seconds: 60 * 60)).Error); // an hour
        Assert.NotNull(sounds.Keep(OggFixture.Make(seconds: 1, bytes: Limits.MaxInternetSoundBytes + 1)).Error); // over the size cap

        // only the latest tracks stay in memory
        uint first = kept.SoundId;
        for (int i = 0; i < YtDlpSounds.KeptTracks; i++)
            Assert.Null(sounds.Keep(OggFixture.Make(seconds: 2)).Error);
        Assert.Null(sounds.Track(first));
    }

    [Fact]
    public void ABadAddressIsAFailedJobAndNothingRuns()
    {
        var sounds = new YtDlpSounds("a program that does not exist");
        foreach (string url in new[] { "ytsearch:x", "file:///x", "-o x", "" })
        {
            long job = sounds.Begin(false, url);
            InternetSoundResult result = sounds.Poll(job);
            Assert.True(result.Done, url);
            Assert.NotNull(result.Error);
            Assert.True(sounds.Poll(job).Error != null); // a job nobody holds any more is a failed one
        }
    }
}
