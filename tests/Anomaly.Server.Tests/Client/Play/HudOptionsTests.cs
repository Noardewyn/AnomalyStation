using System.Collections.Generic;
using System.IO;
using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>The HUD's own options (<see cref="HudOptions"/>): their <c>hud.</c> lines in the options file.</summary>
public class HudOptionsTests
{
    private static string ShippedDefaults([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        string dir = Path.GetDirectoryName(here);
        while (!File.Exists(Path.Combine(dir, "AnomalyStation.sln")))
            dir = Path.GetDirectoryName(dir);
        return File.ReadAllText(Path.Combine(dir, "godot", "default-options.cfg"));
    }

    // the defaults write no hud. line: a file that never set one loads and saves as before
    [Fact]
    public void AnOptionsFileWithoutHudLinesSavesWithoutThem()
    {
        var errors = new List<string>();
        PlayOptions shipped = PlayOptions.Parse(ShippedDefaults(), errors);
        Assert.Empty(errors);
        Assert.DoesNotContain("hud.", shipped.ToText());
        Assert.DoesNotContain("hud.", new PlayOptions().ToText());
    }

    [Fact]
    public void AnUnknownHudLineIsReportedAndSkipped()
    {
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse("hud.no_such_option=1\n", errors);
        Assert.Single(errors);
        Assert.DoesNotContain("hud.", options.ToText());
    }
}
