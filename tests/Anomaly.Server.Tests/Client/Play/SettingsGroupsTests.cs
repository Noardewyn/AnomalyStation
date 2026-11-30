using System.Collections.Generic;
using System.IO;
using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// The Settings window's foldable groups: the header's arrow says open or folded, a folded header counts the settings inside, and the
/// options file remembers the groups the player opened or folded (<c>settings_groups</c>, written only when there is one).
/// </summary>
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

    // an options file from before the groups were remembered reads and writes exactly as it did
    [Fact]
    public void AnOlderFileLoadsAndSavesUnchanged()
    {
        string here = Path.GetDirectoryName(Path.GetFullPath(typeof(SettingsGroupsTests).Assembly.Location));
        while (!File.Exists(Path.Combine(here, "AnomalyStation.sln")))
            here = Path.GetDirectoryName(here);
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse(File.ReadAllText(Path.Combine(here, "godot", "default-options.cfg")), errors);
        Assert.Empty(errors);
        Assert.Empty(options.GroupsOpen);
        string text = options.ToText();
        Assert.DoesNotContain("settings_groups", text);
        Assert.Equal(text, PlayOptions.Parse(text).ToText());
        Assert.Equal(new PlayOptions().ToText(), PlayOptions.Parse(new PlayOptions().ToText()).ToText());
    }

    [Fact]
    public void ARoundTripKeepsTheOpenedAndFoldedGroups()
    {
        var options = new PlayOptions();
        options.GroupsOpen["graphics.quality_details"] = true;
        options.GroupsOpen["gameplay.camera"] = false;
        string text = options.ToText();
        Assert.Contains("\nsettings_groups=-gameplay.camera,+graphics.quality_details\n", text);
        PlayOptions read = PlayOptions.Parse(text);
        Assert.Equal(options.GroupsOpen, read.GroupsOpen);
        Assert.Equal(text, read.ToText());
    }

    // a hand-edited line keeps its good words; an id this build has no group for is kept, and the panel ignores it
    [Fact]
    public void TheLineIsReadTolerantly()
    {
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse("settings_groups=+tts.languages, junk,,-Bad Id,+,-future.group\n", errors);
        Assert.Empty(errors);
        Assert.Equal(new Dictionary<string, bool> { ["tts.languages"] = true, ["future.group"] = false }, options.GroupsOpen);
        Assert.Empty(PlayOptions.Parse("settings_groups=\n").GroupsOpen);
    }
}
