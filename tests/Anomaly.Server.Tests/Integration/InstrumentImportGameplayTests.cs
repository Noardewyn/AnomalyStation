using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The instrument editor's Import a Song through the real server: Bob opens a piano's editor and imports a song pasted into tg's
/// multiline text input, too long for one window action (it goes in UiActPart messages), and the song's lines and tempo are set and
/// sent back to his window.
/// </summary>
public sealed class InstrumentImportGameplayTests
{
    private const int Second = 20;

    private static ServerConfig Config() => new()
    {
        Seed = 11, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, DevCommands = false,
    };

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static UiWindowState Needed(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface)
    {
        UiWindowState window = p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == @interface);
        Assert.True(window != null, "no " + @interface + ": " + string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface)) + "\n" + w.Err);
        return window;
    }

    [Theory]
    [InlineData(3)] // over the 140 bytes of an Action's window action: one part
    [InlineData(120)] // about 9 KB: three parts
    public void Bob_imports_a_pasted_song_into_a_piano(int verses)
    {
        using var w = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(4 * Second);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        int bootRuntimes = w.World.RuntimeErrorCount;
        var piano = In(w, () =>
        {
            var made = Dm.@new<obj_structure_musician_piano>(bobMob.loc);
            Waiting.Detach(made.song.ui_interact(bobMob));
            return made;
        });
        w.Run(Second);

        UiWindowState editor = Needed(w, bob, "InstrumentEditor");
        Assert.True(bob.Session.UiAct(editor.Window, "import_song"));
        w.Run(Second);
        UiWindowState input = Needed(w, bob, "TextInputModal");
        Assert.True(input.Merged.Truthy("multiline"));
        string[] verse = { "E5/0,5,E2-E3-D5/0,5,B2-E-Ab-B4,C5,E2-E3-D/0,5", "An2-A3-A4/0,5,E-A3-C4-E5,E,E2-E3-D5/0,67,C5/2" };
        string song = "BPM: 150\n" + string.Join("\n", Enumerable.Range(0, verses).Select(i => verse[i % 2]));
        Assert.True(bob.Session.UiAct(input.Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of(song)))));
        w.Run(2 * Second);

        Assert.Equal(verses, In(w, () => Dm.length(piano.song.lines)));
        Assert.Equal(4f, In(w, () => piano.song.tempo)); // 600 / 150
        Assert.Equal(verse[0], In(w, () => Dm.str(piano.song.lines[1])));
        UiWindowState after = Needed(w, bob, "InstrumentEditor");
        Assert.Equal(verses, after.Merged.Get("lines").Items.Count);
        Assert.Equal(150, after.Merged.Num("bpm"));
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }
}
