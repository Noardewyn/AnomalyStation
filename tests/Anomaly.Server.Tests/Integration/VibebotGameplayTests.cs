using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The vibebot through the real server and a headless client: a switched-on vibebot spots Bob on his birthday, picks him as its party
/// target (vibebot_ai.dm, the party_friend strategy) and plays him the birthday song on its piano synthesizer (vibebot_ai.dm:22); Bob's
/// client hears the notes, the legacy piano's note files.
/// </summary>
public class VibebotGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    [Fact]
    public void A_vibebot_plays_the_birthday_song_to_bob_and_his_client_hears_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16511, TimeoutSteps = 4000 });
        // the synthesizer plays the legacy piano's note files (play_legacy.dm), which fexists finds in the server's sound index
        // (godot/assets/tg/sound/index.json lists all 88); the rig's test index lists two
        var lengths = new Dictionary<string, float>(RigSoundLengths.Lengths);
        foreach (char note in "ABCDEFG")
            foreach (string acc in new[] { "b", "n" })
                for (int oct = 1; oct <= 9; oct++)
                    lengths.TryAdd($"sound/runtime/instruments/piano/{note}{acc}{oct}.ogg", 20f);
        Do(w, () => SoundLengths.Install(w.World, lengths));
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(Second);
        var runtimes = new List<string>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); previous?.Invoke(e); };
        string Runtimes() => string.Join("\n----\n", runtimes);
        var heard = new List<SoundEvent>();
        bob.Session.Replica.SoundsReceived += events => heard.AddRange(events);

        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        mob_living_basic_bot_vibebot bot = null;
        Do(w, () =>
        {
            ADD_TRAIT(bobMob, TRAIT_BIRTHDAY_BOY, "test");
            turf here = get_turf(bobMob);
            bot = Dm.@new<mob_living_basic_bot_vibebot>(locate(Dm.num(here.x) + 2, Dm.num(here.y), Dm.num(here.z)));
            bot.bot_access_flags = Dm.bitand(bot.bot_access_flags, Dm.bitnot(BOT_COVER_LOCKED));
            bot.set_mode_flags(Dm.bitor(bot.bot_mode_flags, BOT_MODE_ON));
            bot.turn_on();
        });
        var piano = In(w, () => ((datum_ai_controller)bot.ai_controller).blackboard[BB_SONG_INSTRUMENT] as obj_item_instrument_piano_synth);
        Assert.NotNull(piano);

        bool playing = false;
        for (int i = 0; i < 20 && !playing; i++)
        {
            w.Run(Second / 2);
            playing = In(w, () => Dm.truthy(piano.song.playing));
        }
        Assert.True(playing, "the vibebot plays for Bob; runtimes: " + Runtimes());
        Assert.StartsWith("G4/0.5,G4/0.25,A4/0.5", In(w, () => Dm.str(piano.song.lines[1]))); // the birthday song
        w.Run(4 * Second);
        // one file per note, on any free channel
        List<string> notes = heard.Where(e => e.Kind == SoundKind.Play).Select(e => e.File ?? bob.Session.Replica.SoundPath(e.Path))
            .Where(path => path != null && path.StartsWith("sound/runtime/instruments/piano/", StringComparison.Ordinal)).ToList();
        output.WriteLine(string.Join("\n", notes));
        Assert.True(notes.Count >= 4, "Bob's client heard the piano's notes: " + heard.Count + " events");
        Assert.True(runtimes.Count == 0, Runtimes());
    }
}
