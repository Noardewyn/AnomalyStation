using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.World;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Render;

/// <summary>
/// DEVIATION(DV1082): the picture of a dead basic mob is turned on its side. A basic mob's picture is turned only when its posture says it lies limp
/// (a dead one); a carbon's turn comes from the server's own transform, and a standing or live lying basic mob keeps tg's picture.
/// </summary>
public class BasicMobLyingTests
{
    private const string Alien = "/mob/living/basic/alien";
    private const string Human = "/mob/living/carbon/human";

    private sealed class Source : IAppearanceSource
    {
        public readonly Dictionary<TableRef, AppearanceEntry> Entries = new();
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => Entries.TryGetValue(reference, out entry);
        public string ResolveString(TableRef reference) => "s" + reference.Index;
        public string ResolveResource(TableRef reference) => "r" + reference.Index;
    }

    private static (Source Source, VisInsets Insets, TableRef Look) Picture()
    {
        var source = new Source();
        TableRef look = new(1, false);
        source.Entries[look] = new AppearanceEntry { Layer = 3f, PixelY = 4 };
        return (source, new VisInsets(source), look);
    }

    private static TableRef Turn(Source source, VisInsets insets, TableRef look, string type, byte posture, bool turnable = true)
        => BasicMobLying.TurnedLook(insets, source, look, type, posture, turnable);

    private static float[] TransformOf(VisInsets insets, TableRef look)
    {
        Assert.True(insets.TryGetAppearance(look, out AppearanceEntry entry));
        return entry.Transform;
    }

    // matrix.Turn works in float: cos 90 is about 6e-17, not 0
    private static void AssertNear(float[] expected, float[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
            Assert.True(Math.Abs(expected[i] - actual[i]) < 1e-5f, $"component {i}: expected {expected[i]}, got {actual[i]}");
    }

    [Fact]
    public void A_dead_basic_mob_lying_limp_gets_a_turned_copy_that_keeps_the_rest_of_the_picture()
    {
        var (source, insets, look) = Picture();

        TableRef turned = Turn(source, insets, look, Alien, PostureBits.Encode(true, 90, limp: true));
        Assert.NotEqual(look, turned);
        AssertNear(new float[] { 0, 1, 0, -1, 0, 0 }, TransformOf(insets, turned));
        Assert.True(insets.TryGetAppearance(turned, out AppearanceEntry copy));
        Assert.Equal(4, copy.PixelY); // the rest of the picture is kept
        Assert.Equal(turned, Turn(source, insets, look, Alien, PostureBits.Encode(true, 90, limp: true))); // the same copy again
        Assert.Null(source.Entries[look].Transform); // the run's entry is not changed
    }

    [Fact]
    public void The_turn_is_clockwise_to_the_side_the_angle_names()
    {
        var (source, insets, look) = Picture();

        (double x, double y) = Apply(TransformOf(insets, Turn(source, insets, look, Alien, PostureBits.Encode(true, 90, limp: true))));
        Assert.Equal((1d, 0d), (Math.Round(x, 6), Math.Round(y, 6))); // the picture's top goes east

        (x, y) = Apply(TransformOf(insets, Turn(source, insets, look, Alien, PostureBits.Encode(true, 270, limp: true))));
        Assert.Equal((-1d, 0d), (Math.Round(x, 6), Math.Round(y, 6))); // and west
    }

    private static (double X, double Y) Apply(float[] m) => new Affine(m[0], m[1], m[2], m[3], m[4], m[5]).Apply(0, 1); // the picture's top

    [Fact]
    public void The_turn_keeps_the_pictures_own_scale()
    {
        // a larger basic mob's picture is scaled by its transform; the turn comes after the scale, so the picture stays twice as big
        AssertNear(new float[] { 0, 2, 0, -2, 0, 0 }, BasicMobLying.Turned(new float[] { 2, 0, 0, 0, 2, 0 }, 90));
    }

    [Fact]
    public void Carbons_standing_live_flat_untyped_and_unknown_looks_keep_their_look()
    {
        var (source, insets, look) = Picture();
        TableRef unknown = new(9, false);

        Assert.Equal(look, Turn(source, insets, look, Human, PostureBits.Encode(true, 90, limp: true))); // the server turns a carbon's picture itself
        Assert.Equal(look, Turn(source, insets, look, Alien, PostureBits.Encode(false, 0))); // standing
        Assert.Equal(look, Turn(source, insets, look, Alien, PostureBits.Encode(true, 90))); // a live knocked-down basic mob (not limp): tg's picture
        Assert.Equal(look, Turn(source, insets, look, Alien, PostureBits.Encode(true, 0, limp: true))); // no side to turn to
        Assert.Equal(look, Turn(source, insets, look, null, PostureBits.Encode(true, 90, limp: true)));
        Assert.Equal(look, Turn(source, insets, look, Alien, PostureBits.Encode(true, 90, limp: true), turnable: false)); // drawn flat
        Assert.Equal(unknown, Turn(source, insets, unknown, Alien, PostureBits.Encode(true, 90, limp: true))); // unknown: as it is
    }
}
