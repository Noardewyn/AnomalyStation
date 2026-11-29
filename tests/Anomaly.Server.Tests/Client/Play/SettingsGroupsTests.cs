using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>The Settings window's foldable groups: the header's arrow says open or folded, and a folded header counts the settings inside.</summary>
public class SettingsGroupsTests
{
    [Fact]
    public void TheArrowSaysOpenOrFolded()
    {
        Assert.Equal("▾ Camera", SettingsGroups.Title("Camera", true));
        Assert.Equal("▸ Quality details", SettingsGroups.Title("Quality details", false));
    }

    [Fact]
    public void TheCountNamesOneSettingOrMany()
    {
        Assert.Equal("· 1 setting", SettingsGroups.Count(1));
        Assert.Equal("· 16 settings", SettingsGroups.Count(16));
    }
}
