using System.IO;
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
    [RealIconsFact]
    public void Detached_hand_plaques_match_their_themed_siblings_pixel_for_pixel_in_silhouette()
    {
        var library = RealIcons.NewLibrary();
        foreach (string sheet in new[] { Midnight, Plasmafire, "icons/hud/screen_operative.dmi" })
        {
            Assert.True(library.TryGetIcon(sheet, out IIcon icon), sheet);
            foreach ((string action, string sibling) in new[] { ("act_drop", "act_rest"), ("act_swap", "act_resist") })
            {
                Assert.True(icon.TryGetState(action, out IIconState originalState));
                Assert.True(icon.TryGetState(sibling, out IIconState siblingState));
                Raster source = originalState.Get(0, 0), template = siblingState.Get(0, 0);
                var repaired = HudArt.ShortPlaque(source, template);
                Assert.True(repaired.HasValue, $"{sheet} {action}");
                (Raster picture, HudRect bounds) = repaired.Value;
                Assert.Equal(sheet.Contains("operative") ? (30f, 14f) : (32f, 15f), (bounds.Width, bounds.Height));
                var nativeColors = new HashSet<uint>();
                for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    nativeColors.Add(source.Get(x, y));
                    nativeColors.Add(template.Get(x, y));
                    uint originalAlpha = template.Get(x, y) & 0xff, repairedAlpha = picture.Get(x, y) & 0xff;
                    Assert.Equal(originalAlpha == 0, repairedAlpha == 0);
                    Assert.Equal(originalAlpha >= BillboardMath.PickAlpha, repairedAlpha >= BillboardMath.PickAlpha);
                }
                Assert.False(template.Pixels.SequenceEqual(picture.Pixels));
                for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    Assert.Contains(picture.Get(x, y), nativeColors);
                HudRect place = HudFrame.FitArt(new HudRect(5, 5, 40, 20), (bounds.Width, bounds.Height));
                HudRect texture = HudFrame.KeyPicture(place, bounds, picture.Width, picture.Height, 0, 0);
                var picker = new HudPicker(new PlaqueSurface(new HudDrawn(1, texture, picture, 0, 0)));
                Assert.Equal(1, picker.PickScreen(place.Left + place.Width / 2, place.Top + place.Height / 2).Id);
                Assert.False(picker.PickScreen(place.Left + .1f, place.Top + .1f).IsHit);
            }
        }
    }

    private sealed class PlaqueSurface(HudDrawn plaque) : IHudSurface
    {
        public void Collect(List<HudDrawn> drawn) => drawn.Add(plaque);
    }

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
        foreach (UiTheme theme in new[] { UiTheme.Classic, UiTheme.Ss14Neutral })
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
            foreach ((UiTheme _, string sent) in Styles)
                Assert.Equal(HudArt.GraphiteEmberSheet, HudArt.Sheet(sent));
            Assert.Equal("midnight", HudArt.TooltipTheme("midnight"));
            InterfaceThemes.Current = UiTheme.Classic;
            Assert.Equal(Retro, HudArt.Sheet(Retro));
            Assert.Equal("retro", HudArt.TooltipTheme("retro"));
        }
        finally
        {
            InterfaceThemes.Current = theme;
        }
    }

    [Fact]
    public void Graphite_Ember_loads_the_embedded_atlas_and_mirrors_only_its_hand_boxes()
    {
        UiTheme previous = InterfaceThemes.Current;
        try
        {
            var files = new MemoryIconFiles();
            AddSheet(files, Midnight, ("fallback", 0x112233ff));
            var library = new IconLibrary(files) { SheetAlias = HudArt.Sheet };
            InterfaceThemes.Current = UiTheme.GraphiteEmber;
            Assert.True(library.TryGetIcon(Midnight, out IIcon icon));
            var sheet = Assert.IsType<IconSheet>(icon);
            using Stream png = typeof(IconLibrary).Assembly.GetManifestResourceStream("screen_graphite_ember.png");
            using var bytes = new MemoryStream();
            png.CopyTo(bytes);
            Raster source = PngDecoder.Decode(bytes.ToArray());
            // the atlas is drawn in tg's orientation, so its hand boxes load as every other sheet's do (DV212): mirrored
            using Stream json = typeof(IconLibrary).Assembly.GetManifestResourceStream("screen_graphite_ember.json");
            using var jsonText = new StreamReader(json);
            Raster mirrored = PngDecoder.Decode(bytes.ToArray());
            HandBoxes.Mirror(HudArt.GraphiteEmberSheet, IconSheet.Parse(jsonText.ReadToEnd(), mirrored), mirrored);
            string[] handStates = { "hand_l", "hand_r", "lhandactive", "rhandactive" };

            Assert.Equal(62, sheet.States.Count);
            Assert.Equal(66, sheet.States.Sum(state => state.Frames));
            Assert.Equal(new[] { 3d, 3d, 3d, 3d }, sheet.Find("act_sleep_flick").Delays);
            Assert.Equal(new[] { 2d, 1d }, sheet.Find("act_resist_on").Delays);
            foreach (IconState state in sheet.States)
            {
                Assert.True(sheet.TryGetState(state.Name, out IIconState pictures));
                for (int frame = 0; frame < state.Frames; frame++)
                {
                    var (left, top, width, height) = state.Rects[frame];
                    Raster picture = pictures.Get(0, frame);
                    Raster expected = handStates.Contains(state.Name) ? mirrored : source;
                    for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        Assert.Equal(expected.Get(left + x, top + y), picture.Get(x, y));
                }
            }
            foreach (string name in handStates)
            {
                var (left, top, width, height) = sheet.Find(name).Rects[0];
                bool differs = false;
                for (int y = 0; y < height && !differs; y++)
                for (int x = 0; x < width && !differs; x++)
                    differs = source.Get(left + x, top + y) != mirrored.Get(left + x, top + y);
                Assert.True(differs, name); // the mirror changed the hand box, so the comparison above is not vacuous
            }
            Assert.True(sheet.TryGetState("fallback", out _));
            InterfaceThemes.Current = UiTheme.Midnight;
            Assert.True(library.TryGetIcon(Midnight, out IIcon midnight));
            Assert.False(midnight.TryGetState("uniform", out _));
        }
        finally
        {
            InterfaceThemes.Current = previous;
        }
    }

    [RealIconsFact]
    public void Retro_keeps_its_native_storage_grid()
    {
        var library = RealIcons.NewLibrary();
        var files = new DirectoryIconFiles(RealIcons.Root);
        Assert.True(files.TryRead("icons/hud/screen_retro.json", out byte[] json));
        Assert.True(files.TryRead("icons/hud/screen_retro.png", out byte[] png));
        IconSheet native = IconSheet.Parse(System.Text.Encoding.UTF8.GetString(json), PngDecoder.Decode(png));

        foreach (UiTheme theme in new[] { UiTheme.Classic, UiTheme.Retro })
        {
            library.SheetAlias = resource => HudArt.SheetFor(resource, theme);
            Assert.True(library.TryGetIcon(theme == UiTheme.Classic ? Retro : Midnight, out IIcon retro));
            foreach (string name in new[] { "storage_cell", "storage_corner_topleft", "storage_corner_topright",
                "storage_corner_bottomleft", "storage_corner_bottomright", "storage_rowjoin_left", "storage_rowjoin_right" })
            {
                Assert.True(native.TryGetState(name, out IIconState from), name);
                Assert.True(retro.TryGetState(name, out IIconState drawn), name);
                Assert.Equal(from.Get(0, 0).Pixels, drawn.Get(0, 0).Pixels);
            }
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
                if (theme == UiTheme.GraphiteEmber)
                    continue; // The embedded atlas has its own pixel regression below.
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
