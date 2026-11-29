using System.Collections.Generic;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Maptext;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>DV740: the interface theme. Classic, the default, changes nothing and writes no line; another theme recolours the HUD's chrome.</summary>
[Collection(nameof(HudArtTests))] // the current theme is static: these and the HUD art's tests run one at a time
public class InterfaceThemeTests
{
    public static IEnumerable<object[]> Themes() => Enum.GetValues<UiTheme>().Where(t => t != UiTheme.Classic).Select(t => new object[] { t });

    private static readonly UiTheme[] TgStyles =
    {
        UiTheme.Midnight, UiTheme.Retro, UiTheme.Plasmafire, UiTheme.Slimecore, UiTheme.Operative, UiTheme.Clockwork, UiTheme.Glass, UiTheme.TrasenKnox,
        UiTheme.Detective,
    };

    private static (uint, uint, uint, uint, uint) Chrome()
        => (HudChrome.ChipBack, HudChrome.StorageBack, HudChrome.StorageText, HudChrome.StorageLine, HudChrome.CharacterBack);

    [Fact]
    public void TheDefaultIsClassicWhichWritesNoLineAndKeepsEveryColour()
    {
        var options = new PlayOptions();
        Assert.Equal(UiTheme.Classic, options.Theme);
        Assert.DoesNotContain("ui_theme", options.ToText());
        Assert.Equal(UiTheme.Classic, default(UiTheme)); // a client that never reads the options draws Classic too
        Assert.Null(InterfaceColors.Of(UiTheme.Classic));
        UiTheme was = InterfaceThemes.Current;
        try
        {
            InterfaceThemes.Current = UiTheme.Classic;
            Assert.Equal((UiTokens.DollPanelBack, UiTokens.StoragePanelBack, UiTokens.LocalText, UiTokens.StorageLine, UiTokens.CharacterBack), Chrome());
        }
        finally
        {
            InterfaceThemes.Current = was;
        }
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void AChosenThemeSurvivesTheFile(UiTheme theme)
    {
        string text = new PlayOptions { Theme = theme }.ToText();
        Assert.Contains("ui_theme=" + InterfaceColors.IdOf(theme) + "\n", text);
        var errors = new List<string>();
        Assert.Equal(theme, PlayOptions.Parse(text, errors).Theme);
        Assert.Empty(errors);
    }

    [Fact]
    public void ClassicCanBeNamedAndAnUnknownThemeIsAnError()
    {
        var errors = new List<string>();
        Assert.Equal(UiTheme.Classic, PlayOptions.Parse("ui_theme=classic\n", errors).Theme);
        Assert.Empty(errors);
        Assert.Equal(UiTheme.Classic, PlayOptions.Parse("ui_theme=neon\n", errors).Theme);
        Assert.Single(errors);
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void AThemeHasEveryRoleAndLooksLikeNoOther(UiTheme theme)
    {
        InterfaceColors c = InterfaceColors.Of(theme).Value;
        foreach (string hex in new[] { c.PanelBackground, c.PanelBorder, c.Control, c.Text, c.DimText, c.Accent, c.Selected, c.Danger })
            Assert.Matches("^#[0-9a-f]{6}$", hex);
        Assert.NotEqual(c.PanelBackground, c.Text);
        Assert.DoesNotContain(Enum.GetValues<UiTheme>(), other => other != theme && InterfaceColors.Of(other) == c);
    }

    // tg's HUD styles, by tg's names, each with the background, border and text of tg's own tooltip theme for that style
    [Fact]
    public void ATgHudStyleThemeIsTgsOwnPaletteAndName()
    {
        Assert.Equal(TgStyles.Length + 3, Enum.GetValues<UiTheme>().Length); // Classic, SS14 Neutral, Graphite Ember and tg's nine
        foreach (UiTheme theme in TgStyles)
        {
            string id = InterfaceColors.IdOf(theme);
            Assert.Contains(id, TooltipThemes.Names);
            TooltipTheme tg = TooltipThemes.Get(id);
            InterfaceColors c = InterfaceColors.Of(theme).Value;
            Assert.Equal((Hex(tg.Background), Hex(tg.WrapBorder), Hex(tg.Text)), (c.PanelBackground, c.PanelBorder, c.Text));
        }
        Assert.Equal("Trasen-Knox", InterfaceColors.TitleOf(UiTheme.TrasenKnox));

        static string Hex(uint rgba) => "#" + (rgba >> 8).ToString("x6");
    }

    [Fact]
    public void TheCurrentThemeTellsSurfacesWhenItChangesAndTheChromeTakesItsRolesAtTheTokensAlpha()
    {
        UiTheme was = InterfaceThemes.Current;
        int told = 0;
        void Count() => told++;
        try
        {
            InterfaceThemes.Current = UiTheme.Classic;
            InterfaceThemes.Changed += Count;
            InterfaceThemes.Current = UiTheme.Ss14Neutral; // #171e27 background, #2f3d4d border, #e6edf5 text
            InterfaceThemes.Current = UiTheme.Ss14Neutral;
            Assert.Equal(1, told);
            Assert.Equal(InterfaceColors.Of(UiTheme.Ss14Neutral), InterfaceThemes.Colors);
            Assert.Equal((0x171E27B3u, 0x171E2780u, 0xE6EDF5FFu, 0x2F3D4D80u, 0x171E27FFu), Chrome());
            InterfaceThemes.Current = UiTheme.Classic;
            Assert.Equal(2, told);
            Assert.Null(InterfaceThemes.Colors);
        }
        finally
        {
            InterfaceThemes.Changed -= Count;
            InterfaceThemes.Current = was;
        }
    }

    // The windows read the same table: Classic has none, so Settings, the Esc menu, the chat and tgui windows keep their own colours; a theme
    // recolours only a tgui window in tg's default theme, never one with a theme of its own or the Esc menu's look
    [Fact]
    public void AThemeRecoloursOnlyWindowsInTgsDefaultTheme()
    {
        Assert.Null(InterfaceColors.Of(default)); // Classic: no surface has a palette to take
        Assert.True(InterfaceThemes.RecoloursWindow(null, menuStyle: false)); // a vending machine, a dispenser
        Assert.False(InterfaceThemes.RecoloursWindow("ntos", menuStyle: false)); // an NtOS device keeps its theme
        Assert.False(InterfaceThemes.RecoloursWindow("syndicate", menuStyle: false)); // an uplink keeps its theme
        Assert.False(InterfaceThemes.RecoloursWindow(null, menuStyle: true)); // the changelog takes the menu's tint
    }
}
