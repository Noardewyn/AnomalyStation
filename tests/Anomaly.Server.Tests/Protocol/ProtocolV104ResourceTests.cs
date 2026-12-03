using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 104 (DV498): a resource holds up to 8192 bytes, so a long icon recipe (a hung wanted poster's) travels whole in
/// a Snapshot's resource table and a Delta's new resources; one byte more is refused.
/// </summary>
public class ProtocolV104ResourceTests
{
    private static string Recipe(int bytes) => "iconops:icons/obj/poster_wanted.dmi|wanted_background|0|" + new string('3', bytes - 56);

    [Fact]
    public void A_recipe_at_the_cap_round_trips_and_one_byte_more_is_refused()
    {
        Assert.Equal(8192, Limits.MaxResourceBytes);
        string longest = Recipe(Limits.MaxResourceBytes);
        Assert.Equal(Limits.MaxResourceBytes, longest.Length);

        Snapshot s = Msg.Snapshot(10, 0, 0, new[] { "/obj/structure/sign/poster/wanted" });
        s.Resources.Add(longest);
        Assert.True(Codec.TryDecode(Codec.Encode(s), out Snapshot back, out ProtocolError error), error.ToString());
        Assert.Equal(longest, Assert.Single(back.Resources));

        Delta d = Msg.Delta(11);
        d.FirstNewResource = 2;
        d.NewResources.Add(longest);
        Assert.True(Codec.TryDecode(Codec.Encode(d), out Delta got, out error), error.ToString());
        Assert.Equal(longest, Assert.Single(got.NewResources));

        Snapshot over = Msg.Snapshot(10, 0, 0, new[] { "/obj/structure/sign/poster/wanted" });
        over.Resources.Add(Recipe(Limits.MaxResourceBytes + 1));
        Assert.Throws<ProtocolException>(() => Codec.Encode(over));
    }
}
