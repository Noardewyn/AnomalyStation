using System.IO;
using Anomaly.Client.Shared.Audio;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Tools.Sounds;
using Xunit.Abstractions;
using Anomaly.Server.Tests.M3Maps.R4;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;
using SoundIndexEntry = Anomaly.Client.Shared.Audio.SoundIndexEntry;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's legacy MIDI instruments through the real server with headless clients: the sound tool indexes each note's .mid under its
/// tg path with the committed Ogg render, the server reads that index (its lengths, and fexists for play_legacy.dm's note check),
/// Alice plays a song on a space violin, and Bob's client gets the notes' .mid paths, which its index resolves to the renders.
/// </summary>
public class MidiInstrumentGameplayTests(ITestOutputHelper output) : IDisposable
{
    private const int Second = 20;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "anomaly-midi-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, true);
        }
        catch (IOException)
        {
        }
    }

    private static string Fixture()
    {
        for (string dir = AppContext.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
        {
            string candidate = Path.Combine(dir, "tests", "fixtures", "maps", "t2", "multiz");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new InvalidOperationException("tests/fixtures/maps/t2/multiz not found");
    }

    /// <summary>
    /// The sound tool's copy over a clone holding only the violin's .mid names (the copy reads the renders, not the .mid bytes), with
    /// the committed renders: the index file it writes.
    /// </summary>
    private string IndexTheViolin()
    {
        string rendered = SoundToolOptions.DefaultRenderedDirectory();
        string violin = Path.Combine(rendered, "sound", "runtime", "instruments", "violin");
        Assert.True(Directory.Exists(violin), "the committed violin renders: " + violin);
        string tg = Path.Combine(_root, "tg");
        foreach (string render in Directory.GetFiles(violin, "*.ogg"))
        {
            string mid = Path.Combine(tg, "sound", "runtime", "instruments", "violin", Path.ChangeExtension(Path.GetFileName(render), ".mid"));
            Directory.CreateDirectory(Path.GetDirectoryName(mid));
            File.WriteAllBytes(mid, Array.Empty<byte>());
        }
        string outDir = Path.Combine(_root, "out");
        var log = new StringWriter();
        Assert.Equal(0, SoundCopier.Run(new SoundToolOptions(tg, outDir, false, rendered), log, log));
        return Path.Combine(outDir, "sound", "index.json");
    }

    [Fact]
    public void Alice_plays_a_violin_and_bob_hears_its_midi_notes_from_their_renders()
    {
        string indexFile = IndexTheViolin();
        IReadOnlyDictionary<string, float> violinLengths = ServerHost.ReadSoundIndex(indexFile, out string error);
        Assert.Null(error);
        Assert.Equal(97, violinLengths.Count);

        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17731, TimeoutSteps = 4000 }, MapJoinTests.MapConfig("multiz", Fixture()), strict: false);
        // the rig's lengths and the violin's, as a server whose index the sound tool wrote with the renders
        var lengths = new Dictionary<string, float>(RigSoundLengths.Lengths);
        foreach (var (path, ds) in violinLengths)
            lengths[path] = ds;
        SoundLengths.Install(w.Host.World, lengths);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(2 * Second);
        var runtimes = new List<string>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); previous?.Invoke(e); };
        var heard = new List<SoundEvent>();
        bob.Session.Replica.SoundsReceived += events => heard.AddRange(events);

        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        obj_item_instrument_violin violin = null;
        using (w.World.Enter())
        {
            turf here = get_turf(aliceMob);
            Waiting.NoSleep(bobMob.forceMove(here));
            violin = Dm.@new<obj_item_instrument_violin>(here);
            Waiting.NoSleep(aliceMob.put_in_active_hand(violin));
            violin.song.ParseSong(aliceMob, "BPM: 120\nC,E,G,C5");
            violin.song.start_playing(aliceMob);
            Assert.True(Dm.truthy(violin.song.playing), "the violin plays");
        }
        w.Run(4 * Second);

        // the notes come as tg's .mid paths: play_legacy.dm found them (fexists through the index) and played them
        List<string> notes = heard.Where(e => e.Kind == SoundKind.Play).Select(e => e.File ?? bob.Session.Replica.SoundPath(e.Path))
            .Where(path => path != null && path.StartsWith("sound/runtime/instruments/violin/", StringComparison.Ordinal)).ToList();
        output.WriteLine(string.Join("\n", notes));
        Assert.Contains("sound/runtime/instruments/violin/Cn3.mid", notes);
        Assert.Contains("sound/runtime/instruments/violin/En3.mid", notes);
        Assert.Contains("sound/runtime/instruments/violin/Gn3.mid", notes);
        Assert.Contains("sound/runtime/instruments/violin/Cn5.mid", notes);

        // Bob's client resolves each to its Ogg render (the sound library loads the index's file as Ogg Vorbis)
        SoundIndex index = SoundIndex.Load(indexFile, out string problem);
        Assert.Null(problem);
        string assets = Path.GetDirectoryName(Path.GetDirectoryName(indexFile));
        foreach (string note in notes.Distinct())
        {
            Assert.True(index.TryGet(note, out SoundIndexEntry entry), note + " is in the client's index");
            Assert.Equal("ogg", entry.Format);
            Assert.Equal(Path.ChangeExtension(note, ".ogg"), entry.File);
            OggInfo info = OggInfo.Read(File.ReadAllBytes(Path.Combine(assets, entry.File)));
            Assert.True(info.Channels == 1 && info.Deciseconds > 2, note + ": " + info);
        }
        Assert.True(runtimes.Count == 0, string.Join("\n----\n", runtimes));
    }
}
