using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>The client log keeps a server text whole, on one line.</summary>
public class ServerTextLogTests
{
    [Fact]
    public void ALongChatLineIsLoggedWhole()
    {
        string said = "Alice says, \"" + new string('a', 300) + "\"";
        Assert.Equal("[anomaly] server: " + said, ServerTextLog.LineOf(said));
    }

    [Fact]
    public void ATextOfSeveralLinesIsOneLogLine()
    {
        Assert.Equal("[anomaly] server: first second third", ServerTextLog.LineOf("first\nsecond\nthird"));
        Assert.Equal("[anomaly] server: ", ServerTextLog.LineOf(null));
    }

    [Fact]
    public void NoLineBreakOrControlCharacterSplitsTheLogLine()
    {
        Assert.Equal("[anomaly] server: a b", ServerTextLog.LineOf("a\rb"));
        Assert.Equal("[anomaly] server: a  b", ServerTextLog.LineOf("a\r\nb"));
        Assert.Equal("[anomaly] server: a b c d", ServerTextLog.LineOf("a\u2028b\u2029c\u0085d"));
        Assert.Equal("[anomaly] server: a b c", ServerTextLog.LineOf("a\vb\fc"));
        Assert.Equal("[anomaly] server: a\tb", ServerTextLog.LineOf("a\tb")); // a tab stays: it splits no line
    }
}
