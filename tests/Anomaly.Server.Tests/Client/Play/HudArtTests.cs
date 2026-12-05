using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Server.Tests.Client.Render;

namespace Anomaly.Server.Tests.Client.Play;

// InterfaceThemes' state is static: the test that sets it runs while no other test does.
[CollectionDefinition(nameof(HudArtTests), DisableParallelization = true)]
public sealed class HudArtCollection;

/// <summary>
/// DV741: the HUD's art follows the interface theme. With one of tg's nine styles as the theme, any of tg's nine style sheets the server names is
/// drawn from the theme's own sheet; Classic, and a theme with no tg sheet, keep the server's sheet exactly; other sheets are never touched. The
/// icon library reads the theme's sheet in place of the one asked for, and the nine sheets have the states the HUD draws.
/// </summary>
[Collection(nameof(HudArtTests))]
public class HudArtTests
{
    private const string Midnight = "icons/hud/screen_midnight.dmi", Plasmafire = "icons/hud/screen_plasmafire.dmi", Retro = "icons/hud/screen_retro.dmi";

    private static readonly (UiTheme Theme, string Sheet)[] Styles =
    {
        (UiTheme.Midnight, Midnight), (UiTheme.Retro, Retro), (UiTheme.Plasmafire, Plasmafire),
        (UiTheme.Slimecore, "icons/hud/screen_slimecore.dmi"), (UiTheme.Operative, "icons/hud/screen_operative.dmi"),
        (UiTheme.Clockwork, "icons/hud/screen_clockwork.dmi"), (UiTheme.Glass, "icons/hud/screen_glass.dmi"),
        (UiTheme.TrasenKnox, "icons/hud/screen_trasenknox.dmi"), (UiTheme.Detective, "icons/hud/screen_detective.dmi"),
    };

    [Fact]
    public void Each_tg_style_theme_draws_every_style_sheet_from_its_own()
    {
        foreach ((UiTheme theme, string sheet) in Styles)
        foreach ((UiTheme _, string sent) in Styles)
            Assert.Equal(sheet, HudArt.SheetFor(sent, theme));
    }

    [Fact]
    public void Classic_and_a_theme_without_a_tg_sheet_keep_the_servers_sheet_and_other_sheets_are_never_touched()
    {
        foreach (UiTheme theme in new[] { UiTheme.Classic, UiTheme.Ss14Neutral, UiTheme.GraphiteEmber })
        {
            foreach ((UiTheme _, string sent) in Styles)
                Assert.Equal(sent, HudArt.SheetFor(sent, theme));
            Assert.Equal("plasmafire", HudArt.TooltipThemeFor("plasmafire", theme));
        }
        Assert.Equal(default, UiTheme.Classic); // a client that never reads the options draws the server's sheet too
        foreach (UiTheme theme in Enum.GetValues<UiTheme>())
        {
            Assert.Equal("icons/hud/screen_gen.dmi", HudArt.SheetFor("icons/hud/screen_gen.dmi", theme));
            Assert.Equal("icons/hud/screen_alert.dmi", HudArt.SheetFor("icons/hud/screen_alert.dmi", theme));
        }
    }

    [Fact]
    public void The_tooltip_theme_takes_the_themes_style_and_a_machines_own_theme_is_kept()
    {
        Assert.Equal("trasen-knox", HudArt.TooltipThemeFor("midnight", UiTheme.TrasenKnox));
        Assert.Equal("glass", HudArt.TooltipThemeFor("retro", UiTheme.Glass));
        Assert.Equal("pod", HudArt.TooltipThemeFor("pod", UiTheme.Glass));
        Assert.Null(HudArt.TooltipThemeFor(null, UiTheme.Glass));
    }

    [Fact]
    public void The_current_theme_decides_the_sheet()
    {
        UiTheme theme = InterfaceThemes.Current;
        try
        {
            InterfaceThemes.Current = UiTheme.Plasmafire;
            Assert.Equal(Plasmafire, HudArt.Sheet(Midnight));
            Assert.Equal("plasmafire", HudArt.TooltipTheme("midnight"));
            InterfaceThemes.Current = UiTheme.GraphiteEmber;
            Assert.Equal(Midnight, HudArt.Sheet(Midnight));
            InterfaceThemes.Current = UiTheme.Classic;
            Assert.Equal(Retro, HudArt.Sheet(Retro));
            Assert.Equal("retro", HudArt.TooltipTheme("retro"));
        }
        finally
        {
            InterfaceThemes.Current = theme;
        }
    }

    // A 4 x 4 sheet in memory with one solid picture per state.
    private static void AddSheet(MemoryIconFiles files, string resource, params (string State, uint Color)[] states)
    {
        string path = resource[..^4];
        var json = new System.Text.StringBuilder("{\"version\":\"4.0\",\"width\":4,\"height\":4,\"sheetWidth\":").Append(4 * states.Length)
            .Append(",\"sheetHeight\":4,\"states\":[");
        var sheet = new Raster(4 * states.Length, 4);
        for (int i = 0; i < states.Length; i++)
        {
            json.Append(i > 0 ? "," : "").Append("{\"name\":\"").Append(states[i].State).Append("\",\"dirs\":1,\"frames\":1,\"delays\":null,\"loop\":0,")
                .Append("\"rewind\":false,\"movement\":false,\"hotspot\":null,\"first\":0,\"rects\":[[").Append(4 * i).Append(",0,4,4]]}");
            for (int x = 0; x < 4; x++)
            for (int y = 0; y < 4; y++)
                sheet.Set(4 * i + x, y, states[i].Color);
        }
        files.Text(path + ".json", json.Append("]}").ToString());
        files.Files[path + ".png"] = PngEncoder.Encode(sheet, 6, 8, 0, false);
    }

    [Fact]
    public void Storage_cells_follow_the_current_theme_when_the_same_column_is_redrawn()
    {
        var files = new MemoryIconFiles();
        foreach ((UiTheme theme, string sheet) in Styles)
            AddSheet(files, sheet, (LiveHud.BlankSlotState, Tint(theme)));
        var library = new IconLibrary(files) { SheetAlias = HudArt.Sheet };
        UiTheme original = InterfaceThemes.Current;
        try
        {
            foreach (UiTheme theme in Enum.GetValues<UiTheme>().Append(UiTheme.Classic))
            {
                InterfaceThemes.Current = theme;
                var expected = Styles.Any(style => style.Theme == theme) ? theme : UiTheme.Midnight;
                Assert.True(library.GetSheet(Midnight).TryGetState(LiveHud.BlankSlotState, out IIconState slot));
                Assert.Equal(Tint(expected), slot.Get(0, 0).Get(0, 0));
            }
        }
        finally
        {
            InterfaceThemes.Current = original;
        }

        static uint Tint(UiTheme theme) => ((uint)theme + 1u) << 24 | 0xFFu;
    }

    [Fact]
    public void A_state_the_themes_sheet_lacks_is_drawn_from_the_servers_and_a_missing_sheet_leaves_the_other()
    {
        const uint Blue = 0x0000FFFF, Orange = 0xFF8000FF;
        var files = new MemoryIconFiles();
        AddSheet(files, Midnight, ("hand_l", Blue), ("palette", Blue));
        AddSheet(files, Retro, ("hand_l", Orange));
        var library = new IconLibrary(files) { SheetAlias = r => HudArt.SheetFor(r, UiTheme.Retro) };

        Assert.True(library.TryGetIcon(Midnight, out IIcon drawn));
        Assert.True(drawn.TryGetState("hand_l", out IIconState hand));
        Assert.Equal(Orange, hand.Get(0, 0).Get(0, 0));
        Assert.True(drawn.TryGetState("palette", out IIconState palette), "Retro has no palette: Midnight's is drawn");
        Assert.Equal(Blue, palette.Get(0, 0).Get(0, 0));
        Assert.False(drawn.TryGetState("nothing", out _));
        // the theme's sheet read as itself has no fallback (Classic with Retro sent keeps tg's sheet exactly)
        Assert.True(library.TryGetIcon(Retro, out IIcon retro));
        Assert.False(retro.TryGetState("palette", out _));

        // a theme whose sheet is not in the files: the server's sheet alone; the background path agrees
        var slime = new IconLibrary(files) { SheetAlias = r => HudArt.SheetFor(r, UiTheme.Slimecore), Background = true };
        bool got = false, pending = true;
        IIcon fromServer = null;
        for (int i = 0; i < 400 && pending; i++)
        {
            got = slime.TryGetIconNow(Midnight, out fromServer, out pending);
            if (pending)
                Thread.Sleep(5);
        }
        Assert.True(got);
        Assert.True(fromServer.TryGetState("hand_l", out IIconState blue));
        Assert.Equal(Blue, blue.Get(0, 0).Get(0, 0));
    }

    [RealIconsFact]
    public void The_library_reads_the_themes_sheet_and_the_nine_sheets_have_the_states_the_hud_draws()
    {
        IconLibrary library = RealIcons.NewLibrary();
        Assert.True(library.TryGetIcon(Midnight, out IIcon midnight));
        library.SheetAlias = r => HudArt.SheetFor(r, UiTheme.Plasmafire);
        Assert.True(library.TryGetIcon(Midnight, out IIcon drawn));
        Assert.True(library.TryGetIcon(Plasmafire, out IIcon plasmafire));
        Assert.Same(((IconSheet)plasmafire).States, ((IconSheet)drawn).States); // Plasmafire's states, with Midnight's behind them
        Assert.NotSame(midnight, drawn);
        Assert.True(library.TryGetIcon(Midnight, out IIcon drawnAgain));
        Assert.Same(drawn, drawnAgain);
        library.SheetAlias = null;
        Assert.True(library.TryGetIcon(Midnight, out IIcon again));
        Assert.Same(midnight, again);

        // every state of Midnight's sheet is in each style's sheet but "palette", which nothing draws (Operative, Trasen-Knox, Detective and
        // Retro have none); Retro's back, id and pocket have four directions where Midnight's have one, its south one first
        foreach (string state in new[] { "hand_l", "hand_r", "pocket", "id", "back", "template", "template_small", "zone_sel", "act_resist", "combat_off", "combat" })
        foreach ((UiTheme theme, string sheet) in Styles)
        {
            Assert.True(library.TryGetIcon(sheet, out IIcon icon), sheet);
            Assert.True(icon.TryGetState(state, out IIconState _), $"{theme} has no {state}");
        }
    }
}
