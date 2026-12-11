using Anomaly.Client.Shared;
using Anomaly.Core.Tg;

namespace Anomaly.Server.Tests.Client.Play;

// The painted copy is process-wide: the tests that replace it run while no other test does, so no other test reads it mid-replace.
[CollectionDefinition(nameof(PaintedZoneMapsTests), DisableParallelization = true)]
public sealed class PaintedZoneMapsCollection;

// The client's painted copy of the authored zone maps (ui-overhaul.md section 21): a replaced copy is what the client draws with, a change made to it
// bumps the revision its caches read, and the copy the server reads is never the painted one. Each test that replaces the painted copy puts the
// embedded copy back.
[Collection(nameof(PaintedZoneMapsTests))]
public class PaintedZoneMapsTests
{
    private const string Painted = "icons/mob/painted_zone_test.dmi";

    private static AuthoredZoneMaps OneMap() => AuthoredZoneMaps.Parse("""
        {"format":1,"maps":[{"icon":"icons/mob/painted_zone_test.dmi","state":"painted","dir":2,"size":[1,1],"trim":0,"dirs":1,"checked":true,"rows":["1"]}]}
        """);

    [Fact]
    public void Replace_makes_the_painted_copy_current_and_bumps_the_revision()
    {
        long before = PaintedZoneMaps.Revision;
        AuthoredZoneMaps painted = OneMap();
        try
        {
            PaintedZoneMaps.Replace(painted);
            Assert.Same(painted, PaintedZoneMaps.Current);
            Assert.NotNull(PaintedZoneMaps.Current.Find(Painted, "painted", 2));
            Assert.True(PaintedZoneMaps.Revision > before);
        }
        finally
        {
            PaintedZoneMaps.Replace(null);
        }
    }

    [Fact]
    public void A_scope_wins_over_the_painted_copy_and_the_painted_copy_is_back_after_it()
    {
        try
        {
            PaintedZoneMaps.Replace(OneMap());
            var fixture = new AuthoredZoneMaps();
            using (AuthoredZoneMaps.Scope(fixture))
            {
                Assert.Same(fixture, PaintedZoneMaps.Current);
                Assert.Null(PaintedZoneMaps.Current.Find(Painted, "painted", 2));
            }
            Assert.NotNull(PaintedZoneMaps.Current.Find(Painted, "painted", 2));
        }
        finally
        {
            PaintedZoneMaps.Replace(null);
        }
    }

    [Fact]
    public void Without_a_painted_copy_the_embedded_copy_is_current()
    {
        PaintedZoneMaps.Replace(null);
        Assert.Same(AuthoredZoneMaps.Current, PaintedZoneMaps.Current);
    }

    [Fact]
    public void Changed_bumps_the_revision_after_an_edit_made_in_place()
    {
        try
        {
            PaintedZoneMaps.Replace(OneMap());
            long before = PaintedZoneMaps.Revision;
            Assert.True(PaintedZoneMaps.Current.Remove(Painted, "painted", 2));
            Assert.Null(PaintedZoneMaps.Current.Find(Painted, "painted", 2));
            Assert.Equal(before, PaintedZoneMaps.Revision); // the edit alone is not seen by the caches
            PaintedZoneMaps.Changed();
            Assert.True(PaintedZoneMaps.Revision > before);
        }
        finally
        {
            PaintedZoneMaps.Replace(null);
        }
    }

    [Fact]
    public void An_edit_to_the_painted_copy_leaves_the_server_copy_alone()
    {
        AuthoredZoneMaps server = AuthoredZoneMaps.Current;
        try
        {
            PaintedZoneMaps.Replace(new AuthoredZoneMaps());
            PaintedZoneMaps.Current.Set(OneMap().Maps[0]);
            Assert.NotNull(PaintedZoneMaps.Current.Find(Painted, "painted", 2));
            Assert.Same(server, AuthoredZoneMaps.Current);
            Assert.Null(AuthoredZoneMaps.Current.Find(Painted, "painted", 2));
        }
        finally
        {
            PaintedZoneMaps.Replace(null);
        }
    }
}
