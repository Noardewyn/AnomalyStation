using Anomaly.Client.Shared;
using Anomaly.Core.Tg;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>DV723: the client sends the path the server's use in hand answers to.</summary>
public class UseHeldVerbTests
{
    [Fact]
    public void TheClientsPathsAreTheServers()
    {
        Assert.Equal(ClientSeam.UseHeldVerb, PlayOptions.UseHeldVerb);
        Assert.Equal(ClientSeam.AltUseHeldVerb, PlayOptions.AltUseHeldVerb);
    }
}
