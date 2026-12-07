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
    public void DockedLayoutRoundTripsIndependentlyOfCompactAndHands()
    {
        var errors = new List<string>();
        PlayOptions old = PlayOptions.Parse("hud.containers=compact\nhud.hands=together\n", errors);
        Assert.Equal(HudLayoutKind.Upstream, old.Hud.Layout);
        Assert.Equal(0, old.Hud.PanelWidth);

        old.Hud.Layout = HudLayoutKind.Docked;
        old.Hud.PanelWidth = 540;
        PlayOptions saved = PlayOptions.Parse(old.ToText(), errors);
        Assert.Equal(HudLayoutKind.Docked, saved.Hud.Layout);
        Assert.Equal(540, saved.Hud.PanelWidth);
        Assert.Equal(ContainerView.Compact, saved.Hud.Containers);
        Assert.Equal(HandsArrangement.Together, saved.Hud.Hands);

        saved.Hud.Layout = HudLayoutKind.Upstream;
        PlayOptions current = PlayOptions.Parse(saved.ToText(), errors);
        Assert.Equal(HudLayoutKind.Upstream, current.Hud.Layout);
        Assert.Equal(540, current.Hud.PanelWidth);
        Assert.Empty(errors);
    }

    // DV791: belt cells show by default in Docked and the default writes no line; hiding them writes one, and upstream's row has no cells to hide
    [Fact]
    public void BeltCellsAreShownInDockedUnlessHidden()
    {
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse("hud.layout=docked\n", errors);
        Assert.True(options.Hud.BeltCellsShown);
        Assert.DoesNotContain("hud.belt_cells", options.ToText());

        PlayOptions hidden = PlayOptions.Parse("hud.layout=docked\nhud.belt_cells=hidden\n", errors);
        Assert.False(hidden.Hud.BeltCellsShown);
        Assert.Contains("hud.belt_cells=hidden", hidden.ToText());
        Assert.Empty(errors);
        Assert.True(PlayOptions.Parse("hud.belt_cells=hidden\n", errors).Hud.BeltCellsShown); // upstream: not a Docked option
    }

    // the retired public dock saved its own lines; they load without an error and nothing of them is kept
    [Fact]
    public void ARetiredPublicDockLineLoadsWithoutError()
    {
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse(
            "hud.layout=current\nhud.dock_width=540\nhud.dock_order=map,status,chat\nhud.dock_locked=on\nhud.dock_vitals=125\n"
            + "hud.dock_height.map=224\nhud.dock_float.status=42,96\n", errors);
        Assert.Empty(errors);
        Assert.Equal(HudLayoutKind.Upstream, options.Hud.Layout);
        Assert.DoesNotContain("dock_", options.ToText());
    }

    [Fact]
    public void DockedPaneHeightsLockAndLooksRoundTrip()
    {
        var errors = new List<string>();
        var options = new PlayOptions();
        HudOptions hud = options.Hud;
        (hud.Layout, hud.MapHeightPercent, hud.StatusHeightPercent, hud.ChatHeightPercent, hud.PanesLocked) = (HudLayoutKind.Docked, 30, 20, 40, true);
        (hud.BarSide, hud.ViewCentre, hud.VitalsSize, hud.ChatText) = (DockSide.Left, ViewCentring.Screen, VitalsSize.Large, 20);
        hud.KeyButtonsHidden.Add(TgKeyButton.FloorChanger);

        HudOptions saved = PlayOptions.Parse(options.ToText(), errors).Hud;
        Assert.Empty(errors);
        Assert.Equal((30, 20, 40, true), (saved.MapHeightPercent, saved.StatusHeightPercent, saved.ChatHeightPercent, saved.PanesLocked));
        Assert.Equal((DockSide.Left, ViewCentring.Screen, VitalsSize.Large, 20), (saved.BarSide, saved.ViewCentre, saved.VitalsSize, saved.ChatText));
        Assert.Contains(TgKeyButton.FloorChanger, saved.KeyButtonsHidden);
    }

    [Fact]
    public void ChangingBeltHandPlacementPreservesLegacySlotKeyHandSize()
    {
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse("hud.hands=together\n", errors);
        Assert.Equal(HandsArrangement.Together, options.Hud.HandBoxSize(false));
        options.Hud.SetBeltHandPlacement(HandsArrangement.Split);
        options.Hud.Layout = HudLayoutKind.Docked;
        PlayOptions saved = PlayOptions.Parse(options.ToText(), errors);
        Assert.Empty(errors);
        Assert.Equal(HandsArrangement.Split, saved.Hud.HandBoxSize(true));
        Assert.Equal(HandsArrangement.Together, saved.Hud.HandBoxSize(false));
        Assert.Equal(HudLayoutKind.Docked, saved.Hud.Layout);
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
